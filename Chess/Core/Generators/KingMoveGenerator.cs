using System;
using System.Collections.Generic;
using System.Numerics;
using Chess.Core;
using Chess.Extensions;

namespace Chess.Core.Generators;

public static class KingMoveGenerator
{
    private const ulong KingSideEmptyMask  = 0x60ul;
    private const ulong QueenSideEmptyMask = 0x0Eul;
    private const ulong KingSideAttackMask = 0x30ul;
    private const ulong QueenSideAttackMask = 0x18ul;
    
    private static ReadOnlySpan<ulong> KingAttacks =>
    [
        // Rank 1: a1–h1
        0x0000000000000302UL, 0x0000000000000705UL,
        0x0000000000000E0AUL, 0x0000000000001C14UL,
        0x0000000000003828UL, 0x0000000000007050UL,
        0x000000000000E0A0UL, 0x000000000000C040UL,

        // Rank 2: a2–h2
        0x0000000000030203UL, 0x0000000000070507UL,
        0x00000000000E0A0EUL, 0x00000000001C141CUL,
        0x0000000000382838UL, 0x0000000000705070UL,
        0x0000000000E0A0E0UL, 0x0000000000C040C0UL,

        // Rank 3: a3–h3
        0x0000000003020300UL, 0x0000000007050700UL,
        0x000000000E0A0E00UL, 0x000000001C141C00UL,
        0x0000000038283800UL, 0x0000000070507000UL,
        0x00000000E0A0E000UL, 0x00000000C040C000UL,

        // Rank 4: a4–h4
        0x0000000302030000UL, 0x0000000705070000UL,
        0x0000000E0A0E0000UL, 0x0000001C141C0000UL,
        0x0000003828380000UL, 0x0000007050700000UL,
        0x000000E0A0E00000UL, 0x000000C040C00000UL,

        // Rank 5: a5–h5
        0x0000030203000000UL, 0x0000070507000000UL,
        0x00000E0A0E000000UL, 0x00001C141C000000UL,
        0x0000382838000000UL, 0x0000705070000000UL,
        0x0000E0A0E0000000UL, 0x0000C040C0000000UL,

        // Rank 6: a6–h6
        0x0003020300000000UL, 0x0007050700000000UL,
        0x000E0A0E00000000UL, 0x001C141C00000000UL,
        0x0038283800000000UL, 0x0070507000000000UL,
        0x00E0A0E000000000UL, 0x00C040C000000000UL,

        // Rank 7: a7–h7
        0x0302030000000000UL, 0x0705070000000000UL,
        0x0E0A0E0000000000UL, 0x1C141C0000000000UL,
        0x3828380000000000UL, 0x7050700000000000UL,
        0xE0A0E00000000000UL, 0xC040C00000000000UL,

        // Rank 8: a8–h8
        0x0203000000000000UL, 0x0507000000000000UL,
        0x0A0E000000000000UL, 0x141C000000000000UL,
        0x2838000000000000UL, 0x5070000000000000UL,
        0xA0E0000000000000UL, 0x40C0000000000000UL,
    ];

    public static IEnumerable<Move> GetPseudeMoves(Position position, Square? fromFilter, MoveFilter filter)
    {
        ref readonly var board = ref position.Board;
        var black = position.SideToMove.IsBlack;
        
        // find the pawns and our own pieces which would block its moves

        var square = black ? board.BlackKingSquare : board.WhiteKingSquare;
        if (fromFilter is { } fromSquare && square != fromSquare)
            yield break;
        
        var opponents = black ? board.WhiteMask : board.BlackMask;
        var targets = (filter & MoveFilter.All) switch
        {
            MoveFilter.Captures => opponents,
            MoveFilter.Quiet => ~(position.Board.WhiteMask | position.Board.BlackMask),
            MoveFilter.All => ~(black ? position.Board.BlackMask : position.Board.WhiteMask),
            _ => 0UL
        };
        
        // step through the possible moves

        var toMask = KingAttacks[square] & targets;

        while (toMask != 0ul)
        {
            var toIndex = BitOperations.TrailingZeroCount(toMask);
            var type = (opponents & (1UL << toIndex)) != 0 ? MoveType.Capture : MoveType.Quiet;
            yield return new(square, toIndex, type) { PieceMoving = PieceType.King };
            toMask &= toMask - 1;
        }

        // Castling is a quiet move.
        if ((filter & MoveFilter.Quiet) == 0)
            yield break;
        
        // check if we can still castle

        var kingSideCastle = black ? position.BlackKingSideCastleAllowed : position.WhiteKingSideCastleAllowed;
        var queenSideCastle = black ? position.BlackQueenSideCastleAllowed : position.WhiteQueenSideCastleAllowed;

        if (!kingSideCastle && !queenSideCastle)
            yield break;

        var opponent = position.SideToMove.Opponent;
        var occupied = position.Board.WhiteMask | position.Board.BlackMask;
        var offset = black ? 56 : 0;

        kingSideCastle &=
            (occupied & (KingSideEmptyMask << offset)) == 0UL;

        queenSideCastle &=
            (occupied & (QueenSideEmptyMask << offset)) == 0UL;

        if (!kingSideCastle && !queenSideCastle)
            yield break;

        if (MoveGenerator.IsSquareAttacked(in position.Board, square, opponent))
            yield break;

        if (kingSideCastle &&
            !MoveGenerator.IsSquareAttacked(in position.Board, square + 1, opponent))
        {
            yield return new(square, square + 2, MoveType.KingSideCastling) { PieceMoving = PieceType.King };
        }

        if (queenSideCastle &&
            !MoveGenerator.IsSquareAttacked(in position.Board, square - 1, opponent))
        {
            yield return new(square, square - 2, MoveType.QueenSideCastling) { PieceMoving = PieceType.King };
        }
    }

    private static bool Attacked(Position position, ulong targetMask)
    {
        while (targetMask != 0ul)
        {
            var targetSquare = (Square)BitOperations.TrailingZeroCount(targetMask);
            if (MoveGenerator.IsSquareAttacked(position.Board, targetSquare, position.SideToMove.Opponent))
                return true;
            targetMask &= targetMask - 1;
        }

        return false;
    }
    
    public static bool IsSquareAttacked(in Board board, Square square, Side bySide)
    {
        var knights = board.GetPieceMask(Piece.Create(bySide, PieceType.King));
        var sources = KingAttacks[square];

        return (sources & knights) != 0;
    }
}
