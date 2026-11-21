using System;
using Chess.Core;

namespace Chess.Painting;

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