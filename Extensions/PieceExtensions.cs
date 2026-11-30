using System;
using Chess.Core;

namespace Chess.Extensions;

public static class PieceExtensions
{
    extension(Piece piece)
    {
        public bool IsWhite => piece > Piece.Empty;

        public bool IsBlack => piece < Piece.Empty;
        
        public bool IsEmpty => piece == Piece.Empty;

        public PieceType Type => piece != Piece.Empty
            ? (PieceType)Math.Abs((int)piece)
            : throw new InvalidCastException();
        
        public Side Side => piece switch
        {
            > Piece.Empty => Side.White,
            < Piece.Empty => Side.Black,
            _ => throw new InvalidCastException()
        };

        public static Piece Create(Side side, PieceType type)
            => side.IsWhite ? (Piece)type : (Piece)(-(int)type);
    }
}