using System;

namespace Chess.Core;

public readonly record struct Move
{
    private const int SquareMask = 0x003F;
    private const int TypeMask = 0xF000;
    private const int CaptureMask = 0x4000;
    private const int PromotionMask = 0x8000;

    private readonly ushort _value;

    public Move(Square from, Square to, MoveType type = MoveType.Quiet)
    {
        _value = (ushort)(from.Index | (to.Index << 6) | ((int)type << 12));
    }

    private Move(ushort value)
    {
        _value = value;
    }

    public static Move None => default;
    public bool IsNone => _value == 0;
    public ushort Value => _value;

    public Square From => new(_value & SquareMask);
    public Square To => new((_value >> 6) & SquareMask);
    public MoveType Type => (MoveType)(_value >> 12);

    public bool IsCapture => (_value & CaptureMask) != 0;
    public bool IsPromotion => (_value & PromotionMask) != 0;
    public bool IsDoublePush => (_value & TypeMask) == 0x1000;
    public bool IsEnPassant => (_value & TypeMask) == 0x5000;
    public bool IsCastling => (_value & 0xE000) == 0x2000;
    public bool IsKingSideCastling => (_value & TypeMask) == 0x2000;
    public bool IsQueenSideCastling => (_value & TypeMask) == 0x3000;
    public bool IsQuiet => (_value & TypeMask) == 0;

    public PieceType Promotion => !IsPromotion
        ? PieceType.None
        : ((_value >> 12) & 0x03) switch
        {
            0 => PieceType.Knight,
            1 => PieceType.Bishop,
            2 => PieceType.Rook,
            3 => PieceType.Queen,
            _ => throw new InvalidOperationException()
        };

    public static Move FromValue(ushort value) => new(value);

    public override int GetHashCode() => _value;

    public override string ToString()
    {
        if (IsNone)
            return "(none)";

        var suffix = Promotion switch
        {
            PieceType.Knight => "n",
            PieceType.Bishop => "b",
            PieceType.Rook => "r",
            PieceType.Queen => "q",
            _ => ""
        };

        return $"{From}{To}{suffix}";
    }
}
