using System;
using Chess.Games;

namespace ChessApp;

internal readonly record struct EvaluationBar(double WhiteFraction, bool WhiteOnTop, string? Label)
{
    private const double CentipawnScale = 0.0055;

    public static EvaluationBar Create(PositionEvaluation? evaluation, bool flipped)
    {
        if (evaluation is not { } value)
            return new(0.5, flipped, null);

        var score = value.Centipawns;
        if (value.MateInMoves is int mate)
            return new(score > 0 ? 1 : 0, flipped, $"{(score < 0 ? "−" : "+")}M{Math.Abs(mate)}");

        return new(1 / (1 + Math.Exp(-CentipawnScale * score)), flipped, null);
    }
}
