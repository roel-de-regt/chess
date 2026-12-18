using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;
using Chess.Games;
using Chess.Games.Notation;
using Xunit;

namespace Chess.Tests;

public sealed class GameAdjudicationTests
{
    private static readonly string[] Cycle = ["g1f3", "g8f6", "f3g1", "f6g8"];

    [Fact]
    public async Task ImportedHumanTurnWaitsForTouchWithRestoredTimes()
    {
        using var controller = new GameController { WhitePlayer = PlayerType.Computer };
        var game = TimedGame(TimeSpan.FromMinutes(5));
        var end = Append(game.InitialPosition, ["e2e4"]);
        end.ClockState = new ClockState(TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(3));

        await controller.LoadGameAsync(Pgn.Parse(Pgn.Format(game)));

        Assert.True(controller.IsWaitingForFirstTouch);
        Assert.True(controller.CanHumanMove);
        Assert.False(controller.IsClockRunning);
        Assert.Equal(end.ClockState, controller.ClockState);
        controller.TouchPiece();
        Assert.True(controller.IsClockRunning);
        Assert.Equal(end.ClockState?.WhiteRemaining, controller.ClockState?.WhiteRemaining);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportedComputerTurnStartsOnlyForUnfinishedGame(bool finished)
    {
        var engine = new RepeatEngine();
        using var controller = new GameController(action => action(), () => engine)
        {
            BlackPlayer = PlayerType.Computer
        };
        var game = TimedGame(TimeSpan.FromMinutes(5));
        Append(game.InitialPosition, Cycle.Concat(Cycle[..^1]));
        if (finished)
            game.Result = GameResult.WhiteWins;

        await controller.LoadGameAsync(Pgn.Parse(Pgn.Format(game)));

        Assert.Equal(finished ? 0 : 1, engine.Searches);
        Assert.Equal(finished ? GameResult.WhiteWins : GameResult.Draw, controller.Game.Result);
        Assert.False(controller.IsClockRunning);
        Assert.False(controller.IsWaitingForFirstTouch);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TouchResumesRestoredHumanTurn(bool undo)
    {
        using var controller = new GameController { BlackPlayer = PlayerType.Computer };
        var game = TimedGame(TimeSpan.FromMinutes(5));
        var earlier = Append(game.InitialPosition, ["e2e4", "e7e5"]);
        earlier.ClockState = new ClockState(TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(3));
        Append(earlier, ["g1f3", "b8c6"]);
        await controller.LoadGameAsync(game);
        controller.TouchPiece();
        Assert.True(controller.IsClockRunning);

        if (undo)
            controller.UndoMove();
        else
            Assert.True(controller.ResumeAfterComputerMove(earlier));

        Assert.Same(earlier, controller.CurrentPosition);
        Assert.Equal(earlier.ClockState, controller.ClockState);
        Assert.False(controller.IsClockRunning);
        Assert.True(controller.IsWaitingForFirstTouch);
        Assert.True(controller.CanHumanMove);
        Assert.True(controller.CanToggleClock);

        controller.TouchPiece();
        Assert.True(controller.IsClockRunning);
        Assert.False(controller.IsWaitingForFirstTouch);
        Assert.Equal(TimeSpan.FromMinutes(3), controller.ClockState?.BlackRemaining);

        await controller.ToggleClockAsync();
        controller.TouchPiece();
        Assert.True(controller.IsClockPaused);
        Assert.False(controller.IsClockRunning);
    }

    [Fact]
    public async Task TouchAfterUndoCanResumeAFinishedGame()
    {
        using var controller = new GameController();
        var game = TimedGame(TimeSpan.FromMinutes(5));
        Append(game.InitialPosition, Cycle.Concat(Cycle));
        await controller.LoadGameAsync(game);
        controller.TouchPiece();
        Assert.False(controller.IsClockRunning);
        controller.UndoMove();
        AssertDraw(game);
        controller.TouchPiece();
        Assert.True(controller.IsClockRunning);
        Assert.Equal(GameResult.Unfinished, game.Result);
        await Play(controller, "f6h5");
        Assert.True(controller.IsClockRunning);
    }

    [Fact]
    public async Task HumanRepetitionStopsTheClockAndPreventsFurtherMoves()
    {
        using var controller = new GameController();
        var game = TimedGame(TimeSpan.FromMinutes(5));
        await controller.LoadGameAsync(game);
        await controller.ToggleClockAsync();
        Assert.True(controller.IsClockRunning);

        Assert.Equal(1, controller.CurrentPosition.RepetitionCount);
        await PlayCycle(controller);
        Assert.Equal(2, controller.CurrentPosition.RepetitionCount);
        Assert.Equal(GameResult.Unfinished, game.Result);
        Assert.True(controller.IsClockRunning);

        await PlayCycle(controller);
        var terminal = controller.CurrentPosition;
        Assert.Equal(3, terminal.RepetitionCount);
        Assert.True(terminal.IsThreefoldRepetition);
        AssertDraw(game);
        Assert.True(controller.IsGameFinished);
        Assert.False(controller.IsClockRunning);
        Assert.False(controller.CanHumanMove);
        Assert.False(controller.CanToggleClock);

        await Play(controller, "e2e4");
        Assert.Same(terminal, controller.CurrentPosition);

        controller.UndoMove();
        AssertDraw(game);
        Assert.False(controller.IsClockRunning);
        Assert.False(controller.IsThinking);
        controller.RedoMove();
        Assert.Same(terminal, controller.CurrentPosition);
        Assert.False(controller.IsClockRunning);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ComputerRepetitionPreventsTheNextSearch(bool missingBook)
    {
        var engine = new RepeatEngine();
        using var controller = new GameController(action => action(), () => engine)
        {
            WhitePlayer = PlayerType.Computer,
            BlackPlayer = PlayerType.Computer
        };
        var game = new Game();
        if (missingBook) controller.OpeningBook.Configure(Guid.NewGuid().ToString());
        Append(game.InitialPosition, Cycle.Concat(Cycle[..^1]));

        await controller.LoadGameAsync(game);

        Assert.Equal(MoveOrigin.Search, controller.CurrentPosition.IncomingMove!.Origin);
        Assert.Equal(1, engine.Searches);
        AssertDraw(game);
        Assert.Equal(3, controller.CurrentPosition.RepetitionCount);
        Assert.False(controller.IsThinking);
        Assert.False(controller.IsClockRunning);
    }

    [Fact]
    public async Task UndoRedoBrowsingAndResumingKeepTheOutcomeConsistent()
    {
        using var controller = new GameController();
        var game = new Game();
        await controller.LoadGameAsync(game);
        await PlayCycle(controller);
        await PlayCycle(controller);
        var finished = controller.CurrentPosition;

        controller.UndoMove();
        Assert.Same(finished.IncomingMove!.From, controller.CurrentPosition);
        AssertDraw(game);
        Assert.False(controller.IsThinking);
        Assert.False(controller.IsClockRunning);

        controller.RedoMove();
        Assert.Same(finished, controller.CurrentPosition);
        AssertDraw(game);
        Assert.False(controller.CanHumanMove);

        controller.UndoMove();
        await Play(controller, "f6h5");
        Assert.Equal(GameResult.Unfinished, game.Result);
        Assert.Equal(GameTermination.None, game.Termination);
        Assert.Equal(1, controller.CurrentPosition.RepetitionCount);
        Assert.Contains(finished.IncomingMove!, controller.CurrentPosition.IncomingMove!.From.Alternatives);

        await controller.LoadGameAsync(new Game());
        Assert.Equal(GameResult.Unfinished, controller.Game.Result);
        Assert.Equal(GameTermination.None, controller.Game.Termination);
        Assert.Equal(1, controller.CurrentPosition.RepetitionCount);
    }

    [Fact]
    public async Task EditingTheCompletedLineWhileBrowsingClearsTheResult()
    {
        using var controller = new GameController();
        var game = new Game();
        var finished = Append(game.InitialPosition, Cycle.Concat(Cycle));
        await controller.LoadGameAsync(game);
        AssertDraw(game);
        controller.UndoMove();
        AssertDraw(game);

        var earlier = finished.IncomingMove!.From;
        earlier.RemoveContinuation();
        Assert.Same(earlier, controller.CurrentPosition);
        Assert.Equal(GameResult.Unfinished, game.Result);
        Assert.Equal(GameTermination.None, game.Termination);
        Assert.False(controller.CanRedoMove);

        await Play(controller, "f6g8");
        AssertDraw(game);
    }

    [Fact]
    public void RepetitionCountsOnlyTheCurrentVariation()
    {
        var game = new Game();
        var main = Append(game.InitialPosition, Cycle.Concat(Cycle));
        var branch = game.InitialPosition.AddAlternative(FindMove(game.InitialPosition.Position, "b1c3")).To;
        var second = Append(branch, ["b8c6", "c3b1", "c6b8"]);
        Assert.Equal(3, main.RepetitionCount);
        Assert.Equal(2, second.RepetitionCount);
        Assert.False(second.IsThreefoldRepetition);
        Assert.Equal(3, Append(second, Cycle).RepetitionCount);
    }

    [Fact]
    public void RedundantEnPassantInformationDoesNotPreventRepetition()
    {
        var game = new Game(Fen.Parse("4k1n1/8/8/3p4/8/8/8/4K1N1 w - d6 0 2"));
        Assert.Null(game.InitialPosition.Position.EnPassantSquare);
        Assert.Equal(3, Append(game.InitialPosition, Cycle.Concat(Cycle)).RepetitionCount);
    }

    [Fact]
    public void DifferentCastlingRightsAndSideToMovePreventRepetition()
    {
        var castling = new Game(Fen.Parse("4k1n1/8/8/8/8/8/8/4K2R w K - 0 1"));
        var returned = Append(castling.InitialPosition, ["h1h2", "g8f6", "h2h1", "f6g8"]);
        Assert.Equal(castling.InitialPosition.Position.Board, returned.Position.Board);
        Assert.Equal(CastlingRights.None, returned.Position.CastlingRights);
        Assert.Equal(1, returned.RepetitionCount);

        var kings = new Game(Fen.Parse("4k3/8/8/8/8/8/8/4K3 w - - 0 1"));
        var otherSide = Append(kings.InitialPosition, ["e1f1", "e8f8", "f1f2", "f8e8", "f2e1"]);
        Assert.Equal(kings.InitialPosition.Position.Board, otherSide.Position.Board);
        Assert.Equal(Side.Black, otherSide.Position.SideToMove);
        Assert.Equal(1, otherSide.RepetitionCount);
    }

    [Theory]
    [InlineData("4k1n1/8/8/8/8/8/3P4/4K1N1 w - - 0 1", "d2d3")]
    [InlineData("4k1n1/8/8/8/8/8/p7/R3K1N1 w - - 0 1", "a1a2")]
    public void PawnMovesAndCapturesResetTheRepetitionWindow(string fen, string move)
    {
        var game = new Game(Fen.Parse(fen));
        var before = Append(game.InitialPosition, Cycle);
        Assert.Equal(2, before.RepetitionCount);
        var after = Append(before, [move]);
        Assert.Equal(0, after.Position.HalfMoveCount);
        Assert.Equal(1, after.RepetitionCount);
    }

    [Fact]
    public async Task PgnUsesStandardDrawResultAndPreservesAnImportedOutcome()
    {
        using var controller = new GameController();
        var game = new Game();
        Append(game.InitialPosition, Cycle.Concat(Cycle));
        await controller.LoadGameAsync(game);
        AssertDraw(game);

        var pgn = Pgn.Format(game);
        Assert.Contains("[Result \"1/2-1/2\"]", pgn);
        Assert.EndsWith("1/2-1/2", pgn.TrimEnd());
        Assert.DoesNotContain("[Termination", pgn);
        var reloaded = Pgn.Parse(pgn);
        await controller.LoadGameAsync(reloaded);
        Assert.Equal(GameResult.Draw, reloaded.Result);
        Assert.Equal(GameTermination.None, reloaded.Termination);

        var recordedWin = Pgn.Parse(pgn.Replace("1/2-1/2", "1-0"));
        await controller.LoadGameAsync(recordedWin);
        Assert.Equal(3, controller.CurrentPosition.RepetitionCount);
        Assert.Equal(GameResult.WhiteWins, recordedWin.Result);
        Assert.Equal(GameTermination.None, recordedWin.Termination);
    }

    [Theory]
    [InlineData("7k/6Q1/6K1/8/8/8/8/8 b - - 0 1", GameResult.WhiteWins, GameTermination.Checkmate)]
    [InlineData("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1", GameResult.Draw, GameTermination.Stalemate)]
    public async Task TerminalBoardStatesRetainTheirOwnReasons(string fen, GameResult result, GameTermination reason)
    {
        using var controller = new GameController();
        var game = new Game(Fen.Parse(fen));
        await controller.LoadGameAsync(game);
        Assert.Equal(result, game.Result);
        Assert.Equal(reason, game.Termination);
        Assert.False(controller.CanHumanMove);
    }

    [Fact]
    public async Task TimeForfeitStillStopsPlayAndRoundTripsThroughPgn()
    {
        using var controller = new GameController();
        var game = TimedGame(TimeSpan.Zero);
        await controller.LoadGameAsync(game);
        await controller.ToggleClockAsync();
        Assert.Equal(Side.White, controller.TimedOutSide);
        Assert.Equal(GameResult.WhiteLoosesOnTime, game.Result);
        Assert.Equal(GameTermination.TimeForfeit, game.Termination);
        Assert.False(controller.IsClockRunning);

        var reloaded = Pgn.Parse(Pgn.Format(game));
        Assert.Equal(GameResult.WhiteLoosesOnTime, reloaded.Result);
        Assert.Equal(GameTermination.TimeForfeit, reloaded.Termination);
    }

    [Fact]
    public void OutcomeAndTerminationAreUpdatedTogether()
    {
        var game = new Game();
        game.SetResult(GameResult.Draw, GameTermination.ThreefoldRepetition);
        Assert.Throws<ArgumentException>(() => game.SetResult(GameResult.WhiteWins, GameTermination.ThreefoldRepetition));
        AssertDraw(game);
        game.Result = GameResult.Unfinished;
        Assert.Equal(GameTermination.None, game.Termination);
    }

    private static Game TimedGame(TimeSpan time) => new()
    {
        TimeControl = new TimeControl
        {
            Mode = TimeControlMode.Standard,
            Periods = [new TimeControlPeriod { Duration = time }]
        }
    };

    private static GamePosition Append(GamePosition position, IEnumerable<string> moves)
    {
        foreach (var move in moves)
            position = position.AddContinuation(FindMove(position.Position, move)).To;
        return position;
    }

    private static async Task PlayCycle(GameController controller)
    {
        foreach (var move in Cycle)
            await Play(controller, move);
    }

    private static Task Play(GameController controller, string notation)
        => controller.PlayHumanMoveAsync(FindMove(controller.CurrentPosition.Position, notation));

    private static Move FindMove(Position position, string notation)
        => Assert.Single(MoveGenerator.GetLegalMoves(position), move => move.ToString() == notation);

    private static void AssertDraw(Game game)
    {
        Assert.Equal(GameResult.Draw, game.Result);
        Assert.Equal(GameTermination.ThreefoldRepetition, game.Termination);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HumanAnalysisHoldsBothClocksBeforeComputerReply(bool undo)
    {
        var engine = new RepeatEngine();
        using var controller = new GameController(action => action(), () => engine);
        var game = TimedGame(TimeSpan.FromMinutes(5));
        var before = Append(game.InitialPosition, Cycle.Concat(Cycle[..2]));
        await controller.LoadGameAsync(game, Side.White);
        controller.TouchPiece();
        Assert.True(controller.IsClockRunning);

        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken analysisToken = default;
        var turn = controller.PlayHumanMoveAsync(FindMove(before.Position, "f3g1"), async (node, token) =>
        {
            analysisToken = token;
            Assert.Same(controller.CurrentPosition, node);
            Assert.False(controller.IsClockRunning);
            Assert.False(controller.IsClockPaused);
            Assert.False(controller.CanToggleClock);
            var held = controller.ClockState;
            await release.Task;
            if (!token.IsCancellationRequested)
                Assert.Equal(held, controller.ClockState);
        });

        Assert.False(turn.IsCompleted);
        Assert.Equal(0, engine.Searches);
        if (undo)
            controller.UndoMove();
        Assert.Equal(undo, analysisToken.IsCancellationRequested);
        release.SetResult();
        await turn;
        Assert.False(controller.IsClockRunning);
        Assert.Equal(undo ? 0 : 1, engine.Searches);
        if (undo)
            Assert.Same(before, controller.CurrentPosition);
        else
            AssertDraw(game);
    }

    private sealed class RepeatEngine : IChessEngine
    {
        public int Searches { get; private set; }

        public SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history, TimeSpan softLimit,
            TimeSpan hardLimit, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(1, ++Searches);
            Assert.Equal(8, history.Length);
            return new SearchResult(FindMove(position, "f6g8"), 123, new EngineStatistics());
        }

        public SearchResult FindBestMove(Position position, TimeSpan softLimit, TimeSpan hardLimit,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public SearchResult FindBestMove(Position position, int depth,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history, int depth,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
