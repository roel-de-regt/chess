# Polyglot opening books

Five CC0 Rapid books cover target ratings of 1100, 1400, 1600, 1900 and 2100. These describe the repertoire, not engine strength. Books are disabled by default. You can also place an external Polyglot file in the application’s `Books/` directory or configure an absolute path. In **New Game**, select an opening book and a maximum depth in half-moves (default 16). Choose **Disabled** to play without a book. The list refreshes from the application's `Books/` directory every time the dialog opens. **Start Game** applies and saves the settings. **Cancel** leaves them unchanged.

The app stores these preferences in MyChess/settings.json under the platform's local application data directory. For example,

```json
{
  "PgnTimeControl": "-",
  "HumanSide": "White",
  "OpeningBookPath": "Books/Lichess-Rapid-1600.bin",
  "MaxBookPly": 16
}
```

Paths are absolute or relative to the application directory. Omit the path or set it to null to disable books. Depth counts individual moves from the game's initial position, including when starting from FEN. A nonpositive depth disables lookup. The controller API is `controller.OpeningBook.Configure(path, maxPly)`. Configuration applies to the next lookup. UCI, search and normal benchmarks do not consult books.

## Comparing repertoires

See the [move probabilities for all five bundled books](LichessRapid.md). To inspect a different position, run these commands from the repository root. You can substitute an external file path. The optional second argument after the path is a quoted orthodox FEN.

```sh
dotnet build ChessApp -c Release
dotnet run -c Release --project ChessBench -- book ChessApp/bin/Release/net11.0/Books/Lichess-Rapid-1600.bin
dotnet run -c Release --project ChessBench -- book ChessApp/bin/Release/net11.0/Books/Lichess-Rapid-1600.bin "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 1"
```

Output gives the Polyglot key followed by coordinate moves, combined positive weights and selection percentages. Only legal moves participate. The reader expects sorted, immutable 16-byte entries. Disable the book before replacing it. A missing file, invalid length or lack of usable moves falls back to search. Sorting is assumed to avoid scanning large files.

`GameMove.Origin` records the latest play of that move in memory. Navigation preserves it. PGN imports have unknown origin and never require a book. Use `GetCandidates(gamePosition)` for current availability. Only untagged games and games tagged with the Standard variant are eligible. Mark Chess960 games with the Variant tag.

## Distribution

The [book manifest](../ChessApp/OpeningBooks/README.md) records the release, original filenames, rating filters and rights. Build and publish include the extracted files, original JSON metadata, upstream checksums and CC0 text under `Books/`. MSBuild tracks each approved ZIP independently. An archive must contain a single matching `.bin` at its root. Only add an explicit `OpeningBookArchive` item after documenting permission. Use a fresh publish destination to keep personal files out of distributions.
