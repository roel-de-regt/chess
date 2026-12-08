using System;

namespace Chess.Core;

public readonly record struct Move
{
    private const uint SquareMask = 0x003Fu;
    private const uint TypeMask = 0xF000u;
    private const uint CaptureMask = 0x4000u;
    private const uint PromotionMask = 0x8000u;
    private const uint PieceTypeMask = 0x7u;
    private const int PieceMovingShift = 16;
    private const int PieceCapturedShift = 19;
    private const uint ScoreMask = 0x3FFu;
    private const int ScoreShift = 22;

    private readonly uint _value;

    public Move(Square from, Square to, MoveType type = MoveType.Quiet)
    {
        _value = (uint)(from.Index | (to.Index << 6) | ((int)type << 12));
    }

    private Move(uint value)
    {
        _value = value;
    }

    public static Move None => default;
    public bool IsNone => Compact == 0;
    public uint Value => _value;
    public ushort Compact => unchecked((ushort)_value);

    public Square From => new((int)(_value & SquareMask));
    public Square To => new((int)((_value >> 6) & SquareMask));
    public MoveType Type => (MoveType)((_value & TypeMask) >> 12);

    public PieceType PieceMoving
    {
        get => (PieceType)((_value >> PieceMovingShift) & PieceTypeMask);
        init => _value = (_value & ~(PieceTypeMask << PieceMovingShift)) |
                         (((uint)value & PieceTypeMask) << PieceMovingShift);
    }

    public PieceType PieceCaptured
    {
        get => (PieceType)((_value >> PieceCapturedShift) & PieceTypeMask);
        init => _value = (_value & ~(PieceTypeMask << PieceCapturedShift)) |
                         (((uint)value & PieceTypeMask) << PieceCapturedShift);
    }

    public int Score
    {
        get => (int)(_value >> ScoreShift);
        init => _value = (_value & ~(ScoreMask << ScoreShift)) | ((uint)value << ScoreShift);
    }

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

    public static Move FromValue(uint value) => new(value);

    // Piece metadata is optional, including on moves restored from the transposition table.
    public bool Equals(Move other) => Compact == other.Compact;
    public override int GetHashCode() => Compact;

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
