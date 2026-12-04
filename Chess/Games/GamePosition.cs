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
    }
    
    private readonly List<GameMove> _alternatives = [];

    public Game Game { get; }
    
    public Position Position { get; }

    public GameMove? IncomingMove { get; }

    public GameMove? Continuation { get; private set; }

    public IReadOnlyList<GameMove> Alternatives => _alternatives;

    public GameMove AddContinuation(Move move)
    {
        if (Continuation is not null) throw new InvalidOperationException();
        return Continuation = new GameMove(this, move);
    }

    public GameMove AddAlternative(Move move)
    {
        if (Continuation is null) throw new InvalidOperationException();
        var alternative = new GameMove(this, move);
        _alternatives.Add(alternative);
        return alternative;
    }

    internal void RemoveContinuation()
    {
        Continuation = null;
        _alternatives.Clear();
    }
}
