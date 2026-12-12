using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Chess.Extensions;

namespace Chess.Core.Generators;

public static class SlidingMoveGenerator
{
    private const ulong Rank1 = 0x00_00_00_00_00_00_00_FF;
    private const ulong Rank8 = 0xFF_00_00_00_00_00_00_00;
    private const ulong FileA = 0x01_01_01_01_01_01_01_01;
    private const ulong FileH = 0x80_80_80_80_80_80_80_80;

    private readonly record struct Direction(
        Slide Slide,
        int Offset,
        ulong Mask);

    private static readonly Direction[] Directions =
    [
        new(Slide.North, 8, ~Rank8),
        new(Slide.South, -8, ~Rank1),
        new(Slide.East, 1, ~FileH),
        new(Slide.West, -1, ~FileA),
        new(Slide.NorthEast, 9, ~(Rank8 | FileH)),
        new(Slide.NorthWest, 7, ~(Rank8 | FileA)),
        new(Slide.SouthEast, -7, ~(Rank1 | FileH)),
        new(Slide.SouthWest, -9, ~(Rank1 | FileA))
    ];

    public static IEnumerable<Move> GetPseudoMoves(Position position, PieceType pieceType, Square? fromFilter, MoveFilter filter)
        => pieceType switch
        {
            PieceType.Bishop => GetPseudoMoves(position, PieceType.Bishop, Slide.Diagonal, fromFilter, filter),
            PieceType.Rook => GetPseudoMoves(position, PieceType.Rook, Slide.Orthogonal, fromFilter, filter),
            PieceType.Queen => GetPseudoMoves(position, PieceType.Queen, Slide.Orthogonal | Slide.Diagonal, fromFilter, filter),
            _ => throw new InvalidOperationException()
        };

    public static IEnumerable<Move> GetPseudoMoves(Position position, PieceType type, Slide slide, Square? fromFilter, MoveFilter filter)
    {
        var black = position.SideToMove.IsBlack;
        var pieces = position.Board.GetPieceMask(Piece.Create(position.SideToMove, type));
        if (fromFilter.HasValue)
            pieces &= (ulong)fromFilter.Value;
        
        var friends = position.Board.WhiteMask;
        var opponents = position.Board.BlackMask;
        if (black)
            (friends, opponents) = (opponents, friends);

        while (pieces != 0ul)
        {
            var fromIndex = BitOperations.TrailingZeroCount(pieces);
            var fromMask = 1UL << fromIndex;

            foreach (var direction in Directions)
            {
                if ((direction.Slide & slide) == 0) continue;

                var pieceMask = fromMask;
                do
                {
                    // move one step in the direction

                    pieceMask &= direction.Mask;
                    if (direction.Offset > 0)
                        pieceMask <<= direction.Offset;
                    else
                        pieceMask >>= -direction.Offset;

                    // check if we collide with one of our own pieces

                    pieceMask &= ~friends;
                    if (pieceMask == 0ul) break;

                    // we have a pseudo move

                    var isCapture = (pieceMask & opponents) != 0;
                    var moveKind = isCapture ? MoveFilter.Tactical : MoveFilter.Quiet;
                    if ((filter & moveKind) != 0)
                        yield return new(fromIndex, (Square)pieceMask, isCapture ? MoveType.Capture : MoveType.Quiet) { PieceMoving = type };

                    // check if we collide with one of our opponent pieces

                    pieceMask &= ~opponents;

                } while (pieceMask != 0ul);
            }

            pieces &= pieces - 1;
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
        // var empty = ~(board.BlackMask | board.WhiteMask);
        //
        // return IsSquareAttacked(target, rooks | queens, empty, Slide.Orthogonal)
        //        || IsSquareAttacked(target, bishops | queens, empty, Slide.Diagonal);
    }

    // private static bool IsSquareAttacked(ulong target, ulong attackers, ulong empty, Slide slide)
    // {
    //     if (attackers == 0ul) return false;
    //     
    //     foreach (var direction in Directions)
    //     {
    //         if ((direction.Slide & slide) == 0) continue;
    //
    //         var attack = target;
    //         while (attack != 0ul)
    //         {
    //             attack &= direction.Mask;
    //             if (direction.Offset > 0)
    //                 attack <<= direction.Offset;
    //             else
    //                 attack >>= -direction.Offset;
    //
    //             if ((attack & attackers) != 0)
    //                 return true;
    //
    //             attack &= empty;
    //         }
    //     }
    //
    //     return false;
    // }
}
