using System;
using Avalonia.Controls;
using chess.Core;
using Chess.Core;
using Chess.Games;
using Chess.Games.Notation;

namespace chess;

public partial class MainWindow : Window
{
    private string Test1= """
                          [Event "PGN Parser Test"]
                          [Site "Woerden, Netherlands"]
                          [Date "2026.12.01"]
                          [Round "1"]
                          [White "White Player"]
                          [Black "Black Player"]
                          [Result "1-0"]

                          1. e4 e5
                              (1... c5 2. Nf3 d6
                                  (2... Nc6 3. d4)
                               3. d4 cxd4)
                          2. Bc4 {The Bishop's Opening.}
                              (2. Nf3 Nc6 3. Bb5 a6 4. Ba4 Nf6 5. O-O)
                          2... Nc6
                          3. Qh5 $6 Nf6 $2
                              (3... g6 4. Qf3)
                          4. Qxf7# $1 {Scholar's mate.} 1-0
                          """;

    private string Test2 = """
                           [Event "Promotion Test"]
                           [Site "?"]
                           [Date "????.??.??"]
                           [Round "?"]
                           [White "White"]
                           [Black "Black"]
                           [Result "*"]
                           [SetUp "1"]
                           [FEN "4k3/P7/8/8/8/8/8/4K3 w - - 0 42"]

                           42. a8=Q+ Kf7
                               (42... Ke7)
                           *
                           """;
    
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
        Pgn.Parse(Test1);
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