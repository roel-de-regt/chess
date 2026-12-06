using Chess.Core;

namespace Chess.Engine;

public readonly record struct SearchResult(Move? BestMove, int Score, EngineStatistics Statistics);
