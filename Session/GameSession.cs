using Chess.Core;

namespace chess.Session;

public class GameSession
{
    public GameSession()
    {
        Position = Position.Initial;
    }
    
    public Position Position { get; private set; }
    
    public Move? LastMove { get; private set; }

    public void MakeMove(Move move)
    {
        Position = new Position(Position, move);
        LastMove = move;
    }
}