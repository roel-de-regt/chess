using System.Collections.Generic;
using System.Linq;
using Chess.Core;

namespace Chess.Extensions;

public static class BoardExtensions
{
    extension(Board board)
    {
        public IEnumerable<(Square Square, Piece Piece)> OccupiedSquares()
            => from square in Square.All() 
                let piece = board[square] 
                where !piece.IsEmpty 
                select (square, piece);
    }
}