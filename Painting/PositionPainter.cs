using System;
using Avalonia.Media;
using Avalonia.Platform;
using chess;
using Chess.Core;
using Chess.Extensions;
using SkiaSharp;
using Svg.Skia;
using Position = Chess.Core.Position;
using Square = Chess.Core.Square;

namespace Chess.Painting;

public class PositionPainter(BoardDimensions dimensions)
{
    public void Render(DrawingContext context, Board board)
    {
        foreach (var (square, piece) in board.OccupiedSquares())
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

            var bounds = dimensions.GetBounds(square);
            context.Custom(new PieceDrawOperation(picture, bounds));
        }
    }
}