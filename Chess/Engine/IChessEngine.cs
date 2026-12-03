using System.Threading;
using Chess.Core;

namespace Chess.Engine;

public interface IChessEngine
{
    public SearchResult FindBestMove(Position position, int depth, CancellationToken cancellationToken = default);

}