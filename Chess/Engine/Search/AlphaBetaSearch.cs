using System;
using System.Threading;
using Chess.Core;
using static Chess.Engine.SearchResult;

namespace Chess.Engine.Search;

internal sealed class AlphaBetaSearch<TEvaluator, TState>(PositionHistory history, SearchCache cache, bool analysis = false)
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    private const int Infinity = int.MaxValue;

    internal int Search(
        Position position,
        TState state,
        int depth,
        int ply,
        int alpha,
        int beta,
        EngineStatistics statistics,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        statistics.Nodes++;

        switch (position.State)
        {
            case PositionState.Checkmate:
                return -MateScore + ply;

            case PositionState.Stalemate:
                return 0;
        }

        if (depth == 0)
            return Quiescence(
                position, state, ply, alpha, beta,
                statistics, cancellationToken);

        if ((analysis && AnalysisDraw.Applies(position)) || history.RecordAndCheckRepetition(position, ply))
            return 0;

        var originalAlpha = alpha;

        if (cache.TryProbe(
                position, depth, ply, alpha, beta,
                out var preferredMove,
                out var cachedScore))
        {
            return cachedScore;
        }

        var bestMove = Move.None;
        var bestScore = -Infinity;

        foreach (var move in MoveGenerator.GetOrderedLegalMoves(position, preferredMove))
        {
            var nextState = TEvaluator.Update(position, state, move);
            var nextPosition = position.MakeMove(move);

            var score = -Search(
                nextPosition,
                nextState,
                depth - 1,
                ply + 1,
                -beta,
                -alpha,
                statistics,
                cancellationToken);

            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;
            }

            alpha = Math.Max(alpha, bestScore);

            if (alpha >= beta)
                break;
        }

        cache.Store(
            position, depth, ply,
            originalAlpha, beta,
            bestScore, bestMove);

        return bestScore;
    }

    internal int Quiescence(
        Position position,
        TState state,
        int ply,
        int alpha,
        int beta,
        EngineStatistics statistics,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        statistics.QuiescenceNodes++;

        if (ply > statistics.MaxPly)
            statistics.MaxPly = ply;

        var positionState = position.State;

        if (positionState == PositionState.Checkmate)
            return -MateScore + ply;

        if (positionState == PositionState.Stalemate || (analysis && AnalysisDraw.Applies(position)) ||
            history.RecordAndCheckRepetition(position, ply))
            return 0;

        var originalAlpha = alpha;

        if (cache.TryProbe(
                position, 0, ply, alpha, beta,
                out var preferredMove,
                out var cachedScore))
        {
            return cachedScore;
        }

        var inCheck = positionState == PositionState.InCheck;

        var bestMove = Move.None;
        var bestScore = -Infinity;

        if (!inCheck)
        {
            bestScore = TEvaluator.Evaluate(position, state);

            if (bestScore >= beta)
            {
                cache.Store(
                    position, 0, ply,
                    originalAlpha, beta,
                    bestScore, Move.None);

                return bestScore;
            }

            alpha = Math.Max(alpha, bestScore);
        }

        var filter = inCheck
            ? MoveFilter.All
            : MoveFilter.Tactical;

        foreach (var move in MoveGenerator.GetOrderedLegalMoves(
                     position, preferredMove, filter))
        {
            var nextState = TEvaluator.Update(position, state, move);
            var nextPosition = position.MakeMove(move);

            var score = -Quiescence(
                nextPosition,
                nextState,
                ply + 1,
                -beta,
                -alpha,
                statistics,
                cancellationToken);

            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;
            }

            alpha = Math.Max(alpha, bestScore);

            if (alpha >= beta)
                break;
        }

        cache.Store(
            position, 0, ply,
            originalAlpha, beta,
            bestScore, bestMove);

        return bestScore;
    }
}
