using System;
using System.Linq;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine.Evaluators;
using Chess.Extensions;
using Xunit;

namespace Chess.Tests;

public sealed class PawnStructureEvaluatorTests
{
    [Theory]
    [InlineData("4k3/8/8/4P3/8/8/8/4K3 w - - 0 1", 40)]
    [InlineData("4k3/8/8/8/P7/P7/8/4K3 w - - 0 1", 30)] // Two isolated pawns on the same file.
    [InlineData("4k3/8/8/8/4p3/8/8/4K3 b - - 0 1", 40)]
    [InlineData("4k3/8/4p3/4P3/8/8/8/4K3 w - - 0 1", 0)] // Same file ahead.
    [InlineData("4k3/8/3p4/4P3/8/8/8/4K3 w - - 0 1", 0)] // Left file ahead.
    [InlineData("4k3/8/5p2/4P3/8/8/8/4K3 w - - 0 1", 0)] // Right file ahead.
    [InlineData("4k3/8/8/4P3/8/4p3/8/4K3 w - - 0 1", -30)] // Opponent behind. Both pass.
    [InlineData("4k3/8/8/3pP3/8/8/8/4K3 w - - 0 1", 20)] // Same rank. Both pass.
    [InlineData("4k3/8/6p1/4P3/8/8/8/4K3 w - - 0 1", 30)] // Non-adjacent file.
    [InlineData("4k3/8/7p/P7/8/8/8/4K3 w - - 0 1", 30)] // A-file does not wrap.
    [InlineData("4k3/8/p7/7P/8/8/8/4K3 w - - 0 1", 30)] // H-file does not wrap.
    [InlineData("4k3/8/1p6/P7/8/8/8/4K3 w - - 0 1", 0)] // B-file blocks an A-pawn.
    [InlineData("4k3/8/6p1/7P/8/8/8/4K3 w - - 0 1", 0)] // G-file blocks an H-pawn.
    [InlineData("k7/4r3/4N3/4P3/8/8/8/4K3 w - - 0 1", 40)] // Friendly and enemy non-pawn pieces.
    [InlineData("4k3/P7/8/8/7P/3p4/8/4K3 w - - 0 1", 70)] // 120 + 20 - 70.
    [InlineData("4k3/P7/8/8/7P/3p4/8/4K3 b - - 0 1", -70)]
    [InlineData("4k3/8/3P4/7p/8/8/p7/4K3 b - - 0 1", 70)] // Colour swap and rank reflection.
    [InlineData("4k3/8/8/8/8/8/8/4K3 w - - 0 1", 0)]
    public void EvaluateMatchesHandCountAndIndependentReference(string fen, int expected)
    {
        var position = Fen.Parse(fen);
        Assert.Equal(expected, ReferenceScore(position));
        Assert.Equal(expected, PawnStructureEvaluator.Evaluate(position));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 10)]
    [InlineData(4, 20)]
    [InlineData(5, 40)]
    [InlineData(6, 70)]
    [InlineData(7, 120)]
    [InlineData(8, 0)]
    public void RelativeRankBonusesMirrorForBothColours(int relativeRank, int expected)
    {
        // Construct the board directly to exercise even the unused first and eighth ranks.
        var white = KingsOnly();
        white.AddPiece(new Square(3, relativeRank - 1), Piece.WhitePawn);
        var black = KingsOnly();
        black.AddPiece(new Square(3, 8 - relativeRank), Piece.BlackPawn);

        Assert.Equal(expected, PawnStructureEvaluator.Evaluate(CreatePosition(white, Side.White)));
        Assert.Equal(expected, PawnStructureEvaluator.Evaluate(CreatePosition(black, Side.Black)));
        Assert.Equal(-expected, PawnStructureEvaluator.Evaluate(CreatePosition(white, Side.Black)));
        Assert.Equal(-expected, PawnStructureEvaluator.Evaluate(CreatePosition(black, Side.White)));
    }

    [Fact]
    public void EveryPairOfPawnSquaresMatchesTheIndependentReference()
    {
        for (var whiteIndex = 8; whiteIndex < 56; whiteIndex++)
        {
            for (var blackIndex = 8; blackIndex < 56; blackIndex++)
            {
                if (whiteIndex == blackIndex)
                    continue;

                var board = KingsOnly();
                board.AddPiece(whiteIndex, Piece.WhitePawn);
                board.AddPiece(blackIndex, Piece.BlackPawn);
                var position = CreatePosition(board, Side.White);
                var expected = ReferenceScore(position);
                var actual = PawnStructureEvaluator.Evaluate(position);
                Assert.True(expected == actual, $"{Fen.Format(position)}: expected {expected}, got {actual}.");
            }
        }
    }

    internal static int ReferenceScore(Position position)
    {
        var pawns = position.GetPieces().Where(entry => entry.Item2.Type == PieceType.Pawn).ToArray();
        var score = 0;
        foreach (var (square, pawn) in pawns)
        {
            var isWhite = pawn.Side == Side.White;
            var blocked = pawns.Any(enemy =>
                enemy.Item2.Side != pawn.Side &&
                Math.Abs(enemy.Item1.File - square.File) <= 1 &&
                (isWhite ? enemy.Item1.Rank > square.Rank : enemy.Item1.Rank < square.Rank));
            if (blocked)
                continue;

            var relativeRank = isWhite ? square.Rank + 1 : 8 - square.Rank;
            var bonus = relativeRank switch
            {
                3 => 10,
                4 => 20,
                5 => 40,
                6 => 70,
                7 => 120,
                _ => 0
            };
            score += pawn.Side == position.SideToMove ? bonus : -bonus;
        }

        return score;
    }

    private static Board KingsOnly()
    {
        var board = new Board();
        board.AddPiece(new Square(4, 0), Piece.WhiteKing);
        board.AddPiece(new Square(4, 7), Piece.BlackKing);
        return board;
    }

    private static Position CreatePosition(Board board, Side sideToMove)
        => new(board, sideToMove, CastlingRights.None, null, moveNumber: 1, halfMoveCount: 0);
}
