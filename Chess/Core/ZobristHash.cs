using Chess.Extensions;

namespace Chess.Core;

public static class ZobristHash
{
    private static readonly ulong[] PieceKeys = GenerateKeys(12 * 64);
    private static readonly ulong[] CastlingKeys = GenerateKeys(16);
    private static readonly ulong[] EnPassantKeys = GenerateKeys(8);
    private static readonly ulong SideToMoveKey = SplitMix64.Next();

    public static ulong Hash(Position position)
    {
        var hash = 0x19830f1dc2728f26ul;
        
        // if we're starting with black, switch sides

        if (position.SideToMove.IsBlack)
            hash ^= SideToMoveKey;
        
        // hash the pieces

        foreach (var (square, piece) in position.Board.GetPieces())
            hash ^= PieceKeys[((int)square) * 12 + Board.ToIndex(piece)];

        // castling rights

        hash ^= CastlingKeys[(int)position.CastlingRights];
        
        // en passant square

        if (position.EnPassantSquare.HasValue)
            hash ^= EnPassantKeys[position.EnPassantSquare.Value.File];
        
        return hash;
    }

    public static ulong Hash(Position oldPosition, Move move, Position newPosition)
        => Hash(oldPosition, move, newPosition, oldPosition.GetMovingPiece(move));

    internal static ulong Hash(Position oldPosition, Move move, Position newPosition, Piece pieceMoving)
    {
        var hash = oldPosition.Hash;
        
        // switch sides

        hash ^= SideToMoveKey;
        
        // update the piece being moved

        var pieceIndex = Board.ToIndex(pieceMoving);
        hash ^= PieceKeys[((int)move.From) * 12 + pieceIndex];

        if (move.IsPromotion)
            pieceIndex = Board.ToIndex(Piece.Create(oldPosition.SideToMove, move.Promotion));
        
        hash ^= PieceKeys[((int)move.To) * 12 + pieceIndex];

        if (move.IsCastling)
        {
            var rookFrom = new Square(move.IsKingSideCastling ? 7 : 0, move.To.Rank);
            var rookTo = new Square(move.To.File + (move.IsKingSideCastling ? -1 : 1), move.To.Rank);
            var rookIndex = Board.ToIndex(oldPosition[rookFrom]);
            hash ^= PieceKeys[((int)rookFrom) * 12 + rookIndex] ^ PieceKeys[((int)rookTo) * 12 + rookIndex];
        }
        
        // update the piece being captured

        if (move.IsCapture)
        {
            var captureSquare = move.IsEnPassant
                ? new Square(move.To.File, move.From.Rank)
                : move.To;
            var captureIndex = Board.ToIndex(oldPosition[captureSquare]);
            hash ^= PieceKeys[((int)captureSquare) * 12 + captureIndex];
        }
        
        // update the castling rights

        if (oldPosition.CastlingRights != newPosition.CastlingRights)
            hash ^= CastlingKeys[(int)oldPosition.CastlingRights] ^ CastlingKeys[(int)newPosition.CastlingRights];
        
        // update the en passant square

        if (oldPosition.EnPassantSquare is { } oldEnPassantSquare)
            hash ^= EnPassantKeys[oldEnPassantSquare.File];
        if (newPosition.EnPassantSquare is { } newEnPassantSquare)
            hash ^= EnPassantKeys[newEnPassantSquare.File];

        return hash;
    }
    
    private static ulong[] GenerateKeys(int length)
    {
        var keys = new ulong[length];
        for (var i = 0; i < length; i++)
            keys[i] = SplitMix64.Next();
        return keys;
    }
    
    private static class SplitMix64
    {
        private static ulong _state = 0x0d4c9519e36b8a09;

        public static ulong Next()
        {
            unchecked
            {
                var z = _state += 0x9e3779b97f4a7c15;

                z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9;
                z = (z ^ (z >> 27)) * 0x94d049bb133111eb;

                return z ^ (z >> 31);
            }
        }
    }
}
