using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Chess.Core.Generators;
using Chess.Extensions;

namespace Chess.Core;

[Flags]
public enum Slide
{
    North = 1 << 0,
    South = 1 << 1,
    East = 1 << 2,
    West = 1 << 3,
    NorthWest = 1 << 4,
    NorthEast = 1 << 5,
    SouthEast = 1 << 6,
    SouthWest = 1 << 7,
    Diagonal = NorthWest | SouthWest | SouthEast | NorthEast,
    Orthogonal = North | South | West | East
}

[Flags]
public enum MoveFilter
{
    None     = 0,
    Captures = 1,
    Quiet    = 2,
    All      = Captures | Quiet
}

public static class MoveGenerator
{
    private const ulong FileA = 0x0101010101010101UL;
    private const ulong FileH = 0x8080808080808080UL;

    private const ulong Rank2 = 0x000000000000FF00UL;
    private const ulong Rank5 = 0x000000FF00000000UL;

    private static ulong Flip(ulong mask)
        => BinaryPrimitives.ReverseEndianness(mask);

    private static readonly (int Rank, int File)[] KnightOffsets =
    [
        (1, 2),
        (2, 1),
        (2, -1),
        (1, -2),
        (-1, -2),
        (-2, -1),
        (-2, 1),
        (-1, 2)
    ];

    private static readonly (Slide slide, int Rank, int File)[] SlidingOffsets =
    [
        (Slide.North, 1, 0),
        (Slide.NorthEast, 1, 1),
        (Slide.East, 0, 1),
        (Slide.SouthEast, -1, 1),
        (Slide.South, -1, 0),
        (Slide.SouthWest, -1, -1),
        (Slide.West, 0, -1),
        (Slide.NorthWest, 1, -1)
    ];

    public static IEnumerable<Move> GetLegalMoves(Position position, Square? fromFilter = null, PieceType? pieceType = null, MoveFilter filter = MoveFilter.All)
    {
        foreach (var move in GetPseudoMoves(position, fromFilter, pieceType, filter & MoveFilter.Captures))
        {
            var newPosition = position.MakeMove(move);
            if (!IsSquareAttacked(newPosition.Board, newPosition.OpposingKingSquare, newPosition.SideToMove))
                yield return move;
        }
        foreach (var move in GetPseudoMoves(position, fromFilter, pieceType, filter & MoveFilter.Quiet))
        {
            var newPosition = position.MakeMove(move);
            if (!IsSquareAttacked(newPosition.Board, newPosition.OpposingKingSquare, newPosition.SideToMove))
                yield return move;
        }
    }

    public static IEnumerable<Move> GetOrderedLegalMoves(
        Position position,
        Move preferredMove = default,
        MoveFilter filter = MoveFilter.All)
    {
        if (!preferredMove.IsNone)
        {
            foreach (var move in GetLegalMoves(position, fromFilter: preferredMove.From, filter: filter))
            {
                if (move != preferredMove)
                    continue;

                yield return move;
                break;
            }
        }

        if ((filter & MoveFilter.Captures) != 0)
        {
            foreach (var move in SortCaptures(position, preferredMove))
                yield return move;
        }

        if ((filter & MoveFilter.Quiet) != 0)
        {
            foreach (var move in GetLegalMoves(position, filter: MoveFilter.Quiet))
                if (move != preferredMove)
                    yield return move;
        }
    }

    private static Move[] SortCaptures(Position position, Move preferredMove)
    {
        Span<(Move Move, int Score)> captures = stackalloc (Move, int)[32];
        var count = 0;
        foreach (var move in GetLegalMoves(position, filter: MoveFilter.Captures))
        {
            if (move == preferredMove)
                continue;

            if (count == captures.Length)
            {
                var expanded = new (Move, int)[captures.Length * 2];
                captures.CopyTo(expanded);
                captures = expanded;
            }

            var victim = move.IsEnPassant ? PieceType.Pawn : position[move.To].Type;
            var score = (int)victim * 8 - (int)move.PieceMoving;
            var index = count++;
            while (index > 0 && captures[index - 1].Score < score)
            {
                captures[index] = captures[index - 1];
                index--;
            }

            captures[index] = (move, score);
        }

        if (count == 0)
            return [];

        // The iterator can retain the ordered moves across yields, but the stack buffer cannot escape.
        var ordered = new Move[count];
        for (var i = 0; i < count; i++)
            ordered[i] = captures[i].Move;

        return ordered;
    }

    public static IEnumerable<Move> GetPseudoMoves(Position position, Square? fromFilter, PieceType? pieceType = null, MoveFilter filter = MoveFilter.All)
    {
        if (fromFilter is { } square)
        {
            var piece = position[square];
            if (piece == Piece.Empty || piece.Side != position.SideToMove)
                yield break;
            if (pieceType is { } t && t != piece.Type)
                yield break;
            pieceType = piece.Type;
        }
        if (pieceType is null || pieceType.Value == PieceType.Pawn)
        {
            foreach (var move in PawnMoveGenerator.GetPseudoMoves(position, fromFilter, filter))
                yield return move;
        }

        if (pieceType is null || pieceType.Value == PieceType.Knight)
        {
            foreach (var move in KnightMoveGenerator.GetPseudeMoves(position, fromFilter, filter))
                yield return move;
        }

        if (pieceType is null || pieceType.Value == PieceType.Bishop)
        {
            foreach (var move in SlidingMoveGenerator.GetPseudoMoves(position, PieceType.Bishop, fromFilter, filter))
                yield return move;
        }

        if (pieceType is null || pieceType.Value == PieceType.Rook)
        {
            foreach (var move in SlidingMoveGenerator.GetPseudoMoves(position, PieceType.Rook, fromFilter, filter))
                yield return move;
        }

        if (pieceType is null || pieceType.Value == PieceType.Queen)
        {
            foreach (var move in SlidingMoveGenerator.GetPseudoMoves(position, PieceType.Queen, fromFilter, filter))
                yield return move;
        }

        if (pieceType is null || pieceType.Value == PieceType.King)
        {
            foreach (var move in KingMoveGenerator.GetPseudeMoves(position, fromFilter, filter))
                yield return move;
        }
    }
 
    public static bool IsSquareAttacked(in Board board, Square square, Side bySide)
        => PawnMoveGenerator.IsSquareAttacked(board, square, bySide)
               || KnightMoveGenerator.IsSquareAttacked(board, square, bySide)
               || SlidingMoveGenerator.IsSquareAttacked(board, square, bySide)
               || KingMoveGenerator.IsSquareAttacked(board, square, bySide);
}
