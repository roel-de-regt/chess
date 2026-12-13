using System.Numerics;
using Chess.Core;
using Chess.Core.Generators;
using Chess.Extensions;

namespace Chess.Engine.Evaluators;

public static class MobilityEvaluator
{
    public static int Evaluate(Position position)
    {
        ref readonly var board = ref position.Board;

        var occupancy = board.WhiteMask | board.BlackMask;

        var white = EvaluateSide(in board, Side.White, occupancy);

        var black = EvaluateSide(in board, Side.Black, occupancy);

        return position.SideToMove.IsWhite
            ? white - black
            : black - white;
    }

    private static int EvaluateSide(in Board board, Side side, ulong occupancy)
    {
        var friendly = side.IsWhite
            ? board.WhiteMask
            : board.BlackMask;

        var enemySide = side.IsWhite
            ? Side.Black
            : Side.White;

        var enemyPawns = board.GetPieceMask(Piece.Create(enemySide, PieceType.Pawn));

        var mobilityArea =
            ~(friendly | PawnMoveGenerator.GetAttacks(enemyPawns, enemySide));

        var score = 0;

        var knights = board.GetPieceMask(Piece.Create(side, PieceType.Knight));

        while (knights != 0)
        {
            var square = PopSquare(ref knights);
            score += 4 * BitOperations.PopCount(KnightMoveGenerator.GetAttacks(square) & mobilityArea);
        }

        var bishops = board.GetPieceMask(Piece.Create(side, PieceType.Bishop));

        while (bishops != 0)
        {
            var square = PopSquare(ref bishops);
            score += 4 * BitOperations.PopCount(MagicBitboards.BishopAttacks(square, occupancy) & mobilityArea);
        }

        var rooks = board.GetPieceMask(Piece.Create(side, PieceType.Rook));

        while (rooks != 0)
        {
            var square = PopSquare(ref rooks);
            score += 2 * BitOperations.PopCount(MagicBitboards.RookAttacks(square, occupancy) & mobilityArea);
        }

        var queens = board.GetPieceMask(Piece.Create(side, PieceType.Queen));

        while (queens != 0)
        {
            var square = PopSquare(ref queens);
            score += BitOperations.PopCount(MagicBitboards.QueenAttacks(square, occupancy) & mobilityArea);
        }

        return score;
    }

    private static Square PopSquare(ref ulong pieces)
    {
        var index = BitOperations.TrailingZeroCount(pieces);
        pieces &= pieces - 1;
        return index;
    }
}