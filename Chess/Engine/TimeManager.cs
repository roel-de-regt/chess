using System;
using System.Diagnostics;
using Chess.Core;
using Chess.Games;

namespace Chess.Engine;

public readonly record struct SearchTimeBudget(
    TimeSpan SoftLimit,
    TimeSpan HardLimit);

public static class TimeManager
{
    private const int EstimatedMovesToFinish = 30;
    private const int HourglassMovesPerClock = 20;

    private static readonly TimeSpan LowTimeThreshold =
        TimeSpan.FromSeconds(30);

    private static readonly TimeSpan MaximumClockReserve =
        TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Allocates search time from the active side's clock
    /// and current time-control period.
    /// </summary>
    public static SearchTimeBudget GetBudget(
        GamePosition position,
        ClockState? liveClock = null)
    {
        ArgumentNullException.ThrowIfNull(position);

        var control = position.Game.TimeControl;
        var clock = liveClock ?? position.ClockState;
        var whiteToMove = position.Position.SideToMove == Side.White;

        var remaining = whiteToMove
            ? clock?.WhiteRemaining
            : clock?.BlackRemaining;

        var opponentRemaining = whiteToMove
            ? clock?.BlackRemaining
            : clock?.WhiteRemaining;

        if (remaining is not { } available ||
            control.Periods.Count == 0 ||
            control.Mode is not (
                TimeControlMode.Standard or
                TimeControlMode.Hourglass))
        {
            return new SearchTimeBudget(
                TimeSpan.MaxValue,
                TimeSpan.MaxValue);
        }

        if (available <= TimeSpan.Zero)
            return default;

        var reserve = Math.Min(
            MaximumClockReserve.Ticks,
            available.Ticks / 20);

        var spendable = available.Ticks - reserve;

        // The side to move has already completed all preceding
        // full moves.
        var (index, movesCompleted) = TimeControl.FindPeriod(
            control.Periods,
            position.Position.MoveNumber - 1L);

        var period = control.Periods[index];

        var isHourglass =
            control.Mode == TimeControlMode.Hourglass &&
            index == control.Periods.Count - 1;

        var budget = isHourglass
            ? AllocateHourglass(spendable)
            : period.Moves is { } quota
                ? AllocateToMoveQuota(
                    spendable,
                    quota - movesCompleted,
                    period.Increment)
                : AllocateToFinish(
                    spendable,
                    period.Increment);

        if (available <= LowTimeThreshold && opponentRemaining is { } opponent)
            budget = PreserveClockLead(budget, available, opponent, isHourglass);

        var openingFactor = GetOpeningFactor(position.Position.MoveNumber);
        return openingFactor < 1.0 ? ScaleBudget(budget, openingFactor) : budget;
    }

    private static double GetOpeningFactor(int moveNumber)
        => Math.Clamp(
            Math.Pow(moveNumber / 10.0, 1.5),
            0.05,
            1.0);

    private static SearchTimeBudget AllocateToMoveQuota(
        long spendable,
        long movesLeft,
        TimeSpan increment)
    {
        Debug.Assert(movesLeft > 0);

        // The next period is credited after the final move
        // in this quota.
        var target = movesLeft == 1
            ? spendable
            : spendable / (decimal)movesLeft
              + increment.Ticks * 0.75m;

        return LimitBudget(spendable, target, 3);
    }

    private static SearchTimeBudget AllocateToFinish(
        long spendable,
        TimeSpan increment)
    {
        var target = spendable / (decimal)EstimatedMovesToFinish
                     + increment.Ticks * 0.75m;

        return LimitBudget(spendable, target, 3);
    }

    private static SearchTimeBudget AllocateHourglass(
        long spendable)
    {
        // Thinking also gives time to the opponent, so allow
        // less flexibility above the target.
        var target = spendable / (decimal)HourglassMovesPerClock;

        return LimitBudget(spendable, target, 2);
    }

    private static SearchTimeBudget PreserveClockLead(
        SearchTimeBudget budget,
        TimeSpan available,
        TimeSpan opponent,
        bool isHourglass)
    {
        // The balance ranges from 0 to 1:
        // 0.0 = opponent has all the time
        // 0.5 = both clocks are equal
        // 1.0 = engine has all the time
        var balance = available.TotalSeconds /
            (available.TotalSeconds +
             Math.Max(0, opponent.TotalSeconds));

        // Become increasingly conservative as the opponent's
        // relative clock advantage grows.
        var factor = 0.5 + balance * 0.5;

        // In hourglass play, thinking reduces our clock
        // advantage twice as fast.
        if (isHourglass)
            factor *= factor;

        return ScaleBudget(budget, factor);
    }

    private static SearchTimeBudget ScaleBudget(SearchTimeBudget budget, double factor)
        => new(budget.SoftLimit * factor, budget.HardLimit * factor);

    private static SearchTimeBudget LimitBudget(
        long spendable,
        decimal target,
        int hardLimitMultiplier)
        => new(
            TimeSpan.FromTicks(
                (long)Math.Min(spendable, target)),
            TimeSpan.FromTicks(
                (long)Math.Min(
                    spendable,
                    target * hardLimitMultiplier)));
}