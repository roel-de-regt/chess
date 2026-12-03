using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ChessApp.Rendering;

namespace ChessApp.Controls;

public sealed class HighlightLayer : Control
{
    private static readonly IBrush SelectedBrush = new SolidColorBrush(Colors.DarkGreen, 0.5);
    private static readonly IBrush LastMoveBrush = new SolidColorBrush(Colors.LightGreen, 0.5);
    private static readonly IBrush CheckedBrush = new SolidColorBrush(Colors.Red);
    private BoardGeometry _geometry = null!;
    private readonly List<Highlight> _highlights = new(64);

    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;
        InvalidateVisual();
    }
    
    public void Show(IEnumerable<Highlight> highlights)
    {
        _highlights.Clear();
        _highlights.AddRange(highlights);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_geometry is not { } geometry) return;
        
        foreach (var highlight in _highlights)
        {
            var rect = geometry.GetBounds(highlight.Square);
            switch (highlight.Type)
            {
                case HighlightType.Selected:
                    HighlightSelected(context, rect);
                    break;
                case HighlightType.PossibleMove:
                    HighlightPossibleMove(context, rect);
                    break;
                case HighlightType.PossibleCapture:
                    HighlightPossibleCapture(context, rect);
                    break;
                case HighlightType.LastMove:
                    HighlightLastMove(context, rect);
                    break;
                case HighlightType.Check:
                    HighlightChecked(context, rect);
                    break;
            }
        }
    }

    private static void HighlightSelected(DrawingContext context, Rect rect)
    {
        context.DrawRectangle(SelectedBrush, null, rect);
    }
    
    private static void HighlightPossibleMove(DrawingContext context, Rect rect)
    {
        var radius = rect.Width * 0.15;
        context.DrawEllipse(SelectedBrush, null, rect.Center, radius, radius);
    }
    
    private static void HighlightPossibleCapture(DrawingContext context, Rect rect)
    {
        var radius = rect.Width * 0.8;
        var thickness = rect.Width * 0.5;
        using (context.PushClip(rect))
        {
            context.DrawEllipse(null, new Pen(SelectedBrush, thickness), rect.Center, radius, radius);
        }
    }

    private static void HighlightLastMove(DrawingContext context, Rect rect)
    {
        context.DrawRectangle(LastMoveBrush, null, rect);
    }
    
    private static void HighlightChecked(DrawingContext context, Rect rect)
    {
        context.DrawRectangle(CheckedBrush, null, rect);
    }
}