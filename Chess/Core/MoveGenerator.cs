using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Chess.Core.Generators;
using Chess.Extensions;

namespace Chess.Core;

[Flags]
public enum MoveFilter
{
    None     = 0,
    Tactical = 1,
    Quiet    = 2,
    All      = Tactical | Quiet
}

public static class MoveGenerator
{
    public static IEnumerable<Move> GetLegalMoves(Position position, Square? fromFilter = null, PieceType? pieceType = null, MoveFilter filter = MoveFilter.All)
    {
        foreach (var move in GetPseudoMoves(position, fromFilter, pieceType, filter & MoveFilter.Tactical))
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

        if ((filter & MoveFilter.Tactical) != 0)
        {
            foreach (var move in SortTacticalMoves(position, preferredMove))
                yield return move;
        }

        if ((filter & MoveFilter.Quiet) != 0)
        {
            foreach (var move in GetLegalMoves(position, filter: MoveFilter.Quiet))
                if (move != preferredMove)
                    yield return move;
        }
    }

    private static ArraySegment<Move> SortTacticalMoves(Position position, Move preferredMove)
    {
        Move[]? moves = null;
        var count = 0;
        foreach (var move in GetLegalMoves(position, filter: MoveFilter.Tactical))
        {
            if (move == preferredMove)
                continue;

            moves ??= new Move[32];
            if (count == moves.Length)
            {
                var expanded = new Move[moves.Length * 2];
                moves.CopyTo(expanded);
                moves = expanded;
            }

            var victim = move switch
            {
                { IsEnPassant: true } => PieceType.Pawn,
                { IsCapture: true } => position[move.To].Type,
                _ => PieceType.None
            };
            var promotionGain = move.IsPromotion ? (int)move.Promotion - (int)PieceType.Pawn : 0;
            var score = ((int)victim + promotionGain) * 8 - (int)move.PieceMoving;
            var index = count++;
            while (index > 0 && moves[index - 1].Score < score)
            {
                moves[index] = moves[index - 1];
                index--;
            }

            moves[index] = move with { Score = score };
        }

        return new ArraySegment<Move>(moves ?? Array.Empty<Move>(), 0, count);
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
