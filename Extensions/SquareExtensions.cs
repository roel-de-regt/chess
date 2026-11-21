using System;
using System.Collections.Generic;
using System.Linq;
using Chess.Core;

namespace Chess.Extensions;

public static class SquareExtensions
{
    extension(Square square)
    {
        public bool IsDark => (square.File + square.Rank) % 2 == 0;
        
        public static IEnumerable<Square> AllInRank(int rank) =>
            Enumerable.Range(0, 8).Select(file => new Square(rank, file));
        
        public static IEnumerable<Square> AllInFile(int file) =>
            Enumerable.Range(0, 8).Select(rank => new Square(rank, file));

        public static IEnumerable<Square> All() => Enumerable
            .Range(0, 8).SelectMany(Square.AllInRank);

        public static Square? FromFen(ReadOnlySpan<char> fen)
        {
            switch (fen.Length)
            {
                case 2:
                {
                    var rank = fen[0];
                    var file = fen[1];
                    if (rank >= '1' && rank <= '8' && file >= '1' && file <= '8')
                        return new Square(rank - '1', file - 'a');
                    break;
                }
                case 1 when fen[0] == '-':
                    return null;
            }

            throw new FormatException("Invalid fen square");
        }
    }
}