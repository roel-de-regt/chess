using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;
using Chess.Extensions;
using Xunit;

namespace Chess.Tests;

public sealed class SearchCorrectnessTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("4k3/8/8/8/8/8/P7/4K3 w - - 0 1", 100)]
    [InlineData("4k3/8/8/8/8/8/P7/4K3 b - - 0 1", -100)]
    [InlineData("7k/6Q1/6K1/8/8/8/8/8 b - - 0 1", -100000)]
    [InlineData("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1", 0)]
    public void ScoresAreRelativeToTheRootAndTerminalPositionsHaveNoMove(string fen, int expected)
    {
        var root = Fen.Parse(fen);
        var result = new ChessEngine<Material, int>().FindBestMove(root, 2, Move.None, TestToken);
        Assert.Equal(expected, result.Score);
        Assert.Equal(!MoveGenerator.GetLegalMoves(root).Any(), result.BestMove.IsNone);
    }

    [Theory]
    [InlineData("4k3/8/8/8/8/8/P7/4K3 w - - 0 1", null, 100)] // Stand pat
    [InlineData("4k3/8/8/8/2p5/3P4/8/4K3 w - - 0 1", "d3c4", 100)] // Capture
    [InlineData("7k/P7/8/8/8/8/8/4K3 w - - 0 1", "a7a8q", 900)] // Quiet promotion
    [InlineData("1r5k/P7/8/8/8/8/8/4K3 w - - 0 1", "a7b8q", 900)] // Capture promotion
    [InlineData("7k/8/8/8/8/8/4R3/K7 w - - 0 1", null, 500)] // Checking rook moves require quiet evasions
    public void DepthOneMatchesExhaustiveQuiescence(string fen, string? bestMove, int expected)
    {
        var root = Fen.Parse(fen);
        var result = new ChessEngine<Material, int>().FindBestMove(root, 1, Move.None, TestToken);
        AssertMatches(root, 1, result);
        Assert.Equal(expected, result.Score);
        if (bestMove is not null)
            Assert.Equal(bestMove, result.BestMove.ToString());
    }

    [Fact]
    public void QuiescenceMustSeeAnOpponentsQuietPromotion()
    {
        var root = Fen.Parse("7k/8/8/8/8/8/p7/4K3 w - - 0 1");
        var expected = new ReferenceSearch<Material, int>(root).RootScores(root, 1).Values.Max();
        Assert.Equal(-900, expected);
        AssertMatches(root, 1, new ChessEngine<Material, int>().FindBestMove(root, 1, Move.None, TestToken));
    }

    [Fact]
    public void TacticalOrderingScoresCaptureAndQuietPromotionsByPieceType()
    {
        var root = Fen.Parse("1r5k/P7/8/8/8/8/8/4K3 w - - 0 1");
        var promotions = MoveGenerator.GetOrderedLegalMoves(root, filter: MoveFilter.Tactical).ToArray();
        foreach (var group in promotions.GroupBy(move => move.IsCapture))
        {
            var ordered = group.ToArray();
            Assert.Equal(new[] { PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight },
                ordered.Select(move => move.Promotion));
            Assert.True(ordered.Zip(ordered.Skip(1), (higher, lower) => higher.Score > lower.Score).All(ranked => ranked));
        }

        Assert.Equal(8, promotions.Length);
        Assert.True(promotions.Single(move => move.ToString() == "a7b8q").Score >
                    promotions.Single(move => move.ToString() == "a7a8q").Score);
    }

    [Fact]
    public void FixedDepthAndIterativeResultsMatchExhaustiveSearch()
    {
        var engine = new ChessEngine<Material, int>();
        var root = Fen.Parse("4k3/8/6p1/2n5/4P3/8/3N4/4K3 w - - 0 1");
        var iterations = new List<int>();
        var publishedDepths = new List<int>();
        engine.OnSearchProgress += (depth, _) => publishedDepths.Add(depth);
        var result = engine.FindBestMove(root, [], 3, TestToken, (depth, completed) =>
        {
            iterations.Add(depth);
            AssertMatches(root, depth, completed);
        });

        Assert.Equal(new[] { 1, 2, 3 }, iterations);
        Assert.Equal(iterations, publishedDepths);
        AssertMatches(root, 3, result);

        publishedDepths.Clear();
        var fixedResult = new ChessEngine<Material, int>().FindBestMove(root, 3, Move.None, TestToken);
        AssertMatches(root, 3, fixedResult);
    }

    [Fact]
    public void SeededLegalPositionsMatchWithColdAndWarmTableAcrossRootColours()
    {
        var random = new Random(0x5EED);
        var engine = new ChessEngine<Material, int>();
        var root = Fen.Parse("4k3/7p/8/2n5/4P3/8/P2N4/4K3 w - - 0 1");
        for (var ply = 0; ply < 8; ply++)
        {
            var moves = MoveGenerator.GetLegalMoves(root).OrderBy(move => move.Compact).ToArray();
            Assert.NotEmpty(moves);
            root = root.MakeMove(moves[random.Next(moves.Length)]);
            if (ply < 2)
                continue;

            var cold = new ChessEngine<Material, int>().FindBestMove(root, 2, Move.None, TestToken);
            var first = engine.FindBestMove(root, 2, Move.None, TestToken);
            var warm = engine.FindBestMove(root, 2, Move.None, TestToken);
            AssertMatches(root, 2, cold);
            AssertMatches(root, 2, first);
            AssertMatches(root, 2, warm);
            Assert.True(warm.Statistics.QuiescenceNodes < first.Statistics.QuiescenceNodes,
                Fen.Format(root));
        }
    }

    [Theory]
    [InlineData("4k3/8/8/8/8/8/P7/4K3 w - - 0 1")]
    [InlineData("4k3/p7/8/8/8/8/8/4K3 b - - 0 1")]
    public void SearchingTheOtherSideReusesEntriesFromThePreviousRoot(string fen)
    {
        var root = Fen.Parse(fen);
        var warm = new ChessEngine<Material, int>();
        var first = warm.FindBestMove(root, 3, Move.None, TestToken);
        var replyRoot = root.MakeMove(first.BestMove);
        Assert.NotEqual(root.SideToMove, replyRoot.SideToMove);

        var reused = warm.FindBestMove(replyRoot, 2, Move.None, TestToken);
        var cold = new ChessEngine<Material, int>().FindBestMove(replyRoot, 2, Move.None, TestToken);
        AssertMatches(replyRoot, 2, cold);
        AssertMatches(replyRoot, 2, reused);
        Assert.True(reused.Statistics.QuiescenceNodes < cold.Statistics.QuiescenceNodes, Fen.Format(replyRoot));
    }

    [Fact]
    public void PreferredMoveBreaksATieWithoutOverridingABetterScore()
    {
        var engine = new ChessEngine<Material, int>();
        var quiet = Fen.Parse("4k3/8/8/8/8/8/P7/4K3 w - - 0 1");
        foreach (var preferred in MoveGenerator.GetLegalMoves(quiet).Take(2))
        {
            var tied = engine.FindBestMove(quiet, 1, preferred, TestToken);
            Assert.Equal(preferred, tied.BestMove);
            Assert.Equal(100, tied.Score);
        }

        var tactic = Fen.Parse("4k3/8/8/8/2p5/3P4/8/4K3 w - - 0 1");
        var quietMove = MoveGenerator.GetLegalMoves(tactic).First(move => !move.IsCapture);
        Assert.Equal("d3c4", engine.FindBestMove(tactic, 1, quietMove, TestToken).BestMove.ToString());
    }

    [Fact]
    public void MateInOneOutranksSlowerWins()
    {
        var root = Fen.Parse("7k/8/5K2/6Q1/8/8/8/8 w - - 0 1");
        var scores = new ReferenceSearch<Material, int>(root).RootScores(root, 3);
        Assert.Contains(99_997, scores.Values);
        var engine = new ChessEngine<Material, int>();
        var result = engine.FindBestMove(root, 3, Move.None, TestToken);
        AssertMatches(root, 3, result);
        Assert.Equal(99_999, result.Score);
        Assert.Equal(1, result.MateInMoves);
        Assert.Equal(PositionState.Checkmate, root.MakeMove(result.BestMove).State);
    }

    [Fact]
    public void FixedDepthStopsAtTheRequestedQuietMoveHorizon()
    {
        var root = Fen.Parse("7k/8/5K1Q/8/8/8/8/8 b - - 1 1");
        var engine = new ChessEngine<Material, int>();
        var shallow = engine.FindBestMove(root, 1, Move.None, TestToken);
        var deep = engine.FindBestMove(root, 2, Move.None, TestToken);

        AssertMatches(root, 1, shallow);
        AssertMatches(root, 2, deep);
        Assert.Equal(-900, shallow.Score);
        Assert.Equal(-99_998, deep.Score);
        Assert.Equal(-1, deep.MateInMoves);
        Assert.Equal("h8g8", deep.BestMove.ToString());
    }

    [Fact]
    public void CancellationLeavesCompletedIterationAvailableToCaller()
    {
        var root = Position.Initial;
        var engine = new ChessEngine<Material, int>();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var depths = new List<int>();
        SearchResult completed = default;

        Assert.Throws<OperationCanceledException>(() => engine.FindBestMove(root, [], 3, cancel.Token,
            (depth, result) =>
            {
                depths.Add(depth);
                completed = result;
                cancel.Cancel();
            }));

        Assert.Equal(new[] { 1 }, depths);
        AssertMatches(root, 1, completed);
        AssertMatches(root, 2, engine.FindBestMove(root, 2, Move.None, TestToken));
    }

    [Fact]
    public void ZeroTimeBudgetReturnsTheCompletedFirstIteration()
    {
        var root = Position.Initial;
        var engine = new ChessEngine<Material, int>();
        var depths = new List<int>();
        engine.OnSearchProgress += (depth, _) => depths.Add(depth);
        AssertMatches(root, 1, engine.FindBestMove(root, TimeSpan.Zero, TimeSpan.Zero, TestToken));
        Assert.Equal(new[] { 1 }, depths);
    }

    private static void AssertMatches(Position root, int depth, SearchResult result)
    {
        var scores = new ReferenceSearch<Material, int>(root).RootScores(root, depth);
        var expected = scores.Values.Max();
        Assert.True(expected == result.Score, $"{Fen.Format(root)} at depth {depth}: expected {expected}, got {result.Score}.");
        Assert.Contains(result.BestMove, scores.Where(pair => pair.Value == expected).Select(pair => pair.Key));
    }

    internal readonly struct Material : IPositionEvaluator<int>
    {
        public static int Initialize(Position position)
            => position.Board.GetPieces().Sum(entry => (entry.Item2.Side == Side.White ? 1 : -1) *
                (entry.Item2.Type switch
                {
                    PieceType.Pawn => 100,
                    PieceType.Knight => 300,
                    PieceType.Bishop => 325,
                    PieceType.Rook => 500,
                    PieceType.Queen => 900,
                    _ => 0
                }));

        public static int Update(Position position, int state, Move move) => Initialize(position.MakeMove(move));

        public static int Evaluate(Position position, int state) => position.SideToMove == Side.White ? state : -state;
    }
}
