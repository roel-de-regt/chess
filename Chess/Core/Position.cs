using System;
using System.Collections.Generic;
using System.Linq;
using Chess.Core.Notation;
using Chess.Extensions;

namespace Chess.Core;

public enum PositionState
{
    Default,
    InCheck,
    Checkmate,
    Stalemate
}

public sealed class Position
{
    private readonly Board _board;
    private PositionState? _state;
    
    public static readonly Position
        Initial = Fen.Parse("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1");
    // "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1"
    // "8/1P6/7k/8/8/K7/6p1/8 w - - 0 1"
    
    public Position(Board board)
    {
        _board = board;
    }

    //public required Board Board { get; init; }
    public required Side SideToMove { get; init; }
    public required int MoveNumber { get; init; }
    public required int HalfMoveCount { get; init; }
    public required bool WhiteKingSideCastleAllowed { get; init; }
    public required bool WhiteQueenSideCastleAllowed { get; init; }
    public required bool BlackKingSideCastleAllowed { get; init; }
    public required bool BlackQueenSideCastleAllowed { get; init; }
    public Square? EnPassantSquare { get; init; }
    
    public Square KingSquare => SideToMove.IsWhite ? _board.WhiteKingSquare : _board.BlackKingSquare;
    public Square OpposingKingSquare => SideToMove.IsWhite ? _board.BlackKingSquare : _board.WhiteKingSquare;

    public Piece this[Square square] => _board[square];

    public ref readonly Board Board => ref _board;

    public PositionState State => _state ?? CalculateState();
    
    public IEnumerable<(Square, Piece)> GetPieces()
        => _board.GetPieces();
    
    public Position MakeMove(Move move)
    {
        var pieceMoving = _board[move.From];
        if (move.IsNone || pieceMoving.IsEmpty || pieceMoving.Side != SideToMove) throw new InvalidOperationException();

        var (whiteKingSideCastleAllowed, whiteQueenSideCastleAllowed) = 
            CalculateCastleAllowed(Side.White, pieceMoving, move);

        var (blackKingSideCastleAllowed, blackQueenSideCastleAllowed) =
            CalculateCastleAllowed(Side.Black, pieceMoving, move);
        
        return new Position(UpdateBoard(move))
        {
            SideToMove = SideToMove.Opponent,
            MoveNumber = CalculateMoveNumber(),
            HalfMoveCount = CalculateHalfMoveCount(pieceMoving, move),
            WhiteKingSideCastleAllowed = whiteKingSideCastleAllowed,
            WhiteQueenSideCastleAllowed = whiteQueenSideCastleAllowed,
            BlackKingSideCastleAllowed = blackKingSideCastleAllowed,
            BlackQueenSideCastleAllowed = blackQueenSideCastleAllowed,
            EnPassantSquare = CalculateEnPassantSquare(move)
        };
    }

    private Board UpdateBoard(Move move)
    {
        Board nextBoard = _board;
        
        var from = move.From;
        var to = move.To;
         
        switch (move.Type)
        {
            case MoveType.EnPassant:
                nextBoard.MovePiece(from, to);
                nextBoard.RemovePiece(new Square(to.File, from.Rank));
                break;
            case MoveType.KingSideCastling:
                nextBoard.MovePiece(from, to);
                nextBoard.MovePiece(new Square(7, to.Rank), new Square(to.File - 1, to.Rank));
                break;
            case MoveType.QueenSideCastling:
                nextBoard.MovePiece(from, to);
                nextBoard.MovePiece(new Square(0, to.Rank), new Square(to.File + 1, to.Rank));
                break;
            case var _ when move.IsPromotion:
                nextBoard.RemovePiece(from);
                nextBoard[to] = Piece.Create(SideToMove, move.Promotion);
                break;
            default:
                nextBoard.MovePiece(from, to);
                break;
        }

        return nextBoard;
    }
    
    private int CalculateMoveNumber()
        => MoveNumber + (SideToMove == Side.Black ? 1 : 0);

    private int CalculateHalfMoveCount(Piece pieceMoving, Move move)
    {
        if (!move.IsCapture && pieceMoving.Type != PieceType.Pawn)
            return HalfMoveCount + 1;
        else
            return 0;
    }

    private (bool KingSide, bool QueenSide) CalculateCastleAllowed(Side side, Piece pieceMoving, Move move)
    {
        var kingSideCastleAllowed = side.IsWhite ? WhiteKingSideCastleAllowed : BlackKingSideCastleAllowed;
        var queenSideCastleAllowed = side.IsWhite ? WhiteQueenSideCastleAllowed : BlackQueenSideCastleAllowed;

        if (!kingSideCastleAllowed && !queenSideCastleAllowed)
            return (false, false);

        var rank = side.IsWhite ? 0 : 7;
        
        if (side == pieceMoving.Side)
        {
            switch (pieceMoving.Type)
            {
                case PieceType.King:
                    kingSideCastleAllowed = false;
                    queenSideCastleAllowed = false;
                    break;
                case PieceType.Rook when move.From.File == 0 && move.From.Rank == rank:
                    queenSideCastleAllowed = false;
                    break;
                case PieceType.Rook when move.From.File == 7 && move.From.Rank == rank:
                    kingSideCastleAllowed = false;
                    break;
            }
        }
        else
        {
            if (move.To.Rank == rank)
            {
                if (move.To.File == 0)
                    queenSideCastleAllowed = false;
                else if (move.To.File == 7)
                    kingSideCastleAllowed = false;
            }
        }
        return (kingSideCastleAllowed, queenSideCastleAllowed);
    }

    private static Square? CalculateEnPassantSquare(Move move)
        => move.IsDoublePush
            ? new Square(move.To.File, (move.From.Rank + move.To.Rank) / 2)
            : null;

    private PositionState CalculateState()
    {
        // Are we in check and are there any legal moves?

        var inCheck = MoveGenerator.IsSquareAttacked(in _board, KingSquare, SideToMove.Opponent);
        var legalMoves = MoveGenerator.GetLegalMoves(this).Any();

        _state = (inCheck, legalMoves) switch
        {
            (false, false) => PositionState.Stalemate,
            (true, false) => PositionState.Checkmate,
            (true, true) => PositionState.InCheck,
            (false, true) => PositionState.Default
        };

        return _state.Value;
    }
}
