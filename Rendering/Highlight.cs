using Chess.Core;

namespace chess.Rendering;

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