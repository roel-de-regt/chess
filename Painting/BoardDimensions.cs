using System;
using Avalonia;
using Chess.Core;
using Chess.Extensions;

namespace Chess.Painting;

public class BoardDimensions
{
    private readonly Rect _boardBounds;
    private readonly Rect[,] _squareBounds = new Rect[8, 8];

    public BoardDimensions(Rect bounds)
    {
        var boardSize = Math.Min(bounds.Width, bounds.Height);
        var horOffset = (bounds.Width - boardSize) / 2;
        var vertOffset = (bounds.Height - boardSize) / 2;
        _boardBounds = new Rect(bounds.Left + horOffset, bounds.Top + vertOffset, boardSize, boardSize);
        
        var squareSize = boardSize / 8;
        var y = _boardBounds.Bottom;
        for (var rank = 0; rank < 8; rank++)
        {
            y -=  squareSize;
            var x = _boardBounds.Left;
            for (var file = 0; file < 8; file++)
            {
                _squareBounds[rank, file] = new Rect(x, y, squareSize, squareSize);
                x += squareSize;
            }
        }
    }
    
    public Rect GetBounds(Square square) => _squareBounds[square.Rank, square.File];

    public bool FindSquare(Point point, out Square square)
    {
        square = default;
        if (!_boardBounds.Contains(point)) return false;

        var squareBounds = _squareBounds[0, 0];
        var relativePoint = point - _boardBounds.Position;
        
        var rank = Math.Clamp(7 - (int)Math.Truncate(relativePoint.Y / squareBounds.Height), 0, 7);
        var file = Math.Clamp((int)Math.Truncate(relativePoint.X / squareBounds.Width), 0, 7);
        
        square = new Square(rank, file);
        return true;
    }
}