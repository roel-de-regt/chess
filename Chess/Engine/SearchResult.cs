using System;
using Chess.Core;

namespace Chess.Engine;

public readonly record struct SearchResult(Move BestMove, int Score, EngineStatistics Statistics)
{
    internal const int MateScore = 100_000;
    internal const int MateThreshold = MateScore - 1000;

    public int? MateInMoves
    {
        get
        {
            var magnitude = Math.Abs((long)Score);
            return magnitude is >= MateThreshold and <= MateScore
                ? Math.Sign(Score) * (int)((MateScore - magnitude + 1) / 2)
                : null;
        }
    }
}
