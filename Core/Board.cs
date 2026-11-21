using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Avalonia.Input;
using Chess.Extensions;

namespace Chess.Core;

public class Board
{
    public static Board FromFen(string fen)
    {
        var grid = new Piece[8, 8];
        var fenRanks = fen.Split('/');
        if (fenRanks.Length != 8) throw new FormatException("Invalid fen: invalid number of ranks");
        
        var rank = 7;
        foreach (var fenRank in fenRanks)
        {
            var file = 0;
            foreach (var fenChar in fenRank)
            {
                if (file > 7)  throw new FormatException("Invalid fen: too many files");
                if (char.IsDigit(fenChar))
                    file += fenChar - '0';
                else
                    grid[rank, file++] = Piece.FromFen(fenChar);
            }
            rank--;
        }
        if (rank >= 0) throw new FormatException("Invalid fen: not enough files");

        return new Board(grid);
    }
    
    private readonly Piece[,] _grid;

    private Board(Piece[,] grid)
    {
        _grid = (Piece[,])grid.Clone();
        WhiteKingSquare = Find(Piece.WhiteKing);
        BlackKingSquare = Find(Piece.BlackKing);
    }
    
    public Board(Board prevBoard, Move move) : this(prevBoard._grid)
    {
        var (from, to, type) = move;
        
        var pieceMoving = _grid[from.Rank, from.File];
        _grid[from.Rank, from.File] = Piece.Empty;
        
        if (pieceMoving == Piece.WhiteKing)
            WhiteKingSquare = to;
        else if (pieceMoving == Piece.BlackKing)
            BlackKingSquare = to;
        
        switch (type)
        {
            case MoveType.EnPassant:
                _grid[to.Rank, to.File] = pieceMoving;
                _grid[from.Rank, to.File] = Piece.Empty;
                break;
            case MoveType.Castle:
                _grid[to.Rank, to.File] = pieceMoving;
                if (to.File > 3)
                {
                    _grid[to.Rank, to.File - 1] = _grid[to.Rank, 7];
                    _grid[to.Rank, 7] = Piece.Empty;
                }
                else
                {
                    _grid[to.Rank, to.File + 1] = _grid[to.Rank, 0];
                    _grid[to.Rank, 0] = Piece.Empty;
                }
                break;
            case MoveType.PromoteKnight:
                _grid[to.Rank, to.File] = Piece.Create(pieceMoving.Side, PieceType.Knight);
                break;
            case MoveType.PromoteBishop:
                _grid[to.Rank, to.File] = Piece.Create(pieceMoving.Side, PieceType.Bishop);
                break;
            case MoveType.PromoteRook:
                _grid[to.Rank, to.File] = Piece.Create(pieceMoving.Side, PieceType.Rook);
                break;
            case MoveType.PromoteQueen:
                _grid[to.Rank, to.File] = Piece.Create(pieceMoving.Side, PieceType.Queen);
                break;
            default:
                _grid[to.Rank, to.File] = pieceMoving;
                break;
        }
    }
    
    public Piece this[Square square] => _grid[square.Rank, square.File];
    
    public Square WhiteKingSquare { get; }
    
    public Square BlackKingSquare { get; }

    public Square Find(Piece piece)
        => TryFind(piece, out var square) ? square : throw new InvalidOperationException();

    public bool TryFind(Piece piece, out Square square)
    {
        for (var rank = 0; rank < 8; rank++)
            for (var file = 0; file < 8; file++)
            if (_grid[rank, file] == piece)
            {
                square = new Square(rank, file);
                return true;
            }
        square = default;
        return false;
    }
    
    public string ToFen()
    {
        var sb = new StringBuilder(71);
        for (var rank = 7; rank >= 0; rank--)
        {
            var empty = 0;
            for (var file = 0; file < 8; file++)
            {
                var piece = _grid[rank, file];
                if (piece.IsEmpty) 
                    empty++;
                else
                {
                    if (empty != 0) sb.Append((char)('0' + empty));
                    empty = 0;
                    sb.Append(piece.ToFen());
                }
            }

            if (rank != 0) sb.Append('/');
        }

        return sb.ToString();
    }
}