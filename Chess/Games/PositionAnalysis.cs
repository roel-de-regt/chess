using System;
using System.Threading;
using System.Threading.Tasks;
using Chess.Core;
using Chess.Engine;
using Chess.Engine.Evaluators;
using Chess.Engine.Search;

namespace Chess.Games;

public readonly record struct AnalysisSettings(int Depth, int EvaluatorVersion = 1);

// Mate scores retain their sign even for an already checkmated position (M0).
public readonly record struct PositionEvaluation(int Centipawns, int? MateInMoves, AnalysisSettings Settings)
{
    internal static PositionEvaluation FromSearch(SearchResult result, Side turn, AnalysisSettings settings)
    {
        var sign = turn == Side.White ? 1 : -1;
        return new(sign * result.Score, sign * result.MateInMoves, settings);
    }
}

/// <summary>One per view. Requests and publication run on the calling UI context.</summary>
public sealed class PositionAnalysis : IDisposable
{
    private readonly Func<Position, ulong[], int, CancellationToken, SearchResult> _search;
    private CancellationTokenSource? _pending;
    private GamePosition? _node;
    private AnalysisSettings _settings;

    public PositionAnalysis() : this(Search) { }

    internal PositionAnalysis(Func<Position, ulong[], int, CancellationToken, SearchResult> search)
        => _search = search;

    public async Task DisplayAsync(GamePosition? node, AnalysisSettings settings, bool playing,
        Action<PositionEvaluation?> display, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.Depth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Depth, byte.MaxValue);
        if (_pending != null && node == _node && settings == _settings && !playing)
            return;

        var keepDisplay = node != null && node.Game == _node?.Game && settings == _settings;
        Cancel();
        if (node == null)
        {
            display(null);
            return;
        }

        if (node.Evaluation?.Settings != settings)
            node.Evaluation = null;
        _node = node;
        _settings = settings;
        // Hold the previous display through the computer turn and the following search.
        // Only a completed result belongs on the new node.
        if (node.Evaluation != null || !keepDisplay)
            display(node.Evaluation);
        if (playing || node.Evaluation != null)
            return;

        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _pending = request;
        var source = node.Position;
        var snapshot = new Position(source.Board, source.SideToMove, source.CastlingRights,
            source.EnPassantSquare, source.MoveNumber, source.HalfMoveCount);
        var history = node.GetPositionHistory();
        try
        {
            var result = await Task.Run(() => _search(snapshot, history, settings.Depth, request.Token), request.Token);
            if (_pending != request || request.IsCancellationRequested)
                return;

            node.Evaluation = PositionEvaluation.FromSearch(result, snapshot.SideToMove, settings);
            display(node.Evaluation);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally
        {
            if (_pending == request)
                _pending = null;
        }
    }

    private void Cancel()
    {
        var pending = _pending;
        _pending = null;
        _node = null;
        pending?.Cancel();
    }

    public void Dispose() => Cancel();

    private static SearchResult Search(Position position, ulong[] history, int depth, CancellationToken token)
    {
        if (AnalysisDraw.Applies(position) &&
            position.State != PositionState.Checkmate)
            return new SearchResult(Move.None, 0, new EngineStatistics());

        // A small private table per search prevents reuse across different repetition histories.
        var engine = new ChessEngine<AdvancedEvaluator, EvaluationState>(new TranspositionTable(13), analysis: true);
        return engine.FindBestMove(position, history, depth, token);
    }
}
