using System;
using System.IO;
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

    private readonly GamePreferences _preferences;
    private string _pgnTimeControl;

    public NewGameDialog()
        : this(GamePreferences.Default)
    {
    }

    internal NewGameDialog(GamePreferences preferences)
    {
        InitializeComponent();
        _preferences = preferences;
        SelectSide(preferences.HumanSide);
        PopulateBooks();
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

    private void PopulateBooks()
    {
        BookSelector.Items.Add(new ComboBoxItem { Content = "Disabled" });
        var selected = _preferences.MaxBookPly > 0 ? _preferences.OpeningBookPath : null;
        var directory = Path.Combine(AppContext.BaseDirectory, "Books");
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory)
                         .Where(file => file.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                         .Order(StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(file);
                var path = "Books/" + name;
                var item = new ComboBoxItem { Content = name, Tag = path };
                BookSelector.Items.Add(item);
                if (selected == file || selected?.Replace('\\', '/') == path)
                    BookSelector.SelectedItem = item;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The application can run without an accessible Books directory.
        }

        // Keep a manually configured external book available when changing other settings.
        if (BookSelector.SelectedIndex < 0 && !string.IsNullOrWhiteSpace(selected) &&
            File.Exists(Path.Combine(AppContext.BaseDirectory, selected)))
        {
            var external = new ComboBoxItem { Content = Path.GetFileName(selected), Tag = selected };
            BookSelector.Items.Add(external);
            BookSelector.SelectedItem = external;
        }

        if (BookSelector.SelectedIndex < 0)
            BookSelector.SelectedIndex = 0;
        BookDepth.Value = _preferences.MaxBookPly > 0 ? _preferences.MaxBookPly : GamePreferences.Default.MaxBookPly;
        BookDepth.IsEnabled = BookSelector.SelectedIndex > 0;
        BookSelector.SelectionChanged += (_, _) => BookDepth.IsEnabled = BookSelector.SelectedIndex > 0;
    }

    private void SelectSide(Side side)
    {
        if (side == Side.Black)
            PlayBlack.IsChecked = true;
        else
            PlayWhite.IsChecked = true;
    }

    private void StartGame_Click(object? sender, RoutedEventArgs e)
        => Close(_preferences with
        {
            PgnTimeControl = _pgnTimeControl,
            HumanSide = PlayBlack.IsChecked == true ? Side.Black : Side.White,
            OpeningBookPath = (BookSelector.SelectedItem as ComboBoxItem)?.Tag as string,
            MaxBookPly = (int)(BookDepth.Value ?? GamePreferences.Default.MaxBookPly)
        });

    private void Cancel_Click(object? sender, RoutedEventArgs e)
        => Close();
}
