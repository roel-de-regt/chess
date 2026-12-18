using Chess.Core;
using Chess.Extensions;
using static Chess.Engine.SearchResult;

namespace Chess.Engine.Search;

internal sealed class SearchCache(TranspositionTable table, bool analysis = false)
{
    internal void NextGeneration() => table.NextGeneration();

    private static int EncodeScore(int score, int ply) => score switch
    {
        >= MateThreshold => score + ply,
        <= -MateThreshold => score - ply,
        _ => score
    };

    private static int DecodeScore(int score, int ply) => score switch
    {
        >= MateThreshold => score - ply,
        <= -MateThreshold => score + ply,
        _ => score
    };

    internal bool TryProbe(
        Position position,
        int depth,
        int ply,
        int alpha,
        int beta,
        out Move preferredMove,
        out int score)
    {
        preferredMove = Move.None;
        score = 0;

        if (!table.TryGet(position.Hash, out var entry))
            return false;

        preferredMove = entry.BestMove;
        if (!preferredMove.IsNone)
        {
            var piece = position[preferredMove.From];
            if (!piece.IsEmpty)
                preferredMove = preferredMove with { PieceMoving = piece.Type };
        }

        // Analysis uses the table for ordering only. Scores depend on the path
        // through the tree, including repetition and the half-move clock.
        if (analysis || entry.Depth < depth)
            return false;

        score = DecodeScore(entry.Score, ply);

        return entry.Bound switch
        {
            BoundType.Exact => true,
            BoundType.Lower => score >= beta,
            BoundType.Upper => score <= alpha,
            _ => false
        };
    }

    internal void Store(
        Position position,
        int depth,
        int ply,
        int originalAlpha,
        int beta,
        int bestScore,
        Move bestMove)
    {
        // Repetition terminals bypass Store. Ancestor scores can still depend
        // on history, so a position-only table can reuse them on another path.
        table.Store(new TranspositionEntry
        {
            Hash = position.Hash,
            BestMove = bestMove,
            Score = EncodeScore(bestScore, ply),
            Depth = (byte)depth,
            Bound = bestScore <= originalAlpha
                ? BoundType.Upper
                : bestScore >= beta
                    ? BoundType.Lower
                    : BoundType.Exact
        });
    }
}
