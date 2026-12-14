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

[Flags]
public enum CastlingRights : int
{
    None = 0,
    WhiteKingSide = 1,
    WhiteQueenSide = 2,
    BlackKingSide = 4,
    BlackQueenSide = 8,
    WhiteMask = WhiteKingSide | WhiteQueenSide,
    BlackMask = BlackKingSide | BlackQueenSide
}

public sealed class Position
{ 
    private readonly Board _board;
    private PositionState? _state;
    
    public static readonly Position
        Initial = Fen.Parse("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1");
    // "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1"
    // "8/1P6/7k/8/8/K7/6p1/8 w - - 0 1"
    
    public Position(
        Board board, 
        Side sideToMove, 
        CastlingRights castlingRights, 
        Square? enPassantSquare,
        int moveNumber, 
        int halfMoveCount)
    {
        _board = board;
        SideToMove = sideToMove;
        CastlingRights = castlingRights;
        EnPassantSquare = NormalizeEnPassantSquare(enPassantSquare);
        MoveNumber = moveNumber;
        HalfMoveCount = halfMoveCount;
        Hash = ZobristHash.Hash(this);
    }

    private Position(Position oldPosition, Move move)
    {
        if (move.IsNone || move.PieceMoving > PieceType.King)
            throw new InvalidOperationException();

        var pieceMoving = oldPosition.GetMovingPiece(move);
        if (pieceMoving.IsEmpty || pieceMoving.Side != oldPosition.SideToMove ||
            (oldPosition.Board.GetPieceMask(pieceMoving) & (ulong)move.From) == 0)
            throw new InvalidOperationException();

        _board = UpdateBoard(oldPosition.Board, oldPosition.SideToMove, move, pieceMoving);
        SideToMove = oldPosition.SideToMove.Opponent;
        CastlingRights = CalculateCastlingAllowed(oldPosition.CastlingRights, pieceMoving, move);
        EnPassantSquare = move.IsDoublePush
            ? NormalizeEnPassantSquare(new Square(move.To.File, (move.From.Rank + move.To.Rank) / 2))
            : null;
        MoveNumber = CalculateMoveNumber(oldPosition.MoveNumber, oldPosition.SideToMove);
        HalfMoveCount = CalculateHalfMoveCount(oldPosition.HalfMoveCount, pieceMoving, move);
        Hash = ZobristHash.Hash(oldPosition, move, this, pieceMoving);
    }

    public ulong Hash { get; }
    public Side SideToMove { get; }
    public int MoveNumber { get; }
    public int HalfMoveCount { get; }
    public CastlingRights CastlingRights { get; }
    public bool WhiteKingSideCastleAllowed  => (CastlingRights & CastlingRights.WhiteKingSide) != 0;
    public bool WhiteQueenSideCastleAllowed => (CastlingRights & CastlingRights.WhiteQueenSide) != 0;
    public bool BlackKingSideCastleAllowed  => (CastlingRights & CastlingRights.BlackKingSide) != 0;
    public bool BlackQueenSideCastleAllowed => (CastlingRights & CastlingRights.BlackQueenSide) != 0;
    // A geometrically possible capture can still expose the king.
    internal Square? PseudoLegalEnPassantSquare { get; private set; }
    public Square? EnPassantSquare { get; }
    
    public Square KingSquare => SideToMove.IsWhite ? _board.WhiteKingSquare : _board.BlackKingSquare;
    public Square OpposingKingSquare => SideToMove.IsWhite ? _board.BlackKingSquare : _board.WhiteKingSquare;

    public Piece this[Square square] => _board[square];

    internal Piece GetMovingPiece(Move move) => move.PieceMoving == PieceType.None
        ? _board[move.From]
        : Piece.Create(SideToMove, move.PieceMoving);

    public ref readonly Board Board => ref _board;

    public PositionState State => _state ?? CalculateState();
    
    public IEnumerable<(Square, Piece)> GetPieces()
        => _board.GetPieces();

    public Position MakeMove(Move move)
        => new(this, move);

    private static Board UpdateBoard(Board board, Side sideToMove, Move move, Piece pieceMoving)
    {
        Board nextBoard = board;
        
        var from = move.From;
        var to = move.To;
         
        switch (move.Type)
        {
            case MoveType.EnPassant:
                nextBoard.MovePiece(from, to, pieceMoving);
                nextBoard.RemovePiece(new Square(to.File, from.Rank));
                break;
            case MoveType.KingSideCastling:
                nextBoard.MovePiece(from, to, pieceMoving);
                nextBoard.MovePiece(new Square(7, to.Rank), new Square(to.File - 1, to.Rank));
                break;
            case MoveType.QueenSideCastling:
                nextBoard.MovePiece(from, to, pieceMoving);
                nextBoard.MovePiece(new Square(0, to.Rank), new Square(to.File + 1, to.Rank));
                break;
            case var _ when move.IsPromotion:
                nextBoard.RemovePiece(from, pieceMoving);
                nextBoard[to] = Piece.Create(sideToMove, move.Promotion);
                break;
            default:
                nextBoard.MovePiece(from, to, pieceMoving);
                break;
        }

        return nextBoard;
    }
    
    private static int CalculateMoveNumber(int moveNumber, Side sideToMove)
        => moveNumber + (sideToMove.IsBlack ? 1 : 0);

    private static int CalculateHalfMoveCount(int halfMoveCount, Piece pieceMoving, Move move)
    {
        if (!move.IsCapture && pieceMoving.Type != PieceType.Pawn)
            return halfMoveCount + 1;
        else
            return 0;
    }

    private static CastlingRights CalculateCastlingAllowed(CastlingRights rights, Piece pieceMoving, Move move)
    {
        if (rights == CastlingRights.None) 
            return rights;

        var side = pieceMoving.Side;

        if (move.From.Rank == (side.IsWhite ? 0 : 7))
        {
            switch (pieceMoving.Type)
            {
                case PieceType.King:
                    rights &= ~(side.IsWhite ? CastlingRights.WhiteMask : CastlingRights.BlackMask);
                    break;
                case PieceType.Rook:
                    if (move.From.File == 0)
                        rights &= ~(side.IsWhite ? CastlingRights.WhiteQueenSide : CastlingRights.BlackQueenSide);
                    else if (move.From.File == 7)
                        rights &= ~(side.IsWhite ? CastlingRights.WhiteKingSide : CastlingRights.BlackKingSide);
                    break;
            }
        }

        if (move.IsCapture && move.To.Rank == (side.IsWhite ? 7 : 0))
        {
            if (move.To.File == 0)
                rights &= ~(side.IsBlack ? CastlingRights.WhiteQueenSide : CastlingRights.BlackQueenSide);
            else if (move.To.File == 7)
                rights &= ~(side.IsBlack ? CastlingRights.WhiteKingSide : CastlingRights.BlackKingSide);
        }

        return rights;
    }

    private Square? NormalizeEnPassantSquare(Square? candidate)
    {
        if (candidate is not { } target)
            return null;

        var white = SideToMove.IsWhite;
        if (target.Rank != (white ? 5 : 2) ||
            ((_board.WhiteMask | _board.BlackMask) & (ulong)target) != 0)
            return null;

        var opponent = SideToMove.Opponent;
        var capturedPawn = Piece.Create(opponent, PieceType.Pawn);
        var capturedSquare = new Square(target.Index + (white ? -8 : 8));
        var capturedMask = (ulong)capturedSquare;
        if ((_board.GetPieceMask(capturedPawn) & capturedMask) == 0)
            return null;

        var adjacent = (target.File > 0 ? capturedMask >> 1 : 0UL)
                       | (target.File < 7 ? capturedMask << 1 : 0UL);
        var pawn = Piece.Create(SideToMove, PieceType.Pawn);
        var capturers = _board.GetPieceMask(pawn) & adjacent;
        if (capturers == 0)
            return null;

        PseudoLegalEnPassantSquare = target;
        var king = KingSquare;
        while (capturers != 0)
        {
            var from = (Square)(capturers & unchecked(0UL - capturers));
            var board = _board;
            // Both pawns leave the same rank, which can uncover a sliding attack.
            board.RemovePiece(capturedSquare, capturedPawn);
            board.MovePiece(from, target, pawn);
            if (!MoveGenerator.IsSquareAttacked(in board, king, opponent))
                return target;

            capturers &= capturers - 1;
        }

        return null;
    }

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
