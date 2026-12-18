using System;
using System.Collections.Generic;
using Chess.Core;

namespace Chess.Games;

public sealed class GamePosition
{
    public GamePosition(Game game, Position position)
    {
        Game = game;
        Position = position;
    }

    public GamePosition(GameMove incomingMove)
    : this(incomingMove.From.Game, incomingMove.From.Position.MakeMove(incomingMove.Move))
    {
        IncomingMove = incomingMove;
        Ply = incomingMove.From.Ply + 1;
    }
    
    private readonly List<GameMove> _alternatives = [];

    public int Ply { get; }

    public Game Game { get; }
    
    public Position Position { get; }

    public PositionEvaluation? Evaluation { get; internal set; }

    public GameMove? IncomingMove { get; }

    public GameMove? Continuation { get; private set; }

    public IReadOnlyList<GameMove> Alternatives => _alternatives;

    public ClockState? ClockState { get; set; }

    public int RepetitionCount
    {
        get
        {
            var count = 1;
            var remaining = Position.HalfMoveCount;
            var hash = Position.Hash;
            for (var ancestor = this; remaining >= 2 &&
                 ancestor.IncomingMove?.From.IncomingMove?.From is { } previous; remaining -= 2)
            {
                if (previous.Position.Hash == hash)
                    count++;

                ancestor = previous;
            }

            return count;
        }
    }

    public bool IsThreefoldRepetition => Position.HalfMoveCount >= 8 && RepetitionCount >= 3;

    /// <summary>Returns a chronological snapshot of the ancestors and this position.</summary>
    public ulong[] GetPositionHistory()
    {
        var count = 1;
        for (var move = IncomingMove; move is not null; move = move.From.IncomingMove)
            count++;

        var history = new ulong[count];
        for (GamePosition? position = this; position is not null; position = position.IncomingMove?.From)
            history[--count] = position.Position.Hash;

        return history;
    }

    public GameMove AddContinuation(Move move) => AddContinuation(move, MoveOrigin.Unknown);

    private GameMove AddContinuation(Move move, MoveOrigin origin)
    {
        if (Continuation is not null) throw new InvalidOperationException();
        var continuation = new GameMove(this, move) { Origin = origin };
        Continuation = continuation;
        Game.NotifyChanged();
        return continuation;
    }

    public GameMove AddAlternative(Move move)
    {
        if (Continuation is null) throw new InvalidOperationException();
        var alternative = new GameMove(this, move);
        _alternatives.Add(alternative);
        Game.NotifyChanged();
        return alternative;
    }

    internal GameMove PlayContinuation(Move move, MoveOrigin origin)
    {
        if (Continuation is not { } previous)
            return AddContinuation(move, origin);

        if (previous.Move == move)
        {
            if (previous.Origin != origin)
            {
                previous.Origin = origin;
                Game.NotifyChanged();
            }
            return previous;
        }

        var existing = _alternatives.Find(alternative => alternative.Move == move);
        if (existing is not null)
        {
            PromoteAlternative(existing);
        }
        else
        {
            existing = new GameMove(this, move);
            _alternatives.Add(previous);
            Continuation = existing;
        }

        existing.Origin = origin;
        Game.NotifyChanged();
        return existing;
    }

    public void RemoveContinuation()
    {
        if (Continuation is null) return;
        Continuation = null;
        _alternatives.Clear();
        Game.NotifyChanged();
    }

    public bool RemoveAlternative(GameMove move)
    {
        if (!_alternatives.Remove(move)) return false;
        Game.NotifyChanged();
        return true;
    }

    public bool ReorderAlternative(GameMove move, int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _alternatives.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        var previousIndex = _alternatives.IndexOf(move);
        if (previousIndex < 0 || previousIndex == index) return false;
        _alternatives.RemoveAt(previousIndex);
        _alternatives.Insert(index, move);
        Game.NotifyChanged();
        return true;
    }

    internal bool PromoteAlternative(GameMove move)
    {
        var index = _alternatives.IndexOf(move);
        if (index < 0 || Continuation is not { } previous) return false;
        _alternatives[index] = previous;
        Continuation = move;
        return true;
    }
}
