using Chess.Core;

namespace ChessApp.Rendering;

public enum HighlightType
{
    Selected,
    PossibleMove,
    PossibleCapture,
    Check,
    LastMove
}

public readonly record struct Highlight(
    Square Square,
    HighlightType Type);