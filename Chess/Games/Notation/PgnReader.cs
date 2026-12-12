using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Chess.Core;
using Chess.Core.Notation;

namespace Chess.Games.Notation;

public sealed class PgnReader
{
    private readonly PgnTokenizer _tokenizer;

    public PgnReader(TextReader reader)
    {
        _tokenizer = new PgnTokenizer(reader);
    }

    public Game? ReadGame()
    {
        var comments = new List<string>();
        ReadComments(comments);
        var start = _tokenizer.Peek();
        if (start.Type == PgnTokenType.EndOfInput)
            return null;

        var tags = new Dictionary<string, PgnToken>(StringComparer.Ordinal);
        while (_tokenizer.Peek().Type == PgnTokenType.OpenBracket)
        {
            _tokenizer.Read();
            var name = Expect(PgnTokenType.Symbol, comments);
            var value = Expect(PgnTokenType.String, comments);
            Expect(PgnTokenType.CloseBracket, comments);
            if (!tags.TryAdd(name.Value!, value))
                throw Error(name, $"Duplicate PGN tag '{name.Value}'");
            ReadComments(comments);
        }

        var game = new Game(ReadInitialPosition(tags))
        {
            TimeControl = ReadTimeControl(tags)
        };
        foreach (var (name, value) in tags)
            game.Tags.Add(name, value.Value!);
        foreach (var comment in comments)
            AddComment(game.Comments, comment, game.InitialPosition);

        var gameResult = ReadMoves(game);
        if (tags.TryGetValue("Result", out var result) && ParseResult(result) != gameResult)
            throw Error(result, "Result tag does not match the movetext result");

        if (tags.TryGetValue("Termination", out var termination) &&
            string.Equals(termination.Value, "time forfeit", StringComparison.OrdinalIgnoreCase))
        {
            gameResult = gameResult switch
            {
                GameResult.WhiteWins => GameResult.BlackLoosesOnTime,
                GameResult.BlackWins => GameResult.WhiteLoosesOnTime,
                _ => gameResult
            };
        }

        game.SetResult(gameResult);
        return game;
    }

    private GameResult ReadMoves(Game game)
    {
        var position = game.InitialPosition;
        GameMove? lastMove = null;
        var variations = new Stack<GameMove>();
        var variationComments = new List<string>();

        while (true)
        {
            var token = _tokenizer.Read();
            switch (token.Type)
            {
                case PgnTokenType.Integer:
                    if (!int.TryParse(token.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ||
                        number != position.Position.MoveNumber)
                        throw Error(token, $"Expected move number {position.Position.MoveNumber}");
                    while (_tokenizer.Peek().Type == PgnTokenType.Period)
                        _tokenizer.Read();
                    break;

                case PgnTokenType.Symbol:
                    var move = ParseMove(position.Position, token);
                    lastMove = lastMove is null && variations.Count != 0
                        ? position.AddAlternative(move)
                        : position.AddContinuation(move);
                    foreach (var comment in variationComments)
                        AddComment(lastMove.Comments, comment, lastMove.To);
                    variationComments.Clear();
                    position = lastMove.To;
                    break;

                case PgnTokenType.OpenVariation:
                    if (lastMove is null)
                        throw Error(token, "Expected a move before the variation");
                    variations.Push(lastMove);
                    position = lastMove.From;
                    lastMove = null;
                    break;

                case PgnTokenType.CloseVariation:
                    if (variations.Count == 0)
                        throw Error(token, "Unexpected variation close");
                    if (lastMove is null)
                        throw Error(token, "Expected a move in the variation");
                    lastMove = variations.Pop();
                    position = lastMove.To;
                    break;

                case PgnTokenType.Comment:
                    var comments = lastMove?.Comments ??
                        (variations.Count == 0 ? game.Comments : variationComments);
                    AddComment(comments, token.Value!, lastMove?.To ??
                        (variations.Count == 0 ? game.InitialPosition : null));
                    break;

                case PgnTokenType.Annotation:
                    if (lastMove is null)
                        throw Error(token, "Expected a move before the annotation");
                    lastMove.Annotations.Add(ParseAnnotation(token));
                    break;

                case PgnTokenType.Result:
                    if (variations.Count != 0)
                        throw Error(token, "Expected ')' before the game result");
                    return ParseResult(token);

                case PgnTokenType.EndOfInput:
                case PgnTokenType.OpenBracket:
                    throw Error(token, variations.Count == 0
                        ? "Expected a game result"
                        : "Expected ')' to close the variation");

                default:
                    throw Error(token, $"Unexpected {token.Type} in movetext");
            }
        }
    }

    private static void AddComment(List<string> comments, string comment, GamePosition? position)
    {
        if (position is null)
        {
            comments.Add(comment);
            return;
        }

        var remaining = PgnClock.ReadComment(comment, position);
        if (remaining.Length != 0 || comment.Length == 0)
            comments.Add(remaining);
    }

    private static TimeControl ReadTimeControl(Dictionary<string, PgnToken> tags)
    {
        if (!tags.TryGetValue(PgnClock.TimeControlTag, out var token))
            return new TimeControl { Mode = TimeControlMode.Unknown };

        try
        {
            return PgnClock.ParseTimeControl(token.Value!);
        }
        catch (FormatException ex)
        {
            throw Error(token, $"Invalid TimeControl '{token.Value}' ({ex.Message})", ex);
        }
    }

    private void ReadComments(List<string> comments)
    {
        while (_tokenizer.Peek().Type == PgnTokenType.Comment)
            comments.Add(_tokenizer.Read().Value!);
    }

    private PgnToken Expect(PgnTokenType type, List<string> comments)
    {
        ReadComments(comments);
        var token = _tokenizer.Read();
        if (token.Type != type)
            throw Error(token, $"Expected {type}, found {token.Type}");
        return token;
    }

    private static Position ReadInitialPosition(Dictionary<string, PgnToken> tags)
    {
        var hasFen = tags.TryGetValue("FEN", out var fen);
        if (tags.TryGetValue("SetUp", out var setup))
        {
            if (setup.Value is not ("0" or "1"))
                throw Error(setup, "SetUp must be '0' or '1'");
            if (setup.Value == "1" && !hasFen)
                throw Error(setup, "SetUp '1' requires a FEN tag");
            if (setup.Value == "0" && hasFen)
                throw Error(setup, "SetUp '0' conflicts with the FEN tag");
        }

        if (!hasFen)
            return Position.Initial;

        try
        {
            return Fen.Parse(fen.Value!);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw Error(fen, $"Invalid FEN '{fen.Value}'", ex);
        }
    }

    private static Move ParseMove(Position position, PgnToken token)
    {
        try
        {
            return San.Parse(position, token.Value!);
        }
        catch (FormatException ex)
        {
            throw Error(token, $"Invalid move '{token.Value}' ({ex.Message})", ex);
        }
    }

    private static int ParseAnnotation(PgnToken token)
        => token.Value switch
        {
            "!" => 1,
            "?" => 2,
            "!!" => 3,
            "??" => 4,
            "!?" => 5,
            "?!" => 6,
            { } value when value[0] == '$' &&
                byte.TryParse(value.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                => number,
            _ => throw Error(token, $"Invalid annotation '{token.Value}'")
        };

    private static GameResult ParseResult(PgnToken token)
        => token.Value switch
        {
            "*" => GameResult.Unfinished,
            "1-0" => GameResult.WhiteWins,
            "0-1" => GameResult.BlackWins,
            "1/2-1/2" => GameResult.Draw,
            _ => throw Error(token, $"Invalid game result '{token.Value}'")
        };

    private static FormatException Error(PgnToken token, string message, Exception? inner = null)
        => new($"{message} at line {token.Line}, column {token.Column}.", inner);
}
