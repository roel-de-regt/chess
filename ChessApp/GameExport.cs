using System.IO;
using System.Threading.Tasks;
using Chess.Games;
using Chess.Games.Notation;

namespace ChessApp;

internal static class GameExport
{
    internal static string ClipboardText(Game game) => Pgn.Format(game);

    internal static async Task WriteAsync(Game game, Stream stream)
    {
        var pgn = ClipboardText(game);
        if (stream.CanSeek)
            stream.SetLength(0);

        await using var writer = new StreamWriter(stream, leaveOpen: true);
        await writer.WriteAsync(pgn);
    }
}
