using Avalonia.Controls;
using Chess.Core;
using chess.Session;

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

    private void OnMoveRequested(object? sender, Move move)
    {
        _game.MakeMove(move);
        ChessBoard.Display(_game.Position, _game.LastMove);
    }
}