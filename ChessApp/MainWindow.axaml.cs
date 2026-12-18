using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Chess.Core;
using Chess.Games;
using Chess.Games.Notation;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;

namespace ChessApp;

public partial class MainWindow : Window
{
    private static readonly FilePickerFileType PgnFiles = new("Portable Game Notation")
    {
        Patterns = ["*.pgn"]
    };

    private readonly GameController _controller = new(action => Dispatcher.UIThread.Post(action))
    {
        WhitePlayer = PlayerType.Human,
        BlackPlayer = PlayerType.Computer
    };
    private readonly NativeMenuItem _playWhiteMenuItem = new()
    {
        Header = "Play White",
        ToggleType = MenuItemToggleType.Radio
    };
    private readonly NativeMenuItem _playBlackMenuItem = new()
    {
        Header = "Play Black",
        ToggleType = MenuItemToggleType.Radio
    };
    private readonly NativeMenuItem _undoMoveMenuItem = new()
    {
        Header = "Undo Move",
        Gesture = new KeyGesture(Key.Z, KeyModifiers.Meta)
    };
    private readonly NativeMenuItem _redoMoveMenuItem = new()
    {
        Header = "Redo Move",
        Gesture = new KeyGesture(Key.Z, KeyModifiers.Meta | KeyModifiers.Shift)
    };
    private readonly NativeMenuItem _gameNotationMenuItem = new()
    {
        Header = "Game Notation",
        ToggleType = MenuItemToggleType.CheckBox
    };
    private readonly PositionAnalysis _analysis = new();
    private readonly AnalysisSettings _analysisSettings = new(4);
    private readonly NativeMenuItem _pause = new();
    private readonly NativeMenuItem _evaluation = new()
    {
        Header = "Show Evaluation Bar",
        ToggleType = MenuItemToggleType.CheckBox
    };
    private readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly Dictionary<int, NativeMenuItem> _animationSpeeds = new();
    private bool _syncingNotation;
    private readonly DispatcherTimer _clockDisplayTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly string _preferencesPath;
    private GamePreferences _gamePreferences = GamePreferences.Default;
    private IStorageFile? _saveFile;
    private string? _suggestedFileName;
    private bool _fileActionInProgress;
    private GamePosition? _livePosition;

    public MainWindow()
        : this(GamePreferences.FilePath)
    {
    }

    internal MainWindow(string preferencesPath)
    {
        _preferencesPath = preferencesPath;
        InitializeComponent();
        var moveMenu = new NativeMenuItem
        {
            Header = "Move",
            Menu = new NativeMenu { Items = { _undoMoveMenuItem, _redoMoveMenuItem, new NativeMenuItemSeparator(), _pause } }
        };
        var animationMenu = new NativeMenu();
        foreach (var (name, milliseconds) in new[] { ("Off", 0), ("Fast", 100), ("Normal", 175), ("Slow", 300) })
        {
            var item = new NativeMenuItem { Header = name, ToggleType = MenuItemToggleType.Radio };
            item.Click += async (_, _) =>
            {
                _gamePreferences = _gamePreferences with { MoveAnimationMs = milliseconds };
                ApplyAnimationSpeed();
                await SavePreferencesAsync();
            };
            _animationSpeeds.Add(milliseconds, item);
            animationMenu.Items.Add(item);
        }

        var optionsMenu = new NativeMenuItem
        {
            Header = "Options",
            Menu = new NativeMenu
            {
                Items =
                {
                    _playWhiteMenuItem, _playBlackMenuItem, new NativeMenuItemSeparator(),
                    new NativeMenuItem { Header = "Move Animation", Menu = animationMenu }
                }
            }
        };
        var menu = NativeMenu.GetMenu(this)!;
        menu.Items.Insert(1, moveMenu);
        menu.Items.Insert(2, optionsMenu);
        menu.Items.Add(new NativeMenuItem
        {
            Header = "View",
            Menu = new NativeMenu { Items = { _gameNotationMenuItem, _evaluation } }
        });
        _gameNotationMenuItem.Click += GameNotation_Click;
        _playWhiteMenuItem.Click += async (_, _) => await RunTurnsAsync(() => _controller.SetHumanSideAsync(Side.White));
        _playBlackMenuItem.Click += async (_, _) => await RunTurnsAsync(() => _controller.SetHumanSideAsync(Side.Black));
        _undoMoveMenuItem.Click += (_, _) => NavigateGame(_controller.UndoMove);
        _redoMoveMenuItem.Click += (_, _) => NavigateGame(_controller.RedoMove);

        GameNotation.PropertyChanged += (_, change) =>
        {
            if (!_syncingNotation && change.Property == Controls.GameNotationControl.CurrentPositionProperty && GameNotation.IsVisible)
                DisplayBoard();
        };
        GameNotation.PositionSelected += (_, position) => _controller.ResumeAfterComputerMove(position);
        _controller.StateChanged += (_, _) => SyncGame();
        _controller.ClockTicked += (_, _) => DisplayClock();
        _clockDisplayTimer.Tick += (_, _) => DisplayClock();
        _noticeTimer.Tick += (_, _) =>
        {
            CopyNotice.IsVisible = false;
            _noticeTimer.Stop();
        };
        _evaluation.Click += async (_, _) =>
        {
            _gamePreferences = _gamePreferences with { ShowEvaluationBar = !_gamePreferences.ShowEvaluationBar };
            RefreshEvaluation();
            await SavePreferencesAsync();
        };
        PausedOverlay.Click += async (_, _) => await RunTurnsAsync(_controller.ToggleClockAsync);
        _pause.Click += async (_, _) => await RunTurnsAsync(_controller.ToggleClockAsync);
        SyncGame();
        ChessBoard.PieceTouched += (_, _) =>
        {
            _controller.TouchPiece();
            DisplayGameResult();
        };
        ChessBoard.MoveRequested += OnMoveRequested;
        Opened += OnOpened;
        Closed += (_, _) =>
        {
            _clockDisplayTimer.Stop();
            _noticeTimer.Stop();
            _analysis.Dispose();
            _controller.Dispose();
            _saveFile?.Dispose();
        };
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        _gamePreferences = GamePreferences.Load(_preferencesPath);
        ApplyAnimationSpeed();
        SetGameNotationVisible(_gamePreferences.ShowGameNotation);
        await StartGameAsync(_gamePreferences);
    }

    private async void NewGame_Click(object? sender, EventArgs e)
        => await RunFileActionAsync("Could not start game", NewGameAsync);

    private async Task NewGameAsync()
    {
        var currentSide = _controller.BlackPlayer == PlayerType.Human ? Side.Black : Side.White;
        var dialog = new NewGameDialog(_gamePreferences with { HumanSide = currentSide });
        if (await dialog.ShowDialog<GamePreferences?>(this) is not { } selection)
            return;

        selection.Save(_preferencesPath);
        _gamePreferences = selection;
        await StartGameAsync(selection);
    }

    private Task StartGameAsync(GamePreferences preferences)
    {
        var path = preferences.OpeningBookPath;
        _controller.OpeningBook.Configure(string.IsNullOrWhiteSpace(path) ? null :
            System.IO.Path.Combine(AppContext.BaseDirectory, path), preferences.MaxBookPly);
        return SetGameAsync(preferences.CreateGame(), null, preferences.HumanSide);
    }

    private async void OpenGame_Click(object? sender, EventArgs e)
        => await RunFileActionAsync("Could not open game", OpenGameAsync);

    private async void SaveGame_Click(object? sender, EventArgs e)
        => await RunFileActionAsync("Could not save game", SaveGameAsync);

    private async void SaveGameAs_Click(object? sender, EventArgs e)
        => await RunFileActionAsync("Could not save game", SaveGameAsAsync);

    private async Task OpenGameAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open PGN game",
            FileTypeFilter = [PgnFiles, FilePickerFileTypes.All],
            AllowMultiple = false
        });

        if (files.Count == 0)
            return;

        using var file = files[0];
        await using var stream = await file.OpenReadAsync();
        using var reader = new StreamReader(stream, leaveOpen: true);
        var game = new PgnReader(reader).ReadGame()
            ?? throw new FormatException("The selected file contains no PGN game.");

        // The source may contain other games, so saving an imported game uses the save picker.
        await SetGameAsync(game, file.Name);
    }

    private Task SaveGameAsync()
        => _saveFile is { } file ? WriteGameAsync(file) : SaveGameAsAsync();

    private async Task SaveGameAsAsync()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save PGN game",
            SuggestedFileName = _suggestedFileName ?? "Game.pgn",
            DefaultExtension = "pgn",
            FileTypeChoices = [PgnFiles],
            ShowOverwritePrompt = true
        });

        if (file is null)
            return;

        try
        {
            await WriteGameAsync(file);
        }
        catch
        {
            file.Dispose();
            throw;
        }

        _saveFile?.Dispose();
        _saveFile = file;
        _suggestedFileName = file.Name;
    }

    private async void CopyPgn_Click(object? sender, EventArgs e)
    {
        try
        {
            var clipboard = Clipboard ?? throw new NotSupportedException("Clipboard unavailable.");
            await clipboard.SetTextAsync(GameExport.ClipboardText(_controller.Game));
            CopyNotice.IsVisible = true;
            _noticeTimer.Stop();
            _noticeTimer.Start();
        }
        catch (Exception ex)
        {
            await MessageBoxManager.GetMessageBoxStandard("Could not copy PGN", ex.Message, ButtonEnum.Ok)
                .ShowWindowDialogAsync(this);
        }
    }

    private async Task WriteGameAsync(IStorageFile file)
    {
        await using var stream = await file.OpenWriteAsync();
        await GameExport.WriteAsync(_controller.Game, stream);
    }

    private async Task RunFileActionAsync(string title, Func<Task> action)
    {
        if (_fileActionInProgress)
            return;

        _fileActionInProgress = true;
        try
        {
            await action();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or NotSupportedException)
        {
            var message = MessageBoxManager.GetMessageBoxStandard(title, ex.Message, ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error);
            await message.ShowWindowDialogAsync(this);
        }
        finally
        {
            _fileActionInProgress = false;
        }
    }

    private Task SetGameAsync(Game game, string? suggestedFileName, Side? humanSide = null)
    {
        _saveFile?.Dispose();
        _saveFile = null;
        _suggestedFileName = suggestedFileName;
        return RunTurnsAsync(() => _controller.LoadGameAsync(game, humanSide));
    }

    private async void GameNotation_Click(object? sender, EventArgs e)
    {
        var visible = !GameNotation.IsVisible;
        SetGameNotationVisible(visible);
        _gamePreferences = _gamePreferences with { ShowGameNotation = visible };
        await SavePreferencesAsync();
    }

    private void ApplyAnimationSpeed()
    {
        ChessBoard.FinishAnimation();
        var speed = _animationSpeeds.ContainsKey(_gamePreferences.MoveAnimationMs)
            ? _gamePreferences.MoveAnimationMs : GamePreferences.Default.MoveAnimationMs;
        ChessBoard.MoveDuration = TimeSpan.FromMilliseconds(speed);
        foreach (var (duration, item) in _animationSpeeds)
            item.IsChecked = duration == speed;
    }

    private async Task SavePreferencesAsync()
    {
        try
        {
            _gamePreferences.Save(_preferencesPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var message = MessageBoxManager.GetMessageBoxStandard(
                "Could not save preferences", ex.Message, ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error);
            await message.ShowWindowDialogAsync(this);
        }
    }

    private void SetGameNotationVisible(bool visible)
    {
        GameNotation.IsVisible = _gameNotationMenuItem.IsChecked = visible;
        if (GameNotation.IsVisible)
            GameNotation.CurrentPosition = _controller.CurrentPosition;

        UpdateGameLayout();
        DisplayBoard();
    }

    private void GameLayout_SizeChanged(object? sender, SizeChangedEventArgs e)
        => UpdateGameLayout();

    private void UpdateGameLayout()
    {
        var columns = GameLayout.ColumnDefinitions;
        var size = GameLayout.Bounds.Size;
        var clockWidth = Math.Min(152, size.Width * 0.28);
        var boardSpace = size.Width - clockWidth;
        var reservedNotation = GameNotation.IsVisible ? Math.Min(240, boardSpace * 0.4) : 0;
        var boardSide = Math.Min(size.Height, boardSpace - reservedNotation);
        var notationWidth = GameNotation.IsVisible ? Math.Min(360, boardSpace - boardSide) : 0;

        columns[1].Width = new GridLength(clockWidth);
        columns[2].Width = new GridLength(boardSide);
        columns[3].Width = new GridLength(notationWidth);
        ClockPanel.Height = ChessBoard.Height = GameNotation.Height = boardSide;
    }

    private void SyncGame()
    {
        _playWhiteMenuItem.IsChecked = _controller.WhitePlayer == PlayerType.Human;
        _playBlackMenuItem.IsChecked = _controller.BlackPlayer == PlayerType.Human;
        ClockPanel.IsFlipped = ChessBoard.IsFlipped = _playBlackMenuItem.IsChecked;

        var followLive = !GameNotation.IsVisible ||
                         !ReferenceEquals(GameNotation.Game, _controller.Game) ||
                         ReferenceEquals(GameNotation.CurrentPosition, _livePosition);

        _livePosition = _controller.CurrentPosition;
        _syncingNotation = true;
        try
        {
            GameNotation.Game = _controller.Game;
            if (followLive)
                GameNotation.CurrentPosition = _livePosition;
        }
        finally
        {
            _syncingNotation = false;
        }

        DisplayBoard(animate: followLive);
    }

    private void NavigateGame(Action navigate)
    {
        ChessBoard.FinishAnimation();
        navigate();
        GameNotation.CurrentPosition = _controller.CurrentPosition;
    }

    private void DisplayBoard(bool animate = false)
    {
        var position = DisplayedPosition;
        var isLive = ReferenceEquals(position, _controller.CurrentPosition);
        _undoMoveMenuItem.IsEnabled = _controller.CanUndoMove;
        _redoMoveMenuItem.IsEnabled = _controller.CanRedoMove;
        ChessBoard.DisplayTurn(position, isLive ? _controller.TimedOutSide : null,
            waitingForComputer: isLive && _controller.IsThinking,
            canHumanMove: isLive && _controller.CanHumanMove,
            animate: animate && isLive && !_controller.IsClockPaused);
        var paused = isLive && _controller.IsClockPaused && !_controller.IsGameFinished;
        ChessBoard.SetPositionVisible(!paused);
        PausedOverlay.IsVisible = paused;
        RefreshEvaluation();
        DisplayGameResult();
        DisplayClock();
    }

    private async void RefreshEvaluation()
    {
        var visible = _evaluation.IsChecked = _gamePreferences.ShowEvaluationBar;
        await _analysis.DisplayAsync(visible ? DisplayedPosition : null, _analysisSettings, _controller.IsThinking,
            result => ClockPanel.ShowEvaluation(visible, result));
    }

    private void DisplayGameResult()
    {
        var game = _controller.Game;
        var outcome = game.Result switch
        {
            GameResult.WhiteWins or GameResult.BlackLoosesOnTime => "1 – 0",
            GameResult.BlackWins or GameResult.WhiteLoosesOnTime => "0 – 1",
            GameResult.Draw => "½ – ½",
            _ => null
        };

        GameStatus.IsVisible = outcome is not null;
        GameStatus.Text = outcome is null ? null : $"{outcome} — {DescribeGameResult(game)}";
    }

    private static string DescribeGameResult(Game game)
    {
        var winner = game.Result is GameResult.WhiteWins or GameResult.BlackLoosesOnTime ? "White" : "Black";
        return game.Termination switch
        {
            GameTermination.Checkmate => $"{winner} wins by checkmate",
            GameTermination.Stalemate => "Draw by stalemate",
            GameTermination.ThreefoldRepetition => "Draw by threefold repetition",
            GameTermination.TimeForfeit => $"{winner} wins on time",
            GameTermination.Resignation => $"{winner} wins by resignation",
            GameTermination.DrawAgreement => "Draw by agreement",
            _ => game.Result == GameResult.Draw ? "Draw" : $"{winner} wins"
        };
    }

    private GamePosition DisplayedPosition => GameNotation.IsVisible
        ? GameNotation.CurrentPosition ?? _controller.CurrentPosition
        : _controller.CurrentPosition;

    private void DisplayClock()
    {
        var position = DisplayedPosition;
        var liveState = _controller.ClockState;
        var isLive = ReferenceEquals(position, _controller.CurrentPosition);
        var isRunning = _controller.IsClockRunning;
        ClockPanel.ShowTimes(isLive ? liveState ?? position.ClockState : position.ClockState);
        var activeTime = position.Position.SideToMove == Side.White ? liveState?.WhiteRemaining : liveState?.BlackRemaining;
        _clockDisplayTimer.IsEnabled = isLive && isRunning && activeTime < TimeSpan.FromMinutes(1);
        _pause.Header = isRunning ? "Pause Game" : _controller.IsClockPaused || _controller.ClockHasStarted
            ? "Resume Game" : "Start Game";
        _pause.IsEnabled = (isLive || _controller.IsClockPaused) && _controller.CanToggleClock;
    }

    private async void OnMoveRequested(object? sender, Move move)
        => await RunTurnsAsync(() => _controller.PlayHumanMoveAsync(move,
            _gamePreferences.ShowEvaluationBar ? EvaluateHumanMoveAsync : null));

    private Task EvaluateHumanMoveAsync(GamePosition position, CancellationToken token)
    {
        if (DisplayedPosition != position || !_gamePreferences.ShowEvaluationBar)
            return Task.CompletedTask;

        return _analysis.DisplayAsync(position, _analysisSettings, playing: false,
            result => ClockPanel.ShowEvaluation(true, result), token);
    }

    private async Task RunTurnsAsync(Func<Task> play)
    {
        try
        {
            await play();
        }
        catch (InvalidOperationException ex)
        {
            var message = MessageBoxManager.GetMessageBoxStandard(
                "Could not continue game", ex.Message, ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error);
            await message.ShowWindowDialogAsync(this);
        }
    }
}
