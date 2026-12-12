using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Chess.Core.Generators;

public static partial class MagicBitboards
{
    private readonly record struct Magic(
        ulong Mask,
        ulong Multiplier,
        int Shift,
        int Offset);

    private const int RookTableSize = 102_400;
    private const int BishopTableSize = 5_248;

    private static readonly Magic[] RookMagics = new Magic[64];
    private static readonly Magic[] BishopMagics = new Magic[64];
    private static readonly ulong[] Attacks = new ulong[RookTableSize + BishopTableSize];

    static MagicBitboards()
    {
        var rookEnd = Populate(RookMagics, RookMultipliers, false, 0);
        if (rookEnd != RookTableSize)
            throw new InvalidOperationException($"Unexpected rook table size: {rookEnd}.");

        var bishopEnd = Populate(BishopMagics, BishopMultipliers, true, rookEnd);
        if (bishopEnd != Attacks.Length)
            throw new InvalidOperationException($"Unexpected bishop table size: {bishopEnd - rookEnd}.");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong RookAttacks(Square square, ulong occupancy)
        => Lookup(RookMagics, square, occupancy);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong BishopAttacks(Square square, ulong occupancy)
        => Lookup(BishopMagics, square, occupancy);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong QueenAttacks(Square square, ulong occupancy)
        => RookAttacks(square, occupancy) | BishopAttacks(square, occupancy);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong Lookup(Magic[] magics, Square square, ulong occupancy)
    {
        ref readonly var magic = ref magics[square.Index];
        var index = (int)(unchecked((occupancy & magic.Mask) * magic.Multiplier) >> magic.Shift);
        return Attacks[magic.Offset + index];
    }

    private static int Populate(Magic[] magics, ReadOnlySpan<ulong> multipliers, bool diagonal, int offset)
    {
        for (var square = 0; square < magics.Length; square++)
        {
            var mask = SlidingAttackReference.RelevantOccupancyMask(square, diagonal);
            var bits = BitOperations.PopCount(mask);
            var multiplier = multipliers[square];
            var shift = 64 - bits;
            magics[square] = new Magic(mask, multiplier, shift, offset);

            var blockers = 0UL;
            do
            {
                var index = (int)(unchecked(blockers * multiplier) >> shift);
                var attack = SlidingAttackReference.Attacks(square, blockers, diagonal);
                ref var entry = ref Attacks[offset + index];

                // Every rook and bishop square attacks at least one square.
                // Zero therefore identifies an unused entry.
                if (entry != 0 && entry != attack)
                    throw new InvalidOperationException(
                        $"Destructive magic collision for {(diagonal ? "bishop" : "rook")} on {(Square)square} with blockers 0x{blockers:X16}.");

                entry = attack;
                blockers = unchecked(blockers - mask) & mask;
            } while (blockers != 0);

            offset += 1 << bits;
        }

        return offset;
    }
}
