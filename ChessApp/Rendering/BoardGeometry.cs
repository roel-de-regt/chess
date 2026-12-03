using System;
using Avalonia;
using Chess.Core;

namespace ChessApp.Rendering;

public class BoardGeometry
{
    private readonly Rect[,] _squareBounds = new Rect[8, 8];

    public BoardGeometry(Rect bounds)
    {
        var boardSize = Math.Min(bounds.Width, bounds.Height);
        var horOffset = (bounds.Width - boardSize) / 2;
        var vertOffset = (bounds.Height - boardSize) / 2;
        BoardBounds = new Rect(bounds.Left + horOffset, bounds.Top + vertOffset, boardSize, boardSize);
        
        var squareSize = boardSize / 8;
        SquareSize = new Size(squareSize, squareSize);
        
        var y = BoardBounds.Bottom;
        for (var rank = 0; rank < 8; rank++)
        {
            y -=  squareSize;
            var x = BoardBounds.Left;
            for (var file = 0; file < 8; file++)
            {
                _squareBounds[rank, file] = new Rect(x, y, squareSize, squareSize);
                x += squareSize;
            }
        }
    }
    
    public Rect BoardBounds { get; }
    
    public Size SquareSize { get; }
    
    public Rect GetBounds(Square square) => _squareBounds[square.Rank, square.File];

    public bool FindSquare(Point point, out Square square)
    {
        square = default;
        if (!BoardBounds.Contains(point)) return false;

        var squareBounds = _squareBounds[0, 0];
        var relativePoint = point - BoardBounds.Position;
        
        var rank = Math.Clamp(7 - (int)Math.Truncate(relativePoint.Y / squareBounds.Height), 0, 7);
        var file = Math.Clamp((int)Math.Truncate(relativePoint.X / squareBounds.Width), 0, 7);
        
        square = new Square(file, rank);
        return true;
    }

    public Point ToPoint(BoardPoint value)
        => new Point(
            BoardBounds.Left + value.File * SquareSize.Width,
            BoardBounds.Bottom - value.Rank * SquareSize.Height);

    public BoardPoint ToBoardPoint(Point point)
        => new BoardPoint(
             (point.X - BoardBounds.Left) / SquareSize.Width,
            (BoardBounds.Bottom - point.Y) / SquareSize.Height);
}