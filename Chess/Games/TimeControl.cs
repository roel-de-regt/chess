using System;
using System.Collections.Generic;

namespace Chess.Games;

public enum TimeControlMode
{
    Unknown,
    Unlimited,
    Standard,
    Hourglass
}

public sealed record TimeControl
{
    public TimeControlMode Mode { get; init; }

    public IReadOnlyList<TimeControlPeriod> Periods { get; init; } = [];

    internal static (int Index, long MovesCompleted) FindPeriod(
        IReadOnlyList<TimeControlPeriod> periods, long movesCompleted)
    {
        for (var index = 0; index < periods.Count - 1; index++)
        {
            var moves = periods[index].Moves!.Value;
            if (movesCompleted < moves)
                return (index, movesCompleted);
            movesCompleted -= moves;
        }

        var last = periods.Count - 1;
        return (last, periods[last].Moves is { } quota ? movesCompleted % quota : movesCompleted);
    }
}

public record struct TimeControlPeriod
{
    public TimeSpan Duration { get; init; }

    public int? Moves { get; init; }
    
    public TimeSpan Increment { get; init; }
}