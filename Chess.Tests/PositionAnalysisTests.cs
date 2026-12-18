using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;
using Chess.Games;
using Chess.Games.Notation;
using ChessApp;
using Xunit;

namespace Chess.Tests;

public sealed class PositionAnalysisTests(ITestOutputHelper output)
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;
    private static readonly AnalysisSettings Settings = new(4);
    private static Move MoveAt(GamePosition node, string uci)
        => MoveGenerator.GetLegalMoves(node.Position).Single(move => move.ToString() == uci);

    [Fact]
    public async Task ReusesPromotedBranchesAndInvalidatesOnSettingsChange()
    {
        var root = new Game().InitialPosition;
        var main = root.AddContinuation(MoveAt(root, "e2e4")).To;
        var other = root.AddAlternative(MoveAt(root, "d2d4")).To;
        var calls = 0;
        using var analysis = new PositionAnalysis((_, _, _, _) => new(Move.None, ++calls, new()));
        PositionEvaluation? shown = null;
        Task Visit(GamePosition node, AnalysisSettings settings) =>
            analysis.DisplayAsync(node, settings, false, value => shown = value, TestToken);

        await Visit(main, Settings);
        await Visit(other, Settings);
        other.IncomingMove!.PromoteVariation();
        var cached = Visit(main, Settings);
        Assert.True(cached.IsCompletedSuccessfully);
        await cached;
        Assert.Equal(-1, shown?.Centipawns);
        Assert.Equal(-2, other.Evaluation?.Centipawns);
        Assert.Equal(2, calls);
        await Visit(main, new(3));
        await Visit(main, new(3, 2));
        Assert.Equal(4, calls);
        Assert.Equal(new AnalysisSettings(3, 2), main.Evaluation?.Settings);
    }

    [Fact]
    public async Task HoldsMateUntilReplyAnalysisCompletes()
    {
        var root = new Game().InitialPosition;
        var turn = root.AddContinuation(MoveAt(root, "e2e4")).To;
        var reply = turn.AddContinuation(MoveAt(turn, "e7e5")).To;
        root.Evaluation = new(-SearchResult.MateScore + 3, -2, Settings);
        using var analysis = new PositionAnalysis((_, _, _, _) => new(Move.None, 75, new()));
        var labels = new List<string?>();
        void Show(PositionEvaluation? value) => labels.Add(EvaluationBar.Create(value, false).Label);

        await analysis.DisplayAsync(root, Settings, false, Show, TestToken);
        await analysis.DisplayAsync(turn, Settings, true, Show, TestToken);
        Assert.Null(turn.Evaluation);
        Assert.Equal("−M2", Assert.Single(labels));
        await analysis.DisplayAsync(reply, Settings, false, Show, TestToken);
        Assert.Equal(75, reply.Evaluation?.Centipawns);
        Assert.Equal(2, labels.Count);
        Assert.Null(labels[1]);
        await analysis.DisplayAsync(new Game().InitialPosition, Settings, true, Show, TestToken);
        Assert.Equal(3, labels.Count);
        Assert.Null(labels[2]);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task ObsoleteCompletionCannotPublish(bool hidden, bool playing)
    {
        var first = new Game().InitialPosition;
        var next = new Game().InitialPosition;
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        using var analysis = new PositionAnalysis((_, _, _, token) =>
        {
            if (!started.TrySetResult(token))
                return new(Move.None, 20, new());
            release.Wait(TimeSpan.FromSeconds(5));
            return new(Move.None, 10, new());
        });
        PositionEvaluation? shown = null;
        var obsolete = analysis.DisplayAsync(first, Settings, false, value => shown = value, TestToken);
        var token = await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await analysis.DisplayAsync(hidden ? null : next, Settings, playing, value => shown = value, TestToken);
        release.Set();
        await obsolete;
        Assert.True(token.IsCancellationRequested);
        Assert.Null(first.Evaluation);
        Assert.Equal(hidden || playing ? (int?)null : 20, shown?.Centipawns);
        Assert.Equal(next.Evaluation, shown);
    }

    [Fact]
    public async Task SnapshotKeepsRepetitionAndDoesNotChangePgn()
    {
        var game = new Game();
        var node = game.InitialPosition;
        string[] cycle = ["g1f3", "g8f6", "f3g1", "f6g8"];
        foreach (var move in cycle.Concat(cycle))
            node = node.AddContinuation(MoveAt(node, move)).To;
        game.InitialPosition.AddAlternative(MoveAt(game.InitialPosition, "e2e4")).Comments.Add("alternative");
        var before = Pgn.Format(game);
        using var probe = new PositionAnalysis((position, history, _, _) =>
        {
            Assert.NotSame(node.Position, position);
            Assert.Equal(node.GetPositionHistory(), history);
            history[0] = 0;
            return new(Move.None, 10, new());
        });
        await probe.DisplayAsync(node, new(1), false, _ => { }, TestToken);
        Assert.True(node.IsThreefoldRepetition);
        using var analysis = new PositionAnalysis();
        await analysis.DisplayAsync(node, Settings, false, _ => { }, TestToken);
        Assert.Equal(0, node.Evaluation?.Centipawns);
        using var stream = new System.IO.MemoryStream();
        await GameExport.WriteAsync(game, stream);
        var fileText = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        Assert.Equal(before, fileText);
        Assert.Equal(fileText, GameExport.ClipboardText(game));
        Assert.Contains("alternative", fileText);
    }

    [Theory]
    [InlineData("7k/6Q1/6K1/8/8/8/8/8 b - - 0 1", "+M0")]
    [InlineData("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1", null)]
    [InlineData("7k/8/6K1/8/8/8/8/2B5 w - - 0 1", null)]
    [InlineData("7k/8/6K1/8/8/8/8/2Q5 w - - 100 60", null)]
    public async Task TerminalScores(string fen, string? label)
    {
        using var analysis = new PositionAnalysis();
        var node = new Game(Fen.Parse(fen)).InitialPosition;
        await analysis.DisplayAsync(node, Settings, false, _ => { }, TestToken);
        Assert.Equal(label, EvaluationBar.Create(node.Evaluation, false).Label);
    }

    [Fact]
    public void BarUsesWhitePerspectiveAndFollowsOrientation()
    {
        var value = PositionEvaluation.FromSearch(new(Move.None, -125, new()), Side.Black, Settings);
        var bar = EvaluationBar.Create(value, false);
        Assert.Null(bar.Label);
        Assert.Null(EvaluationBar.Create(null, false).Label);
        Assert.InRange(bar.WhiteFraction, 0.66, 0.67);
        Assert.False(bar.WhiteOnTop);
        Assert.Equal(bar with { WhiteOnTop = true }, EvaluationBar.Create(value, true));
        Assert.Equal(0.5, EvaluationBar.Create(new(0, null, Settings), false).WhiteFraction);
        var mate = PositionEvaluation.FromSearch(new(Move.None, SearchResult.MateScore - 3, new()), Side.Black, Settings);
        Assert.Equal(new EvaluationBar(0, true, "−M2"), EvaluationBar.Create(mate, true));
    }

    [Fact]
    public async Task AnalysisDoesNotResumePausedClockOrChangeLivePosition()
    {
        using var controller = new GameController();
        var game = new Game { TimeControl = Pgn.ParseTimeControl("300") };
        await controller.LoadGameAsync(game, Side.White);
        controller.TouchPiece();
        Assert.True(controller.IsClockRunning);
        await controller.ToggleClockAsync();
        var paused = controller.ClockState;
        using var analysis = new PositionAnalysis();
        await analysis.DisplayAsync(game.InitialPosition, new(1), false, _ => { }, TestToken);
        Assert.Same(game.InitialPosition, controller.CurrentPosition);
        Assert.True(controller.IsClockPaused);
        Assert.Equal(paused, controller.ClockState);
        await controller.ToggleClockAsync();
        Assert.True(controller.IsClockRunning);
    }

    [Fact]
    public async Task DepthFourSearches()
    {
        using var analysis = new PositionAnalysis();
        foreach (var position in new[] { Position.Initial,
                     Fen.Parse("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1"),
                     Fen.Parse("8/5pk1/6p1/8/4P3/5K2/8/8 w - - 0 1") })
        {
            for (var i = 0; i < 4; i++)
            {
                var node = new Game(position).InitialPosition;
                var timer = Stopwatch.StartNew();
                await analysis.DisplayAsync(node, Settings, false, _ => { }, TestToken);
                output.WriteLine($"{timer.Elapsed.TotalMilliseconds:F2} ms");
                Assert.Equal(Settings, node.Evaluation?.Settings);
            }
        }
    }
}
