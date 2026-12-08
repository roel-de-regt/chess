using System;
using System.Diagnostics;
using System.Threading;
using Chess.Core;
using Chess.Extensions;

namespace Chess.Engine;

public class ChessEngine<TEvaluator, TState> : IChessEngine
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    private const int DefaultSearchDepth = 8;
    private const int StabilityScoreThreshold = 25;
    private const int Infinity = int.MaxValue;
    private const int MateScore = 100_000;
    private const int MateThreshold = MateScore - 1000;
    
    private TranspositionTable _table = new();

    public event Action<int, EngineStatistics>? OnSearchProgress;

    public SearchResult FindBestMove(Position position, TimeSpan softLimit, TimeSpan hardLimit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(softLimit, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(hardLimit, softLimit);
        var timer = Stopwatch.StartNew();
        cancellationToken.ThrowIfCancellationRequested();
        var result = FindBestMove(position, 1, Move.None, cancellationToken);
        OnSearchProgress?.Invoke(1, result.Statistics);
        cancellationToken.ThrowIfCancellationRequested();

        var elapsed = timer.Elapsed;
        if (result.BestMove.IsNone || elapsed >= softLimit || elapsed >= hardLimit)
            return result;

        using var searchCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var hardTimeRemaining = hardLimit - timer.Elapsed;
        if (hardTimeRemaining <= TimeSpan.Zero)
            return result;

        // CancelAfter uses the system timer's unsigned millisecond range.
        var maxTimerDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1);
        if (hardLimit != TimeSpan.MaxValue)
            searchCancellation.CancelAfter(hardTimeRemaining < maxTimerDelay ? hardTimeRemaining : maxTimerDelay);

        try
        {
            // Keep the untimed depth and respect the byte-sized transposition depth.
            var maxDepth = softLimit == TimeSpan.MaxValue ? DefaultSearchDepth : byte.MaxValue;
            Span<int> previousScores = stackalloc int[2];
            previousScores[1] = result.Score;
            
            var isStable = false;
            for (var depth = 2; depth <= maxDepth; depth++)
            {
                elapsed = timer.Elapsed;
                Debug.WriteLine($"{depth} {isStable} {elapsed} {softLimit} {hardLimit}");
                if (elapsed >= hardLimit || (elapsed >= softLimit && isStable))
                    break;

                searchCancellation.Token.ThrowIfCancellationRequested();
                result = FindBestMove(position, depth, result.BestMove, searchCancellation.Token);
                searchCancellation.Token.ThrowIfCancellationRequested();
                if (timer.Elapsed >= hardLimit)
                    break;

                if (depth > 3)
                {
                    isStable = Math.Abs(previousScores[0] - result.Score) < StabilityScoreThreshold;
                }
                previousScores[0] = previousScores[1];
                previousScores[1] = result.Score;
                OnSearchProgress?.Invoke(depth, result.Statistics);
            }
        }
        catch (OperationCanceledException) when (searchCancellation.IsCancellationRequested)
        {
            // A hard timeout leaves the last completed iteration available.
            cancellationToken.ThrowIfCancellationRequested();
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    public SearchResult FindBestMove(Position position, int maxDepth, CancellationToken cancellationToken = default)
    {
        var preferredMove = Move.None;
        SearchResult result = default;
        EngineStatistics statistics = new();
        for (var depth = 1; depth <= maxDepth; depth++)
        {
            result = FindBestMove(position, depth, preferredMove, cancellationToken);
            preferredMove = result.BestMove;
            OnSearchProgress?.Invoke(depth, result.Statistics);
            statistics.Nodes += result.Statistics.Nodes;
            statistics.QuiescenceNodes += result.Statistics.QuiescenceNodes;
            statistics.MaxPly = Math.Max(statistics.MaxPly, result.Statistics.MaxPly);
        }
        return result;
    }

    public SearchResult FindBestMove(Position position, int depth, Move preferredMove, CancellationToken cancellationToken = default)
    {
        _table.NextGeneration();
        
        var statistics = new EngineStatistics();
        Move bestMove = Move.None;
        var bestScore = int.MinValue;
        
        var alpha = -Infinity;
        var beta = Infinity;
        //var count = 1;
        
        var state = TEvaluator.Initialize(position);
        foreach (var move in MoveGenerator.GetOrderedLegalMoves(position, preferredMove))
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
                if (score == MateScore - 1)
                {
                    break;
                }
                alpha = int.Max(alpha, bestScore);
                //count = 1;
            }
            // else if (score == bestScore)
            // {
            //     Debug.WriteLine("Equal score");
            //     if (Random.Shared.Next(++count) == 0)
            //     {
            //         bestMove = move;
            //         Debug.WriteLine("Changed best move");                    
            //     }
            // }
        }
        return new SearchResult(bestMove, bestScore, statistics);
    }

    private int Search(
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

        var originalAlpha = alpha;

        if (TryProbe(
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

        Store(
            position, depth, ply,
            originalAlpha, beta,
            bestScore, bestMove);

        return bestScore;
    }
    
    private int Quiescence(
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

        var originalAlpha = alpha;

        if (TryProbe(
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
                Store(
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

        Store(
            position, 0, ply,
            originalAlpha, beta,
            bestScore, bestMove);

        return bestScore;
    }

    private static int EncodeScore(int score, int ply) => score switch
    {
        >= MateThreshold => score + ply,
        <= -MateThreshold => score - ply,
        _ => score
    };

    private static int DecodeScore(int score, int ply) => score switch
    {
        >= MateThreshold => score - ply,
        <= -MateThreshold => score + ply,
        _ => score
    };
    
    private bool TryProbe(
        Position position,
        int depth,
        int ply,
        int alpha,
        int beta,
        out Move preferredMove,
        out int score)
    {
        preferredMove = Move.None;
        score = 0;

        if (!_table.TryGet(position.Hash, out var entry))
            return false;

        preferredMove = entry.BestMove;
        if (!preferredMove.IsNone)
        {
            var piece = position[preferredMove.From];
            if (!piece.IsEmpty)
                preferredMove = preferredMove with { PieceMoving = piece.Type };
        }

        if (entry.Depth < depth)
            return false;

        score = DecodeScore(entry.Score, ply);

        return entry.Bound switch
        {
            BoundType.Exact => true,
            BoundType.Lower => score >= beta,
            BoundType.Upper => score <= alpha,
            _ => false
        };
    }
    
    private void Store(
        Position position,
        int depth,
        int ply,
        int originalAlpha,
        int beta,
        int bestScore,
        Move bestMove)
    {
        _table.Store(new TranspositionEntry
        {
            Hash = position.Hash,
            BestMove = bestMove,
            Score = EncodeScore(bestScore, ply),
            Depth = (byte)depth,
            Bound = bestScore <= originalAlpha
                ? BoundType.Upper
                : bestScore >= beta
                    ? BoundType.Lower
                    : BoundType.Exact
        });
    }
}
