using System;
using System.Threading;
using Chess.Core;

namespace Chess.Engine;

public interface IChessEngine
{
    SearchResult FindBestMove(Position position, int depth, CancellationToken cancellationToken = default);

    /// <summary>
    /// Searches with one hash per known position, from the earliest through the root.
    /// An empty history means only the root is known.
    /// </summary>
    SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history, int depth,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes depth one before applying time limits measured from the start of the search.
    /// Past the soft limit, search continues only while successive iterations are unstable.
    /// The hard limit interrupts the current iteration.
    /// </summary>
    SearchResult FindBestMove(Position position, TimeSpan softLimit, TimeSpan hardLimit,
        CancellationToken cancellationToken = default);

    /// <summary>Searches with the same chronological history convention as the depth-based overload.</summary>
    SearchResult FindBestMove(Position position, ReadOnlySpan<ulong> history, TimeSpan softLimit, TimeSpan hardLimit,
        CancellationToken cancellationToken = default);
}