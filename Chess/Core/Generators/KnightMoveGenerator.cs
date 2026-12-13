
using System;
using System.Collections.Generic;
using System.Numerics;
using Chess.Extensions;

namespace Chess.Core.Generators;

public class KnightMoveGenerator
{
    private static ReadOnlySpan<ulong> KnightAttacks =>
    [
        // Rank 1: a1–h1
        0x0000000000020400UL, 0x0000000000050800UL,
        0x00000000000A1100UL, 0x0000000000142200UL,
        0x0000000000284400UL, 0x0000000000508800UL,
        0x0000000000A01000UL, 0x0000000000402000UL,

        // Rank 2: a2–h2
        0x0000000002040004UL, 0x0000000005080008UL,
        0x000000000A110011UL, 0x0000000014220022UL,
        0x0000000028440044UL, 0x0000000050880088UL,
        0x00000000A0100010UL, 0x0000000040200020UL,

        // Rank 3: a3–h3
        0x0000000204000402UL, 0x0000000508000805UL,
        0x0000000A1100110AUL, 0x0000001422002214UL,
        0x0000002844004428UL, 0x0000005088008850UL,
        0x000000A0100010A0UL, 0x0000004020002040UL,

        // Rank 4: a4–h4
        0x0000020400040200UL, 0x0000050800080500UL,
        0x00000A1100110A00UL, 0x0000142200221400UL,
        0x0000284400442800UL, 0x0000508800885000UL,
        0x0000A0100010A000UL, 0x0000402000204000UL,

        // Rank 5: a5–h5
        0x0002040004020000UL, 0x0005080008050000UL,
        0x000A1100110A0000UL, 0x0014220022140000UL,
        0x0028440044280000UL, 0x0050880088500000UL,
        0x00A0100010A00000UL, 0x0040200020400000UL,

        // Rank 6: a6–h6
        0x0204000402000000UL, 0x0508000805000000UL,
        0x0A1100110A000000UL, 0x1422002214000000UL,
        0x2844004428000000UL, 0x5088008850000000UL,
        0xA0100010A0000000UL, 0x4020002040000000UL,

        // Rank 7: a7–h7
        0x0400040200000000UL, 0x0800080500000000UL,
        0x1100110A00000000UL, 0x2200221400000000UL,
        0x4400442800000000UL, 0x8800885000000000UL,
        0x100010A000000000UL, 0x2000204000000000UL,

        // Rank 8: a8–h8
        0x0004020000000000UL, 0x0008050000000000UL,
        0x00110A0000000000UL, 0x0022140000000000UL,
        0x0044280000000000UL, 0x0088500000000000UL,
        0x0010A00000000000UL, 0x0020400000000000UL
    ];

    public static IEnumerable<Move> GetPseudeMoves(Position position, Square? fromFilter, MoveFilter filter)
    {
        ref readonly var board = ref position.Board;
        var black = position.SideToMove.IsBlack;
        
        // find the pawns and our own pieces which would block its moves

        var knights = position.Board.GetPieceMask(black ? Piece.BlackKnight : Piece.WhiteKnight);
        if (fromFilter.HasValue)
            knights &= (ulong)fromFilter.Value;
        
        var opponents = black ? board.WhiteMask : board.BlackMask;
        var targets = (filter & MoveFilter.All) switch
        {
            MoveFilter.Tactical => opponents,
            MoveFilter.Quiet => ~(position.Board.WhiteMask | position.Board.BlackMask),
            MoveFilter.All => ~(black ? position.Board.BlackMask : position.Board.WhiteMask),
            _ => 0UL
        };
        
        // step through the knights

        while (knights != 0ul)
        {
            var fromIndex = BitOperations.TrailingZeroCount(knights);
            var toMask = KnightAttacks[fromIndex] & targets;

            while (toMask != 0ul)
            {
                var toIndex = BitOperations.TrailingZeroCount(toMask);
                var type = (opponents & (1UL << toIndex)) != 0 ? MoveType.Capture : MoveType.Quiet;
                yield return new(fromIndex, toIndex, type) { PieceMoving = PieceType.Knight };
                toMask &= toMask - 1;
            }
            
            knights &= knights - 1;
        }
    }

    public static ulong GetAttacks(Square square)
        => KnightAttacks[square];
    
    public static bool IsSquareAttacked(in Board board, Square square, Side bySide)
    {
        var knights = board.GetPieceMask(Piece.Create(bySide, PieceType.Knight));
        var sources = KnightAttacks[square];

        return (sources & knights) != 0;
    }
}
