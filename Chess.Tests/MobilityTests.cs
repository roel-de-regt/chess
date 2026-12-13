using System;
using System.Linq;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine.Evaluators;
using Chess.Extensions;
using Xunit;

namespace Chess.Tests;

public sealed class MobilityTests
{
    [Theory]
    [InlineData("6k1/8/8/8/8/8/4K3/N7 w - - 0 1", 8)] // Two knight targets from a1.
    [InlineData("6k1/8/8/8/8/8/4K3/B7 w - - 0 1", 28)]
    [InlineData("6k1/8/8/8/8/8/4K3/R7 w - - 0 1", 28)]
    [InlineData("6k1/8/8/8/8/8/4K3/Q7 w - - 0 1", 21)]
    [InlineData("7k/3p4/8/5p2/3N4/1P6/8/K7 w - - 0 1", 20)] // b3 friendly, f5 capturable; c6/e6 pawn-controlled.
    [InlineData("7k/8/1p3P2/8/3B4/8/8/4K3 w - - 0 1", 32)] // Stops at b6, which controls c5, and before f6.
    [InlineData("7k/8/5p2/8/3B4/8/8/4K3 w - - 0 1", 40)] // f6 is capturable and e5 is excluded.
    [InlineData("7k/8/3P4/8/3R4/8/3p4/4K3 w - - 0 1", 20)] // d5 north, d3/d2 south, seven horizontal.
    [InlineData("7k/8/3P4/8/3Q4/8/3p4/4K3 w - - 0 1", 23)] // Ten straight and thirteen diagonal.
    [InlineData("7k/8/8/8/8/2N1N3/8/4K3 w - - 0 1", 64)] // d1 and d5 count for both knights.
    [InlineData("7k/8/8/8/8/2N1N3/8/4K3 b - - 0 1", -64)]
    [InlineData("4k3/8/2n1n3/8/8/8/8/7K b - - 0 1", 64)] // Rank reflection plus colour swap.
    [InlineData("4k3/8/2n1n3/8/8/8/8/7K w - - 0 1", -64)]
    public void MobilityMatchesHandCountAndIndependentGeometry(string fen, int expected)
    {
        var position = Fen.Parse(fen);
        Assert.Equal(expected, ReferenceScore(position));
        Assert.Equal(expected, MobilityEvaluator.Evaluate(position));
    }

    [Theory]
    [InlineData("a7a8n", -8)]
    [InlineData("a7a8b", -28)]
    [InlineData("a7a8r", -26)]
    [InlineData("a7a8q", -20)]
    public void PromotedPiecesCountImmediately(string moveText, int expected)
    {
        var position = Fen.Parse("6k1/P7/8/8/8/8/8/4K3 w - - 0 1");
        Assert.Equal(0, MobilityEvaluator.Evaluate(position));
        var promotion = Assert.Single(MoveGenerator.GetLegalMoves(position), move => move.ToString() == moveText);
        var next = position.MakeMove(promotion);
        Assert.Equal(expected, ReferenceScore(next));
        Assert.Equal(expected, MobilityEvaluator.Evaluate(next));
    }

    // Enumerate destinations by square coordinates, then inspect each intervening square.
    // This uses no attack masks, move generation, or production evaluation.
    internal static int ReferenceScore(Position position)
    {
        var score = 0;
        var pawns = position.Board.GetPieces().Where(entry => entry.Item2.Type == PieceType.Pawn).ToArray();
        foreach (var (from, piece) in position.Board.GetPieces())
        {
            var weight = piece.Type switch
            {
                PieceType.Knight or PieceType.Bishop => 4,
                PieceType.Rook => 2,
                PieceType.Queen => 1,
                _ => 0
            };
            if (weight == 0)
                continue;

            foreach (var to in Square.All())
            {
                if (to == from)
                    continue;

                var destination = position[to];
                if (!destination.IsEmpty && destination.Side == piece.Side)
                    continue;

                var file = Math.Abs(to.File - from.File);
                var rank = Math.Abs(to.Rank - from.Rank);
                var reaches = piece.Type switch
                {
                    PieceType.Knight => file * rank == 2,
                    PieceType.Bishop => file == rank,
                    PieceType.Rook => file == 0 || rank == 0,
                    PieceType.Queen => file == rank || file == 0 || rank == 0,
                    _ => false
                };
                if (!reaches || (piece.Type != PieceType.Knight && !RayIsClear(position, from, to)))
                    continue;

                if (pawns.Any(pawn => pawn.Item2.Side != piece.Side &&
                    Math.Abs(to.File - pawn.Item1.File) == 1 &&
                    to.Rank - pawn.Item1.Rank == (pawn.Item2.Side == Side.White ? 1 : -1)))
                    continue;

                score += piece.Side == position.SideToMove ? weight : -weight;
            }
        }

        return score;
    }

    private static bool RayIsClear(Position position, Square from, Square to)
    {
        var dx = Math.Sign(to.File - from.File);
        var dy = Math.Sign(to.Rank - from.Rank);
        var file = from.File + dx;
        var rank = from.Rank + dy;
        while (file != to.File || rank != to.Rank)
        {
            if (!position[new Square(file, rank)].IsEmpty)
                return false;
            file += dx;
            rank += dy;
        }

        return true;
    }
}
