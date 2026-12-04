using Chess.Core;

namespace Chess.Engine;

public interface IPositionEvaluator<TState>
    where TState : struct
{
    static abstract TState Initialize(Position position);

    static abstract TState Update(
        Position position,
        TState state,
        Move move);

    static abstract int Evaluate(
        Position position,
        TState state);
}