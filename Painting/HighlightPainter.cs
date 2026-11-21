using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Chess.Core;

namespace Chess.Painting;

public class HighlightPainter
{
    private static readonly IBrush SelectedBrush = new SolidColorBrush(Colors.DarkGreen, 0.5);
    private static readonly IBrush LastMoveBrush = new SolidColorBrush(Colors.LightGreen, 0.5);
    private static readonly IBrush CheckedBrush = new SolidColorBrush(Colors.Red);
    private readonly BoardDimensions _dimensions;
    
    public HighlightPainter(BoardDimensions dimensions)
    {
        _dimensions = dimensions;
    }
    
    public void Render(DrawingContext context, IEnumerable<Highlight> highlights)
    {
        foreach (var highlight in highlights)
        {
            var rect = _dimensions.GetBounds(highlight.Square);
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