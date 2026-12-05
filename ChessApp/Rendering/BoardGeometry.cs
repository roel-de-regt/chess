using System;
using Avalonia;
using Chess.Core;

namespace ChessApp.Rendering;

public class BoardGeometry
{
    private readonly Rect[,] _squareBounds = new Rect[8, 8];

    public BoardGeometry(Rect bounds, bool isFlipped = false)
    {
        IsFlipped = isFlipped;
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
                _squareBounds[Orient(rank, 7), Orient(file, 7)] = new Rect(x, y, squareSize, squareSize);
                x += squareSize;
            }
        }
    }
    
    public Rect BoardBounds { get; }
    public bool IsFlipped { get; }
    
    public Size SquareSize { get; }
    
    public Rect GetBounds(Square square) => _squareBounds[square.Rank, square.File];

    public bool FindSquare(Point point, out Square square)
    {
        square = default;
        if (SquareSize.Width <= 0 || !BoardBounds.Contains(point)) return false;

        var squareBounds = _squareBounds[0, 0];
        var relativePoint = point - BoardBounds.Position;
        
        var rank = Math.Clamp(7 - (int)Math.Truncate(relativePoint.Y / squareBounds.Height), 0, 7);
        var file = Math.Clamp((int)Math.Truncate(relativePoint.X / squareBounds.Width), 0, 7);
        
        square = new Square(Orient(file, 7), Orient(rank, 7));
        return true;
    }

    public Point ToPoint(BoardPoint value)
        => new Point(
            BoardBounds.Left + Orient(value.File, 8) * SquareSize.Width,
            BoardBounds.Bottom - Orient(value.Rank, 8) * SquareSize.Height);

    public BoardPoint ToBoardPoint(Point point)
        => new BoardPoint(
            Orient((point.X - BoardBounds.Left) / SquareSize.Width, 8),
            Orient((BoardBounds.Bottom - point.Y) / SquareSize.Height, 8));

    private int Orient(int coordinate, int edge) => IsFlipped ? edge - coordinate : coordinate;
    private double Orient(double coordinate, double edge) => IsFlipped ? edge - coordinate : coordinate;
}
