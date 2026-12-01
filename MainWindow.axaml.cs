using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Chess.Core;
using Chess.Games;
using Chess.Games.Notation;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;

namespace chess;

public partial class MainWindow : Window
{
    private static readonly FilePickerFileType PgnFiles = new("Portable Game Notation")
    {
        Patterns = ["*.pgn"]
    };

    private Game _game = new();
    private GamePosition _gamePosition;
    private IStorageFile? _saveFile;
    private string? _suggestedFileName;
    private bool _fileActionInProgress;

    public MainWindow()
    {
        InitializeComponent();

        _gamePosition = _game.InitialPosition;
        DisplayPosition();
        ChessBoard.MoveRequested += OnMoveRequested;
        Closed += (_, _) => _saveFile?.Dispose();
    }

    private void NewGame_Click(object? sender, EventArgs e)
    {
        if (!_fileActionInProgress)
            SetGame(new Game(), null);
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
        SetGame(game, file.Name);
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
        var pgn = Pgn.Format(_game);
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

    private void SetGame(Game game, string? suggestedFileName)
    {
        _saveFile?.Dispose();
        _saveFile = null;
        _suggestedFileName = suggestedFileName;
        _game = game;
        _gamePosition = game.InitialPosition;
        while (_gamePosition.Continuation is { } move)
            _gamePosition = move.To;

        DisplayPosition();
    }

    private void DisplayPosition()
        => ChessBoard.Display(_gamePosition.Position, _gamePosition.IncomingMove?.Move);

    private void OnMoveRequested(object? sender, Move move)
    {
        _gamePosition = _gamePosition.AddContinuation(move).To;
        DisplayPosition();
    }
}
