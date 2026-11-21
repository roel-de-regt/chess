using System;

namespace Chess.Core;

public enum MoveType
{
    Default = 0,
    EnPassant,
    Castle,
    Promote,
    PromoteQueen,
    PromoteRook,
    PromoteBishop,
    PromoteKnight,
    Check,
    CheckMate
}