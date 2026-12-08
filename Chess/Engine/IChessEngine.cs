using System;
using System.Threading;
using Chess.Core;

namespace Chess.Engine;

public interface IChessEngine
{
    SearchResult FindBestMove(Position position, int depth, CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes depth one before applying time limits measured from the start of the search.
    /// Past the soft limit, search continues only while successive iterations are unstable.
    /// The hard limit interrupts the current iteration.
    /// </summary>
    SearchResult FindBestMove(Position position, TimeSpan softLimit, TimeSpan hardLimit,
        CancellationToken cancellationToken = default);
}