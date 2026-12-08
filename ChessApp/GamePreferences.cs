using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Chess.Core;
using Chess.Games.Notation;

namespace ChessApp;

internal sealed record GamePreferences(string PgnTimeControl, Side HumanSide, bool ShowGameNotation = false)
{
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

            Pgn.ParseTimeControl(pgn);
            return preferences;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or FormatException)
        {
            return Default;
        }
    }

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
