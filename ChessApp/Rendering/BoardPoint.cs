using Chess.Core;

namespace ChessApp.Rendering;

public record BoardPoint(double File, double Rank)
{
    public static implicit operator BoardPoint(Square square)
        => new BoardPoint(square.File + 0.5, square.Rank + 0.5);
}