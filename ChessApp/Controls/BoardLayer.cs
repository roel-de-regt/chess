using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;
using ChessApp.Rendering;

namespace ChessApp.Controls;

public sealed class BoardLayer : Control
{
    private static readonly IBrush DarkBrush = Brushes.BurlyWood;
    private static readonly IBrush LightBrush = Brushes.BlanchedAlmond;
    private BoardGeometry? _geometry;
    private FormattedText[] _vertLabels = null!;
    private FormattedText[] _horLabels = null!;
    private double _horLabelMargin;
    private double _vertLabelMargin;
 
    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;

        var squareBounds = geometry.GetBounds(default);
        var fontSize = squareBounds.Height * 0.15;
        _horLabelMargin = fontSize / 2;
        _vertLabelMargin = fontSize / 4;
        _vertLabels = SetupLabels('1', fontSize, geometry.IsFlipped);
        _horLabels = SetupLabels('a', fontSize, !geometry.IsFlipped);
        
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (_geometry is not { } geometry) return;
        
        foreach (var square in Square.All())
        {
            var bounds = geometry.GetBounds(square);
            var brush = square.IsDark ? DarkBrush : LightBrush;
            context.DrawRectangle(brush, null, bounds);
        }

        foreach (var square in Square.AllInRank(geometry.IsFlipped ? 7 : 0))
        {
            var formattedText = _horLabels[square.File];
            var rect = geometry.GetBounds(square);
            var x = rect.Left + _horLabelMargin;
            var y = rect.Bottom - formattedText.Height - _vertLabelMargin;
            context.DrawText(formattedText, new Point(x, y));
        }

        foreach (var square in Square.AllInFile(geometry.IsFlipped ? 0 : 7))
        {
            var formattedText = _vertLabels[square.Rank];
            var rect = geometry.GetBounds(square);
            var x = rect.Right - formattedText.Width - _horLabelMargin;
            var y = rect.Top + _vertLabelMargin;
            context.DrawText(formattedText, new Point(x, y));
        }
    }
    
    private static FormattedText[] SetupLabels(char label, double emSize, bool isDarkSquare)
    {
        var labels = new FormattedText[8];
        for (var i = 0; i < 8; i++)
        {
            var text = $"{(char)(label + i)}";
            labels[i] = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Typeface.Default, emSize, isDarkSquare ? LightBrush : DarkBrush);
            isDarkSquare = !isDarkSquare;
        }

        return labels;
    }
}
