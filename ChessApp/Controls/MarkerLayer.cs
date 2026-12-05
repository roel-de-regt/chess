using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ChessApp.Rendering;

namespace ChessApp.Controls;

public sealed class MarkerLayer : Control
{
    private BoardGeometry? _geometry;
    private readonly List<Marker> _markers = [];

    public MarkerLayer() => IsHitTestVisible = false;

    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;
        InvalidateVisual();
    }

    public void Show(IEnumerable<Marker> markers)
    {
        _markers.Clear();
        _markers.AddRange(markers);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_geometry is not { SquareSize.Width: > 0 } geometry) return;

        foreach (var marker in _markers)
        {
            var square = geometry.GetBounds(marker.Square);
            var side = square.Height * (1.4 / 3);
            var margin = square.Height * 0.045;
            var bounds = new Rect(square.Right - margin - side, square.Top + margin, side, side);
            var picture = marker.Type switch
            {
                MarkerType.Equal => Pictures.Equal,
                MarkerType.Crown => Pictures.Crown,
                MarkerType.Flag => Pictures.Flag,
                MarkerType.Timer => Pictures.Timer,
                MarkerType.Trophy => Pictures.Trophy,
                _ => throw new ArgumentOutOfRangeException(nameof(marker))
            };
            context.Custom(new SvgDrawOperation(picture, bounds));
        }
    }
}
