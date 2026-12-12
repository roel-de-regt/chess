namespace Chess.Core.Generators;

internal static class SlidingAttackReference
{
    private static readonly (int File, int Rank)[] RookDirections
        = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private static readonly (int File, int Rank)[] BishopDirections
        = [(1, 1), (-1, 1), (1, -1), (-1, -1)];

    internal static ulong RelevantOccupancyMask(int square, bool diagonal)
    {
        var mask = 0UL;
        foreach (var (fileStep, rankStep) in diagonal ? BishopDirections : RookDirections)
        {
            var file = (square & 7) + fileStep;
            var rank = (square >> 3) + rankStep;

            // A blocker on the last square cannot hide any squares behind it.
            while (OnBoard(file + fileStep, rank + rankStep))
            {
                mask |= 1UL << (rank * 8 + file);
                file += fileStep;
                rank += rankStep;
            }
        }

        return mask;
    }

    internal static ulong Attacks(int square, ulong occupancy, bool diagonal)
    {
        var attacks = 0UL;
        foreach (var (fileStep, rankStep) in diagonal ? BishopDirections : RookDirections)
        {
            var file = (square & 7) + fileStep;
            var rank = (square >> 3) + rankStep;
            while (OnBoard(file, rank))
            {
                var target = 1UL << (rank * 8 + file);
                attacks |= target;
                if ((occupancy & target) != 0)
                    break;

                file += fileStep;
                rank += rankStep;
            }
        }

        return attacks;
    }

    private static bool OnBoard(int file, int rank)
        => file is >= 0 and < 8 && rank is >= 0 and < 8;
}
