using System;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;
using chess.Rendering;

namespace Chess.Controls;

public sealed class PositionLayer : Control
{
    private BoardGeometry _geometry = null!;
    private Board? _board;

    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;
        InvalidateVisual();
    }

    public void SetBoard(Board board)
    {
        _board = board;
        InvalidateVisual();
    }
    
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_board is null) return;
        
        foreach (var (square, piece) in _board.OccupiedSquares())
        {
            var picture = piece switch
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

            var bounds = _geometry.GetBounds(square);
            context.Custom(new PieceDrawOperation(picture, bounds));
        }
    }
    
}