using Chess.Books;
using Chess.Core.Notation;
using Chess.Games;
using Chess.Core;
using Chess.Engine;
using Chess.Engine.Evaluators;
using ChessBench;

if (args is ["book", var path, ..] && args.Length is 2 or 3)
{
    var position = args.Length == 3 ? Fen.Parse(args[2]) : Position.Initial;
    using var book = new OpeningBook(path);
    var candidates = book.GetCandidates(new Game(position).InitialPosition);
    Console.WriteLine($"Polyglot 0x{PolyglotHash.Compute(position):X16}");
    if (candidates.Count == 0)
        Console.WriteLine("Book unavailable or no legal positive-weight moves.");
    var total = candidates.Sum(candidate => candidate.Weight);
    foreach (var candidate in candidates.OrderByDescending(c => c.Weight))
        Console.WriteLine($"{candidate.Move} {candidate.Weight} {(double)candidate.Weight / total:P3}");
    return;
}

Console.WriteLine("Running performance benchmark");
var benchmark = new SpeedBenchmark();
benchmark.WarmUp();
benchmark.Run();
var gameBenchmark = new GameBenchmark();
gameBenchmark.Run();
Console.WriteLine("Run 2");
gameBenchmark.Run();

// var position = Position.Initial;
// var move = new Move(new Square(4, 1), new Square(4, 3), MoveType.DoublePush);
// position = position.MakeMove(move);
//
// var engine = new ChessEngine<PositionalEvaluator, PositionalState>();
// for (var depth = 1; depth < 7; depth++)
// {
//     var result = engine.FindBestMove(position, depth);
//     Console.WriteLine($"{depth} {result.Score} {result.Nodes} {result.BestMove!.Value.From} {result.BestMove.Value.To}");
// }