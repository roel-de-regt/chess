using System;
using System.Collections.Generic;
using System.Linq;
using Chess.Extensions;
using HarfBuzzSharp;

namespace Chess.Core;

public class MoveGenerator
{
    private enum Occupancy
    {
        Empty,
        Enemy,
        Friendly
    };
    
    [Flags]
    private enum Slide
    {
        North = 1 << 0,
        South = 1 << 1,
        East = 1 << 2,
        West = 1 << 3,
        NorthWest = 1 << 4,
        NorthEast = 1 << 5,
        SouthEast = 1 << 6,
        SouthWest =  1 << 7,
        Diagonal = NorthWest | SouthWest | SouthEast | NorthEast,
        Orthogonal = North | South | West | East
    }
    
    private static readonly (int Rank, int File)[] KnightOffsets =
    [
        ( 1,  2),
        ( 2,  1),
        ( 2, -1),
        ( 1, -2),
        (-1, -2),
        (-2, -1),
        (-2,  1),
        (-1,  2)
    ];

    private static readonly (Slide slide, int Rank, int File)[] SlidingOffsets =
    [
        ( Slide.North, 1, 0 ),
        ( Slide.NorthEast, 1, 1 ),
        ( Slide.East, 0, 1 ),
        ( Slide.SouthEast, -1, 1 ),
        ( Slide.South, -1, 0 ),
        ( Slide.SouthWest, -1, -1 ),
        ( Slide.West, 0, -1 ),
        ( Slide.NorthWest, 1, -1)
    ];
    
    private readonly Position _position;
    
    public MoveGenerator(Position position)
    {
        _position = position;
    }

    public IEnumerable<Move> GetPossibleValidMoves(Square from)
    {
        var sideToMove = _position.SideToMove;
        foreach (var move in GetPossibleMoves(from))
        {
            var testBoard = new Board(_position.Board, move);
            if (!IsSquareAttacked(sideToMove.IsWhite ? testBoard.WhiteKingSquare : testBoard.BlackKingSquare, sideToMove.Opponent, testBoard))
                yield return move;
        }
    }
    
    public IEnumerable<Move> GetPossibleMoves(Square from)
    {
        var piece = _position.Board[from];
        if (piece == Piece.Empty)
            return Enumerable.Empty<Move>();
        if (piece.Side != _position.SideToMove)
            return Enumerable.Empty<Move>();

        return piece.Type switch
        {
            PieceType.Pawn => GetPossiblePawnMoves(from),
            PieceType.Knight => GetPossibleKnightMoves(from),
            PieceType.Bishop => GetPossibleSlidingMoves(from, Slide.Diagonal),
            PieceType.Rook => GetPossibleSlidingMoves(from, Slide.Orthogonal),
            PieceType.Queen => GetPossibleSlidingMoves(from, Slide.Diagonal | Slide.Orthogonal),
            PieceType.King => GetPossibleKingMoves(from, piece.Side),
            _ => Enumerable.Empty<Move>()
        };
    }

    public bool IsSquareAttacked(Square target)
        => IsSquareAttacked(target, _position.SideToMove.Opponent, _position.Board);
    
    public bool IsSquareAttacked(Square target, Side attackerSide, Board board)
    {
        var attackingPawn = Piece.Create(attackerSide, PieceType.Pawn);
        var pawnDirection = attackerSide.IsWhite ? -1 : 1;
        {
            if (target.TryStep(pawnDirection, 1, out var attackerSquare)
                && board[attackerSquare] == attackingPawn) return true;
        }
        {
            if (target.TryStep(pawnDirection, -1, out var attackerSquare)
                && board[attackerSquare] == attackingPawn) return true;
        }
        
        var attackingKnight = Piece.Create(attackerSide, PieceType.Knight);
        foreach (var direction in KnightOffsets)
        {
            if (target.TryStep(direction.Rank, direction.File, out var attackerSquare))
            {
                var piece = _position.Board[attackerSquare];
                if (piece == attackingKnight)
                    return true;
            }
        }
        
        foreach (var direction in SlidingOffsets)
        {
            var attackerSquare = target;
            var distance = 0;
            while (attackerSquare.TryStep(direction.Rank, direction.File, out attackerSquare))
            {
                distance++;
                var piece = board[attackerSquare];
                if (piece.IsEmpty) continue;
                if (piece.Side == attackerSide)
                    if (IsAttacker(direction.slide, piece.Type, distance))
                        return true;
                break;
            }
        }

        return false;
    }

    private bool IsAttacker(Slide slide, PieceType type, int distance)
        => type switch
        {
            PieceType.Queen => true,
            PieceType.Rook => (slide & Slide.Orthogonal) != 0,
            PieceType.Bishop => (slide & Slide.Diagonal) != 0,
            PieceType.King => distance == 1,
            _ => false
        };
    
    private IEnumerable<Move> GetPossiblePawnMoves(Square from)
    {
        var side = _position.SideToMove;
        var direction = side == Side.White ? 1 : -1;
        var startingRank = side == Side.White ? 1 : 6;

        var to = from.Step(direction, 0);
        var occupancy = GetOccupancy(to);
        if (occupancy == Occupancy.Empty)
        {
            yield return new Move(from, to, to.Rank is 0 or 7 ? MoveType.Promote : MoveType.Default);
            if (from.Rank == startingRank)
            {
                to = to.Step(direction, 0);
                occupancy = GetOccupancy(to);
                if (occupancy == Occupancy.Empty)
                    yield return new Move(from, to);
            }
        }

        foreach (var file in (int[])[-1, 1])
        {
            if (!from.TryStep(direction, file, out to)) continue;
            occupancy = GetOccupancy(to);
            if (occupancy != Occupancy.Enemy) continue;
            yield return new Move(from, to, to.Rank is 0 or 7 ? MoveType.Promote : MoveType.Default);
        }

        if (_position.EnPassantSquare.HasValue)
        {
            var enPassantSquare = _position.EnPassantSquare.Value;
            if (enPassantSquare.Rank == from.Rank)
            {
                var offset = enPassantSquare.File - from.File;
                if (offset == 1 || offset == -1)
                    yield return new Move(from, from.Step(direction, offset), MoveType.EnPassant);
            }
        }
    }

    private IEnumerable<Move> GetPossibleKnightMoves(Square from)
    {
        foreach (var offset in KnightOffsets)
        {
            if (!from.TryStep(offset.Rank, offset.File, out var to)) continue;
            var occupancy = GetOccupancy(to);
            if (occupancy == Occupancy.Friendly) continue;
            yield return new Move(from, to);
        }
    }

    private IEnumerable<Move> GetPossibleSlidingMoves(Square from, Slide slide)
    {
        foreach (var offset in SlidingOffsets.Where(o => slide.HasFlag(o.slide)))
        {
            var to = from;
            while (true)
            {
                if (!to.TryStep(offset.Rank, offset.File, out to)) break;
                var occupancy = GetOccupancy(to);
                if (occupancy == Occupancy.Friendly) break;
                yield return new Move(from, to);
                if (occupancy != Occupancy.Empty) break;
            }
        }
    }

    private IEnumerable<Move> GetPossibleKingMoves(Square from, Side side)
    {
        foreach (var offset in SlidingOffsets)
        {
            if (!from.TryStep(offset.Rank, offset.File, out var to)) continue;
            var occupancy = GetOccupancy(to);
            if (occupancy == Occupancy.Friendly) continue;
            yield return new Move(from, to);
        }

        if (side.IsWhite ? _position.WhiteKingSideCastleAllowed : _position.BlackKingSideCastleAllowed)
        {
            if (GetOccupancy(from.Step(0, 1))==Occupancy.Empty &&
                GetOccupancy(from.Step(0, 2))==Occupancy.Empty)
                yield return new Move(from, from.Step(0, 2), MoveType.Castle);
        }

        if (side.IsWhite ? _position.WhiteQueenSideCastleAllowed : _position.BlackQueenSideCastleAllowed)
        {
            if (GetOccupancy(from.Step(0, -1))==Occupancy.Empty &&
                GetOccupancy(from.Step(0, -2))==Occupancy.Empty &&
                GetOccupancy(from.Step(0, -3))==Occupancy.Empty)
                yield return new Move(from, from.Step(0, -2), MoveType.Castle);
        }
    }
    
    private Occupancy GetOccupancy(Square square)
    {
        var piece = _position.Board[square];
        if (piece == Piece.Empty)
            return Occupancy.Empty;
        else if (piece.Side == _position.SideToMove)
            return Occupancy.Friendly;
        else
            return Occupancy.Enemy;
    }
}