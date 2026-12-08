using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Chess.Core;
using Chess.Core.Notation;

namespace Chess.Games.Notation;

public sealed class PgnWriter
{
    private const int MovetextLineLength = 79;

    private static readonly string[] Roster = ["Event", "Site", "Date", "Round", "White", "Black", "Result"];
    private static readonly string InitialFen = Fen.Format(Position.Initial);

    private readonly TextWriter _writer;
    private int _column;
    private bool _afterOpenVariation;

    public PgnWriter(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _writer = writer;
    }

    public void WriteGame(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        var result = game.Result switch
        {
            GameResult.Unfinished => "*",
            GameResult.WhiteWins or GameResult.BlackLoosesOnTime => "1-0",
            GameResult.BlackWins or GameResult.WhiteLoosesOnTime => "0-1",
            GameResult.Draw => "1/2-1/2",
            _ => throw new ArgumentOutOfRangeException(nameof(game), "Invalid game result.")
        };

        WriteTags(game, result);
        _writer.WriteLine();
        _column = 0;
        _afterOpenVariation = false;

        foreach (var comment in game.Comments)
            WriteComment(comment);

        if (game.InitialPosition.ClockState is { } initialClock)
            WriteComment(PgnClock.FormatClockState(game.InitialPosition, initialClock));

        if (game.InitialPosition.Continuation is { } first)
            WriteMoves(first);

        WriteMovetext(result);
        _writer.WriteLine();
        _writer.WriteLine();
    }

    private void WriteTags(Game game, string result)
    {
        var tags = new Dictionary<string, string>(game.Tags, StringComparer.Ordinal);
        tags["Result"] = result;
        if (game.Result is GameResult.WhiteLoosesOnTime or GameResult.BlackLoosesOnTime)
            tags["Termination"] = "time forfeit";
        else if (game.Result != GameResult.Draw &&
            string.Equals(tags.GetValueOrDefault("Termination"), "time forfeit", StringComparison.OrdinalIgnoreCase))
            tags.Remove("Termination");
        if (game.TimeControl.Mode != TimeControlMode.Unknown || game.TimeControl.Periods.Count != 0 ||
            tags.ContainsKey(PgnClock.TimeControlTag))
            tags[PgnClock.TimeControlTag] = PgnClock.FormatTimeControl(game.TimeControl);

        var fen = Fen.Format(game.InitialPosition.Position);
        if (fen != InitialFen || tags.ContainsKey("FEN") || tags.GetValueOrDefault("SetUp") == "1")
        {
            tags["SetUp"] = "1";
            tags["FEN"] = fen;
        }

        foreach (var name in Roster)
        {
            if (tags.Remove(name, out var value))
                WriteTag(name, value);
            else
                WriteTag(name, name == "Date" ? "????.??.??" : "?");
        }

        foreach (var (name, value) in tags.OrderBy(tag => tag.Key, StringComparer.Ordinal))
            WriteTag(name, value);
    }

    private void WriteTag(string name, string value)
    {
        if (name.Length == 0 || !char.IsAsciiLetter(name[0]) ||
            name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new FormatException($"Invalid PGN tag name '{name}'.");

        if (value.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new FormatException($"PGN tag '{name}' contains a line break.");

        var escaped = value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        _writer.WriteLine($"[{name} \"{escaped}\"]");
    }

    private void WriteMoves(GameMove first)
    {
        var pendingVariations = new Stack<(GameMove Parent, int NextAlternative)>();
        GameMove? move = first;
        var startOfLine = true;

        while (move is not null || pendingVariations.Count > 0)
        {
            if (move is null)
            {
                WriteMovetext(")");
                var (parent, nextAlternative) = pendingVariations.Pop();
                if (StartVariation(parent, nextAlternative, pendingVariations) is { } alternative)
                {
                    move = alternative;
                    startOfLine = true;
                }
                else
                {
                    move = parent.To.Continuation;
                    startOfLine = true;
                }

                continue;
            }

            var position = move.From.Position;
            var white = position.SideToMove == Side.White;
            var san = San.Format(position, move.Move, move.To.Position);
            if (white || startOfLine)
            {
                var number = position.MoveNumber.ToString(CultureInfo.InvariantCulture);
                WriteMovetext(white ? $"{number}. {san}" : $"{number}... {san}");
            }
            else
            {
                WriteMovetext(san);
            }

            foreach (var annotation in move.Annotations)
            {
                if (annotation is < 0 or > 255)
                    throw new FormatException($"Invalid PGN annotation '{annotation}'.");
                WriteMovetext("$" + annotation.ToString(CultureInfo.InvariantCulture));
            }

            foreach (var comment in move.Comments)
                WriteComment(comment);

            if (move.To.ClockState is { } clock)
                WriteComment(PgnClock.FormatClockState(move.To, clock));

            // The first move of a variation shares its source with other alternatives.
            if (ReferenceEquals(move, move.From.Continuation) &&
                StartVariation(move, 0, pendingVariations) is { } branch)
            {
                move = branch;
                startOfLine = true;
                continue;
            }

            startOfLine = move.Annotations.Count != 0 || move.Comments.Count != 0 || move.To.ClockState is not null;
            move = move.To.Continuation;
        }
    }

    private GameMove? StartVariation(GameMove parent, int index, Stack<(GameMove Parent, int NextAlternative)> pending)
    {
        var alternatives = parent.From.Alternatives;
        if (index >= alternatives.Count)
            return null;

        pending.Push((parent, index + 1));
        WriteMovetext("(");
        return alternatives[index];
    }

    private void WriteComment(string comment)
    {
        if (!comment.Contains('}'))
        {
            WriteMovetext("{" + comment + "}");
            return;
        }

        if (comment.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new FormatException("A PGN comment containing '}' must fit on one line.");

        WriteMovetext(";" + comment);
        _writer.WriteLine();
        _column = 0;
    }

    private void WriteMovetext(string text)
    {
        var span = text.AsSpan();
        var lineBreak = span.IndexOfAny('\r', '\n');
        var firstLineLength = lineBreak < 0 ? text.Length : lineBreak;
        var needsSpace = _column != 0 && !_afterOpenVariation && text != ")";

        if (_column != 0 && _column + firstLineLength + (needsSpace ? 1 : 0) > MovetextLineLength)
        {
            _writer.WriteLine();
            _column = 0;
        }
        else if (needsSpace)
        {
            _writer.Write(' ');
            _column++;
        }

        _writer.Write(text);
        _column = lineBreak < 0 ? _column + text.Length : text.Length - span.LastIndexOfAny('\r', '\n') - 1;
        _afterOpenVariation = text == "(";
    }
}
