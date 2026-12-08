using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Games;

namespace ChessApp.Controls;

internal sealed class GameNotationLayout
{
    internal abstract record Block(int Depth);
    internal sealed record MainRow(int Number, GameMove? White, GameMove? Black) : Block(0);
    internal sealed record Variation(int Level, IReadOnlyList<VariationMove> Moves) : Block(Level);
    internal sealed record Comment(int Level, string Text) : Block(Level);
    internal sealed record VariationMove(GameMove Move, string Prefix);

    private readonly ConditionalWeakTable<GameMove, string> _san = new();

    public string MoveText(GameMove move)
    {
        var san = _san.GetValue(move, m => San.Format(m.From.Position, m.Move, m.To.Position));
        foreach (var annotation in move.Annotations)
        {
            san += annotation switch
            {
                1 => "!",
                2 => "?",
                3 => "!!",
                4 => "??",
                5 => "!?",
                6 => "?!",
                _ => $" ${annotation}"
            };
        }

        return san;
    }

    internal static char? CaptureSymbol(GameMove move)
    {
        if (!move.Move.IsCapture)
            return null;

        var square = move.Move.IsEnPassant
            ? new Square(move.Move.To.File, move.Move.From.Rank)
            : move.Move.To;

        return move.From.Position[square] switch
        {
            Piece.WhiteKing => '♚',
            Piece.WhiteQueen => '♛',
            Piece.WhiteRook => '♜',
            Piece.WhiteBishop => '♝',
            Piece.WhiteKnight => '♞',
            Piece.WhitePawn => '♟',
            Piece.BlackKing => '♔',
            Piece.BlackQueen => '♕',
            Piece.BlackRook => '♖',
            Piece.BlackBishop => '♗',
            Piece.BlackKnight => '♘',
            Piece.BlackPawn => '♙',
            _ => null
        };
    }

    public static IEnumerable<Block> Read(Game game)
    {
        foreach (var comment in game.Comments)
            yield return new Comment(0, comment);

        GameMove? white = null;
        List<VariationMove> variation = [];
        var variationDepth = 0;

        foreach (var (move, depth, startsVariation) in ReadMoves(game))
        {
            var position = move.From.Position;
            var isWhite = position.SideToMove == Side.White;
            if (white is not null && (depth != 0 || isWhite))
            {
                yield return new MainRow(white.From.Position.MoveNumber, white, null);
                white = null;
            }

            if (variation.Count != 0 && (depth != variationDepth || startsVariation))
            {
                yield return new Variation(variationDepth, variation);
                variation = [];
            }

            if (depth == 0)
            {
                if (isWhite)
                    white = move;
                else
                {
                    yield return new MainRow(position.MoveNumber, white, move);
                    white = null;
                }
            }
            else
            {
                var prefix = isWhite ? $"{position.MoveNumber}. " :
                    variation.Count == 0 ? $"{position.MoveNumber}... " : "";
                variation.Add(new VariationMove(move, prefix));
                variationDepth = depth;
            }

            if (move.Comments.Count == 0) continue;

            if (white is not null)
            {
                yield return new MainRow(position.MoveNumber, white, null);
                white = null;
            }

            if (variation.Count != 0)
            {
                yield return new Variation(variationDepth, variation);
                variation = [];
            }

            foreach (var comment in move.Comments)
                yield return new Comment(depth, comment);
        }

        if (white is not null)
            yield return new MainRow(white.From.Position.MoveNumber, white, null);
        if (variation.Count != 0)
            yield return new Variation(variationDepth, variation);
    }

    private static IEnumerable<(GameMove Move, int Depth, bool StartsVariation)> ReadMoves(Game game)
    {
        var pending = new Stack<(GameMove Move, int Depth, bool StartsVariation)>();
        if (game.InitialPosition.Continuation is { } first)
            pending.Push((first, 0, false));

        while (pending.TryPop(out var entry))
        {
            yield return entry;
            var (move, depth, startsVariation) = entry;
            if (move.To.Continuation is { } next)
                pending.Push((next, depth, false));

            if (startsVariation) continue;

            var alternatives = move.From.Alternatives;
            for (var i = alternatives.Count - 1; i >= 0; i--)
                pending.Push((alternatives[i], depth + 1, true));
        }
    }
}
