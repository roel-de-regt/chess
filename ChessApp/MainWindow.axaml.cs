using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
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

    private readonly GameController _controller = new()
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
    private IStorageFile? _saveFile;
    private string? _suggestedFileName;
    private bool _fileActionInProgress;
    private GamePosition? _livePosition;

    public MainWindow()
    {
        InitializeComponent();
        var moveMenu = new NativeMenuItem
        {
            Header = "Move",
            Menu = new NativeMenu { Items = { _undoMoveMenuItem, _redoMoveMenuItem } }
        };
        var optionsMenu = new NativeMenuItem
        {
            Header = "Options",
            Menu = new NativeMenu { Items = { _playWhiteMenuItem, _playBlackMenuItem } }
        };
        var menu = NativeMenu.GetMenu(this)!;
        menu.Items.Insert(1, moveMenu);
        menu.Items.Insert(2, optionsMenu);
        _playWhiteMenuItem.Click += async (_, _) => await RunTurnsAsync(() => _controller.SetHumanSideAsync(Side.White));
        _playBlackMenuItem.Click += async (_, _) => await RunTurnsAsync(() => _controller.SetHumanSideAsync(Side.Black));
        _undoMoveMenuItem.Click += (_, _) => NavigateGame(_controller.UndoMove);
        _redoMoveMenuItem.Click += (_, _) => NavigateGame(_controller.RedoMove);

        GameNotation.PropertyChanged += (_, change) =>
        {
            if (change.Property == Controls.GameNotationControl.CurrentPositionProperty && GameNotation.IsVisible)
                DisplayBoard();
        };
        GameNotation.PositionSelected += (_, position) => _controller.ResumeAfterComputerMove(position);
        _controller.StateChanged += (_, _) => SyncGame();
        SyncGame();
        ChessBoard.MoveRequested += OnMoveRequested;
        Closed += (_, _) =>
        {
            _controller.Dispose();
            _saveFile?.Dispose();
        };
    }

    private async void NewGame_Click(object? sender, EventArgs e)
    {
        if (!_fileActionInProgress)
            await SetGameAsync(new Game(), null);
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

    private async Task WriteGameAsync(IStorageFile file)
    {
        var pgn = Pgn.Format(_controller.Game);
        await using var stream = await file.OpenWriteAsync();
        if (stream.CanSeek)
            stream.SetLength(0);

        await using var writer = new StreamWriter(stream, leaveOpen: true);
        await writer.WriteAsync(pgn);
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

    private Task SetGameAsync(Game game, string? suggestedFileName)
    {
        _saveFile?.Dispose();
        _saveFile = null;
        _suggestedFileName = suggestedFileName;
        return RunTurnsAsync(() => _controller.LoadGameAsync(game));
    }

    private void GameNotation_Click(object? sender, EventArgs e)
    {
        var item = (NativeMenuItem)sender!;
        GameNotation.IsVisible = item.IsChecked = !GameNotation.IsVisible;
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
        if (GameNotation.IsVisible)
        {
            var size = GameLayout.Bounds.Size;
            var notationWidth = Math.Min(240, size.Width * 0.4);
            var boardSide = Math.Min(size.Height, size.Width - notationWidth);
            ChessBoard.Height = boardSide;
            columns[0].Width = columns[3].Width = GridLength.Star;
            columns[1].Width = new GridLength(boardSide);
            columns[2].Width = new GridLength(Math.Min(360, size.Width - boardSide));
        }
        else
        {
            ChessBoard.Height = double.NaN;
            columns[0].Width = columns[2].Width = columns[3].Width = new GridLength(0);
            columns[1].Width = GridLength.Star;
        }
    }

    private void SyncGame()
    {
        _playWhiteMenuItem.IsChecked = _controller.WhitePlayer == PlayerType.Human;
        _playBlackMenuItem.IsChecked = _controller.BlackPlayer == PlayerType.Human;
        ChessBoard.IsFlipped = _playBlackMenuItem.IsChecked;

        var followLive = !GameNotation.IsVisible ||
                         !ReferenceEquals(GameNotation.Game, _controller.Game) ||
                         ReferenceEquals(GameNotation.CurrentPosition, _livePosition);

        _livePosition = _controller.CurrentPosition;
        GameNotation.Game = _controller.Game;
        if (followLive)
            GameNotation.CurrentPosition = _livePosition;

        DisplayBoard();
    }

    private void NavigateGame(Action navigate)
    {
        navigate();
        GameNotation.CurrentPosition = _controller.CurrentPosition;
    }

    private void DisplayBoard()
    {
        var position = GameNotation.IsVisible
            ? GameNotation.CurrentPosition ?? _controller.CurrentPosition
            : _controller.CurrentPosition;
        var isLive = ReferenceEquals(position, _controller.CurrentPosition);
        _undoMoveMenuItem.IsEnabled = _controller.CanUndoMove;
        _redoMoveMenuItem.IsEnabled = _controller.CanRedoMove;
        ChessBoard.Display(position.Position, position.IncomingMove?.Move);
        ChessBoard.IsWaitingForComputer = isLive && _controller.IsThinking;
        ChessBoard.IsHitTestVisible = isLive && (_controller.IsThinking || _controller.CanHumanMove);
    }

    private async void OnMoveRequested(object? sender, Move move)
        => await RunTurnsAsync(() => _controller.PlayHumanMoveAsync(move));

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
