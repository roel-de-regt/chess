using System;
using System.Diagnostics;
using System.Threading;
using Chess.Core;

namespace Chess.Engine;

public class ChessEngine<TEvaluator, TState> : IChessEngine
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    private const int Infinity = int.MaxValue;
    private const int MateScore = 100_000;
    
    public SearchResult FindBestMove(Position position, int depth, CancellationToken cancellationToken = default)
    {
        var statistics = new EngineStatistics();
        Move? bestMove = null;
        var bestScore = int.MinValue;
        
        var alpha = -Infinity;
        var beta = Infinity;
        var count = 1;
        
        var state = TEvaluator.Initialize(position);
        foreach (var move in MoveGenerator.GetLegalMoves(position))
        {
            var nextState = TEvaluator.Update(position, state, move);
            var nextPosition = position.MakeMove(move);
            var score = -Search(nextPosition, nextState, depth - 1, 1, -beta, -alpha,
                statistics, cancellationToken);
            Debug.WriteLine($"{move.From} {move.To} {score} {alpha}");
            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;
                alpha = int.Max(alpha, bestScore - 1);
                count = 1;
            }
            else if (score == bestScore)
            {
                Debug.WriteLine("Equal score");
                if (Random.Shared.Next(++count) == 0)
                {
                    bestMove = move;
                    Debug.WriteLine("Changed best move");                    
                }
            }
        }
        return new SearchResult(bestMove, bestScore, statistics);
    }

    private static int Search(Position position, TState state, int depth, int ply, int alpha, int beta, EngineStatistics statistics, CancellationToken cancellationToken)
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
                position, state, ply, alpha, beta, statistics, cancellationToken);
        
        var score = int.MinValue;

        foreach (var move in MoveGenerator.GetLegalMoves(position))
        {
            var nextState = TEvaluator.Update(position, state, move);
            var nextPosition = position.MakeMove(move);
            score = int.Max(score, -Search(nextPosition, nextState, depth - 1, ply + 1, -beta, -alpha, statistics, cancellationToken));
            alpha = Math.Max(alpha, score);
            if (alpha >= beta)
                break;
        }
        
        return score;
    }
    
    private static int Quiescence(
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

        if (positionState == PositionState.Stalemate)
            return 0;

        var inCheck = positionState == PositionState.InCheck;

        var bestScore = -Infinity;

        if (!inCheck)
        {
            bestScore = TEvaluator.Evaluate(position, state);

            if (bestScore >= beta)
                return bestScore;

            alpha = Math.Max(alpha, bestScore);
        }

        var filter = inCheck
            ? MoveFilter.All
            : MoveFilter.Captures;

        foreach (var move in MoveGenerator.GetLegalMoves(position, null, filter))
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

            bestScore = Math.Max(bestScore, score);

            if (score >= beta)
                return score;

            alpha = Math.Max(alpha, score);
        }

        return bestScore;
    }
}
