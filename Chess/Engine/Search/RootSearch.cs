using System.Diagnostics;
using System.Threading;
using Chess.Core;
using static Chess.Engine.SearchResult;

namespace Chess.Engine.Search;

internal sealed class RootSearch<TEvaluator, TState>(
    PositionHistory history, AlphaBetaSearch<TEvaluator, TState> search, bool analysis = false)
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    private const int Infinity = int.MaxValue;
    private const int RepetitionThreshold = -900;

    internal SearchResult Search(
        Position position,
        int depth,
        Move preferredMove,
        CancellationToken cancellationToken)
    {
        var statistics = new EngineStatistics();

        var bestMove = Move.None;
        var bestScore = int.MinValue;

        var repetitionMove = Move.None;

        var alpha = -Infinity;
        var beta = Infinity;

        if (history.IsRootRepetition(position))
        {
            using var moves = MoveGenerator
                .GetOrderedLegalMoves(position, preferredMove)
                .GetEnumerator();

            if (moves.MoveNext())
                return new SearchResult(moves.Current, 0, statistics);

            return new SearchResult(
                Move.None,
                position.State == PositionState.Checkmate
                    ? -MateScore
                    : 0,
                statistics);
        }

        var state = TEvaluator.Initialize(position);

        foreach (var move in MoveGenerator.GetOrderedLegalMoves(
                     position, preferredMove))
        {
            var nextPosition = position.MakeMove(move);

            // Keep repetition moves separate from the search.
            if (history.RecordAndCheckRepetition(nextPosition, 1))
            {
                if (repetitionMove.IsNone)
                    repetitionMove = move;

                continue;
            }

            var nextState = TEvaluator.Update(position, state, move);

            var score = -search.Search(
                nextPosition,
                nextState,
                depth - 1,
                1,
                -beta,
                -alpha,
                statistics,
                cancellationToken);

            Debug.WriteLine(
                $"{move.From} {move.To} {score} {alpha}");

            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;

                if (score == MateScore - 1)
                    break;

                alpha = int.Max(alpha, bestScore);
            }
        }

        // Analysis values an available draw at zero. Play keeps its existing draw avoidance.
        if (!repetitionMove.IsNone &&
            (bestMove.IsNone || bestScore < (analysis ? 0 : RepetitionThreshold)))
        {
            return new SearchResult(repetitionMove, 0, statistics);
        }

        if (bestMove.IsNone)
            bestScore = position.State == PositionState.Checkmate
                ? -MateScore
                : 0;

        return new SearchResult(bestMove, bestScore, statistics);
    }
}
