using System;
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
    private CancellationTokenSource? _search;

    public PlayerType WhitePlayer { get; init; }
    public PlayerType BlackPlayer { get; init; }

    public Game Game { get; private set; }
    public GamePosition CurrentPosition { get; private set; }
    public bool IsThinking { get; private set; }
    public bool CanHumanMove => Game.Result == GameResult.Unfinished && CurrentPlayer == PlayerType.Human;
    public bool CanUndoMove => FindUndoPosition() is not null;

    public event EventHandler? StateChanged;

    private PlayerType CurrentPlayer => GetPlayer(CurrentPosition);

    private PlayerType GetPlayer(GamePosition position)
        => position.Position.SideToMove == Side.White ? WhitePlayer : BlackPlayer;

    public GameController()
    {
        Game = new Game();
        CurrentPosition = Game.InitialPosition;
    }

    public Task LoadGameAsync(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        CancelSearch();
        Game = game;
        CurrentPosition = game.InitialPosition;
        while (CurrentPosition.Continuation is { } move)
            CurrentPosition = move.To;

        return ContinueTurnsAsync();
    }

    public Task PlayHumanMoveAsync(Move move)
    {
        if (!CanHumanMove || !MoveGenerator.GetLegalMoves(CurrentPosition.Position).Contains(move))
            return Task.CompletedTask;

        ApplyMove(move);
        return ContinueTurnsAsync();
    }

    public void UndoMove()
    {
        if (FindUndoPosition() is not { } position)
            return;

        CancelSearch();
        position.RemoveContinuation();
        CurrentPosition = position;
        Game.Result = GameResult.Unfinished;
        UpdateTurn();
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

        try
        {
            while (IsThinking)
            {
                StateChanged?.Invoke(this, EventArgs.Empty);
                var position = CurrentPosition.Position;
                var result = await Task.Run(() => new ChessEngine<PositionalEvaluator, PositionalState>().FindBestMove(position, 4, token), token);
                token.ThrowIfCancellationRequested();

                if (result.BestMove is not { } move)
                    throw new InvalidOperationException("The computer did not return a move for the current position.");

                ApplyMove(move);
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
        => CurrentPosition = CurrentPosition.AddContinuation(move).To;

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

    public void Dispose() => CancelSearch();
}
