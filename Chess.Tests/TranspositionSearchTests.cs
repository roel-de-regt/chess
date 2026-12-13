using System.Linq;
using System.Reflection;
using System.Threading;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;
using Xunit;
using Material = Chess.Tests.SearchCorrectnessTests.Material;

namespace Chess.Tests;

public sealed class TranspositionSearchTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    // Root searches always use a full window. Exercise the internal window boundary
    // directly so the test does not depend on which unrelated root move was visited first.
    [Theory]
    [InlineData(-200, 200, BoundType.Exact, -500, 500, -500, 500)]
    [InlineData(0, 100, BoundType.Lower, -50, 100, 0, 200)]
    [InlineData(100, 200, BoundType.Upper, 100, 250, 0, 200)]
    public void BoundsCutOffOnlyWhenTheyResolveTheWindow(
        int alpha, int beta, BoundType bound, int cutoffAlpha, int cutoffBeta, int openAlpha, int openBeta)
    {
        var root = Fen.Parse("4k3/8/8/8/8/8/P7/4K3 w - - 0 1");
        var engine = new ChessEngine<Material, int>();
        var cold = Visit(engine, root, 1, 0, alpha, beta);
        Assert.Equal(100, cold.Score);
        Assert.True(Table(engine).TryGet(root.Hash, out var entry));
        Assert.Equal(bound, entry.Bound);
        Assert.Equal(1, entry.Depth);
        if (bound == BoundType.Lower)
            Assert.Equal(2, cold.Statistics.Nodes); // Root plus the first child.
        else
            Assert.Equal(1 + MoveGenerator.GetLegalMoves(root).Count(), cold.Statistics.Nodes);

        var cutoff = Visit(engine, root, 1, 0, cutoffAlpha, cutoffBeta);
        Assert.Equal(100, cutoff.Score);
        Assert.Equal(1, cutoff.Statistics.Nodes);

        var open = Visit(engine, root, 1, 0, openAlpha, openBeta);
        Assert.Equal(100, open.Score);
        Assert.Equal(bound == BoundType.Exact, open.Statistics.Nodes == 1);
    }

    [Fact]
    public void ShallowerExactEntryCannotAnswerADeeperRequest()
    {
        var root = Fen.Parse("4k3/8/8/8/8/8/P7/4K3 w - - 0 1");
        var engine = new ChessEngine<Material, int>();
        Table(engine).Store(new TranspositionEntry
        {
            Hash = root.Hash, Depth = 1, Score = 77, Bound = BoundType.Exact
        });

        Assert.Equal(77, Visit(engine, root, 1, 0).Score);
        var deeper = Visit(engine, root, 2, 0);
        Assert.Equal(100, deeper.Score);
        Assert.True(deeper.Statistics.Nodes > 1);
        Assert.True(Table(engine).TryGet(root.Hash, out var entry));
        Assert.Equal(2, entry.Depth);
        Assert.Equal(100, entry.Score);

        Table(engine).Store(new TranspositionEntry
        {
            Hash = root.Hash, Depth = 1, Score = 77, Bound = BoundType.Upper
        });
        Assert.Equal(100, Visit(engine, root, 2, 0).Score);
    }

    [Theory]
    [InlineData("7k/8/5KQ1/8/8/8/8/8 w - - 0 1", 1, 99_997, 99_995)]
    [InlineData("7k/8/5K1Q/8/8/8/8/8 b - - 1 1", 2, -99_996, -99_994)]
    public void CachedMateScoreAdjustsToTheProbePly(string fen, int depth, int firstScore, int reusedScore)
    {
        var root = Fen.Parse(fen);
        var engine = new ChessEngine<Material, int>();
        var first = Visit(engine, root, depth, 2);
        Assert.Equal(firstScore, first.Score);
        var reused = Visit(engine, root, depth, 4);
        Assert.Equal(reusedScore, reused.Score);
        Assert.Equal(1, reused.Statistics.Nodes);
        Assert.Equal(Visit(new ChessEngine<Material, int>(), root, depth, 4).Score, reused.Score);
    }

    [Theory]
    [InlineData("4k3/8/8/8/8/8/P7/4K3 w - - 0 1", -1, 100, 100, 1)] // Stand-pat cutoff.
    [InlineData("4k3/8/8/8/2p5/3P4/8/4K3 w - - 0 1", -2000, 2000, 100, 2)]
    [InlineData("1r5k/P7/8/8/8/8/8/4K3 w - - 0 1", -2000, 2000, 900, 2)]
    [InlineData("k3r3/5p2/8/8/8/8/8/4K3 w - - 0 1", -2000, 2000, -600, 2)]
    public void QuiescenceVisitsTacticsAndQuietEvasions(
        string fen, int alpha, int beta, int expected, int minimumNodes)
    {
        var root = Fen.Parse(fen);
        var result = Visit(new ChessEngine<Material, int>(), root, 0, 0, alpha, beta);
        Assert.Equal(expected, result.Score);
        Assert.True(result.Statistics.QuiescenceNodes >= minimumNodes);
        if (minimumNodes == 1)
            Assert.Equal(1, result.Statistics.QuiescenceNodes);
    }

    private static (int Score, EngineStatistics Statistics) Visit(
        ChessEngine<Material, int> engine, Position position, int depth, int ply,
        int alpha = -200_000, int beta = 200_000)
    {
        engine.FindBestMove(position, 0, TestToken);
        var statistics = new EngineStatistics();
        var method = engine.GetType().GetMethod("Search", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var score = (int)method.Invoke(engine,
            [position, Material.Initialize(position), depth, ply, alpha, beta, statistics, TestToken])!;
        return (score, statistics);
    }

    private static TranspositionTable Table(ChessEngine<Material, int> engine)
        => (TranspositionTable)engine.GetType().GetField("_table", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(engine)!;
}
