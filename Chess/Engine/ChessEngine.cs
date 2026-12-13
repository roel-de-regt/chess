using System;
using System.Diagnostics;
using System.Threading;
using Chess.Core;
using Chess.Extensions;
using static Chess.Engine.SearchResult;

namespace Chess.Engine;

public class ChessEngine<TEvaluator, TState> : IChessEngine
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    private const int DefaultSearchDepth = 8;
    private const int StabilityScoreThreshold = 25;
    private const int Infinity = int.MaxValue;
    private const int RepetitionThreshold = -900;
    
    private readonly TranspositionTable _table = new();
    private ulong[] _positionHistory = [];
    private int _rootIndex;

    public event Action<int, EngineStatistics>? OnSearchProgress;

    public SearchResult FindBestMove(Position position, TimeSpan softLimit, TimeSpan hardLimit,
        CancellationToken cancellationToken = default)
        => FindBestMove(position, ReadOnlySpan<ulong>.Empty, softLimit, hardLimit, cancellationToken);

    public SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history,
        TimeSpan softLimit, TimeSpan hardLimit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(softLimit, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(hardLimit, softLimit);
        var timer = Stopwatch.StartNew();
        cancellationToken.ThrowIfCancellationRequested();
        // Keep the untimed depth and respect the byte-sized transposition depth.
        var maxDepth = softLimit == TimeSpan.MaxValue ? DefaultSearchDepth : byte.MaxValue;
        InitializeHistory(position, history, maxDepth);
        var result = SearchRoot(position, 1, Move.None, cancellationToken);
        OnSearchProgress?.Invoke(1, result.Statistics);
        cancellationToken.ThrowIfCancellationRequested();

        var elapsed = timer.Elapsed;
        if (result.Statistics.Nodes == 0 || elapsed >= softLimit || elapsed >= hardLimit)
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
                result = SearchRoot(position, depth, result.BestMove, searchCancellation.Token);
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
        => FindBestMove(position, ReadOnlySpan<ulong>.Empty, maxDepth, cancellationToken);

    public SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history, int maxDepth,
        CancellationToken cancellationToken = default)
        => FindBestMove(position, history, maxDepth, cancellationToken, null);

    public SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history, int maxDepth,
        CancellationToken cancellationToken, Action<int, SearchResult>? onIteration)
    {
        InitializeHistory(position, history, maxDepth);
        var preferredMove = Move.None;
        SearchResult result = default;
        for (var depth = 1; depth <= maxDepth; depth++)
        {
            result = SearchRoot(position, depth, preferredMove, cancellationToken);
            preferredMove = result.BestMove;
            OnSearchProgress?.Invoke(depth, result.Statistics);
            onIteration?.Invoke(depth, result);
            // A terminal root is resolved without visiting any children.
            if (result.Statistics.Nodes == 0)
                break;
        }
        return result;
    }

    public SearchResult FindBestMove(Position position, int depth, Move preferredMove, CancellationToken cancellationToken = default)
        => FindBestMove(position, ReadOnlySpan<ulong>.Empty, depth, preferredMove, cancellationToken);

    public SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history, int depth, Move preferredMove,
        CancellationToken cancellationToken = default)
    {
        InitializeHistory(position, history, depth);
        return SearchRoot(position, depth, preferredMove, cancellationToken);
    }

private SearchResult SearchRoot(
    Position position,
    int depth,
    Move preferredMove,
    CancellationToken cancellationToken)
{
    cancellationToken.ThrowIfCancellationRequested();
    _table.NextGeneration();

    var statistics = new EngineStatistics();

    var bestMove = Move.None;
    var bestScore = int.MinValue;

    var repetitionMove = Move.None;

    var alpha = -Infinity;
    var beta = Infinity;

    if (IsThreefoldRepetition(position, _rootIndex))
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
        if (RecordAndCheckRepetition(nextPosition, 1))
        {
            if (repetitionMove.IsNone)
                repetitionMove = move;

            continue;
        }

        var nextState = TEvaluator.Update(position, state, move);

        var score = -Search(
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

    // Accept repetition only when no reasonable alternative exists.
    if (!repetitionMove.IsNone &&
        (bestMove.IsNone || bestScore < RepetitionThreshold))
    {
        return new SearchResult(repetitionMove, 0, statistics);
    }

    if (bestMove.IsNone)
        bestScore = position.State == PositionState.Checkmate
            ? -MateScore
            : 0;

    return new SearchResult(bestMove, bestScore, statistics);
}
    private void InitializeHistory(Position position, ReadOnlySpan<ulong> history, int depth)
    {
        if (!history.IsEmpty && history[^1] != position.Hash)
            throw new ArgumentException("History must end with the root position.", nameof(history));

        _rootIndex = Math.Max(0, history.Length - 1);
        // Reserve the root, planned search depth, and space for quiescence extensions.
        EnsureHistoryCapacity(checked(_rootIndex + 1 + Math.Clamp(depth, 1, byte.MaxValue) + 64));
        history.CopyTo(_positionHistory);
        _positionHistory[_rootIndex] = position.Hash;
    }

    private void EnsureHistoryCapacity(int count)
    {
        if (count <= _positionHistory.Length)
            return;

        var doubled = (int)Math.Min(Array.MaxLength, (long)_positionHistory.Length * 2);
        Array.Resize(ref _positionHistory, Math.Max(count, doubled));
    }

    private bool RecordAndCheckRepetition(Position position, int ply)
    {
        var index = _rootIndex + ply;
        if (index >= _positionHistory.Length)
            EnsureHistoryCapacity(checked(index + 1));

        _positionHistory[index] = position.Hash;
        return IsThreefoldRepetition(position, index);
    }

    private bool IsThreefoldRepetition(Position position, int index)
    {
        // Two reversible cycles require at least eight half-moves.
        if (index < 8 || position.HalfMoveCount < 8)
            return false;

        var limit = Math.Max(0, index - position.HalfMoveCount);
        var hash = position.Hash;
        var matches = 0;
        for (var i = index - 4; i >= limit; i -= 2)
        {
            if (_positionHistory[i] == hash && ++matches == 2)
                return true;
        }

        return false;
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

        if (RecordAndCheckRepetition(position, ply))
            return 0;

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

        if (positionState == PositionState.Stalemate || RecordAndCheckRepetition(position, ply))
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
        // Repetition terminals bypass Store. Ancestor scores can still depend
        // on history, so a position-only table can reuse them on another path.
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
