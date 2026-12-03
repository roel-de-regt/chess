using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace ChessApp.Rendering;

public class PieceDrawOperation(SKPicture picture, Rect bounds)
    : ICustomDrawOperation
{
    public Rect Bounds => bounds;

    public bool HitTest(Point p) => Bounds.Contains(p);

    public void Render(ImmediateDrawingContext context)
    {
        var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();

        if (feature is null)
            return;

        using var lease = feature.Lease();

        var canvas = lease.SkCanvas;
        var svgBounds = picture.CullRect;

        float scale = (float)Math.Min(
            bounds.Width / svgBounds.Width,
            bounds.Height / svgBounds.Height);

        canvas.Save();

        canvas.Translate(
            (float)bounds.X +
            ((float)bounds.Width - svgBounds.Width * scale) / 2,
            (float)bounds.Y +
            ((float)bounds.Height - svgBounds.Height * scale) / 2);

        canvas.Scale(scale);
        canvas.Translate(-svgBounds.Left, -svgBounds.Top);

        canvas.DrawPicture(picture);
        canvas.Restore();
    }

    public bool Equals(ICustomDrawOperation? other) => false;

    public void Dispose()
    {
    }
}