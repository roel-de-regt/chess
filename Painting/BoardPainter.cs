using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;

namespace Chess.Painting;

internal class BoardPainter
{
    private static readonly IBrush DarkBrush = Brushes.BurlyWood;
    private static readonly IBrush LightBrush = Brushes.BlanchedAlmond;
    private readonly BoardDimensions _boardDimensions;
    private readonly FormattedText[] _vertLabels;
    private readonly FormattedText[] _horLabels;
    private readonly double _horLabelMargin;
    private readonly double _vertLabelMargin;
    
    public BoardPainter(BoardDimensions dimensions)
    {
        _boardDimensions = dimensions;

        var squareBounds = dimensions.GetBounds(Square.A1);
        var fontSize = squareBounds.Height * 0.15;
        _horLabelMargin = fontSize / 2;
        _vertLabelMargin = fontSize / 4;
        _vertLabels = SetupLabels('1', fontSize, false);
        _horLabels = SetupLabels('a', fontSize, true);
    }
    
    public void Render(DrawingContext context)
    {
        foreach (var square in Square.All())
        {
            var bounds = _boardDimensions.GetBounds(square);
            var brush = square.IsDark ? DarkBrush : LightBrush;
            context.DrawRectangle(brush, null, bounds);
        }

        foreach (var square in Square.AllInRank(0))
        {
            var formattedText = _horLabels[square.File];
            var rect = _boardDimensions.GetBounds(square);
            var x = rect.Left + _horLabelMargin;
            var y = rect.Bottom - formattedText.Height - _vertLabelMargin;
            context.DrawText(formattedText, new Point(x, y));
        }

        foreach (var square in Square.AllInFile(7))
        {
            var formattedText = _vertLabels[square.Rank];
            var rect = _boardDimensions.GetBounds(square);
            var x = rect.Right - formattedText.Width - _horLabelMargin;
            var y = rect.Top + _vertLabelMargin;
            context.DrawText(formattedText, new Point(x, y));
        }
    }

    private FormattedText[] SetupLabels(char label, double emSize, bool isDarkSquare)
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