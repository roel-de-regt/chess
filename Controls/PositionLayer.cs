using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;
using chess.Rendering;

namespace Chess.Controls;

public sealed class PositionLayer : Control
{
    private record OccupiedSquare
    {
        public required Square Square;
        public required Piece Piece;
        public required BoardPoint Point { get; set; }
    }
    
    private BoardGeometry _geometry = null!;
    private Board? _board;
    private readonly List<OccupiedSquare> _occupiedSquares = new(32);

    private OccupiedSquare? _dragObject;
    
    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;
        InvalidateVisual();
    }

    public void SetBoard(Board board)
    {
        _board = board;
        _occupiedSquares.Clear();
        foreach (var (square, piece) in board.OccupiedSquares())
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

    public void DragStart(Square square, BoardPoint point)
    {
        var index = _occupiedSquares.FindIndex(os => os.Square == square);
        var occupiedSquare = _occupiedSquares[index];
        _occupiedSquares.RemoveAt(index);
        _occupiedSquares.Add(occupiedSquare);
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
        if (_dragObject is null) throw new InvalidOperationException();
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
        if (_board is null || _geometry is null) return;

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

            var size = _geometry.SquareSize;
            var point = _geometry.ToPoint(occupiedSquare.Point);
            var bounds = new Rect(point.X - size.Height / 2, point.Y - size.Width / 2, size.Width, size.Height);
            context.Custom(new PieceDrawOperation(picture, bounds));
        }
    }
    
}