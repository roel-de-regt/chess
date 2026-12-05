using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using ChessApp.Rendering;
using SkiaSharp;

namespace ChessApp.Controls;

public sealed class PromotionLayer : Control
{ 
    private record PromotionPiece(MoveType Type, SKPicture Picture);
    
    private static readonly IBrush BackgroundBrush = Brushes.Moccasin;
    private static readonly IBrush BorderBrush = Brushes.SaddleBrown;
    private static readonly IBrush HoverBrush = Brushes.DarkSeaGreen;
    private static readonly BoxShadows MenuShadow = new(
        new BoxShadow
        {
            OffsetX = 4,
            OffsetY = 6,
            Blur = 16,
            Spread = 0,
            Color = Color.FromArgb(70, 0, 0, 0)
        });
    
    private BoardGeometry _geometry = null!;
    private readonly List<PromotionPiece> _pieces = new(4);
    private readonly List<Rect> _bounds = new(4);
    
    public event Action<Move>? PromotionSelected;
    public event Action? PromotionCancelled;

    private Move _promotionMove;
    private BoardPoint? _hoverPoint;
    
    public PromotionLayer()
    {
        IsVisible = false;
    }
    
    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;
        InvalidateVisual();
    }
    
    public void Show(Move promotionMove, BoardPoint hoverPoint)
    {
        if (_geometry is null) throw new InvalidOperationException();
        
        _promotionMove = promotionMove;
        var to = promotionMove.To;
        _pieces.Clear();
        if (to.Rank == 0)
        {
            _pieces.Add(new (MoveType.PromoteQueen, Pictures.BlackQueen));
            _pieces.Add(new (MoveType.PromoteRook, Pictures.BlackRook));
            _pieces.Add(new(MoveType.PromoteBishop, Pictures.BlackBishop));
            _pieces.Add(new (MoveType.PromoteKnight, Pictures.BlackKnight));
        }
        else
        {
            _pieces.Add(new (MoveType.PromoteQueen, Pictures.WhiteQueen));
            _pieces.Add(new (MoveType.PromoteRook, Pictures.WhiteRook));
            _pieces.Add(new(MoveType.PromoteBishop, Pictures.WhiteBishop));
            _pieces.Add(new (MoveType.PromoteKnight, Pictures.WhiteKnight));
        }
        if (!IsTopRank())
            _pieces.Reverse();
        
        _hoverPoint = hoverPoint;
        IsVisible = true;
    }

    public void OnHover(BoardPoint point)
    {
        if (!IsVisible) return;
        _hoverPoint = point;
        InvalidateVisual();
    }

    public void OnClick(BoardPoint boardPoint)
    {
        if (!IsVisible) return;
        if (_geometry is not { } geometry) return;

        var point = geometry.ToPoint(boardPoint);
        for (var i = 0; i < _bounds.Count; i++)
        {
            if (!_bounds[i].Contains(point)) continue;
            IsVisible = false;
            var type = _pieces[i].Type | (_promotionMove.IsCapture ? MoveType.Capture : MoveType.Quiet);
            PromotionSelected?.Invoke(new Move(_promotionMove.From, _promotionMove.To, type));
            InvalidateVisual();
            return;
        }

        IsVisible = false;
        PromotionCancelled?.Invoke();
        InvalidateVisual();
    }
    
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (!IsVisible) return;
        if (_geometry is not { } geometry) return;

        var (width, height) = _geometry.SquareSize;
        var target = _geometry.GetBounds(_promotionMove.To);
        var menuHeight = 3.2 * height;
        var top = IsTopRank() ? target.Top + 0.1 * height : target.Bottom - 0.1 * height - menuHeight;
        var topLeft = new Point(target.Left + 0.1 * width, top);
        var outerBounds = new Rect(topLeft, new Size(0.8 * width, menuHeight));
        
        var radius = width * 0.1;
        var borderWidth = width * 0.06;
        
        var outerRect = new RoundedRect(outerBounds, radius);
        var innerRect = new RoundedRect(outerBounds.Deflate(borderWidth), Math.Max(0, radius - borderWidth));
        
        context.DrawRectangle(BorderBrush, null, outerRect, MenuShadow);
        context.DrawRectangle(BackgroundBrush, null, innerRect);

        var hoverPoint = _hoverPoint is not null
            ? _geometry.ToPoint(_hoverPoint)
            : new Point(Double.MinValue, Double.MinValue);
        
        using (context.PushClip(innerRect))
        {
            var pieceSize = new Size(innerRect.Rect.Width, innerRect.Rect.Height / 4);
            var bounds = new Rect(innerRect.Rect.TopLeft, pieceSize);
            _bounds.Clear();
            foreach (var piece in _pieces)
            {
                _bounds.Add(bounds);
                if (bounds.Contains(hoverPoint))
                    context.DrawRectangle(HoverBrush, null, bounds);
                context.Custom(new SvgDrawOperation(piece.Picture, bounds));
                bounds = new Rect(new Point(bounds.X, bounds.Y + pieceSize.Height), pieceSize);
            }
        }
    }

    private bool IsTopRank() => _promotionMove.To.Rank == (_geometry.IsFlipped ? 0 : 7);
}
