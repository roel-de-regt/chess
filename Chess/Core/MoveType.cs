namespace Chess.Core;

public enum MoveType
{
    Default = 0,
    EnPassant,
    CastleKing,
    CastleQueen,
    PromoteQueen,
    PromoteRook,
    PromoteBishop,
    PromoteKnight
}