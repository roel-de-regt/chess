using Chess.Core;

namespace Chess.Engine.Evaluators;

public readonly struct AdvancedEvaluator : IPositionEvaluator<EvaluationState>
{
    public static EvaluationState Initialize(Position position)
        => PositionEvaluator.Initialize(position);

    public static EvaluationState Update(Position position, EvaluationState state, Move move)
        => PositionEvaluator.Update(position, state, move);

    public static int Evaluate(Position position, EvaluationState state)
    {
        var score = PositionEvaluator.Evaluate(position, state);
        score += MobilityEvaluator.Evaluate(position);
        score += PawnStructureEvaluator.Evaluate(position);
        return score;
    }
}