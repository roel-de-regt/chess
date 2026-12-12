using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Chess.Extensions;

namespace Chess.Core.Generators;

public static class SlidingMoveGenerator
{
    public static IEnumerable<Move> GetPseudoMoves(
        Position position,
        PieceType pieceType,
        Square? fromFilter,
        MoveFilter filter)
    {
        if (filter == MoveFilter.None)
            yield break;

        ref readonly var board = ref position.Board;

        var pieces = board.GetPieceMask(Piece.Create(position.SideToMove, pieceType));

        if (fromFilter.HasValue)
            pieces &= (ulong)fromFilter.Value;

        var friends = board.WhiteMask;
        var opponents = board.BlackMask;

        if (position.SideToMove.IsBlack)
            (friends, opponents) = (opponents, friends);

        var occupancy = friends | opponents;

        var targetMask = filter switch
        {
            MoveFilter.Tactical => opponents,
            MoveFilter.Quiet    => ~occupancy,
            MoveFilter.All      => ~friends,
            _                   => 0UL
        };

        while (pieces != 0UL)
        {
            var fromIndex = BitOperations.TrailingZeroCount(pieces);
            pieces &= pieces - 1;

            var attacks = pieceType switch
            {
                PieceType.Bishop => MagicBitboards.BishopAttacks(
                    fromIndex, occupancy),

                PieceType.Rook => MagicBitboards.RookAttacks(
                    fromIndex, occupancy),

                PieceType.Queen => MagicBitboards.QueenAttacks(
                    fromIndex, occupancy),

                _ => throw new InvalidOperationException()
            };

            var destinations = attacks & targetMask;

            while (destinations != 0UL)
            {
                var toIndex = BitOperations.TrailingZeroCount(destinations);
                destinations &= destinations - 1;

                var isCapture = ((1UL << toIndex) & opponents) != 0;

                yield return new Move(
                    fromIndex,
                    (Square)toIndex,
                    isCapture ? MoveType.Capture : MoveType.Quiet)
                {
                    PieceMoving = pieceType
                };
            }
        }
    }

    public static bool IsSquareAttacked(in Board board, Square square, Side bySide)
    {
        var target = (ulong)square;
        var queens = board.GetPieceMask(Piece.Create(bySide, PieceType.Queen));
        var rooks = board.GetPieceMask(Piece.Create(bySide, PieceType.Rook));
        var bishops = board.GetPieceMask(Piece.Create(bySide, PieceType.Bishop));
        
        var occupancy = board.BlackMask | board.WhiteMask;
        
        var orthogonal = rooks | queens;
        var diagonal = bishops | queens;
        
        return
            (orthogonal != 0 && (MagicBitboards.RookAttacks(square, occupancy) & orthogonal) != 0)
            ||
            (diagonal != 0 && (MagicBitboards.BishopAttacks(square, occupancy) & diagonal) != 0);
    }
}
