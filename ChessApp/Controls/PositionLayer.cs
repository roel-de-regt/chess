using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using ChessApp.Rendering;

namespace ChessApp.Controls;

public sealed class PositionLayer : Control
{
    private record OccupiedSquare
    {
        public required Square Square;
        public required Piece Piece;
        public required BoardPoint Point { get; set; }
    }
    
    private BoardGeometry? _geometry;
    private readonly List<OccupiedSquare> _occupiedSquares = new(32);

    private OccupiedSquare? _dragObject;
    
    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;
        InvalidateVisual();
    }

    public void SetPosition(Position position)
    {
        _dragObject = null;
        _occupiedSquares.Clear();
        foreach (var (square, piece) in position.GetPieces())
        {
            var occupiedSquare = new OccupiedSquare()
            {
                Square = square,
                Piece = piece,
                Point = square
            };
            _occupiedSquares.Add(occupiedSquare);
        }
        InvalidateVisual();
    }

    internal bool IsDragging => _dragObject is not null;

    // Draw moving pieces last, above any capture still on the starting board.
    private OccupiedSquare BringToFront(Square square)
    {
        var index = _occupiedSquares.FindIndex(os => os.Square == square);
        var occupiedSquare = _occupiedSquares[index];
        _occupiedSquares.RemoveAt(index);
        _occupiedSquares.Add(occupiedSquare);
        return occupiedSquare;
    }

    internal Action<double> PrepareSlide(Move move, bool reverse)
    {
        Action<double> Slide(Square from, Square to)
        {
            if (reverse) (from, to) = (to, from);
            var piece = BringToFront(from);
            BoardPoint start = from;
            BoardPoint end = to;
            return progress => piece.Point = new BoardPoint(
                start.File + (end.File - start.File) * progress,
                start.Rank + (end.Rank - start.Rank) * progress);
        }

        Action<double>? rook = null;
        if (move.IsCastling)
        {
            var rank = move.From.Rank;
            rook = Slide(new Square(move.IsKingSideCastling ? 7 : 0, rank),
                         new Square(move.IsKingSideCastling ? 5 : 3, rank));
        }

        var mover = Slide(move.From, move.To);
        return progress =>
        {
            rook?.Invoke(progress);
            mover(progress);
            InvalidateVisual();
        };
    }

    public void DragStart(Square square, BoardPoint point)
    {
        var occupiedSquare = BringToFront(square);
        occupiedSquare.Point = point;
        _dragObject = occupiedSquare;
        InvalidateVisual();
    }

    public void DragMove(BoardPoint point)
    {
        if (_dragObject is null) throw new InvalidOperationException();
        _dragObject.Point = point;
        InvalidateVisual();
    }

    public void DragFinish(Square square)
    {
        if (_dragObject is null) return;
        var index = _occupiedSquares.FindIndex(os => os.Square == square);
        if (index >= 0)
            _occupiedSquares.RemoveAt(index);
        _dragObject.Point = square;
        _dragObject = null;
        InvalidateVisual();
    }

    public void DragCancel()
    {
        _dragObject?.Point = _dragObject.Square;
        _dragObject = null;
        InvalidateVisual();
    }
    
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_geometry is not { } geometry) return;

        foreach (var occupiedSquare in _occupiedSquares)
        {
            var picture = occupiedSquare.Piece switch
            {
                Piece.BlackKing => Pictures.BlackKing,
                Piece.WhiteKing => Pictures.WhiteKing,
                Piece.BlackQueen => Pictures.BlackQueen,
                Piece.WhiteQueen => Pictures.WhiteQueen,
                Piece.BlackRook => Pictures.BlackRook,
                Piece.WhiteRook => Pictures.WhiteRook,
                Piece.BlackBishop => Pictures.BlackBishop,
                Piece.WhiteBishop => Pictures.WhiteBishop,
                Piece.BlackKnight => Pictures.BlackKnight,
                Piece.WhiteKnight => Pictures.WhiteKnight,
                Piece.BlackPawn => Pictures.BlackPawn,
                Piece.WhitePawn => Pictures.WhitePawn,
                _ => throw new InvalidOperationException()
            };

            var size = geometry.SquareSize;
            var point = geometry.ToPoint(occupiedSquare.Point);
            var bounds = new Rect(point.X - size.Height / 2, point.Y - size.Width / 2, size.Width, size.Height);
            context.Custom(new SvgDrawOperation(picture, bounds));
        }
    }
    
}