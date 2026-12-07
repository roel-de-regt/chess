using System;
using System.Text;
using System.Text.RegularExpressions;
using Chess.Extensions;

namespace Chess.Core.Notation;

public static partial class San
{
    [GeneratedRegex(
        """
        \A
        (?:
            (?<piece>[KQRBN])?
            (?<file>[a-h])?
            (?<rank>[1-8])?
            (?<capture>x)?
            (?<to>[a-h][1-8])
            (?:=(?<promotion>[QRNB]))?
        |
            (?<castleKing>O-O)
        |
            (?<castleQueen>O-O-O)
        )
        [#+]?
         \z
        """, 
        RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant)]
    private static partial Regex SanRegex();
    
    public static string Format(Position position, Move move)
        => Format(position, move, position.MakeMove(move));

    public static string Format(Position position, Move move, Position nextPosition)
    {
        // take care of castling moves

        switch (move.Type)
        {
            case MoveType.KingSideCastling:
                return "O-O" + GetCheckSuffix(nextPosition.State);
            case MoveType.QueenSideCastling:
                return "O-O-O" + GetCheckSuffix(nextPosition.State);
        }

        // get the piece that is being moved

        var pieceType = position.GetMovingPiece(move).Type;
        
        // create a span in which we'll build the san

        var san = new StringBuilder(9);
        
        // get the piece symbol, capture, target square and suffix

        san.Append(GetSymbol(pieceType));
        san.Append(Disambiguate(position, pieceType, move));
        if (move.IsCapture) san.Append('x');
        san.Append(move.To.ToString());
        san.Append(GetPromotionSuffix(move));
        san.Append(GetCheckSuffix(nextPosition.State));
         
        return san.ToString();
    }

    public static Move Parse(Position position, string san)
    {
        var match = SanRegex().Match(san);
        if (!match.Success)
            throw new FormatException("Invalid SAN");

        var groups = match.Groups;

        // Parse the san so we have a move that is valid

        var move = Parse(position, groups);

        // Verify that the move matches its canonical san presentation

        var canonical = Format(position, move);

        if (!string.Equals(canonical, san, StringComparison.Ordinal))
            throw new FormatException($"Invalid SAN: '{san}', expected '{canonical}'");
        
        return move;
    }
    
    private static Move Parse(Position position, GroupCollection groups)
    {
        if (groups["castleKing"].Success)
            return ParseCastle(position, MoveType.KingSideCastling);

        if (groups["castleQueen"].Success)
            return ParseCastle(position, MoveType.QueenSideCastling);
        
        var pieceGroup = groups["piece"];
        var pieceType = PieceType.Pawn;
        if (pieceGroup.Success)
        {
            pieceType = pieceGroup.ValueSpan[0] switch
            {
                'K' => PieceType.King,
                'Q' => PieceType.Queen,
                'R' => PieceType.Rook,
                'B' => PieceType.Bishop,
                'N' => PieceType.Knight,
                _ => throw new FormatException("Invalid SAN: Invalid piece symbol")
            };
        }
        
        var fileGroup = groups["file"];
        var fromFile = fileGroup.Success ? fileGroup.ValueSpan[0] - 'a' : -1;
        var rankGroup = groups["rank"];
        var fromRank = rankGroup.Success ? rankGroup.ValueSpan[0] - '1' : -1;

        var toSpan = groups["to"].ValueSpan;
        var to = new Square(toSpan[0] - 'a', toSpan[1] - '1');
        var capture = groups["capture"].Success;


        var promotionGroup = groups["promotion"];
        var promotion = promotionGroup.Success
            ? promotionGroup.ValueSpan[0] switch
            {
                'Q' => PieceType.Queen,
                'R' => PieceType.Rook,
                'B' => PieceType.Bishop,
                'N' => PieceType.Knight,
                _ => throw new FormatException("Invalid promotion")
            }
            : PieceType.None;

        Move? result = null;
        
        foreach (var move in MoveGenerator.GetLegalMoves(position, pieceType: pieceType))
        {
            if (move.To != to) continue;
            if (fromRank >= 0 && fromRank != move.From.Rank) continue;
            if (fromFile >= 0 && fromFile != move.From.File) continue;
            if (move.IsCastling || move.IsCapture != capture || move.Promotion != promotion) continue;
            
            if (result is not null)
                throw new FormatException("Invalid SAN: ambiguous move detected");

            result = move;
        }

        return result
            ?? throw new FormatException("Invalid SAN: no legal move");
    }

    private static Move ParseCastle(Position position, MoveType moveType)
    {
        foreach (var move in MoveGenerator.GetLegalMoves(position, pieceType: PieceType.King))
        {
            if (move.Type == moveType)
                return move;
        }

        throw new FormatException("Invalid SAN: not a legal move");
    }
    
    private static string GetSymbol(PieceType type)
        => type switch
        {
            PieceType.Knight => "N",
            PieceType.Bishop => "B",
            PieceType.Rook   => "R",
            PieceType.Queen  => "Q",
            PieceType.King   => "K",
            _ => string.Empty
        };

    private static string GetCheckSuffix(PositionState state)
        => state switch
        {
            PositionState.Checkmate => "#",
            PositionState.InCheck => "+",
            _ => ""
        };

    private static string GetPromotionSuffix(Move move)
        => move.Promotion switch
        {
            PieceType.Bishop => "=B",
            PieceType.Knight => "=N",
            PieceType.Rook   => "=R",
            PieceType.Queen  => "=Q",
            _ => string.Empty
        };
    
    private static string Disambiguate(Position position, PieceType pieceType, Move move)
    {
        if (pieceType == PieceType.King)
            return string.Empty;
    
        if (pieceType == PieceType.Pawn)
            return move.From.File != move.To.File
                ? ((char)('a' + move.From.File)).ToString()
                : string.Empty;
        
        var ambiguous = false;
        var sameFile = false;
        var sameRank = false;
    
        // generate the legal moves of the specified piece type

        foreach (var other in MoveGenerator.GetLegalMoves(position, pieceType: pieceType))
        {
            if (other.To != move.To) continue;
            if (other.From == move.From) continue;
        
            // we have found an ambiguity

            ambiguous = true;
            sameFile |= other.From.File == move.From.File;
            sameRank |= other.From.Rank == move.From.Rank;

            if (sameFile & sameRank)
                break;
        }

        if (!ambiguous)
            return string.Empty;
        
        return (sameFile, sameRank) switch
        {
            (false, _) => $"{ (char)('a' + move.From.File) }",
            (true, true) => move.From.ToString(),
            (true, false) => $"{ (char)('1' + move.From.Rank) }"
        };
    }
}
