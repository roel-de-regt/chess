using System;
using System.Threading;
using Chess.Core;

namespace Chess.Engine.V2;

public class ChessEngine : IChessEngine
{
    private const int Infinity = int.MaxValue;
    private const int MateScore = 100_000;

    private readonly bool _randomEnabled;

    public ChessEngine(bool randomEnabled)
    {
        _randomEnabled = randomEnabled;
    }
    
    public SearchResult FindBestMove(Position position, int depth, CancellationToken cancellationToken = default)
    {
        Move? bestMove = null;
        var bestScore = int.MinValue;
        var nodes = 0L;

        var alpha = -Infinity;
        var beta = Infinity;
        
        foreach (var move in MoveGenerator.GetLegalMoves(position))
        {
            var nextPosition = position.MakeMove(move);
            var score = -Search(nextPosition, depth - 1, 1, -beta, -alpha,
                ref nodes, cancellationToken);

            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;
                alpha = int.Max(alpha, bestScore);
            }
        }
        return new SearchResult(bestMove, bestScore, nodes);
    }

    private static int Search(Position position, int depth, int ply, int alpha, int beta, ref long nodes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        nodes++;
        
        switch (position.State)
        {
            case PositionState.Checkmate:
                return -MateScore + ply;
            case PositionState.Stalemate:
                return 0;
        }
        
        if (depth == 0)
        {
            return PositionEvaluator.Evaluate(position);
        }

        var score = int.MinValue;

        foreach (var move in MoveGenerator.GetLegalMoves(position))
        {
            var nextPosition = position.MakeMove(move);
            score = int.Max(score, -Search(nextPosition, depth - 1, ply + 1, -beta, -alpha, ref nodes, cancellationToken));
            alpha = Math.Max(alpha, score);
            if (alpha >= beta)
                break;
        }
        
        return score;
    }
}
