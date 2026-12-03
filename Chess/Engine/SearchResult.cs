using Chess.Core;

namespace chess.Engine;

public readonly record struct SearchResult(Move? BestMove, int Score, long Nodes);
