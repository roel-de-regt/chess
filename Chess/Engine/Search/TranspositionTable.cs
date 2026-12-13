using System;
using System.Runtime.CompilerServices;

namespace Chess.Engine.Search;

public class TranspositionTable
{
    private const int BucketSize = 8;
    private const int AgePenalty = 2;
    private readonly Bucket[] _buckets;
    private readonly ulong _mask;
    private byte _generation;
    
    [InlineArray(BucketSize)]
    private struct Bucket
    {
        private TranspositionEntry _first;
    }

    public TranspositionTable(int sizeBits = 19)
    {
        if (sizeBits is < 1 or > 30)
            throw new ArgumentOutOfRangeException(nameof(sizeBits));

        _buckets = new Bucket[1 << sizeBits];
        _mask = (ulong)(_buckets.Length - 1);
    }

    public void NextGeneration()
    {
        _generation = (byte)((_generation + 1) & 0x3F);
    }

    public bool TryGet(ulong hash, out TranspositionEntry entry)
    {
        ref var bucket = ref _buckets[(int)(hash & _mask)];

        for (var i = 0; i < BucketSize; i++)
        {
            ref var current = ref bucket[i];

            if (current.Bound != BoundType.None &&
                current.Hash == hash)
            {
                current.Generation = _generation;
                entry = current;
                return true;
            }
        }

        entry = default;
        return false;
    }
    
    public void Store(TranspositionEntry entry)
    {
        ref var bucket = ref _buckets[(int)(entry.Hash & _mask)];

        entry.Generation = _generation;

        var replacementIndex = -1;
        var lowestPriority = int.MaxValue;

        for (var i = 0; i < BucketSize; i++)
        {
            ref var current = ref bucket[i];

            // Same position: preserve deeper search results.
            if (current.Bound != BoundType.None &&
                current.Hash == entry.Hash)
            {
                if (entry.Depth >= current.Depth)
                    current = entry;
                else
                    current.Generation = _generation;

                return;
            }

            // Empty slots have the lowest possible priority.
            var priority = current.Bound == BoundType.None
                ? int.MinValue
                : GetPriority(in current);

            if (priority < lowestPriority)
            {
                lowestPriority = priority;
                replacementIndex = i;
            }
        }

        // Only replace an entry if the new entry has
        // sufficient replacement priority.
        if (replacementIndex >= 0 &&
            entry.Depth >= lowestPriority)
        {
            bucket[replacementIndex] = entry;
        }
    }

    private int GetPriority(in TranspositionEntry entry)
    {
        var age = (_generation - entry.Generation) & 0x3F;

        return entry.Depth - age * AgePenalty;
    }
}