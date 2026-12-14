using System;
using System.Linq;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine.Evaluators;
using Chess.Extensions;
using Xunit;

namespace Chess.Tests;

public sealed class PawnConnectivityTests
{
    [Theory]
    [InlineData("4k3/8/8/8/8/8/8/4K3 w - - 0 1", 0)] // Empty.
    [InlineData("4k3/8/8/8/3P4/8/8/4K3 w - - 0 1", 0)] // Single pawn.
    [InlineData("4k3/8/8/8/2P1P3/8/8/4K3 w - - 0 1", 0)] // Disconnected.
    [InlineData("4k3/8/8/8/3P4/2P5/8/4K3 w - - 0 1", 12)] // Two-pawn chain.
    [InlineData("4k3/8/8/4P3/3P4/2P5/8/4K3 w - - 0 1", 24)] // Three-pawn chain.
    [InlineData("4k3/8/8/8/2PP4/8/8/4K3 w - - 0 1", 12)] // Two-pawn phalanx.
    [InlineData("4k3/8/8/8/2PPP3/8/8/4K3 w - - 0 1", 18)] // Middle pawn counts once.
    [InlineData("4k3/8/8/8/3P4/2P1P3/8/4K3 w - - 0 1", 12)] // Two defenders, one protected pawn.
    [InlineData("4k3/8/8/8/3PP3/2P5/8/4K3 w - - 0 1", 24)] // d4 earns both bonuses.
    [InlineData("4k3/8/8/8/PP6/8/8/4K3 w - - 0 1", 12)] // A-file neighbour.
    [InlineData("4k3/8/8/8/6PP/8/8/4K3 w - - 0 1", 12)] // H-file neighbour.
    [InlineData("4k3/8/8/8/P7/7P/8/4K3 w - - 0 1", 0)] // H3 and A4 must not wrap.
    [InlineData("4k3/8/8/P7/7P/8/8/4K3 w - - 0 1", 0)] // A5 is not attacked from H4.
    [InlineData("4k3/8/8/3P4/3P4/8/8/4K3 w - - 0 1", 0)] // Doubled pawns.
    [InlineData("4k3/8/8/4p3/3P4/8/8/4K3 w - - 0 1", 0)] // Opposing pawns attack each other.
    [InlineData("4k3/8/8/8/3P4/2B5/8/4K3 w - - 0 1", 0)] // Friendly bishop defends d4.
    [InlineData("4k3/8/2p5/3pp3/8/8/8/4K3 b - - 0 1", 24)] // Black reflection of both bonuses.
    [InlineData("4k3/8/2p5/3pp3/8/8/8/4K3 w - - 0 1", -24)] // Same board, other turn.
    [InlineData("4k3/8/pp6/8/3PP3/2P5/8/4K3 w - - 0 1", 12)] // 24 White, 12 Black.
    public void OnlyAdvancedAddsPassedPawnAndConnectivityScores(string fen, int expected)
    {
        var position = Fen.Parse(fen);
        var standardState = StandardEvaluator.Initialize(position);
        Assert.Equal(expected, ReferenceScore(position));

        var passed = PawnStructureEvaluatorTests.ReferenceScore(position);
        Assert.Equal(passed + expected, PawnStructureEvaluator.Evaluate(position));

        var baseline = PositionEvaluator.Evaluate(position, standardState) + MobilityTests.ReferenceScore(position);
        Assert.Equal(baseline, StandardEvaluator.Evaluate(position, standardState));
        Assert.Equal(baseline + passed + expected, AdvancedEvaluator.Evaluate(position, standardState));
    }

    internal static int ReferenceScore(Position position)
    {
        var pawns = position.GetPieces().Where(entry => entry.Item2.Type == PieceType.Pawn).ToArray();
        var score = 0;
        foreach (var (square, pawn) in pawns)
        {
            var rankBehind = square.Rank + (pawn.Side == Side.White ? -1 : 1);
            var pair = pawns.Where(other => other.Item2.Side == pawn.Side &&
                Math.Abs(other.Item1.File - square.File) == 1).ToArray();
            var bonus = (pair.Any(other => other.Item1.Rank == rankBehind) ? 12 : 0)
                + (pair.Any(other => other.Item1.Rank == square.Rank) ? 6 : 0);
            score += pawn.Side == position.SideToMove ? bonus : -bonus;
        }

        return score;
    }
}
