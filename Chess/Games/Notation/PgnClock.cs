using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Chess.Core;

namespace Chess.Games.Notation;

internal static class PgnClock
{
    internal const string TimeControlTag = "TimeControl";

    private static readonly Regex ClockCommands = new(
        @"\[%(clk|clkstate)[ \t]+([^\]\r\n]+)\]", RegexOptions.CultureInvariant);

    internal static TimeControl ParseTimeControl(string value)
    {
        if (value == "?")
            return new TimeControl { Mode = TimeControlMode.Unknown };
        if (value == "-")
            return new TimeControl { Mode = TimeControlMode.Unlimited };

        var periods = new List<TimeControlPeriod>();
        var mode = TimeControlMode.Standard;
        var fields = value.Split(':');
        for (var index = 0; index < fields.Length; index++)
        {
            var field = fields[index].AsSpan();
            int? moves = null;
            var increment = TimeSpan.Zero;
            if (field.StartsWith("*"))
            {
                if (index != fields.Length - 1 || !TryParseSeconds(field[1..], out var hourglass) ||
                    hourglass == TimeSpan.Zero)
                    throw new FormatException("Invalid hourglass period.");
                mode = TimeControlMode.Hourglass;
                periods.Add(new TimeControlPeriod { Duration = hourglass });
                continue;
            }

            var slash = field.IndexOf('/');
            if (slash >= 0)
            {
                if (!int.TryParse(field[..slash], NumberStyles.None, CultureInfo.InvariantCulture, out var count) ||
                    count <= 0)
                    throw new FormatException("Invalid move count in time control.");
                moves = count;
                field = field[(slash + 1)..];
            }
            else if (index != fields.Length - 1)
            {
                throw new FormatException("A time control period before the final period requires a move count.");
            }

            var plus = field.IndexOf('+');
            if (plus >= 0)
            {
                if (!TryParseSeconds(field[(plus + 1)..], out increment))
                    throw new FormatException("Invalid time control increment.");
                field = field[..plus];
            }

            if (!TryParseSeconds(field, out var duration))
                throw new FormatException("Invalid time control duration.");
            periods.Add(new TimeControlPeriod { Duration = duration, Moves = moves, Increment = increment });
        }

        return new TimeControl { Mode = mode, Periods = periods };
    }

    internal static string FormatTimeControl(TimeControl control)
    {
        if (control.Mode is TimeControlMode.Unknown or TimeControlMode.Unlimited)
        {
            if (control.Periods.Count != 0)
                throw new FormatException("An unknown or unlimited time control cannot have periods.");
            return control.Mode == TimeControlMode.Unknown ? "?" : "-";
        }

        if (control.Mode is not (TimeControlMode.Standard or TimeControlMode.Hourglass) || control.Periods.Count == 0)
            throw new FormatException("Invalid PGN time control.");

        return string.Join(":", control.Periods.Select((period, index) =>
        {
            var last = index == control.Periods.Count - 1;
            var hourglass = last && control.Mode == TimeControlMode.Hourglass;
            if (period.Moves is <= 0 || (!last && period.Moves is null) ||
                (hourglass && (period.Moves is not null || period.Increment != TimeSpan.Zero ||
                    period.Duration <= TimeSpan.Zero)))
                throw new FormatException("Invalid PGN time control period.");

            var duration = FormatSeconds(period.Duration);
            if (hourglass)
                return "*" + duration;

            var moves = period.Moves is { } count ? count.ToString(CultureInfo.InvariantCulture) + "/" : "";
            var increment = period.Increment != TimeSpan.Zero ? "+" + FormatSeconds(period.Increment) : "";
            return moves + duration + increment;
        }));
    }

    internal static string ReadComment(string comment, GamePosition position)
    {
        var consumed = false;
        var remaining = ClockCommands.Replace(comment, match =>
        {
            var value = match.Groups[2].Value.AsSpan().Trim();
            if (match.Groups[1].Value == "clkstate")
            {
                var comma = value.IndexOf(',');
                if (comma < 0 || !TryParseOptionalClock(value[..comma], out var white) ||
                    !TryParseOptionalClock(value[(comma + 1)..], out var black))
                    return match.Value;
                position.ClockState = new ClockState(white, black);
            }
            else
            {
                if (position.IncomingMove is not { } move || !TryParseClock(value, out var time))
                    return match.Value;
                var state = position.ClockState.GetValueOrDefault();
                position.ClockState = move.From.Position.SideToMove == Side.White
                    ? state with { WhiteRemaining = time }
                    : state with { BlackRemaining = time };
            }

            consumed = true;
            return "";
        });

        return consumed ? remaining.Trim() : remaining;
    }

    internal static string FormatClockState(GamePosition position, ClockState state)
    {
        var clock = "";
        if (position.IncomingMove is { } move)
        {
            var whiteMoved = move.From.Position.SideToMove == Side.White;
            var mover = whiteMoved ? state.WhiteRemaining : state.BlackRemaining;
            var opponent = whiteMoved ? state.BlackRemaining : state.WhiteRemaining;
            if (mover is { } time)
            {
                clock = $"[%clk {FormatClock(time)}]";
                if (opponent is null)
                    return clock;
                clock += " ";
            }
        }

        // PGN's clk command records the mover only. Preserve complete and initial snapshots.
        var white = state.WhiteRemaining is { } whiteTime ? FormatClock(whiteTime) : "-";
        var black = state.BlackRemaining is { } blackTime ? FormatClock(blackTime) : "-";
        return $"{clock}[%clkstate {white},{black}]";
    }

    private static bool TryParseOptionalClock(ReadOnlySpan<char> value, out TimeSpan? result)
    {
        result = null;
        if (value.SequenceEqual("-"))
            return true;
        if (!TryParseClock(value, out var time))
            return false;
        result = time;
        return true;
    }

    private static bool TryParseClock(ReadOnlySpan<char> value, out TimeSpan result)
    {
        result = default;
        var firstColon = value.IndexOf(':');
        var lastColon = value.LastIndexOf(':');
        if (firstColon < 0 || firstColon == lastColon ||
            !int.TryParse(value[..firstColon], NumberStyles.None, CultureInfo.InvariantCulture, out var hours) ||
            !int.TryParse(value[(firstColon + 1)..lastColon], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) ||
            minutes >= 60 || !TryParseSeconds(value[(lastColon + 1)..], out var seconds) ||
            seconds >= TimeSpan.FromMinutes(1))
            return false;

        var ticks = hours * (decimal)TimeSpan.TicksPerHour + minutes * TimeSpan.TicksPerMinute + seconds.Ticks;
        if (ticks > long.MaxValue)
            return false;
        result = TimeSpan.FromTicks((long)ticks);
        return true;
    }

    private static string FormatClock(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
            throw new FormatException("PGN clock times cannot be negative.");

        var hours = value.Ticks / TimeSpan.TicksPerHour;
        var seconds = TimeSpan.FromTicks(value.Ticks % TimeSpan.TicksPerMinute);
        return string.Create(CultureInfo.InvariantCulture, $"{hours}:{value.Minutes:D2}:{FormatSeconds(seconds, "00.#######")}");
    }

    private static bool TryParseSeconds(ReadOnlySpan<char> value, out TimeSpan result)
    {
        result = default;
        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) ||
            seconds < 0 || seconds > long.MaxValue / (decimal)TimeSpan.TicksPerSecond)
            return false;
        var ticks = seconds * TimeSpan.TicksPerSecond;
        if (ticks != decimal.Truncate(ticks))
            return false;
        result = TimeSpan.FromTicks((long)ticks);
        return true;
    }

    private static string FormatSeconds(TimeSpan time, string format = "0.#######")
    {
        if (time < TimeSpan.Zero)
            throw new FormatException("PGN clock times cannot be negative.");
        return (time.Ticks / (decimal)TimeSpan.TicksPerSecond).ToString(format, CultureInfo.InvariantCulture);
    }
}
