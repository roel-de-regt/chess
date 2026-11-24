using System;
using Avalonia.Controls;
using chess.Core;
using Chess.Core;

namespace chess;

public partial class MainWindow : Window
{
    private GameSession _game = new GameSession();
    
    public MainWindow()
    {
        InitializeComponent();

        ChessBoard.Display(_game.Position, _game.LastMove);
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
        _game.MakeMove(move);
        ChessBoard.Display(_game.Position, _game.LastMove);
    }
}