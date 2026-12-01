using System;
using Avalonia.Controls;
using chess.Core;
using Chess.Core;
using Chess.Games;

namespace chess;

public partial class MainWindow : Window
{
    private Game _game;
    private GamePosition _gamePosition;
    
    public MainWindow()
    {
        InitializeComponent();

        _game = new Game();
        _gamePosition = _game.InitialPosition;
        
        ChessBoard.Display(_gamePosition.Position, _gamePosition.IncomingMove?.Move);
        ChessBoard.MoveRequested += OnMoveRequested;
    }

    private async void NewGame_Click(object? sender, EventArgs e)
    {
        
    }

    private async void OpenGame_Click(object? sender, EventArgs e)
    {
        
    }

    private async void SaveGame_Click(object? sender, EventArgs e)
    {
        
    }

    private async void SaveGameAs_Click(object? sender, EventArgs e)
    {
        
    }
    
    private void OnMoveRequested(object? sender, Move move)
    {
        _gamePosition = _gamePosition.AddContinuation(move).To;
        ChessBoard.Display(_gamePosition.Position, _gamePosition.IncomingMove!.Move);
    }
}