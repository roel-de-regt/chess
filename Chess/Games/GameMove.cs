using System.Collections.Generic;
using System.Linq;
using Chess.Core;

namespace Chess.Games;

public enum MoveOrigin { Unknown, Human, Search, OpeningBook }

public sealed class GameMove
{
    public GameMove(GamePosition from, Move move)
    {
        From = from;
        Move = move;
        To = new GamePosition(this);
    }
    
    public MoveOrigin Origin { get; internal set; }

    public Move Move { get; }

    public GamePosition From { get; }

    public GamePosition To { get; }

    public List<string> Comments { get; } = [];

    public List<int> Annotations { get; } = [];

    // A move inside a variation belongs to the nearest branch encountered going back.
    public GameMove? FindVariationStart()
    {
        for (GameMove? move = this; move is not null; move = move.From.IncomingMove)
            if (!ReferenceEquals(move, move.From.Continuation) && move.From.Alternatives.Contains(move))
                return move;

        return null;
    }

    public void PromoteVariation(bool toMainLine = false)
    {
        var variation = FindVariationStart();
        if (variation is null) return;

        do
        {
            variation.From.PromoteAlternative(variation);
            variation = toMainLine ? variation.From.IncomingMove?.FindVariationStart() : null;
        }
        while (variation is not null);

        From.Game.NotifyChanged();
    }

    public void DeleteVariation()
    {
        if (FindVariationStart() is { } variation)
            variation.From.RemoveAlternative(variation);
    }
}
