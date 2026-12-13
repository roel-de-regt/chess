using Chess.Core;

namespace Chess.Engine.Search;

public enum BoundType : byte
{
    None,
    Exact,
    Lower,
    Upper
}

public struct TranspositionEntry
{
    public ulong Hash;
    public int Score;
    private ushort _bestMove;
    public byte Depth;
    private byte _metadata;

    public Move BestMove
    {
        readonly get => Move.FromValue(_bestMove);
        set => _bestMove = value.Compact;
    }
    
    public BoundType Bound
    {
        readonly get => (BoundType)(_metadata & 0x03);
        set => _metadata = (byte)(
            (_metadata & 0xFC) | (byte)value);
    }

    public byte Generation
    {
        readonly get => (byte)(_metadata >> 2);
        set => _metadata = (byte)(
            (_metadata & 0x03) | ((value & 0x3F) << 2));
    }}
