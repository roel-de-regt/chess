using Chess.Core;
using Chess.Engine;
using Chess.Engine.Evaluators;
using ChessBench;

Console.WriteLine("Running performance benchmark");
var benchmark = new SpeedBenchmark();
benchmark.WarmUp();
benchmark.Run();
// var gameBenchmark = new GameBenchmark();
// gameBenchmark.Run();
// Console.WriteLine("Run 2");
// gameBenchmark.Run();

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