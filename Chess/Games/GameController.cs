using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    private const int SearchDepth = 8;
    private ChessEngine<PositionalEvaluator, PositionalState>? _engine;
    private CancellationTokenSource? _search;
    private readonly Stack<(GamePosition Position, bool Browsing)> _redo = new();
    private bool _browsing;
    private PlayerType _whitePlayer;
    private PlayerType _blackPlayer;
    
    public PlayerType WhitePlayer { get => _whitePlayer; init => _whitePlayer = value; }
    public PlayerType BlackPlayer { get => _blackPlayer; init => _blackPlayer = value; }

    public Game Game { get; private set; }
    public GamePosition CurrentPosition { get; private set; }
    public bool IsThinking { get; private set; }
    public bool CanHumanMove => CurrentPlayer == PlayerType.Human &&
        (_browsing
            ? CurrentPosition.Position.State is not (PositionState.Checkmate or PositionState.Stalemate)
            : Game.Result == GameResult.Unfinished);
    public bool CanUndoMove => FindUndoPosition() is not null;
    public bool CanRedoMove => _redo.Count != 0 || CurrentPosition.Continuation is not null;

    public event EventHandler? StateChanged;

    private PlayerType CurrentPlayer => GetPlayer(CurrentPosition);

    private PlayerType GetPlayer(GamePosition position)
        => position.Position.SideToMove == Side.White ? WhitePlayer : BlackPlayer;

    public GameController()
    {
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

        CancelSearch();
        _whitePlayer = whitePlayer;
        _blackPlayer = blackPlayer;
        if (_browsing && CurrentPlayer == PlayerType.Computer && CurrentPosition.Continuation is { } reply)
        {
            _redo.Clear();
            Navigate(reply.To, browsing: true);
            return Task.CompletedTask;
        }

        return ContinueTurnsAsync();
    }

    public Task LoadGameAsync(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        CancelSearch();
        if (!ReferenceEquals(Game, game))
            _engine = null;

        _redo.Clear();
        _browsing = false;
        Game.Changed -= OnGameChanged;
        Game = game;
        Game.Changed += OnGameChanged;
        CurrentPosition = game.InitialPosition;
        while (CurrentPosition.Continuation is { } move)
            CurrentPosition = move.To;

        return ContinueTurnsAsync();
    }

    public Task PlayHumanMoveAsync(Move move)
    {
        if (!CanHumanMove || !MoveGenerator.GetLegalMoves(CurrentPosition.Position).Contains(move))
            return Task.CompletedTask;

        _redo.Clear();
        _browsing = false;
        Game.Result = GameResult.Unfinished;
        ApplyMove(move);
        CurrentPosition.IncomingMove!.PromoteVariation(toMainLine: true);
        return ContinueTurnsAsync();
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
        CurrentPosition = position;
        _browsing = browsing;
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

    private async Task ContinueTurnsAsync()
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
        var engine = _engine ??= new ChessEngine<PositionalEvaluator, PositionalState>();

        try
        {
            while (IsThinking)
            {
                StateChanged?.Invoke(this, EventArgs.Empty);
                var position = CurrentPosition.Position;
                var result = await Task.Run(() =>
                {
                    // Cancellation can leave the previous search unwinding on a worker thread.
                    lock (engine)
                    {
                        token.ThrowIfCancellationRequested();
                        return engine.FindBestMove(position, SearchDepth, token);
                    }
                }, token);
                token.ThrowIfCancellationRequested();

                if (result.BestMove == Move.None)
                    throw new InvalidOperationException("The computer did not return a move for the current position.");

                _redo.Clear();
                ApplyMove(result.BestMove);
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

    private void ApplyMove(Move move)
        => CurrentPosition = CurrentPosition.PlayContinuation(move).To;

    private void OnGameChanged(object? sender, EventArgs e)
    {
        var redoChanged = _redo.Any(entry => !ReferenceEquals(FindSurvivingPosition(entry.Position), entry.Position));
        if (redoChanged)
            _redo.Clear();

        // The notation editor can remove the live line while the board is showing another position.
        var survivingPosition = FindSurvivingPosition(CurrentPosition);

        if (ReferenceEquals(survivingPosition, CurrentPosition))
        {
            if (redoChanged)
                StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        CancelSearch();
        CurrentPosition = survivingPosition;
        _browsing = false;
        Game.Result = GameResult.Unfinished;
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

    private void UpdateTurn()
    {
        var position = CurrentPosition.Position;
        if (Game.Result == GameResult.Unfinished)
        {
            Game.Result = position.State switch
            {
                PositionState.Stalemate => GameResult.Draw,
                PositionState.Checkmate => position.SideToMove == Side.White ? GameResult.BlackWins : GameResult.WhiteWins,
                _ => GameResult.Unfinished
            };
        }

        IsThinking = Game.Result == GameResult.Unfinished && CurrentPlayer == PlayerType.Computer;
    }

    private void CancelSearch()
    {
        var search = _search;
        _search = null;
        search?.Cancel();
        IsThinking = false;
    }

    public void Dispose()
    {
        Game.Changed -= OnGameChanged;
        CancelSearch();
        _engine = null;
    }
}
