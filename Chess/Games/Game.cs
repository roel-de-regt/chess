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

    private GameResult _result;

    public GameResult Result
    {
        get => _result;
        set => SetResult(value);
    }

    /// <summary>None means the game is unfinished or its termination reason is unknown.</summary>
    public GameTermination Termination { get; private set; }

    public void SetResult(GameResult result, GameTermination termination = GameTermination.None)
    {
        if (result is GameResult.WhiteLoosesOnTime or GameResult.BlackLoosesOnTime &&
            termination == GameTermination.None)
            termination = GameTermination.TimeForfeit;

        var consistent = termination switch
        {
            GameTermination.None => result is GameResult.Unfinished or GameResult.WhiteWins or GameResult.BlackWins or GameResult.Draw,
            GameTermination.Checkmate or GameTermination.Resignation => result is GameResult.WhiteWins or GameResult.BlackWins,
            GameTermination.Stalemate or GameTermination.ThreefoldRepetition or GameTermination.DrawAgreement => result == GameResult.Draw,
            GameTermination.TimeForfeit => result is GameResult.WhiteLoosesOnTime or GameResult.BlackLoosesOnTime,
            _ => false
        };
        if (!consistent)
            throw new ArgumentException("The termination reason does not match the game result.", nameof(termination));

        if (result == GameResult.Unfinished && _result != GameResult.Unfinished)
            Tags.Remove("Termination");

        _result = result;
        Termination = termination;
    }

    public event EventHandler? Changed;

    /// <summary>Signals edits to the game's public comment or annotation lists.</summary>
    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
