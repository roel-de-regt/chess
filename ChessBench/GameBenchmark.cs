using System.Diagnostics;
using System.Runtime.InteropServices;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;
using Chess.Engine.Evaluators;
using Chess.Extensions;
using Chess.Games;
using Chess.Games.Notation;

namespace ChessBench;

public class GameBenchmark
{
    private static string PgnGame = """
                                [Event "?"]
                                [Site "?"]
                                [Date "????.??.??"]
                                [Round "?"]
                                [White "Engine 3.4.1 depth 6"]
                                [Black "Stockfish Level 2"]
                                [Result "1-0"]
                                
                                1. Nc3 Nc6 2. e4 Nf6 3. d4 Nxd4 4. Qxd4 e6 5. e5 Nh5 6. g4 Nf6 7. exf6 a6
                                8. fxg7 Rg8 9. gxf8=N Rb8 10. Nxh7 c6 11. Nf6+ Qxf6 12. Qxf6 Rxg4 13. Bf4 d6
                                14. Bxd6 e5 15. Qe7# 1-0
                                """;

    private readonly Game _game;
    
    public GameBenchmark()
    {
        _game = Pgn.Parse(PgnGame);
    }

    public void Run()
    {
        Console.WriteLine("Running game benchmark");
        var engine = new ChessEngine<PositionalEvaluator, PositionalState>();
        // engine.OnSearchProgress += (depth, statistics) =>
        // {
        //     Console.WriteLine($"    {statistics.Nodes} nodes, {statistics.QuiescenceNodes} quiescence nodes, {statistics.MaxPly} ply");
        // };

        var position = _game.InitialPosition;
        var history = new List<ulong> { position.Position.Hash };
        var total = TimeSpan.Zero;
        //while (position.Continuation?.To.Continuation is not null)
        //    position = position.Continuation.To;

        while (position.Continuation is { } continuation)
        {
            if (position.Position.SideToMove.IsWhite)
            {
                total += RunBenchmark(engine, position.Position, CollectionsMarshal.AsSpan(history));
            }

            position = continuation.To;
            history.Add(position.Position.Hash);
        }
        Console.WriteLine($"Thought for {total.TotalSeconds} sec.");
    }

    private TimeSpan RunBenchmark(IChessEngine engine, Position position, ReadOnlySpan<ulong> history)
    {
         var start = Stopwatch.GetTimestamp();
        var result = engine.FindBestMove(position, history, 6);
        var elapsed = Stopwatch.GetElapsedTime(start);

        var stat = result.Statistics;
        Console.WriteLine($"{position.MoveNumber}: {San.Format(position, result.BestMove)} {stat.Nodes} nodes, {stat.QuiescenceNodes} quiescence nodes, {stat.MaxPly} ply, {elapsed.TotalMilliseconds} ms");
        return elapsed;
    }
}