using System;
using Chess.Core;
using Chess.Extensions;

namespace Chess.Engine.Evaluators;

public readonly struct MaterialEvaluator : IPositionEvaluator
{
    private static ReadOnlySpan<int> Weights => [0, -900, -500, -330, -320, -100, 100, 320, 330, 500, 900, 0];
    
    public static int Evaluate(Position position)
    {
        // get the board material balance
        
        Span<int> counts = stackalloc int[12];
        position.Board.CountMaterial(counts);

        var evaluation = 0;
        for (var i = 0; i < 12; i++)
        {
            evaluation += counts[i] * Weights[i];
        }

        return position.SideToMove.IsWhite ? evaluation : -evaluation;
    }
}