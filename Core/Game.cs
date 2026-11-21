using Chess.Extensions;

namespace Chess.Core;

public class Game
{
    private Position  _position;
    private Move? _lastMove;
    private bool _kingIsChecked;
    
    public Game()
    {
        _position = Position.Initial;
    }
    
    public Position Position => _position;
    
    public Move? LastMove => _lastMove;

    public bool KingIsChecked => _kingIsChecked;
    
    public void Move(Move move)
    {
        _position = new Position(_position, move);
        var moveGenerator = new MoveGenerator(_position);
        var kingSquare = _position.SideToMove.IsWhite ? _position.Board.WhiteKingSquare : _position.Board.BlackKingSquare;
        _kingIsChecked = moveGenerator.IsSquareAttacked(kingSquare);
        _lastMove = move;
    }
}