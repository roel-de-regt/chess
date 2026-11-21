using System;
using System.ComponentModel;
using Chess.Core;

namespace Chess.Extensions;

public static class SideExtensions
{
    extension(Side side)
    {
        public Side Opponent => side == Side.White ? Side.Black : Side.White;

        public bool IsWhite => side == Side.White;
        public bool IsBlack => side == Side.Black;
        
        public static Side FromFen(ReadOnlySpan<char> fen)
        {
            if (fen.Length != 1)
                throw new FormatException("Invalid fen");
            return fen[0] switch
            {
                'w' => Side.White,
                'b' => Side.Black,
                _ => throw new FormatException("Invalid fen")
            };
        }
        
        public char ToFen() => side switch
        {
            Side.Black => 'b',
            Side.White => 'w',
            _ => throw new InvalidCastException()
        };
    }
}