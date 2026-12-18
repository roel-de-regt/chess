using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chess.Core;
using Chess.Games;
using Chess.Games.Notation;

namespace ChessApp;

internal sealed record GamePreferences(string PgnTimeControl, Side HumanSide, bool ShowGameNotation = false,
    string? OpeningBookPath = null, int MaxBookPly = 16, int MoveAnimationMs = 175,
    bool ShowEvaluationBar = false)
{
    internal const string Human15Computer5 = "human15-computer5";

    internal static readonly GamePreferences Default = new("-", Side.White);

    internal static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MyChess", "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter<Side>(allowIntegerValues: false) }
    };

    internal static GamePreferences Load(string path)
    {
        try
        {
            var preferences = JsonSerializer.Deserialize<GamePreferences>(File.ReadAllText(path), JsonOptions);
            if (preferences is not { PgnTimeControl: { } pgn })
                return Default;

            ParseTimeControl(pgn);
            return preferences;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or FormatException)
        {
            return Default;
        }
    }

    internal Game CreateGame()
    {
        var game = new Game { TimeControl = ParseTimeControl(PgnTimeControl) };
        if (PgnTimeControl == Human15Computer5)
        {
            var humanTime = TimeSpan.FromMinutes(15);
            var computerTime = TimeSpan.FromMinutes(5);
            game.InitialPosition.ClockState = HumanSide == Side.White
                ? new ClockState(humanTime, computerTime)
                : new ClockState(computerTime, humanTime);
        }

        return game;
    }

    // PGN's TimeControl tag describes a shared control. The initial clock
    // snapshot stores the per-color starting times and survives a PGN round trip.
    private static TimeControl ParseTimeControl(string preset)
        => Pgn.ParseTimeControl(preset == Human15Computer5 ? "300" : preset);

    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
