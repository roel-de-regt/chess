using System;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Chess.Core;
using Chess.Games;

namespace ChessApp.Controls;

public partial class ChessClockControl : UserControl
{
    public static readonly StyledProperty<bool> IsFlippedProperty =
        AvaloniaProperty.Register<ChessClockControl, bool>(nameof(IsFlipped));

    private PositionEvaluation? _evaluation;
    private ClockState? _state;

    public ChessClockControl()
    {
        InitializeComponent();
        Track.SizeChanged += (_, _) => UpdateBar();
        RefreshFaces();
    }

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

    public void ShowEvaluation(bool visible, PositionEvaluation? evaluation)
    {
        EvaluationPanel.IsVisible = visible;
        _evaluation = evaluation;
        UpdateBar();
    }

    private void UpdateBar()
    {
        var bar = EvaluationBar.Create(_evaluation, IsFlipped);
        MateBadge.IsVisible = bar.Label is not null;
        Score.Text = bar.Label;
        WhiteFill.VerticalAlignment = bar.WhiteOnTop
            ? Avalonia.Layout.VerticalAlignment.Top : Avalonia.Layout.VerticalAlignment.Bottom;
        WhiteFill.Height = Track.Bounds.Height * bar.WhiteFraction;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsFlippedProperty)
        {
            RefreshFaces();
            UpdateBar();
        }
    }

    private void RefreshFaces()
    {
        ShowFace(TopTime, IsFlipped ? Side.White : Side.Black);
        ShowFace(BottomTime, IsFlipped ? Side.Black : Side.White);
    }

    private void ShowFace(TextBlock time, Side side)
    {
        var remaining = side == Side.White ? _state?.WhiteRemaining : _state?.BlackRemaining;
        time.Text = FormatTime(remaining);
        AutomationProperties.SetName(time, $"{(side == Side.White ? "White" : "Black")} {time.Text}");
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
}
