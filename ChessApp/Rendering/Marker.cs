using Chess.Core;

namespace ChessApp.Rendering;

public enum MarkerType
{
    Equal,
    Crown,
    Flag,
    Timer,
    Trophy
}

public readonly record struct Marker(Square Square, MarkerType Type);
