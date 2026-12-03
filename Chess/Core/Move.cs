namespace Chess.Core;

public record Move(Square From, Square To, MoveType Type = MoveType.Default)
{
    public bool IsPromotion
        => Type is MoveType.PromoteQueen or MoveType.PromoteRook or MoveType.PromoteBishop or MoveType.PromoteKnight;
}