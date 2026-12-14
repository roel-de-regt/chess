using System;
using Chess.Core;

namespace Chess.Books;

public static class PolyglotHash
{
    public static ulong Compute(Position position)
    {
        var random = PolyglotRandom.Values;
        ulong key = 0;
        foreach (var (square, piece) in position.Board.GetPieces())
        {
            // Alternating black, white for each type, starting with pawns.
            var index = 2 * (Math.Abs((int)piece) - 1) + ((int)piece > 0 ? 1 : 0);
            key ^= random[64 * index + square.Index];
        }

        if (position.WhiteKingSideCastleAllowed) key ^= random[768];
        if (position.WhiteQueenSideCastleAllowed) key ^= random[769];
        if (position.BlackKingSideCastleAllowed) key ^= random[770];
        if (position.BlackQueenSideCastleAllowed) key ^= random[771];
        if (position.PseudoLegalEnPassantSquare is { } target) key ^= random[772 + target.File];
        if (position.SideToMove == Side.White) key ^= random[780];
        return key;
    }
}
