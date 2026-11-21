namespace Chess.Core;

public record Move(Square From, Square To, MoveType Type = MoveType.Default);