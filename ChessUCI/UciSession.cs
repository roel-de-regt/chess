using System.Diagnostics;
using System.Globalization;
using Chess.Core;
using Chess.Core.Notation;
using Chess.Engine;

namespace ChessUCI;

internal sealed class UciSession<TEvaluator, TState>(string engineName)
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    private Position? _position = Position.Initial;
    private ChessEngine<TEvaluator, TState> _engine = new();
    private CancellationTokenSource? _stop;
    private Task? _search;

    public async Task RunAsync()
    {
        try
        {
            while (await Console.In.ReadLineAsync() is { } line)
            {
                var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length == 0)
                    continue;

                try
                {
                    switch (tokens[0])
                    {
                        case "uci":
                            Console.WriteLine($"id name {engineName}");
                            Console.WriteLine("uciok");
                            break;
                        case "isready":
                            Console.WriteLine("readyok");
                            break;
                        case "ucinewgame":
                            await StopAsync();
                            _position = Position.Initial;
                            _engine = new();
                            break;
                        case "position":
                            await StopAsync();
                            _position = null;
                            _position = ParsePosition(tokens);
                            break;
                        case "go":
                            await StopAsync();
                            var position = _position;
                            if (position is null)
                            {
                                Console.WriteLine("info string Search requires a valid position.");
                                Console.WriteLine("bestmove 0000");
                                break;
                            }

                            var limits = SearchLimits.Parse(tokens, position.SideToMove);
                            _stop = new CancellationTokenSource();
                            var token = _stop.Token;
                            _search = Task.Run(() => Search(position, limits, token));
                            break;
                        case "stop":
                            await StopAsync();
                            break;
                        case "quit":
                            return;
                    }
                }
                catch (Exception exception) when (exception is FormatException or OverflowException)
                {
                    Console.WriteLine($"info string {exception.Message}");
                }
            }
        }
        finally
        {
            await StopAsync();
        }
    }

    private async Task StopAsync()
    {
        if (_stop is null)
            return;

        _stop.Cancel();
        await _search!;
        _stop.Dispose();
        _stop = null;
        _search = null;
    }

    private static Position ParsePosition(string[] tokens)
    {
        var index = tokens.ElementAtOrDefault(1) == "fen" ? 8 : 2;
        var position = tokens.ElementAtOrDefault(1) switch
        {
            "startpos" => Position.Initial,
            "fen" when tokens.Length >= index => Fen.Parse(string.Join(' ', tokens[2..index])),
            _ => throw new FormatException("Expected position startpos or position fen with six FEN fields.")
        };

        if (index == tokens.Length)
            return position;
        if (tokens[index++] != "moves")
            throw new FormatException("Expected moves after the position.");

        for (; index < tokens.Length; index++)
        {
            var move = MoveGenerator.GetLegalMoves(position)
                .FirstOrDefault(candidate => candidate.ToString() == tokens[index]);
            if (move.IsNone)
                throw new FormatException($"Illegal move: {tokens[index]}");
            position = position.MakeMove(move);
        }

        return position;
    }

    private static string FormatMove(Move move) => move.IsNone ? "0000" : move.ToString();

    private void Search(Position position, SearchLimits limits, CancellationToken stop)
    {
        var bestMove = Move.None;
        try
        {
            bestMove = MoveGenerator.GetLegalMoves(position).FirstOrDefault();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
            if (limits.Milliseconds == 0)
                deadline.Cancel();
            else if (limits.Milliseconds is { } milliseconds)
                deadline.CancelAfter(milliseconds);

            var timer = Stopwatch.StartNew();
            long nodes = 0;
            for (var depth = 1; depth <= limits.Depth && !bestMove.IsNone; depth++)
            {
                deadline.Token.ThrowIfCancellationRequested();
                var result = _engine.FindBestMove(position, depth, depth == 1 ? Move.None : bestMove, deadline.Token);
                bestMove = result.BestMove;
                nodes += result.Statistics.Nodes + result.Statistics.QuiescenceNodes;
                var score = result.MateInMoves is { } mate
                    ? FormattableString.Invariant($"mate {mate}")
                    : FormattableString.Invariant($"cp {result.Score}");
                Console.WriteLine(FormattableString.Invariant(
                    $"info depth {depth} score {score} nodes {nodes} time {timer.ElapsedMilliseconds} pv {FormatMove(bestMove)}"));
            }

            if (limits.Infinite)
                stop.WaitHandle.WaitOne();
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested || limits.Milliseconds.HasValue)
        {
            // Use the last completed iteration, or the initial legal move.
        }
        finally
        {
            Console.WriteLine($"bestmove {FormatMove(bestMove)}");
        }
    }
}

internal readonly record struct SearchLimits(int Depth, int? Milliseconds, bool Infinite)
{
    public static SearchLimits Parse(string[] tokens, Side side)
    {
        var values = new Dictionary<string, int>();
        var infinite = false;
        for (var index = 1; index < tokens.Length; index++)
        {
            var option = tokens[index];
            if (option == "infinite")
            {
                infinite = true;
                continue;
            }

            if (option is not ("depth" or "movetime" or "wtime" or "btime" or "winc" or "binc" or "movestogo"))
                throw new FormatException($"Unsupported go option: {option}");
            if (++index == tokens.Length ||
                !int.TryParse(tokens[index], NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
                ((option is "depth" or "movestogo") && value == 0))
            {
                throw new FormatException($"Invalid value for go {option}.");
            }

            values[option] = value;
        }

        int? milliseconds = null;
        if (!infinite)
        {
            if (values.TryGetValue("movetime", out var moveTime))
                milliseconds = moveTime;
            else if (values.TryGetValue(side == Side.White ? "wtime" : "btime", out var remaining))
            {
                var increment = values.GetValueOrDefault(side == Side.White ? "winc" : "binc");
                var moves = values.GetValueOrDefault("movestogo", 30);
                var spendable = remaining - Math.Min(50, remaining / 20);
                milliseconds = (int)Math.Min(spendable, spendable / moves + increment * 0.75);
            }
        }

        var defaultDepth = infinite || milliseconds.HasValue ? byte.MaxValue : 8;
        var depth = Math.Min(byte.MaxValue, values.GetValueOrDefault("depth", defaultDepth));
        return new SearchLimits(depth, milliseconds, infinite);
    }
}
