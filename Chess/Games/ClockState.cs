using System;

namespace Chess.Games;

public readonly record struct ClockState(
    TimeSpan? WhiteRemaining,
    TimeSpan? BlackRemaining);