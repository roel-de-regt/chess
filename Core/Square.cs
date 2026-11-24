using System;

namespace Chess.Core;

public readonly record struct Square(int File, int Rank)
{
    public static readonly Square A1 =  new Square(0, 0);
    
    public override string ToString() => $"{(char)('a' + File)}{(char)('1' + Rank)}";

    public Square Step(int rankOffset, int fileOffset)
        => TryStep(rankOffset, fileOffset, out var to) ? to : throw new InvalidOperationException();
    
    public bool TryStep(int rankOffset, int fileOffset, out Square to)
    {
        var rank = Rank + rankOffset;
        var file = File + fileOffset;
        if (rank is >= 0 and <= 7 && file is >= 0 and <= 7)
        {
            to = new Square(file, rank);
            return true;
        }
        else
        {
            to = default;
            return false;
        }
    }
}
