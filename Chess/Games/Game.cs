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

    public TimeControl TimeControl { get; init; } = new() { Mode = TimeControlMode.Unknown };
    
    public GamePosition InitialPosition { get; }

    public Dictionary<string, string> Tags { get; } = new(StringComparer.Ordinal);

    public List<string> Comments { get; } = [];

    public GameResult Result { get; set; } = GameResult.Unfinished;

    public event EventHandler? Changed;

    /// <summary>Signals edits to the game's public comment or annotation lists.</summary>
    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
