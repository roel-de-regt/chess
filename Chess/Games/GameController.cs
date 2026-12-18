using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Chess.Books;
using Chess.Core;
using Chess.Engine;
using Chess.Engine.Evaluators;

namespace Chess.Games;

public enum PlayerType
{
    Human,
    Computer
}

public sealed class GameController : IDisposable
{
    public OpeningBook OpeningBook { get; } = new();
    private IChessEngine? _engine;
    private readonly Func<IChessEngine> _createEngine;
    private GamePosition? _finishedLineEnd;
    private CancellationTokenSource? _search;
    private readonly Stack<(GamePosition Position, bool Browsing)> _redo = new();
    private readonly Action<Action> _dispatchClockEvent;
    private ChessClock? _clock;
    private bool _clockHasStarted;
    private bool _awaitingFirstTouch;
    private bool _clockPaused;
    private bool _evaluatingMove;
    private bool _browsing;
    private PlayerType _whitePlayer;
    private PlayerType _blackPlayer;
    
    public PlayerType WhitePlayer { get => _whitePlayer; init => _whitePlayer = value; }
    public PlayerType BlackPlayer { get => _blackPlayer; init => _blackPlayer = value; }

    public Game Game { get; private set; }
    public GamePosition CurrentPosition { get; private set; }
    public bool IsThinking { get; private set; }
    public ClockState? ClockState => _clock?.State;
    public bool ClockHasStarted => _clockHasStarted;
    public bool IsClockRunning => _clock?.IsRunning == true;
    public bool IsClockPaused => _clockPaused;
    public bool IsWaitingForFirstTouch => _awaitingFirstTouch ||
        ((_browsing || _clockHasStarted) && !_clockPaused && !IsClockRunning &&
         CurrentPlayer == PlayerType.Human && CanToggleClock);
    public Side? TimedOutSide => _browsing ? null : Game.Result switch
    {
        GameResult.WhiteLoosesOnTime => Side.White,
        GameResult.BlackLoosesOnTime => Side.Black,
        _ => null
    };
    public bool ClockHasExpired => _clock?.HasExpired == true || TimedOutSide is not null;
    public bool IsGameFinished => (Game.Result != GameResult.Unfinished &&
        (!_browsing || ReferenceEquals(CurrentPosition, _finishedLineEnd))) ||
        CurrentPosition.Position.State is PositionState.Checkmate or PositionState.Stalemate;
    public bool CanToggleClock => _clock is not null && !_evaluatingMove && !_awaitingFirstTouch && !ClockHasExpired && !IsGameFinished;

    private bool CanPlayTimedTurn => _clock is null || IsClockRunning;
    public bool CanHumanMove => (CanPlayTimedTurn || IsWaitingForFirstTouch) && CurrentPlayer == PlayerType.Human &&
        !IsGameFinished;
    public bool CanUndoMove => FindUndoPosition() is not null;
    public bool CanRedoMove => _redo.Count != 0 || CurrentPosition.Continuation is not null;

    public event EventHandler? StateChanged;
    public event EventHandler? ClockTicked;

    private PlayerType CurrentPlayer => GetPlayer(CurrentPosition);

    private PlayerType GetPlayer(GamePosition position)
        => position.Position.SideToMove == Side.White ? WhitePlayer : BlackPlayer;

    public GameController()
        : this(action => action())
    {
    }

    public GameController(Action<Action> dispatchClockEvent)
        : this(dispatchClockEvent, static () => new ChessEngine<AdvancedEvaluator, EvaluationState>())
    {
    }

    internal GameController(Action<Action> dispatchClockEvent, Func<IChessEngine> createEngine)
    {
        ArgumentNullException.ThrowIfNull(dispatchClockEvent);
        _dispatchClockEvent = dispatchClockEvent;
        _createEngine = createEngine;
        Game = new Game();
        Game.Changed += OnGameChanged;
        CurrentPosition = Game.InitialPosition;
    }

    public Task SetHumanSideAsync(Side side)
    {
        var whitePlayer = side == Side.White ? PlayerType.Human : PlayerType.Computer;
        var blackPlayer = side == Side.Black ? PlayerType.Human : PlayerType.Computer;
        if (WhitePlayer == whitePlayer && BlackPlayer == blackPlayer)
            return Task.CompletedTask;

        if (_evaluatingMove)
            _clock?.Resume();
        CancelSearch();
        SetPlayers(whitePlayer, blackPlayer);
        if (_browsing && CurrentPlayer == PlayerType.Computer && CurrentPosition.Continuation is { } reply)
        {
            _redo.Clear();
            Navigate(reply.To, browsing: true);
            return Task.CompletedTask;
        }

        if (!_browsing && _awaitingFirstTouch && CurrentPlayer == PlayerType.Computer)
            TryStartClock();
        return ContinueTurnsAsync();
    }

    private void SetPlayers(PlayerType white, PlayerType black)
    {
        _whitePlayer = white;
        _blackPlayer = black;
    }

    public Task LoadGameAsync(Game game)
        => LoadGameAsync(game, null);

    public Task LoadGameAsync(Game game, Side? humanSide)
    {
        ArgumentNullException.ThrowIfNull(game);
        OpeningBook.Release();
        CancelSearch();
        if (humanSide is { } side)
        {
            SetPlayers(
                side == Side.White ? PlayerType.Human : PlayerType.Computer,
                side == Side.Black ? PlayerType.Human : PlayerType.Computer);
        }

        if (!ReferenceEquals(Game, game))
            _engine = null;

        _redo.Clear();
        _browsing = false;
        Game.Changed -= OnGameChanged;
        Game = game;
        Game.Changed += OnGameChanged;
        CurrentPosition = GetMainLineEnd();
        _finishedLineEnd = game.Result == GameResult.Unfinished ? null : CurrentPosition;

        LoadClock();
        // PGN imports retain the selected sides and resume at the end of the main line.
        if (_clock is not null && WhitePlayer != BlackPlayer &&
            !IsGameFinished && !CurrentPosition.IsThreefoldRepetition && !ClockHasExpired)
        {
            if (CurrentPlayer == PlayerType.Computer)
                TryStartClock();
            else
                _awaitingFirstTouch = true;
        }

        return ContinueTurnsAsync();
    }

    public async Task ToggleClockAsync()
    {
        if (_clock is not { } clock || !CanToggleClock)
            return;

        if (clock.IsRunning)
        {
            clock.Pause();
            _clockPaused = !clock.HasExpired;
            CancelSearch();
            StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (TryStartClock())
            await ContinueTurnsAsync();
    }

    public void TouchPiece()
    {
        if (!IsWaitingForFirstTouch || !CanHumanMove || !TryStartClock())
            return;

        // Keep the board's in-progress pointer gesture intact.
        ClockTicked?.Invoke(this, EventArgs.Empty);
    }

    private bool TryStartClock()
    {
        if (_browsing)
        {
            ResumePlay();
            UpdateTurn();
            if (IsGameFinished)
            {
                StateChanged?.Invoke(this, EventArgs.Empty);
                return false;
            }
        }

        var clock = _clock!;
        _awaitingFirstTouch = false;
        _clockPaused = false;
        CurrentPosition.ClockState ??= clock.State;
        if (_clockHasStarted)
            clock.Resume();
        else
            clock.Start();
        _clockHasStarted = true;
        return true;
    }

    public Task PlayHumanMoveAsync(Move move,
        Func<GamePosition, CancellationToken, Task>? evaluateMove = null)
    {
        if (!CanHumanMove || !MoveGenerator.GetLegalMoves(CurrentPosition.Position).Contains(move))
            return Task.CompletedTask;

        TouchPiece();
        if (!CanHumanMove)
            return Task.CompletedTask;

        if (_browsing)
        {
            ResumePlay();
            UpdateTurn();
            if (IsGameFinished)
                return ContinueTurnsAsync();
        }

        _redo.Clear();
        if (TryApplyMove(move, MoveOrigin.Human))
            CurrentPosition.IncomingMove!.PromoteVariation(toMainLine: true);
        return ContinueTurnsAsync(evaluateMove);
    }

    public bool ResumeAfterComputerMove(GamePosition position)
    {
        if (!ReferenceEquals(position.Game, Game) ||
            position.IncomingMove is not { } move ||
            GetPlayer(move.From) != PlayerType.Computer ||
            GetPlayer(position) != PlayerType.Human ||
            !ReferenceEquals(FindSurvivingPosition(position), position))
        {
            return false;
        }

        if (!ReferenceEquals(position, CurrentPosition) || (!_browsing && Game.Result != GameResult.Unfinished))
        {
            _redo.Clear();
            Navigate(position, browsing: true);
        }

        return true;
    }

    public void UndoMove()
    {
        if (FindUndoPosition() is not { } position)
            return;

        _redo.Push((CurrentPosition, _browsing));
        Navigate(position, browsing: true);
    }

    public void RedoMove()
    {
        if (_redo.TryPop(out var previous))
        {
            Navigate(previous.Position, previous.Browsing);
        }
        else if (CurrentPosition.Continuation is { } move)
        {
            var position = move.To;
            while (GetPlayer(position) == PlayerType.Computer && position.Continuation is { } next)
                position = next.To;

            Navigate(position, browsing: position.Continuation is not null);
        }
    }

    private void Navigate(GamePosition position, bool browsing)
    {
        CancelSearch();
        OpeningBook.Release();
        CurrentPosition = position;
        _browsing = browsing;
        RestoreClock();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private GamePosition? FindUndoPosition()
    {
        // Return to the last turn at which the human could choose a move.
        for (var position = CurrentPosition.IncomingMove?.From;
             position is not null;
             position = position.IncomingMove?.From)
        {
            if (GetPlayer(position) == PlayerType.Human)
                return position;
        }

        return null;
    }

    private async Task ContinueTurnsAsync(Func<GamePosition, CancellationToken, Task>? evaluateMove = null)
    {
        UpdateTurn();
        if (!IsThinking)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        using var search = new CancellationTokenSource();
        _search = search;
        var token = search.Token;

        try
        {
            if (evaluateMove != null)
            {
                // The move and its increment are already recorded. Hold the clock
                // without entering the user-visible paused state.
                _evaluatingMove = true;
                _clock?.Pause();
                try
                {
                    StateChanged?.Invoke(this, EventArgs.Empty);
                    token.ThrowIfCancellationRequested();
                    await evaluateMove(CurrentPosition, token);
                }
                finally
                {
                    // Undo, load and side changes take ownership of the clock.
                    if (ReferenceEquals(_search, search))
                    {
                        _evaluatingMove = false;
                        _clock?.Resume();
                    }
                }
                token.ThrowIfCancellationRequested();
            }

            while (IsThinking)
            {
                StateChanged?.Invoke(this, EventArgs.Empty);
                var position = CurrentPosition;
                token.ThrowIfCancellationRequested();
                if (OpeningBook.ChooseMove(position) is { } bookMove)
                {
                    _redo.Clear();
                    TryApplyMove(bookMove, MoveOrigin.OpeningBook);
                    UpdateTurn();
                    continue;
                }

                var engine = _engine ??= _createEngine();
                var history = position.GetPositionHistory();
                var clock = _clock;
                var result = await Task.Run(() =>
                {
                    // Cancellation can leave the previous search unwinding on a worker thread.
                    lock (engine)
                    {
                        token.ThrowIfCancellationRequested();
                        var budget = TimeManager.GetBudget(position, clock?.State);
                        return engine.FindBestMove(position.Position, history, budget.SoftLimit, budget.HardLimit, token);
                    }
                }, token);
                token.ThrowIfCancellationRequested();

                if (result.BestMove == Move.None)
                    throw new InvalidOperationException("The computer did not return a move for the current position.");

                _redo.Clear();
                TryApplyMove(result.BestMove, MoveOrigin.Search);
                UpdateTurn();
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_search, search))
            {
                _search = null;
                if (IsThinking)
                {
                    IsThinking = false;
                    StateChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }
    }

    private bool TryApplyMove(Move move, MoveOrigin origin)
    {
        var state = _clock?.MakeMove();
        if (state is not null && _clock!.SideToMove == CurrentPosition.Position.SideToMove)
            return false;

        CurrentPosition = CurrentPosition.PlayContinuation(move, origin).To;
        // A book reply may end the line before the next computer turn.
        if (OpeningBook.IsOpen && CurrentPlayer == PlayerType.Human)
            OpeningBook.GetCandidates(CurrentPosition);
        if (state is not null)
            CurrentPosition.ClockState = state;
        return true;
    }

    private void LoadClock()
    {
        _clock?.Dispose();
        _clock = null;
        _clockHasStarted = false;
        _awaitingFirstTouch = false;
        _clockPaused = false;
        if (Game.TimeControl.Mode is not (TimeControlMode.Standard or TimeControlMode.Hourglass))
            return;

        var clock = new ChessClock(Game.TimeControl);
        _clock = clock;
        clock.Tick += (_, _) => _dispatchClockEvent(() =>
        {
            if (ReferenceEquals(_clock, clock))
                ClockTicked?.Invoke(this, EventArgs.Empty);
        });
        clock.TimeExpired += (_, side) => _dispatchClockEvent(() =>
        {
            if (!ReferenceEquals(_clock, clock) || !clock.HasExpired ||
                _browsing || CurrentPosition.Position.SideToMove != side || Game.Result != GameResult.Unfinished)
                return;

            FinishGame(side == Side.White ? GameResult.WhiteLoosesOnTime : GameResult.BlackLoosesOnTime,
                GameTermination.TimeForfeit);
            StateChanged?.Invoke(this, EventArgs.Empty);
        });
        RestoreClock();
    }

    private void RestoreClock()
    {
        if (_clock is not { } clock)
            return;

        clock.Pause();
        var position = CurrentPosition;
        clock.SetPosition(position.Position.SideToMove, position.ClockState, position.Position.MoveNumber);
    }

    private void OnGameChanged(object? sender, EventArgs e)
    {
        var redoChanged = _redo.Any(entry => !ReferenceEquals(FindSurvivingPosition(entry.Position), entry.Position));
        if (redoChanged)
            _redo.Clear();

        // A structural edit can replace the completed line while another position is displayed.
        var resultCleared = _finishedLineEnd is not null && !ReferenceEquals(_finishedLineEnd, GetMainLineEnd());
        if (resultCleared)
        {
            ResetResult();
            CancelSearch();
            _browsing = true;
        }

        var survivingPosition = FindSurvivingPosition(CurrentPosition);

        if (ReferenceEquals(survivingPosition, CurrentPosition))
        {
            if (redoChanged || resultCleared)
                StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        CancelSearch();
        OpeningBook.Release();
        CurrentPosition = survivingPosition;
        _browsing = true;
        RestoreClock();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private static GamePosition FindSurvivingPosition(GamePosition position)
    {
        var survivingPosition = position;
        for (var move = position.IncomingMove; move is not null; move = move.From.IncomingMove)
            if (!ReferenceEquals(move, move.From.Continuation) && !move.From.Alternatives.Contains(move))
                survivingPosition = move.From;

        return survivingPosition;
    }

    private GamePosition GetMainLineEnd()
    {
        var position = Game.InitialPosition;
        while (position.Continuation is { } move)
            position = move.To;

        return position;
    }

    private void ResetResult()
    {
        Game.SetResult(GameResult.Unfinished);
        _finishedLineEnd = null;
    }

    private void ResumePlay()
    {
        ResetResult();
        _browsing = false;
        CurrentPosition.IncomingMove?.PromoteVariation(toMainLine: true);
    }

    private void FinishGame(GameResult result, GameTermination termination)
    {
        OpeningBook.Release();
        Game.SetResult(result, termination);
        _finishedLineEnd = GetMainLineEnd();
        _awaitingFirstTouch = false;
        _clockPaused = false;
        _clock?.Pause();
        if (_clock?.State is { } state)
            CurrentPosition.ClockState = state;

        CancelSearch();
    }

    private void UpdateTurn()
    {
        if (!_browsing && Game.Result == GameResult.Unfinished)
        {
            var position = CurrentPosition.Position;
            switch (position.State)
            {
                case PositionState.Checkmate:
                    FinishGame(position.SideToMove == Side.White ? GameResult.BlackWins : GameResult.WhiteWins,
                        GameTermination.Checkmate);
                    break;
                case PositionState.Stalemate:
                    FinishGame(GameResult.Draw, GameTermination.Stalemate);
                    break;
                default:
                    if (CurrentPosition.IsThreefoldRepetition)
                        FinishGame(GameResult.Draw, GameTermination.ThreefoldRepetition);
                    break;
            }
        }

        IsThinking = !_browsing && CanPlayTimedTurn && Game.Result == GameResult.Unfinished &&
            CurrentPlayer == PlayerType.Computer;
    }

    private void CancelSearch()
    {
        var search = _search;
        _search = null;
        _evaluatingMove = false;
        search?.Cancel();
        IsThinking = false;
    }

    public void Dispose()
    {
        OpeningBook.Dispose();
        Game.Changed -= OnGameChanged;
        CancelSearch();
        _clock?.Dispose();
        _clock = null;
        _engine = null;
    }
}
