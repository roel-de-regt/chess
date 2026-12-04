using System.Diagnostics;
using System.Numerics;

namespace Chess.Core;

public readonly record struct Square
{
    private readonly int _index;

    public static implicit operator int(Square square) => square._index;
    
    public static explicit operator ulong(Square square) => 1ul << square._index;

    public static explicit operator Square(ulong mask) => new Square(mask);

    public static implicit operator Square(int index) => new Square(index);
    
    public Square(int index)
    {
        Debug.Assert(index is >=0 and <64);
        _index = index;
    }
    
    public Square(ulong mask)
    {
        Debug.Assert(BitOperations.IsPow2(mask), "Square: invalid mask");
        _index = BitOperations.TrailingZeroCount(mask);
    }

    public Square(int file, int rank)
    {
        Debug.Assert(file is >=0 and <=7, "Square: invalid file");
        Debug.Assert(rank is >=0 and <=7, "Square: invalid rank");
        _index = rank << 3 | file;
    }

    public int Index => _index;

    public int File => _index & 7;

    public int Rank => _index >> 3;
    
    public override string ToString() => $"{(char)('a' + File)}{(char)('1' + Rank)}";
}
//
// public readonly record struct Square(int File, int Rank)
// {
//     public static readonly Square A1 =  new Square(0, 0);
//     
//     public override string ToString() => $"{(char)('a' + File)}{(char)('1' + Rank)}";
//
//     public Square Step(int rankOffset, int fileOffset)
//         => TryStep(rankOffset, fileOffset, out var to) ? to : throw new InvalidOperationException();
//     
//     public bool TryStep(int rankOffset, int fileOffset, out Square to)
//     {
//         var rank = Rank + rankOffset;
//         var file = File + fileOffset;
//         if (rank is >= 0 and <= 7 && file is >= 0 and <= 7)
//         {
//             to = new Square(file, rank);
//             return true;
//         }
//         else
//         {
//             to = default;
//             return false;
//         }
//     }
// }
