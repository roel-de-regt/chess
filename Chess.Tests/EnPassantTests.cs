using System;
using System.Linq;
using Chess.Core;
using Chess.Core.Notation;
using Xunit;

namespace Chess.Tests;

public sealed class EnPassantTests
{
    [Theory]
    [InlineData("4k3/8/8/3p4/8/8/8/4K3 w - d6 0 2", null)]
    [InlineData("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 2", "e5")]
    [InlineData("k3r3/8/8/3pP3/8/8/8/4K3 w - d6 0 2", null)]
    [InlineData("k7/8/8/r2pP2K/8/8/8/8 w - d6 0 2", null)]
    [InlineData("4k3/8/8/8/3Pp3/8/8/4K3 b - d3 0 2", "e4")]
    [InlineData("k3r3/8/8/2PpP3/8/8/8/4K3 w - d6 0 2", "c5")]
    [InlineData("k1r5/8/8/2PpP3/8/8/8/2K5 w - d6 0 2", "e5")]
    [InlineData("4k3/8/8/pP6/8/8/8/4K3 w - a6 0 2", "b5")]
    [InlineData("4k3/8/8/8/6pP/8/8/4K3 b - h3 0 2", "g4")]
    [InlineData("4k3/8/8/p7/7P/8/8/4K3 w - a6 0 2", null)]
    [InlineData("4k3/8/8/p7/7P/8/8/4K3 b - h3 0 2", null)]
    public void FenAndHashReflectLegalAvailability(string fen, string? capturer)
    {
        var position = Fen.Parse(fen);
        var target = fen.Split(' ')[3];
        var withoutTarget = Fen.Parse(fen.Replace($" {target} ", " - "));
        var captures = MoveGenerator.GetLegalMoves(position).Where(move => move.IsEnPassant);

        if (capturer is null)
        {
            Assert.Null(position.EnPassantSquare);
            Assert.Empty(captures);
            Assert.Equal(withoutTarget.Hash, position.Hash);
            Assert.Equal(Fen.Format(withoutTarget), Fen.Format(position));
        }
        else
        {
            Assert.Equal(ParseSquare(target), position.EnPassantSquare);
            Assert.Equal(ParseSquare(capturer), Assert.Single(captures).From);
            Assert.NotEqual(withoutTarget.Hash, position.Hash);
            Assert.Equal(fen, Fen.Format(position));
        }
    }

    [Theory]
    [InlineData("4k3/3p4/8/8/8/8/8/4K3 b - - 0 1", "d7", "d5", null, null)]
    [InlineData("4k3/8/8/8/8/8/3P4/4K3 w - - 0 1", "d2", "d4", null, null)]
    [InlineData("4k3/3p4/8/4P3/8/8/8/4K3 b - - 0 1", "d7", "d5", "d6", "e5")]
    [InlineData("4k3/8/8/8/4p3/8/3P4/4K3 w - - 0 1", "d2", "d4", "d3", "e4")]
    [InlineData("k7/3p4/8/r3P2K/8/8/8/8 b - - 0 1", "d7", "d5", null, null)]
    public void DoublePushAndCaptureKeepIncrementalHashesCorrect(
        string fen, string from, string to, string? target, string? capturer)
    {
        var afterPush = Play(Fen.Parse(fen), from, to);
        Assert.Equal(target, afterPush.EnPassantSquare?.ToString());
        Assert.Equal(afterPush.Hash, Fen.Parse(Fen.Format(afterPush)).Hash);

        if (target is not null && capturer is not null)
        {
            var pawn = afterPush[ParseSquare(capturer)];
            var afterCapture = Play(afterPush, capturer, target);
            Assert.Null(afterCapture.EnPassantSquare);
            Assert.Equal(pawn, afterCapture[ParseSquare(target)]);
            Assert.Equal(Piece.Empty, afterCapture[ParseSquare(to)]);
            Assert.Equal(Piece.Empty, afterCapture[ParseSquare(capturer)]);
        }
    }

    [Theory]
    [InlineData("4k3/8/8/3pP3/8/8/8/4K3", "d3")]
    [InlineData("4k3/8/3n4/3pP3/8/8/8/4K3", "d6")]
    [InlineData("4k3/8/8/4P3/8/8/8/4K3", "d6")]
    [InlineData("4k3/8/8/3PP3/8/8/8/4K3", "d6")]
    public void PublicConstructorDiscardsInvalidTargets(string placement, string target)
    {
        var board = Fen.ParseBoard(placement);
        var position = new Position(board, Side.White, CastlingRights.None, ParseSquare(target), 2, 0);
        Assert.Null(position.EnPassantSquare);
        Assert.Equal(Fen.Parse($"{placement} w - - 0 2").Hash, position.Hash);
    }

    [Fact]
    public void CaptureCanResolveCheck()
    {
        var position = Fen.Parse("k7/3p4/8/4P3/4K3/8/8/8 b - - 0 1");
        var afterPush = Play(position, "d7", "d5");
        Assert.Equal(PositionState.InCheck, afterPush.State);
        Assert.Equal(ParseSquare("d6"), afterPush.EnPassantSquare);

        var afterCapture = Play(afterPush, "e5", "d6");
        Assert.False(MoveGenerator.IsSquareAttacked(afterCapture.Board, afterCapture.OpposingKingSquare, Side.Black));
    }

    [Fact]
    public void AvailabilityExpiresEvenIfTheCapturingPawnRemains()
    {
        var position = Fen.Parse("4k3/3p4/8/4P3/8/8/8/4K3 b - - 0 1");
        var afterPush = Play(position, "d7", "d5");
        Assert.Equal(ParseSquare("d6"), afterPush.EnPassantSquare);

        var afterQuietMove = Play(afterPush, "e1", "f1");
        Assert.Null(afterQuietMove.EnPassantSquare);
        Assert.Equal(Piece.WhitePawn, afterQuietMove[ParseSquare("e5")]);
        var whiteToMove = Play(afterQuietMove, "e8", "f8");
        Assert.DoesNotContain(MoveGenerator.GetLegalMoves(whiteToMove), move => move.IsEnPassant);
    }

    [Fact]
    public void ReversibleSequenceRestoresHashAfterDoublePushWithoutCapture()
    {
        var position = Fen.Parse("4k3/8/8/8/8/8/3P4/4K3 w - - 0 1");
        var afterPush = Play(position, "d2", "d4");
        Assert.Null(afterPush.EnPassantSquare);

        var next = Play(afterPush, "e8", "f8");
        next = Play(next, "e1", "f1");
        next = Play(next, "f8", "e8");
        next = Play(next, "f1", "e1");
        Assert.Equal(afterPush.Board, next.Board);
        Assert.Equal(afterPush.SideToMove, next.SideToMove);
        Assert.Equal(afterPush.Hash, next.Hash);
    }

    private static Position Play(Position position, string from, string to)
    {
        var source = ParseSquare(from);
        var target = ParseSquare(to);
        var move = Assert.Single(MoveGenerator.GetLegalMoves(position, fromFilter: source), move => move.To == target);
        var next = position.MakeMove(move);
        Assert.Equal(ZobristHash.Hash(next), next.Hash);
        return next;
    }

    private static Square ParseSquare(string square)
        => new(square[0] - 'a', square[1] - '1');
}
