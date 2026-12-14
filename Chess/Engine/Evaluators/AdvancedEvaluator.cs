using Chess.Core;

namespace Chess.Engine.Evaluators;

public readonly struct AdvancedEvaluator : IPositionEvaluator<EvaluationState>
{
    public static EvaluationState Initialize(Position position)
        => StandardEvaluator.Initialize(position);

    public static EvaluationState Update(Position position, EvaluationState state, Move move)
        => StandardEvaluator.Update(position, state, move);

    public static int Evaluate(Position position, EvaluationState state)
        => StandardEvaluator.Evaluate(position, state) + PawnStructureEvaluator.Evaluate(position);
}
