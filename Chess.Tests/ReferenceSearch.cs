using System.Collections.Generic;
using System.Linq;
using Chess.Core;
using Chess.Engine;

namespace Chess.Tests;

// Exhaustive negamax using the same legal positions, with no pruning, cache or move ordering.
internal sealed class ReferenceSearch<TEvaluator, TState>
    where TEvaluator : struct, IPositionEvaluator<TState>
    where TState : struct
{
    internal const int Mate = 100_000;
    private readonly List<ulong> _path;

    public ReferenceSearch(Position root, IEnumerable<ulong>? history = null)
        => _path = history?.ToList() ?? [root.Hash];

    public Dictionary<Move, int> RootScores(Position root, int depth)
    {
        var scores = new Dictionary<Move, int>();
        var repetitions = new List<Move>();
        foreach (var move in MoveGenerator.GetLegalMoves(root))
        {
            var child = root.MakeMove(move);
            if (IsRepetition(root) || IsNewRepetition(child))
                repetitions.Add(move);
            else
                scores.Add(move, -VisitChild(child, depth - 1, 1));
        }

        // Match the existing root policy for choosing an immediate repetition.
        if (repetitions.Count > 0 && (scores.Count == 0 || scores.Values.Max() < -900))
        {
            scores.Clear();
            foreach (var move in repetitions)
                scores.Add(move, 0);
        }

        return scores;
    }

    private bool IsNewRepetition(Position child)
    {
        _path.Add(child.Hash);
        var repeated = IsRepetition(child);
        _path.RemoveAt(_path.Count - 1);
        return repeated;
    }

    private bool IsRepetition(Position position)
        => _path.TakeLast(position.HalfMoveCount + 1).Count(hash => hash == position.Hash) >= 3;

    private int VisitChild(Position child, int depth, int ply)
    {
        _path.Add(child.Hash);
        try
        {
            return Score(child, depth, ply);
        }
        finally
        {
            _path.RemoveAt(_path.Count - 1);
        }
    }

    private int Score(Position position, int depth, int ply)
    {
        if (position.State == PositionState.Checkmate)
            return -Mate + ply;
        if (position.State == PositionState.Stalemate || IsRepetition(position))
            return 0;

        var inCheck = position.State == PositionState.InCheck;
        var best = depth == 0 && !inCheck
            ? TEvaluator.Evaluate(position, TEvaluator.Initialize(position))
            : int.MinValue;

        foreach (var move in MoveGenerator.GetLegalMoves(position))
        {
            if (depth == 0 && !inCheck && !move.IsCapture && !move.IsPromotion)
                continue;
            best = System.Math.Max(best, -VisitChild(position.MakeMove(move), System.Math.Max(0, depth - 1), ply + 1));
        }

        return best;
    }
}
