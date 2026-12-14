using System;
using System.Numerics;
using Chess.Core;
using Chess.Core.Generators;
using Chess.Extensions;

namespace Chess.Engine.Evaluators;

public static class PawnStructureEvaluator
{
    private const int ProtectedPawnBonus = 12;
    private const int PhalanxPawnBonus = 6;

    private static readonly ulong[] WhitePassedPawnMasks = BuildPassedPawnMasks(rankStep: 1);
    private static readonly ulong[] BlackPassedPawnMasks = BuildPassedPawnMasks(rankStep: -1);

    // Indexed by zero-based relative rank, from the home rank to the promotion rank.
    private static ReadOnlySpan<int> PassedPawnBonuses => [0, 0, 10, 20, 40, 70, 120, 0];

    public static int Evaluate(Position position)
    {
        ref readonly var board = ref position.Board;
        var whitePawns = board.GetPieceMask(Piece.WhitePawn);
        var blackPawns = board.GetPieceMask(Piece.BlackPawn);

        var white = EvaluatePassedPawns(whitePawns, blackPawns, WhitePassedPawnMasks, rankFlip: 0)
            + EvaluateConnectivity(whitePawns, Side.White);
        var black = EvaluatePassedPawns(blackPawns, whitePawns, BlackPassedPawnMasks, rankFlip: 7)
            + EvaluateConnectivity(blackPawns, Side.Black);

        return position.SideToMove.IsWhite ? white - black : black - white;
    }

    private static int EvaluateConnectivity(ulong pawns, Side side)
    {
        var protectedPawns = pawns & PawnMoveGenerator.GetAttacks(pawns, side);
        var phalanxPawns = pawns &
            (((pawns & ~PawnMoveGenerator.FileH) << 1) | ((pawns & ~PawnMoveGenerator.FileA) >> 1));

        return ProtectedPawnBonus * BitOperations.PopCount(protectedPawns)
            + PhalanxPawnBonus * BitOperations.PopCount(phalanxPawns);
    }

    private static int EvaluatePassedPawns(ulong pawns, ulong opposingPawns, ulong[] masks, int rankFlip)
    {
        var bonuses = PassedPawnBonuses;
        var score = 0;
        while (pawns != 0)
        {
            var square = BitOperations.TrailingZeroCount(pawns);
            pawns &= pawns - 1;

            if ((masks[square] & opposingPawns) == 0)
                score += bonuses[(square >> 3) ^ rankFlip];
        }

        return score;
    }

    private static ulong[] BuildPassedPawnMasks(int rankStep)
    {
        var masks = new ulong[64];
        for (var index = 0; index < masks.Length; index++)
        {
            var square = new Square(index);
            var firstFile = Math.Max(0, square.File - 1);
            var lastFile = Math.Min(7, square.File + 1);
            for (var rank = square.Rank + rankStep; rank is >= 0 and < 8; rank += rankStep)
            {
                for (var file = firstFile; file <= lastFile; file++)
                    masks[index] |= (ulong)new Square(file, rank);
            }
        }

        return masks;
    }
}
