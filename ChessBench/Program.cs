using ChessBench;

Console.WriteLine("Running performance benchmark");
var benchmark = new SpeedBenchmark();
benchmark.WarmUp();
benchmark.Run();