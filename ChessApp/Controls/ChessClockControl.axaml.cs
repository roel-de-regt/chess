using System;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Chess.Core;
using Chess.Games;

namespace ChessApp.Controls;

public partial class ChessClockControl : UserControl
{
    public static readonly StyledProperty<bool> IsFlippedProperty =
        AvaloniaProperty.Register<ChessClockControl, bool>(nameof(IsFlipped));

    private static readonly Geometry PlayIcon = Geometry.Parse("M2,0 L16,8 L2,16 Z");
    private static readonly Geometry PauseIcon = Geometry.Parse("M2,0 H7 V16 H2 Z M10,0 H15 V16 H10 Z");
    private static readonly Geometry StopIcon = Geometry.Parse("M0,0 H16 V16 H0 Z");

    private ClockState? _state;

    public ChessClockControl()
    {
        InitializeComponent();
        RefreshFaces();
    }

    public event EventHandler? ToggleRequested;

    public bool IsFlipped
    {
        get => GetValue(IsFlippedProperty);
        set => SetValue(IsFlippedProperty, value);
    }

    public void ShowTimes(ClockState? state)
    {
        _state = state;
        RefreshFaces();
    }

    public void ShowControl(bool hasClock, bool hasStarted, bool isRunning, bool canToggle, bool hasExpired,
        bool waitsForFirstTouch = false, bool isGameFinished = false)
    {
        ToggleButton.IsVisible = hasClock;
        var isStopped = hasExpired || isGameFinished;
        ToggleButton.IsEnabled = canToggle && !isStopped;
        ToggleIcon.Data = isStopped ? StopIcon : isRunning ? PauseIcon : PlayIcon;
        var label = hasExpired ? "Time expired" : isGameFinished ? "Game over" :
            waitsForFirstTouch ? "Touch a piece to start" :
            isRunning ? "Pause" : hasStarted ? "Resume" : "Start";
        AutomationProperties.SetName(ToggleButton, label);
        ToolTip.SetTip(ToggleButton, label);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsFlippedProperty)
            RefreshFaces();
    }

    private void RefreshFaces()
    {
        ShowFace(TopSide, TopTime, IsFlipped ? Side.White : Side.Black);
        ShowFace(BottomSide, BottomTime, IsFlipped ? Side.Black : Side.White);
    }

    private void ShowFace(TextBlock label, TextBlock time, Side side)
    {
        label.Text = side == Side.White ? "White" : "Black";
        var remaining = side == Side.White ? _state?.WhiteRemaining : _state?.BlackRemaining;
        time.Text = FormatTime(remaining);
    }

    private static string FormatTime(TimeSpan? remaining)
    {
        if (remaining is not { } time)
            return "—";

        if (time < TimeSpan.FromMinutes(1))
        {
            var tenths = time.Ticks / (TimeSpan.TicksPerSecond / 10);
            return (tenths / 10m).ToString("0.0", CultureInfo.CurrentCulture) + "s";
        }

        var seconds = time.Ticks / TimeSpan.TicksPerSecond;
        if (time.Ticks % TimeSpan.TicksPerSecond != 0)
            seconds++;
        return seconds >= 3600
            ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
            : $"{seconds / 60}:{seconds % 60:00}";
    }

    private void Toggle_Click(object? sender, RoutedEventArgs e)
        => ToggleRequested?.Invoke(this, EventArgs.Empty);
}
