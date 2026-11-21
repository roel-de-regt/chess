using System;
using System.Collections;
using System.Text.RegularExpressions;
using Chess.Extensions;

namespace Chess.Core;

public record Position
{
    public static readonly Position
        Initial = new Position("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1");
    // "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1"
    // "8/1P6/7k/8/8/K7/6p1/8 w - - 0 1"
    public Position(string fenString)
    {
        var fenArgs = fenString.Split(' ');
        if (fenArgs.Length != 6) throw new FormatException("Invalid fen: invalid length");

        Board = Board.FromFen(fenArgs[0]);
        SideToMove = Side.FromFen(fenArgs[1]);
        
        WhiteKingSideCastleAllowed = fenArgs[2].Contains('K');
        WhiteQueenSideCastleAllowed = fenArgs[2].Contains('Q');
        BlackKingSideCastleAllowed = fenArgs[2].Contains('k');
        BlackQueenSideCastleAllowed = fenArgs[2].Contains('q');

        EnPassantSquare = Square.FromFen(fenArgs[3]);
        HalfMoveCount = int.Parse(fenArgs[4]);
        MoveNumber = int.Parse(fenArgs[5]);
    }

    public Position(Position prevPosition, Move move)
    {
        var pieceMoving = prevPosition.Board[move.From];
        if (pieceMoving.IsEmpty || pieceMoving.Side != prevPosition.SideToMove) throw new InvalidOperationException();

        Board = new Board(prevPosition.Board, move);
        SideToMove = prevPosition.SideToMove.Opponent;
        MoveNumber = CalculateMoveNumber(prevPosition);
        HalfMoveCount = CalculateHalfMoveCount(prevPosition, pieceMoving, move);
        (WhiteKingSideCastleAllowed, WhiteQueenSideCastleAllowed) =
            CalculateCastleAllowed(Side.White, prevPosition, pieceMoving, move);
        (BlackKingSideCastleAllowed, BlackQueenSideCastleAllowed) =
            CalculateCastleAllowed(Side.Black, prevPosition, pieceMoving, move);
        EnPassantSquare = CalculateEnPassantSquare(pieceMoving, move);
    }

    public Board Board { get; }
    public Side SideToMove { get; }
    public int MoveNumber { get; }
    public int HalfMoveCount { get; }
    public bool WhiteKingSideCastleAllowed { get; }
    public bool WhiteQueenSideCastleAllowed { get; }
    public bool BlackKingSideCastleAllowed { get; }
    public bool BlackQueenSideCastleAllowed { get; }
    public Square? EnPassantSquare { get; }
    
    public Square KingSquare => SideToMove.IsWhite ? Board.WhiteKingSquare : Board.BlackKingSquare;
    public Square OpposingKingSquare => SideToMove.IsWhite ? Board.BlackKingSquare : Board.WhiteKingSquare;
    
    private static int CalculateMoveNumber(Position prevPosition)
        => prevPosition.MoveNumber + prevPosition.SideToMove == Side.Black ? 1 : 0;

    private static int CalculateHalfMoveCount(Position prevPosition, Piece pieceMoving, Move move)
    {
        var to = prevPosition.Board[move.To];

        if (to.IsEmpty && pieceMoving.Type != PieceType.Pawn)
            return prevPosition.HalfMoveCount + 1;
        else
            return 0;
    }

    private static (bool, bool) CalculateCastleAllowed(Side side, Position prevPosition, Piece pieceMoving, Move move)
    {
        var kingSideCastleAllowed = side.IsWhite ? prevPosition.WhiteKingSideCastleAllowed : prevPosition.BlackKingSideCastleAllowed;
        var queenSideCastleAllowed = side.IsWhite ? prevPosition.WhiteQueenSideCastleAllowed : prevPosition.BlackQueenSideCastleAllowed;

        if (side == pieceMoving.Side)
        {
            switch (pieceMoving.Type)
            {
                case PieceType.King:
                    kingSideCastleAllowed = false;
                    queenSideCastleAllowed = false;
                    break;
                case PieceType.Rook when move.From.File == 0:
                    queenSideCastleAllowed = false;
                    break;
                case PieceType.Rook when move.From.Rank == 7:
                    kingSideCastleAllowed = false;
                    break;
            }
        }

        return (kingSideCastleAllowed, queenSideCastleAllowed);
    }

    private static Square? CalculateEnPassantSquare(Piece pieceMoving, Move move)
        => pieceMoving.Type == PieceType.Pawn && Math.Abs(move.From.Rank - move.To.Rank) == 2
            ? move.To
            : null;
}
