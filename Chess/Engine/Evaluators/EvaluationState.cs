using System;

namespace Chess.Engine.Evaluators;

public readonly record struct EvaluationState(int Middlegame, int Endgame, int Phase)
{
    public int Score
    {
        get
        {
            var phase = Math.Min(Phase, 24);

            return (Middlegame * phase +
                    Endgame * (24 - phase)) / 24;
        }
    }
}
