using System;
using Avalonia.Platform;
using SkiaSharp;
using Svg.Skia;

namespace ChessApp.Rendering;

public static class Pictures
{
    public static readonly SKPicture WhitePawn = LoadPicture("wP");
    public static readonly SKPicture BlackPawn = LoadPicture("bP");
    public static readonly SKPicture WhiteKnight = LoadPicture("wN");
    public static readonly SKPicture BlackKnight = LoadPicture("bN");
    public static readonly SKPicture WhiteRook = LoadPicture("wR");
    public static readonly SKPicture BlackRook = LoadPicture("bR");
    public static readonly SKPicture WhiteBishop = LoadPicture("wB");
    public static readonly SKPicture BlackBishop = LoadPicture("bB");
    public static readonly SKPicture WhiteQueen = LoadPicture("wQ");
    public static readonly SKPicture BlackQueen = LoadPicture("bQ");
    public static readonly SKPicture WhiteKing = LoadPicture("wK");
    public static readonly SKPicture BlackKing = LoadPicture("bK");

    private static SKPicture LoadPicture(string symbol)
    {
        var uri = new Uri($"avares://chessapp/assets/pieces/{symbol}.svg");
        using var stream = AssetLoader.Open(uri);
        var svg = new SKSvg();
        return svg.Load(stream) ?? throw new InvalidOperationException();
    }
}