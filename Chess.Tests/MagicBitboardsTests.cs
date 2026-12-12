using System;
using System.Buffers.Binary;
using System.Numerics;
using Chess.Core;
using Chess.Core.Generators;
using Xunit;

namespace Chess.Tests;

public sealed class MagicBitboardsTests
{
    [Theory]
    [InlineData(false, 102_400)]
    [InlineData(true, 5_248)]
    public void EveryRelevantOccupancyMatchesReference(bool diagonal, int expectedCount)
    {
        var count = 0;
        for (var index = 0; index < 64; index++)
        {
            var square = new Square(index);
            var (mask, _) = FindRayMasks(square, diagonal);
            var relevantBits = new ulong[BitOperations.PopCount(mask)];
            for (var bit = 0; mask != 0; bit++)
            {
                relevantBits[bit] = 1UL << BitOperations.TrailingZeroCount(mask);
                mask &= mask - 1;
            }

            // Expand a dense counter into board coordinates independently of
            // the carry-rippler used to construct the production tables.
            for (var subset = 0; subset < 1 << relevantBits.Length; subset++)
            {
                var occupancy = 0UL;
                for (var bit = 0; bit < relevantBits.Length; bit++)
                {
                    if ((subset & (1 << bit)) != 0)
                        occupancy |= relevantBits[bit];
                }

                AssertAttacks(square, occupancy, diagonal);
                count++;
            }
        }

        Assert.Equal(expectedCount, count);
    }

    [Fact]
    public void BoardExtremesAndIndividualBlockersMatchReference()
    {
        for (var index = 0; index < 64; index++)
        {
            var square = new Square(index);
            AssertAllAttacks(square, 0);
            AssertAllAttacks(square, ulong.MaxValue);

            var (_, rookTerminals) = FindRayMasks(square, false);
            var (_, bishopTerminals) = FindRayMasks(square, true);
            var terminals = rookTerminals | bishopTerminals;
            AssertAllAttacks(square, terminals);
            AssertAllAttacks(square, terminals | (ulong)square);

            // Includes the origin, every individual ray square, and squares off the rays.
            for (var blocker = 0; blocker < 64; blocker++)
                AssertAllAttacks(square, 1UL << blocker);
        }
    }

    [Fact]
    public void RandomFullBoardOccupanciesMatchReference()
    {
        var random = new Random(0x5EED);
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        for (var sample = 0; sample < 256; sample++)
        {
            random.NextBytes(bytes);
            var occupancy = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
            for (var index = 0; index < 64; index++)
                AssertAllAttacks(new Square(index), occupancy);
        }
    }

    private static (ulong Relevant, ulong Terminals) FindRayMasks(Square square, bool diagonal)
    {
        var emptyAttacks = ReferenceAttacks(square, 0, diagonal);
        var relevant = 0UL;
        for (var targets = emptyAttacks; targets != 0; targets &= targets - 1)
        {
            var blocker = 1UL << BitOperations.TrailingZeroCount(targets);
            if (ReferenceAttacks(square, blocker, diagonal) != emptyAttacks)
                relevant |= blocker;
        }

        return (relevant, emptyAttacks & ~relevant);
    }

    private static void AssertAllAttacks(Square square, ulong occupancy)
    {
        var rook = AssertAttacks(square, occupancy, false);
        var bishop = AssertAttacks(square, occupancy, true);
        AssertAttack(rook | bishop, MagicBitboards.QueenAttacks(square, occupancy), "queen", square, occupancy);
    }

    private static ulong AssertAttacks(Square square, ulong occupancy, bool diagonal)
    {
        var expected = ReferenceAttacks(square, occupancy, diagonal);
        var actual = diagonal
            ? MagicBitboards.BishopAttacks(square, occupancy)
            : MagicBitboards.RookAttacks(square, occupancy);
        AssertAttack(expected, actual, diagonal ? "bishop" : "rook", square, occupancy);
        return expected;
    }

    private static void AssertAttack(ulong expected, ulong actual, string piece, Square square, ulong occupancy)
    {
        if (expected != actual)
            Assert.Fail($"{piece} on {square} with occupancy 0x{occupancy:X16}: expected 0x{expected:X16}, got 0x{actual:X16}.");
    }

    // Test each potential destination geometrically, then check the squares
    // strictly between it and the origin. The destination itself may be occupied.
    private static ulong ReferenceAttacks(Square square, ulong occupancy, bool diagonal)
    {
        var result = 0UL;
        for (var target = 0; target < 64; target++)
        {
            if (target == square.Index)
                continue;

            var fileDelta = (target & 7) - square.File;
            var rankDelta = (target >> 3) - square.Rank;
            var onRay = diagonal
                ? Math.Abs(fileDelta) == Math.Abs(rankDelta)
                : fileDelta == 0 || rankDelta == 0;
            if (!onRay)
                continue;

            var distance = Math.Max(Math.Abs(fileDelta), Math.Abs(rankDelta));
            var step = Math.Sign(fileDelta) + 8 * Math.Sign(rankDelta);
            var between = 0UL;
            for (var i = 1; i < distance; i++)
                between |= 1UL << (square.Index + i * step);

            if ((occupancy & between) == 0)
                result |= 1UL << target;
        }

        return result;
    }
}
