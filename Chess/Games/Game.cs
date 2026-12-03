using System;
using System.Collections.Generic;
using Chess.Core;

namespace Chess.Games;

public sealed class Game
{
    public Game()
    : this(Position.Initial)
    { }

    public Game(Position initialPosition)
    {
        InitialPosition = new GamePosition(this, initialPosition);
    }
    
    public GamePosition InitialPosition { get; }

    public Dictionary<string, string> Tags { get; } = new(StringComparer.Ordinal);

    public List<string> Comments { get; } = [];

    public GameResult Result { get; set; } = GameResult.Unfinished;
}
