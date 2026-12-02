using System.Threading;
using Chess.Core;

namespace chess.Engine;

public class ChessEngine
{
    private const int MateScore = 100_000;
        
    public static SearchResult FindBestMove(Position position, int depth, CancellationToken cancellationToken = default)
    {
        Move? bestMove = null;
        var bestScore = int.MinValue;
        var nodes = 0L;
        
        foreach (var move in MoveGenerator.GetLegalMoves(position))
        {
            var nextPosition = position.MakeMove(move);
            var score = -Search(nextPosition, depth, 0, ref nodes, cancellationToken);
            if (score > bestScore)
            {
                bestMove = move;
                bestScore = score;
            }
        }

        return new SearchResult(bestMove, bestScore, nodes);
    }

    private static int Search(Position position, int depth, int ply, ref long nodes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        nodes++;
        
        switch (position.State)
        {
            case PositionState.Checkmate:
                return -MateScore + ply;
            case PositionState.Stalemate:
                return ply;
        }
        
        if (depth == 0)
        {
            return PositionEvaluator.Evaluate(position);
        }

        var score = int.MinValue;

        foreach (var move in MoveGenerator.GetLegalMoves(position))
        {
            var nextPosition = position.MakeMove(move);
            score = int.Max(score, -Search(nextPosition, depth - 1, ply + 1, ref nodes, cancellationToken));
        }
        
        return score;
    }
}
