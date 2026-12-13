using System;
using Chess.Core;

namespace Chess.Engine.Search;

internal sealed class PositionHistory
{
    private ulong[] _positionHistory = [];
    private int _rootIndex;

    internal bool IsRootRepetition(Position position) => IsThreefoldRepetition(position, _rootIndex);

    internal void Initialize(Position position, ReadOnlySpan<ulong> history, int depth)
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

    internal bool RecordAndCheckRepetition(Position position, int ply)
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
}
