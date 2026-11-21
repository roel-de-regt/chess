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
        
        public char ToFen() => piece switch
        {
            Piece.BlackKing => 'k',
            Piece.WhiteKing => 'K',
            Piece.BlackQueen => 'q',
            Piece.WhiteQueen => 'Q',
            Piece.BlackRook => 'r',
            Piece.WhiteRook => 'R',
            Piece.BlackBishop => 'b',
            Piece.WhiteBishop => 'B',
            Piece.BlackKnight => 'n',
            Piece.WhiteKnight => 'N',
            Piece.BlackPawn => 'p',
            Piece.WhitePawn => 'P',
            _ => '1'
        };

        public static Piece FromFen(char fen) => fen switch
        {
            'K' => Piece.WhiteKing,
            'Q' => Piece.WhiteQueen,
            'R' => Piece.WhiteRook,
            'B' => Piece.WhiteBishop,
            'N' => Piece.WhiteKnight,
            'P' => Piece.WhitePawn,
            'p' => Piece.BlackPawn,
            'n' => Piece.BlackKnight,
            'b' => Piece.BlackBishop,
            'r' => Piece.BlackRook,
            'q' => Piece.BlackQueen,
            'k' => Piece.BlackKing,
            _ => throw new InvalidCastException()
        };
    }
}