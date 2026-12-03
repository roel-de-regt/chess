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
            Enumerable.Range(0, 8).Select(file => new Square(file, rank));
        
        public static IEnumerable<Square> AllInFile(int file) =>
            Enumerable.Range(0, 8).Select(rank => new Square(file, rank));

        public static IEnumerable<Square> All() => Enumerable
            .Range(0, 8).SelectMany(Square.AllInRank);
        
        public Square Step(int rankOffset, int fileOffset)
            => square.TryStep(rankOffset, fileOffset, out var to) ? to : throw new InvalidOperationException();
    
        public bool TryStep(int rankOffset, int fileOffset, out Square to)
        {
            var rank = square.Rank + rankOffset;
            var file = square.File + fileOffset;
            if (rank is >= 0 and <= 7 && file is >= 0 and <= 7)
            {
                to = new Square(file, rank);
                return true;
            }
            else
            {
                to = default;
                return false;
            }
        }
    }
}