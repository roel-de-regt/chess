using System;
using System.Linq;
using System.Threading;
using Chess.Core;

namespace Chess.Games;

public sealed class ChessClock : IDisposable
{
    private readonly object _gate = new();
    private readonly TimeControlPeriod[] _periods;
    private readonly TimeControlMode _mode;
    private readonly TimeProvider _timeProvider;
    private readonly ITimer? _timer;
    private ClockState _state;
    private Side _sideToMove;
    private long _moveNumber = 1;
    private long _startedAt;
    private long _displayedSeconds;
    private bool _running;
    private bool _expired;
    private bool _disposed;

    public ChessClock(TimeControl timeControl)
        : this(timeControl, TimeProvider.System)
    {
    }

    public ChessClock(TimeControl timeControl, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeControl);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _mode = timeControl.Mode;
        _timeProvider = timeProvider;
        _periods = timeControl.Periods.ToArray();

        if (_mode is TimeControlMode.Unknown or TimeControlMode.Unlimited)
            return;

        if (_mode is not (TimeControlMode.Standard or TimeControlMode.Hourglass) || _periods.Length == 0)
            throw new ArgumentException("A timed clock requires at least one period.", nameof(timeControl));

        for (var index = 0; index < _periods.Length; index++)
        {
            var period = _periods[index];
            if (period.Duration < TimeSpan.Zero || period.Increment < TimeSpan.Zero ||
                period.Moves is <= 0 || (index < _periods.Length - 1 && period.Moves is null) ||
                (IsHourglass(index) && (period.Duration <= TimeSpan.Zero || period.Moves is not null ||
                    period.Increment != TimeSpan.Zero)))
                throw new ArgumentException("Invalid time control period.", nameof(timeControl));
        }

        _state = new ClockState(PeriodAllocation(0), PeriodAllocation(0));
        _timer = timeProvider.CreateTimer(OnTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Reports the side that flagged. Timer notifications can arrive on a background thread.</summary>
    public event EventHandler<Side>? TimeExpired;

    /// <summary>Reports the clock snapshot when its displayed countdown crosses a second boundary.</summary>
    public event EventHandler<ClockState>? Tick;

    public Side SideToMove
    {
        get { lock (_gate) return _sideToMove; }
    }

    public bool IsRunning
    {
        get { lock (_gate) return _running; }
    }

    public bool HasExpired
    {
        get { lock (_gate) return _expired; }
    }

    public ClockState? State
    {
        get
        {
            lock (_gate)
                return _timer is null ? null : ReadState(_timeProvider.GetTimestamp());
        }
    }

    public void Start() => Resume();

    public void Resume()
    {
        Side? expired;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_timer is null || _running || _expired)
                return;

            _running = true;
            _startedAt = _timeProvider.GetTimestamp();
            expired = UpdateState(_startedAt);
            ResetTimer();
        }

        NotifyExpiry(expired);
    }

    public void Pause()
    {
        Side? expired;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_running)
                return;

            expired = UpdateState(_timeProvider.GetTimestamp());
            _running = false;
            ResetTimer();
        }

        NotifyExpiry(expired);
    }

    /// <summary>
    /// Completes the active side's move and returns the new position's clock state.
    /// A side that has already run out of time cannot switch the clock.
    /// </summary>
    public ClockState? MakeMove()
    {
        Side? expired;
        ClockState? state;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            expired = UpdateState(_timeProvider.GetTimestamp());
            if (!_expired)
            {
                if (_timer is not null)
                {
                    var completed = MovesCompleted(_sideToMove);
                    var (period, _) = TimeControl.FindPeriod(_periods, completed);
                    var (nextPeriod, movesInNextPeriod) = TimeControl.FindPeriod(_periods, completed + 1);
                    var remaining = AddTime(Remaining(_state, _sideToMove), _periods[period].Increment);
                    if (movesInNextPeriod == 0)
                        remaining = AddTime(remaining, PeriodAllocation(nextPeriod));
                    _state = WithRemaining(_state, _sideToMove, remaining);
                }

                if (_sideToMove == Side.Black)
                    _moveNumber++;
                _sideToMove = Opponent(_sideToMove);
            }

            ResetTimer();
            state = _timer is null ? null : _state;
        }

        NotifyExpiry(expired);
        return state;
    }

    /// <summary>
    /// Restores a position using its one-based full move number and the side to move.
    /// Missing clock values default to that side's current period allocation.
    /// </summary>
    public void SetPosition(Side sideToMove, ClockState? clockState, int moveNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(moveNumber, 1);
        if (sideToMove is not (Side.White or Side.Black))
            throw new ArgumentOutOfRangeException(nameof(sideToMove));
        if (clockState?.WhiteRemaining < TimeSpan.Zero || clockState?.BlackRemaining < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(clockState));

        Side? expired = null;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sideToMove = sideToMove;
            _moveNumber = moveNumber;
            _expired = false;
            if (_timer is not null)
            {
                _state = new ClockState(
                    clockState?.WhiteRemaining ?? PeriodAllocation(TimeControl.FindPeriod(_periods, MovesCompleted(Side.White)).Index),
                    clockState?.BlackRemaining ?? PeriodAllocation(TimeControl.FindPeriod(_periods, MovesCompleted(Side.Black)).Index));
                _startedAt = _timeProvider.GetTimestamp();
                expired = UpdateState(_startedAt);
                ResetTimer();
            }
        }

        NotifyExpiry(expired);
    }

    private void OnTimer(object? _)
    {
        Side? expired;
        ClockState state;
        bool ticked;
        lock (_gate)
        {
            if (!_running)
                return;

            expired = UpdateState(_timeProvider.GetTimestamp());
            state = _state;
            ticked = _displayedSeconds != DisplayedSeconds(Remaining(state, _sideToMove));
            ResetTimer();
        }

        if (ticked)
            Tick?.Invoke(this, state);
        NotifyExpiry(expired);
    }

    private Side? UpdateState(long timestamp)
    {
        if (!_running)
            return null;

        _state = ReadState(timestamp);
        _startedAt = timestamp;
        if (Remaining(_state, _sideToMove) > TimeSpan.Zero)
            return null;

        _running = false;
        _expired = true;
        return _sideToMove;
    }

    private ClockState ReadState(long timestamp)
    {
        if (!_running)
            return _state;

        var remaining = Remaining(_state, _sideToMove);
        var elapsed = _timeProvider.GetElapsedTime(_startedAt, timestamp);
        var used = elapsed < remaining ? elapsed : remaining;
        var state = WithRemaining(_state, _sideToMove, remaining - used);
        if (IsHourglass(TimeControl.FindPeriod(_periods, MovesCompleted(_sideToMove)).Index))
        {
            var opponent = Opponent(_sideToMove);
            state = WithRemaining(state, opponent, AddTime(Remaining(state, opponent), used));
        }

        return state;
    }

    private void ResetTimer()
    {
        if (_timer is null)
            return;

        var due = Timeout.InfiniteTimeSpan;
        if (_running)
        {
            var remaining = Remaining(_state, _sideToMove);
            _displayedSeconds = DisplayedSeconds(remaining);
            var ticks = remaining.Ticks % TimeSpan.TicksPerSecond;
            // System timers use whole milliseconds. Round up so an early callback cannot spin.
            due = TimeSpan.FromMilliseconds(remaining == TimeSpan.Zero ? 0 : ticks == 0 ? 1000 :
                (ticks + TimeSpan.TicksPerMillisecond - 1) / TimeSpan.TicksPerMillisecond);
        }

        _timer.Change(due, Timeout.InfiniteTimeSpan);
    }

    private long MovesCompleted(Side side)
        => _moveNumber - 1 + (side == Side.White && _sideToMove == Side.Black ? 1 : 0);

    private bool IsHourglass(int period)
        => _mode == TimeControlMode.Hourglass && period == _periods.Length - 1;

    private TimeSpan PeriodAllocation(int period)
        => IsHourglass(period)
            ? TimeSpan.FromTicks(_periods[period].Duration.Ticks / 2)
            : _periods[period].Duration;

    private static Side Opponent(Side side) => side == Side.White ? Side.Black : Side.White;

    private static TimeSpan Remaining(ClockState state, Side side)
        => (side == Side.White ? state.WhiteRemaining : state.BlackRemaining).GetValueOrDefault();

    private static ClockState WithRemaining(ClockState state, Side side, TimeSpan time)
        => side == Side.White ? state with { WhiteRemaining = time } : state with { BlackRemaining = time };

    private static TimeSpan AddTime(TimeSpan left, TimeSpan right)
        => right > TimeSpan.MaxValue - left ? TimeSpan.MaxValue : left + right;

    private static long DisplayedSeconds(TimeSpan remaining)
        => remaining.Ticks / TimeSpan.TicksPerSecond + (remaining.Ticks % TimeSpan.TicksPerSecond == 0 ? 0 : 1);

    private void NotifyExpiry(Side? side)
    {
        if (side is { } expired)
            TimeExpired?.Invoke(this, expired);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            if (_running)
                _state = ReadState(_timeProvider.GetTimestamp());
            _running = false;
            _disposed = true;
            _timer?.Dispose();
        }
    }
}
