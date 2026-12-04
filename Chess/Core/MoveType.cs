namespace Chess.Core;

public enum MoveType : byte
{
    Quiet                = 0b0000,
    DoublePush           = 0b0001,
    KingSideCastling     = 0b0010,
    QueenSideCastling    = 0b0011,

    Capture              = 0b0100,
    EnPassant            = 0b0101,

    PromoteKnight        = 0b1000,
    PromoteBishop        = 0b1001,
    PromoteRook          = 0b1010,
    PromoteQueen         = 0b1011,

    CapturePromoteKnight = 0b1100,
    CapturePromoteBishop = 0b1101,
    CapturePromoteRook   = 0b1110,
    CapturePromoteQueen  = 0b1111
}
