using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Chess.Games;

namespace ChessApp.Controls;

public partial class GameNotationControl : UserControl
{
    public static readonly StyledProperty<Game?> GameProperty =
        AvaloniaProperty.Register<GameNotationControl, Game?>(nameof(Game));

    public static readonly StyledProperty<GamePosition?> CurrentPositionProperty =
        AvaloniaProperty.Register<GameNotationControl, GamePosition?>(
            nameof(CurrentPosition), defaultBindingMode: BindingMode.TwoWay);

    private readonly GameNotationLayout _layout = new();
    private readonly Dictionary<GamePosition, Button> _moveButtons = new(ReferenceEqualityComparer.Instance);
    private Game? _subscribedGame;
    private Game? _displayedGame;
    private Button? _highlighted;
    private GamePosition? _editorPosition;
    private bool _refreshPending;
    private bool _revealPending;

    public Game? Game
    {
        get => GetValue(GameProperty);
        set => SetValue(GameProperty, value);
    }

    public GamePosition? CurrentPosition
    {
        get => GetValue(CurrentPositionProperty);
        set => SetValue(CurrentPositionProperty, value);
    }

    /// <summary>Raised when the user selects a position by choosing a move or navigating.</summary>
    public event EventHandler<GamePosition>? PositionSelected;

    public GameNotationControl()
    {
        InitializeComponent();
        FirstButton.Click += (_, _) => NavigateFromToolbar(Key.Home);
        PreviousButton.Click += (_, _) => NavigateFromToolbar(Key.Left);
        NextButton.Click += (_, _) => NavigateFromToolbar(Key.Right);
        LastButton.Click += (_, _) => NavigateFromToolbar(Key.End);
        AddHandler(KeyDownEvent, OnNavigationKey, RoutingStrategies.Tunnel);
        LayoutUpdated += RevealSelection;
        UpdateNavigation(null);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe(Game);
        _revealPending = true;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Subscribe(null);
        CloseEditor();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GameProperty && this.IsAttachedToVisualTree())
        {
            Subscribe(Game);
            QueueRefresh();
        }
        else if (change.Property == CurrentPositionProperty && this.IsAttachedToVisualTree())
        {
            _revealPending = true;
            UpdateSelection();
            if (ReferenceEquals(Game, _displayedGame) && IsDisplayed(CurrentPosition))
                RevealSelection(null, EventArgs.Empty);
            else
                QueueRefresh();
        }
    }

    private void Subscribe(Game? game)
    {
        if (_subscribedGame is not null)
            _subscribedGame.Changed -= OnGameChanged;

        _subscribedGame = game;
        if (game is not null)
            game.Changed += OnGameChanged;
    }

    private void OnGameChanged(object? sender, EventArgs e) => QueueRefresh();

    // Coalesce a batch of edits and allow both bindings to settle when replacing the game.
    private void QueueRefresh()
    {
        if (_refreshPending) return;
        _refreshPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _refreshPending = false;
            if (this.IsAttachedToVisualTree())
                Refresh();
        });
    }

    private void Refresh()
    {
        var changedGame = !ReferenceEquals(_displayedGame, Game);
        if (_highlighted is { } selected && selected.IsArrangeValid &&
            selected.TranslatePoint(default, NotationScroll) is { } origin &&
            origin.Y >= 0 && origin.Y + selected.Bounds.Height <= NotationScroll.Viewport.Height)
        {
            _revealPending = true;
        }

        _displayedGame = Game;
        if (NotationBlocks.IsKeyboardFocusWithin)
            Focus();
        _highlighted = null;
        _moveButtons.Clear();
        NotationBlocks.Children.Clear();

        if (Game is { } game)
        {
            foreach (var block in GameNotationLayout.Read(game))
                NotationBlocks.Children.Add(CreateBlock(block));
        }

        if (_editorPosition is not null && !IsDisplayed(_editorPosition))
            CloseEditor();

        if (changedGame)
        {
            NotationScroll.Offset = default;
            _revealPending = true;
        }

        var position = CurrentPosition;
        while (position is not null && ReferenceEquals(position.Game, Game) && !IsDisplayed(position))
            position = position.IncomingMove?.From;
        if (!IsDisplayed(position))
            position = Game?.InitialPosition;

        SelectPosition(position);
        UpdateSelection();
    }

    private bool IsDisplayed(GamePosition? position)
        => position is not null &&
           (ReferenceEquals(position, _displayedGame?.InitialPosition) || _moveButtons.ContainsKey(position));

    private void SelectPosition(GamePosition? position)
    {
        if (!ReferenceEquals(position, CurrentPosition))
            SetCurrentValue(CurrentPositionProperty, position);
    }

    private void SelectPositionFromInput(GamePosition position)
    {
        SelectPosition(position);
        PositionSelected?.Invoke(this, position);
    }

    private void UpdateSelection()
    {
        _highlighted?.Classes.Remove("selected");
        _highlighted = CurrentPosition is { } position ? _moveButtons.GetValueOrDefault(position) : null;
        _highlighted?.Classes.Add("selected");
        UpdateNavigation(IsDisplayed(CurrentPosition) ? CurrentPosition : null);
    }

    private void RevealSelection(object? sender, EventArgs e)
    {
        if (!_revealPending || _refreshPending) return;
        if (_highlighted is { } button)
        {
            if (!button.IsArrangeValid || button.Bounds.Height <= 0 || NotationScroll.Viewport.Height <= 0)
                return;
            button.BringIntoView();
        }
        else if (CurrentPosition is not null && ReferenceEquals(CurrentPosition, Game?.InitialPosition))
        {
            NotationScroll.Offset = default;
        }

        _revealPending = false;
    }

    private void UpdateNavigation(GamePosition? position)
    {
        FirstButton.IsEnabled = PreviousButton.IsEnabled = position?.IncomingMove is not null;
        NextButton.IsEnabled = LastButton.IsEnabled = position?.Continuation is not null;
    }

    private void OnNavigationKey(object? sender, KeyEventArgs e)
    {
        if (!NotationEditor.IsKeyboardFocusWithin && e.KeyModifiers == KeyModifiers.None &&
            e.Key is Key.Home or Key.Left or Key.Right or Key.End)
        {
            Navigate(e.Key);
            e.Handled = true;
        }
    }

    private void Navigate(Key key)
    {
        if (!ReferenceEquals(Game, _displayedGame) || !IsDisplayed(CurrentPosition)) return;

        var position = CurrentPosition!;
        var target = key switch
        {
            Key.Home => Game?.InitialPosition,
            Key.Left => position.IncomingMove?.From,
            Key.Right => position.Continuation?.To,
            Key.End => LastPosition(position),
            _ => null
        };
        if (target is not null && !ReferenceEquals(target, position))
            SelectPositionFromInput(target);
    }

    private void NavigateFromToolbar(Key key)
    {
        Focus();
        Navigate(key);
    }

    private static GamePosition LastPosition(GamePosition position)
    {
        while (position.Continuation is { } move)
            position = move.To;
        return position;
    }

    private Control CreateBlock(GameNotationLayout.Block block)
    {
        // Cap indentation so deeply nested lines still have room on narrow panels.
        var indent = Math.Min(block.Depth, 5) * 9;
        switch (block)
        {
            case GameNotationLayout.MainRow row:
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("52,*,*") };
                var number = new TextBlock { Text = row.White is null ? $"{row.Number}..." : $"{row.Number}." };
                number.Classes.Add("notationNumber");
                var gutter = new Border { Child = number };
                gutter.Classes.Add("notationNumberGutter");
                grid.Children.Add(gutter);
                AddMainMove(grid, row.White, 1);
                AddMainMove(grid, row.Black, 2);
                return grid;

            case GameNotationLayout.Variation variation:
                var panel = new WrapPanel { Margin = new Thickness(indent, 1, 0, 1) };
                panel.Classes.Add("notationVariation");
                foreach (var entry in variation.Moves)
                    panel.Children.Add(CreateMove(entry.Move, entry.Prefix, isMain: false));
                return panel;

            case GameNotationLayout.Comment comment:
                var text = new TextBlock { Text = comment.Text, Margin = new Thickness(indent + 5, 1, 4, 2) };
                text.Classes.Add("notationComment");
                return text;

            default:
                throw new ArgumentOutOfRangeException(nameof(block));
        }
    }

    private void AddMainMove(Grid grid, GameMove? move, int column)
    {
        if (move is null) return;
        var button = CreateMove(move, "", isMain: true);
        Grid.SetColumn(button, column);
        grid.Children.Add(button);
    }

    private Button CreateMove(GameMove move, string prefix, bool isMain)
    {
        var label = prefix + _layout.MoveText(move);
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap };
        if (GameNotationLayout.CaptureSymbol(move) is { } symbol)
        {
            text.Inlines!.Add(new Run(label + "\u00A0"));
            text.Inlines.Add(new Run($"{symbol}\uFE0E") { FontSize = FontSize + 3 });
            label += $" {symbol}";
        }
        else
        {
            text.Text = label;
        }

        var button = new Button { Content = text };
        if (move.Origin == MoveOrigin.OpeningBook)
        {
            button.Classes.Add("notationBook");
            ToolTip.SetTip(button, "Opening book");
            label += ", opening book";
        }
        AutomationProperties.SetName(button, label);
        button.Classes.Add("notationMove");
        button.Classes.Add(isMain ? "notationMain" : "notationVariationMove");
        _moveButtons.Add(move.To, button);
        button.Click += (_, _) => SelectPositionFromInput(move.To);
        var menu = new ContextMenu();
        menu.Opening += (_, _) => PopulateMenu(menu, move);
        button.ContextMenu = menu;
        return button;
    }

    private void PopulateMenu(ContextMenu menu, GameMove move)
    {
        menu.Items.Clear();

        void Add(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) =>
            {
                if (!_refreshPending && IsDisplayed(move.To))
                    action();
            };
            menu.Items.Add(item);
        }

        if (move.FindVariationStart() is { } variation)
        {
            Add("Promote variation one level", () => move.PromoteVariation());
            if (variation.From.IncomingMove?.FindVariationStart() is not null)
                Add("Promote variation to the main line", () => move.PromoteVariation(toMainLine: true));
            Add("Delete variation", move.DeleteVariation);
        }

        if (move.To.Continuation is not null)
            Add("Delete all continuations", move.To.RemoveContinuation);

        Add("Edit move comment", () => OpenEditor(move, annotations: false));
        Add("Edit move annotations", () => OpenEditor(move, annotations: true));
    }

    private void OpenEditor(GameMove move, bool annotations)
    {
        _editorPosition = move.To;
        var title = annotations ? "Move annotations (NAG numbers 0–255)" : "Move comment";
        var originalText = annotations ? string.Join(" ", move.Annotations) : string.Join("\n", move.Comments);
        var input = new TextBox
        {
            Text = originalText,
            AcceptsReturn = !annotations,
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = 100
        };
        AutomationProperties.SetName(input, title);
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var save = new Button { Content = "Save" };
        var cancel = new Button { Content = "Cancel" };
        var actions = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 4,
            Children = { save, cancel }
        };
        NotationEditor.Content = new StackPanel
        {
            Margin = new Thickness(4), Spacing = 3,
            Children = { new TextBlock { Text = title }, input, error, actions }
        };

        save.Click += (_, _) =>
        {
            if (_refreshPending || !IsDisplayed(move.To)) return;
            var text = input.Text ?? "";
            if (string.Equals(text, originalText, StringComparison.Ordinal))
            {
                CloseEditor();
                Focus();
                return;
            }

            if (annotations)
            {
                var values = new List<int>();
                foreach (var token in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!byte.TryParse(token.AsSpan(token.StartsWith('$') ? 1 : 0),
                            NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                    {
                        error.Text = "Enter space-separated NAG numbers from 0 to 255.";
                        error.IsVisible = true;
                        return;
                    }
                    values.Add(value);
                }
                move.Annotations.Clear();
                move.Annotations.AddRange(values);
            }
            else
            {
                if (text.Contains('}') && text.AsSpan().IndexOfAny('\r', '\n') >= 0)
                {
                    error.Text = "Keep comments containing } on a single line for PGN export.";
                    error.IsVisible = true;
                    return;
                }
                move.Comments.Clear();
                if (!string.IsNullOrWhiteSpace(text))
                    move.Comments.Add(text);
            }

            CloseEditor();
            Focus();
            move.From.Game.NotifyChanged();
        };
        cancel.Click += (_, _) =>
        {
            CloseEditor();
            Focus();
        };
        input.Focus();
    }

    private void CloseEditor()
    {
        _editorPosition = null;
        NotationEditor.Content = null;
    }
}
