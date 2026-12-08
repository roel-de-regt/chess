using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Chess.Games.Notation;

public static class Pgn
{
    public static TimeControl ParseTimeControl(string value)
        => PgnClock.ParseTimeControl(value);

    public static Game Parse(string pgn)
    {
        using var reader = new StringReader(pgn);
        return new PgnReader(reader).ReadGame()
            ?? throw new FormatException("Expected a PGN game.");
    }

    public static IEnumerable<Game> Parse(TextReader reader)
    {
        var parser = new PgnReader(reader);
        while (parser.ReadGame() is { } game)
            yield return game;
    }

    public static string Format(Game game)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
        Format(writer, game);
        return writer.ToString();
    }

    public static void Format(TextWriter writer, Game game)
        => new PgnWriter(writer).WriteGame(game);
}
