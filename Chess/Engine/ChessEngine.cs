using System;
using System.Diagnostics;
using System.Threading;
using Chess.Core;
using Chess.Engine.Search;

namespace Chess.Engine;

public class ChessEngine<TEvaluator, TState> : IChessEngine
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    private const int DefaultSearchDepth = 8;
    private const int StabilityScoreThreshold = 25;

    private readonly PositionHistory _history = new();
    private readonly SearchCache _cache;
    private readonly RootSearch<TEvaluator, TState> _rootSearch;

    public ChessEngine() : this(new TranspositionTable()) { }

    internal ChessEngine(TranspositionTable table, bool analysis = false)
    {
        _cache = new SearchCache(table, analysis);
        var search = new AlphaBetaSearch<TEvaluator, TState>(_history, _cache, analysis);
        _rootSearch = new RootSearch<TEvaluator, TState>(_history, search, analysis);
    }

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
        _history.Initialize(position, history, maxDepth);
        
        var result = SearchIteration(position, 1, Move.None, cancellationToken);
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
                result = SearchIteration(position, depth, result.BestMove, searchCancellation.Token);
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
        _history.Initialize(position, history, maxDepth);
        var preferredMove = Move.None;
        SearchResult result = default;
        for (var depth = 1; depth <= maxDepth; depth++)
        {
            result = SearchIteration(position, depth, preferredMove, cancellationToken);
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
        _history.Initialize(position, history, depth);
        return SearchIteration(position, depth, preferredMove, cancellationToken);
    }

    private SearchResult SearchIteration(
        Position position, int depth, Move preferredMove, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _cache.NextGeneration();
        return _rootSearch.Search(position, depth, preferredMove, cancellationToken);
    }
}
