using System;
using System.Globalization;
using System.Text;
using Chess.Core;
using Chess.Extensions;

namespace chess.Core.Notation;

public static class Fen
{
    public static Position Parse(string fen)
    {
        var fenArgs = fen.Split(' ');
        if (fenArgs.Length != 6) throw new FormatException("Invalid fen: invalid length");

        return new Position(ParseBoard(fenArgs[0]))
        {
            SideToMove = ParseSide(fenArgs[1]),

            WhiteKingSideCastleAllowed = fenArgs[2].Contains('K'),
            WhiteQueenSideCastleAllowed = fenArgs[2].Contains('Q'),
            BlackKingSideCastleAllowed = fenArgs[2].Contains('k'),
            BlackQueenSideCastleAllowed = fenArgs[2].Contains('q'),

            EnPassantSquare = ParseSquare(fenArgs[3]),
            HalfMoveCount = int.Parse(fenArgs[4], CultureInfo.InvariantCulture),
            MoveNumber = int.Parse(fenArgs[5], CultureInfo.InvariantCulture)
        };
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
                if (char.IsDigit(fenChar))
                    file += fenChar - '0';
                else
                    board.AddPiece(new Square(file++, rank), ParsePiece(fenChar));
            }
            rank--;
        }
        if (rank >= 0) throw new FormatException("Invalid fen: not enough files");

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
