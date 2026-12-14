using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using Chess.Extensions;

namespace Chess.Core.Generators;

public static class PawnMoveGenerator
{
    internal const ulong FileA = 0x0101010101010101UL;
    internal const ulong FileH = 0x8080808080808080UL;

    private const ulong Rank2 = 0x000000000000FF00UL;
    private const ulong Rank5 = 0x000000FF00000000UL;
    private const ulong Rank7 = 0x00FF000000000000UL;
    
    public static IEnumerable<Move> GetPseudoMoves(Position position, Square? fromFilter, MoveFilter filter)
    {
        ref readonly var board = ref position.Board;
        var black = position.SideToMove == Side.Black;

        var pawns = position.Board.GetPieceMask(
            black ? Piece.BlackPawn : Piece.WhitePawn);
        if (fromFilter.HasValue)
            pawns &= (ulong)fromFilter.Value;

        var friends = black
            ? position.Board.BlackMask
            : position.Board.WhiteMask;

        var opponents = black
            ? position.Board.WhiteMask
            : position.Board.BlackMask;

        var enPassant = position.EnPassantSquare is { } square
            ? (ulong)square
            : 0UL;

        // Normalize: all pawns move toward higher ranks.
        if (black)
        {
            pawns = Flip(pawns);
            friends = Flip(friends);
            opponents = Flip(opponents);
            enPassant = Flip(enPassant);
        }

        var empty = ~(friends | opponents);

        // Every result contains SOURCE squares.

        // One square forward.
        var single = pawns & (empty >> 8);

        // Two squares forward, both intermediate and
        // destination squares must be empty.
        var doubleStep = pawns & Rank2
                               & (empty >> 8)
                               & (empty >> 16);

        // Diagonal captures.
        var captureLeft = pawns & ~FileA
                                & (opponents >> 7);

        var captureRight = pawns & ~FileH
                                 & (opponents >> 9);

        // En passant: target square is already normalized.
        var epLeft = pawns & Rank5 & ~FileA
                     & (enPassant >> 7);

        var epRight = pawns & Rank5 & ~FileH
                      & (enPassant >> 9);

        // Emit all moves.
        if ((filter & MoveFilter.Quiet) != 0)
        {
            foreach (var move in Emit(single & ~Rank7, 8, black))
                yield return move;
            foreach (var move in Emit(doubleStep, 16, black, MoveType.DoublePush))
                yield return move;
        }

        if ((filter & MoveFilter.Tactical) != 0)
        {
            foreach (var move in Emit(single & Rank7, 8, black))
                yield return move;

            foreach (var move in Emit(captureLeft, 7, black, MoveType.Capture))
                yield return move;

            foreach (var move in Emit(captureRight, 9, black, MoveType.Capture))
                yield return move;

            foreach (var move in Emit(epLeft, 7, black, MoveType.EnPassant))
                yield return move;

            foreach (var move in Emit(epRight, 9, black, MoveType.EnPassant))
                yield return move;
        }
    }

    public static ulong GetAttacks(ulong pawns, Side bySide)
        => bySide.IsWhite
            ? ((pawns & ~FileA) << 7) | ((pawns & ~FileH) << 9)
            : ((pawns & ~FileH) >> 7) | ((pawns & ~FileA) >> 9);

    public static bool IsSquareAttacked(in Board board, Square square, Side bySide)
    {
        var target = (ulong)square;
        var pawns = board.GetPieceMask(Piece.Create(bySide, PieceType.Pawn));

        return (GetAttacks(pawns, bySide) & target) != 0;
    }
    
    private static IEnumerable<Move> Emit(
        ulong sources,
        int offset,
        bool black,
        MoveType type = MoveType.Quiet)
    {
        while (sources != 0)
        {
            var fromIndex = BitOperations.TrailingZeroCount(sources);
            var toIndex = fromIndex + offset;

            var fromMask = 1UL << fromIndex;
            var toMask = 1UL << toIndex;

            if (black)
            {
                fromMask = Flip(fromMask);
                toMask = Flip(toMask);
            }

            var from = (Square)fromMask;
            var to = (Square)toMask;

            // Promotion: destination is rank 8 in
            // normalized coordinates.
            if (toIndex >= 56)
            {
                yield return new(from, to, MoveType.PromoteQueen | type) { PieceMoving = PieceType.Pawn };
                yield return new(from, to, MoveType.PromoteRook | type) { PieceMoving = PieceType.Pawn };
                yield return new(from, to, MoveType.PromoteBishop | type) { PieceMoving = PieceType.Pawn };
                yield return new(from, to, MoveType.PromoteKnight | type) { PieceMoving = PieceType.Pawn };
            }
            else
            {
                yield return new Move(from, to, type) { PieceMoving = PieceType.Pawn };
            }

            // Remove the lowest set bit.
            sources &= sources - 1;
        }
    }
    
    private static ulong Flip(ulong mask)
        => BinaryPrimitives.ReverseEndianness(mask);
}
