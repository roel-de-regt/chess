using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Chess.Extensions;

namespace Chess.Core.Notation;

public static class Fen
{
    public static Position Parse(string fen)
    {
        var fenArgs = fen.Split(' ');
        if (fenArgs.Length != 6) throw new FormatException("Invalid fen: invalid length");

        var board = ParseBoard(fenArgs[0]);
        if (BitOperations.PopCount(board.GetPieceMask(Piece.WhiteKing)) != 1 ||
            BitOperations.PopCount(board.GetPieceMask(Piece.BlackKing)) != 1)
            throw new FormatException("Invalid FEN: expected exactly one king per side.");

        var side = ParseSide(fenArgs[1]);

        var castling = fenArgs[2];
        ValidateCastling(board, castling);
        var castlingRights =
            (castling.Contains('K') ? CastlingRights.WhiteKingSide : CastlingRights.None) |
            (castling.Contains('Q') ? CastlingRights.WhiteQueenSide : CastlingRights.None) |
            (castling.Contains('k') ? CastlingRights.BlackKingSide : CastlingRights.None) |
            (castling.Contains('q') ? CastlingRights.BlackQueenSide : CastlingRights.None);
        
        var enPassantSquare = ParseSquare(fenArgs[3]);
        if (enPassantSquare is { } target)
            ValidateEnPassant(board, side, target);
        
        return new Position(
            board,
            side,
            castlingRights,
            enPassantSquare,
            int.Parse(fenArgs[5], CultureInfo.InvariantCulture),
            int.Parse(fenArgs[4], CultureInfo.InvariantCulture));
     }
    
    public static string Format(Position position)
    {
        var castling = new StringBuilder(4);
        if (position.WhiteKingSideCastleAllowed)
            castling.Append('K');
        if (position.WhiteQueenSideCastleAllowed)
            castling.Append('Q');
        if (position.BlackKingSideCastleAllowed)
            castling.Append('k');
        if (position.BlackQueenSideCastleAllowed)
            castling.Append('q');

        return string.Join(' ',
            FormatBoard(position),
            Format(position.SideToMove),
            castling.Length == 0 ? "-" : castling.ToString(),
            position.EnPassantSquare is { } square ? Format(square) : "-",
            position.HalfMoveCount.ToString(CultureInfo.InvariantCulture),
            position.MoveNumber.ToString(CultureInfo.InvariantCulture));
    }
    
    public static Board ParseBoard(string fen)
    {
        var board = new Board();
        
        var fenRanks = fen.Split('/');
        if (fenRanks.Length != 8) throw new FormatException("Invalid fen: invalid number of ranks");
        
        var rank = 7;
        foreach (var fenRank in fenRanks)
        {
            var file = 0;
            foreach (var fenChar in fenRank)
            {
                if (file > 7)  throw new FormatException("Invalid fen: too many files");
                if (fenChar is >= '1' and <= '8')
                    file += fenChar - '0';
                else
                    board.AddPiece(new Square(file++, rank), ParsePiece(fenChar));
            }
            if (file != 8)
                throw new FormatException($"Invalid FEN: rank {rank + 1} must describe exactly eight squares.");

            rank--;
        }

        return board;
    }

    public static string FormatBoard(Position position)
    {
        var sb = new StringBuilder(71);
        for (var rank = 7; rank >= 0; rank--)
        {
            var empty = 0;
            for (var file = 0; file < 8; file++)
            {
                var piece = position[new Square(file, rank)];
                if (piece.IsEmpty) 
                    empty++;
                else
                {
                    if (empty != 0) sb.Append((char)('0' + empty));
                    empty = 0;
                    sb.Append(Format(piece));
                }
            }

            if (empty != 0)
                sb.Append((char)('0' + empty));

            if (rank != 0) sb.Append('/');
        }

        return sb.ToString();
    }

    private static Side ParseSide(string fen)
        => fen switch
        {
            "w" => Side.White,
            "b" => Side.Black,
            _ => throw new FormatException("Invalid fen: invalid side")
        };

    private static string Format(Side side)
        => side == Side.White ? "w" : "b";

    private static void ValidateCastling(in Board board, string castling)
    {
        if (castling == "-")
            return;

        if (castling.Length == 0)
            throw new FormatException("Invalid FEN: missing castling field.");

        foreach (var right in castling)
        {
            if (right is not ('K' or 'Q' or 'k' or 'q') || castling.IndexOf(right) != castling.LastIndexOf(right))
                throw new FormatException("Invalid FEN: invalid or repeated castling right.");

            var side = right is 'K' or 'Q' ? Side.White : Side.Black;
            var rank = side.IsWhite ? 0 : 7;
            var rookFile = right is 'K' or 'k' ? 7 : 0;
            if (board[new Square(4, rank)] != Piece.Create(side, PieceType.King) ||
                board[new Square(rookFile, rank)] != Piece.Create(side, PieceType.Rook))
                throw new FormatException($"Invalid FEN: castling right '{right}' requires the king and rook on their home squares.");
        }
    }

    private static void ValidateEnPassant(in Board board, Side side, Square target)
    {
        var targetRank = side.IsWhite ? 5 : 2;
        if (target.Rank != targetRank)
            throw new FormatException("Invalid FEN: en passant target rank disagrees with the side to move.");

        var direction = side.IsWhite ? 1 : -1;
        var pawnSquare = new Square(target.File, target.Rank - direction);
        var origin = new Square(target.File, target.Rank + direction);
        if (board.IsOccupied(target) || board.IsOccupied(origin) ||
            board[pawnSquare] != Piece.Create(side.Opponent, PieceType.Pawn))
            throw new FormatException("Invalid FEN: en passant target does not match an opposing pawn's double step.");
    }
    
    private static Square? ParseSquare(string fen)
    {
        switch (fen.Length)
        {
            case 2:
            {
                var file = fen[0];
                var rank = fen[1];
                if (file is >= 'a' and <= 'h' && rank is '3' or '6')
                    return new Square(file - 'a', rank - '1');
                break;
            }
            case 1 when fen[0] == '-':
                return null;
        }

        throw new FormatException("Invalid fen square");
    }

    private static string Format(Square square)
        => $"{ (char)('a' + square.File) }{ (char)('1' + square.Rank) }";
    
    private static Piece ParsePiece(char fen)
        => fen switch
        {
            'K' => Piece.WhiteKing,
            'Q' => Piece.WhiteQueen,
            'R' => Piece.WhiteRook,
            'B' => Piece.WhiteBishop,
            'N' => Piece.WhiteKnight,
            'P' => Piece.WhitePawn,
            'p' => Piece.BlackPawn,
            'n' => Piece.BlackKnight,
            'b' => Piece.BlackBishop,
            'r' => Piece.BlackRook,
            'q' => Piece.BlackQueen,
            'k' => Piece.BlackKing,
            _ => throw new FormatException("Invalid fen: invalid piece")
        };

    private static char Format(Piece piece) => piece switch
    {
        Piece.BlackKing => 'k',
        Piece.WhiteKing => 'K',
        Piece.BlackQueen => 'q',
        Piece.WhiteQueen => 'Q',
        Piece.BlackRook => 'r',
        Piece.WhiteRook => 'R',
        Piece.BlackBishop => 'b',
        Piece.WhiteBishop => 'B',
        Piece.BlackKnight => 'n',
        Piece.WhiteKnight => 'N',
        Piece.BlackPawn => 'p',
        Piece.WhitePawn => 'P',
        _ => '1'
    };
}
