using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Chess.Core;

namespace ChessApp;

public partial class NewGameDialog : Window
{
    private static readonly (string Category, (string Label, string Pgn)[] Choices)[] Presets =
    [
        ("Unlimited", [("No clock", "-")]),
        ("Bullet", [("1 min", "60"), ("2+1", "120+1")]),
        ("Blitz", [("3 min", "180"), ("3+2", "180+2"), ("5 min", "300"), ("5+3", "300+3")]),
        ("Rapid", [("10 min", "600"), ("10+5", "600+5"), ("15+10", "900+10")]),
        ("Classical", [("30 min", "1800"), ("30+20", "1800+20"), ("60+30", "3600+30")]),
        ("Handicap", [("Human 15 min / Computer 5 min", GamePreferences.Human15Computer5)]),
        ("Hourglass", [("60 sec", "*60")])
    ];

    private string _pgnTimeControl;

    public NewGameDialog()
        : this(GamePreferences.Default)
    {
    }

    internal NewGameDialog(GamePreferences preferences)
    {
        InitializeComponent();
        SelectSide(preferences.HumanSide);
        _pgnTimeControl = Presets.Any(preset => preset.Choices.Any(choice => choice.Pgn == preferences.PgnTimeControl))
            ? preferences.PgnTimeControl
            : GamePreferences.Default.PgnTimeControl;

        foreach (var (category, choices) in Presets)
        {
            var row = TimeControls.RowDefinitions.Count;
            TimeControls.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock { Text = category, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(label, row);
            TimeControls.Children.Add(label);

            var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            Grid.SetRow(options, row);
            Grid.SetColumn(options, 1);
            TimeControls.Children.Add(options);

            foreach (var (text, pgn) in choices)
            {
                var option = new RadioButton { Content = text, GroupName = "TimeControl", MinWidth = 68 };
                Avalonia.Automation.AutomationProperties.SetName(option, $"{category} {text}");
                option.IsCheckedChanged += (_, _) =>
                {
                    if (option.IsChecked == true)
                        _pgnTimeControl = pgn;
                };
                options.Children.Add(option);
                option.IsChecked = pgn == _pgnTimeControl;
            }
        }
    }

    private void SelectSide(Side side)
    {
        if (side == Side.Black)
            PlayBlack.IsChecked = true;
        else
            PlayWhite.IsChecked = true;
    }

    private void StartGame_Click(object? sender, RoutedEventArgs e)
        => Close(new GamePreferences(_pgnTimeControl, PlayBlack.IsChecked == true ? Side.Black : Side.White));

    private void Cancel_Click(object? sender, RoutedEventArgs e)
        => Close();
}
