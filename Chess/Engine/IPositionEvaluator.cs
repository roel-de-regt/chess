using Chess.Core;

namespace Chess.Engine;

public interface IPositionEvaluator
{
    static abstract int Evaluate(Position position);
}