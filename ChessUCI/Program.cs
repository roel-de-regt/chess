using Chess.Engine.Evaluators;
using ChessUCI;

switch (args)
{
    case ["--advanced"]:
        await new UciSession<AdvancedEvaluator, EvaluationState>("ChessUCI Advanced").RunAsync();
        return 0;
    default:
        await new UciSession<StandardEvaluator, EvaluationState>("ChessUCI Standard").RunAsync();
        return 0;
}
