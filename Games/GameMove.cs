using System.Collections.Generic;
using Chess.Core;

namespace Chess.Games;

public sealed class GameMove
{
    public GameMove(GamePosition from, Move move)
    {
        From = from;
        Move = move;
        To = new GamePosition(this);
    }
    
    public Move Move { get; }

    public GamePosition From { get; }

    public GamePosition To { get; }

    public List<string> Comments { get; } = [];

    public List<int> Annotations { get; } = [];
}