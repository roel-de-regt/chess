using Chess.Core;

namespace Chess.Engine.Search;

internal static class AnalysisDraw
{
    // Call after checking for mate, which takes precedence over the fifty-move rule.
    internal static bool Applies(Position position)
        => position.HalfMoveCount >= 100 || InsufficientMaterial(position);

    private static bool InsufficientMaterial(Position position)
    {
        ref readonly var board = ref position.Board;
        if ((board.GetPieceMask(Piece.WhitePawn) | board.GetPieceMask(Piece.BlackPawn) |
             board.GetPieceMask(Piece.WhiteQueen) | board.GetPieceMask(Piece.BlackQueen) |
             board.GetPieceMask(Piece.WhiteRook) | board.GetPieceMask(Piece.BlackRook)) != 0)
            return false;

        int? bishopColor = null;
        var knights = 0;
        foreach (var (square, piece) in position.GetPieces())
        {
            switch (piece)
            {
                case Piece.WhiteKing or Piece.BlackKing:
                    break;
                case Piece.WhiteKnight or Piece.BlackKnight:
                    knights++;
                    break;
                case Piece.WhiteBishop or Piece.BlackBishop:
                    var color = (square.File + square.Rank) % 2;
                    bishopColor ??= color;
                    if (bishopColor != color) return false;
                    break;
                default:
                    return false;
            }
        }
        return knights == 0 || (knights == 1 && bishopColor == null);
    }
}
