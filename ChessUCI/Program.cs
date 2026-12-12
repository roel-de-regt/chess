using Chess.Engine.Evaluators;
using ChessUCI;

switch (args)
{
    case [] or ["--positional"]:
        await new UciSession<PositionalEvaluator, PositionalState>("ChessUCI Positional").RunAsync();
        return 0;
    case ["--material"]:
        await new UciSession<MaterialEvaluator, MaterialState>("ChessUCI Material").RunAsync();
        return 0;
    default:
        Console.Error.WriteLine("Usage: ChessUCI [--positional | --material]");
        return 2;
}
