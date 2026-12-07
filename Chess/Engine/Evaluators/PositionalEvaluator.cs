using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Chess.Core;
using Chess.Extensions;

namespace Chess.Engine.Evaluators;

internal static class PieceSquareTables
{
    // a1 = 0, h8 = 63
    // All tables are from White's perspective.
    public static ReadOnlySpan<int> Pawn =>
    [
          0,   0,   0,   0,   0,   0,   0,   0,
          5,  10,  10, -20, -20,  10,  10,   5,
          5,  -5, -10,   0,   0, -10,  -5,   5,
          0,   0,   0,  20,  20,   0,   0,   0,
          5,   5,  10,  25,  25,  10,   5,   5,
         10,  10,  20,  30,  30,  20,  10,  10,
         50,  50,  50,  50,  50,  50,  50,  50,
          0,   0,   0,   0,   0,   0,   0,   0
    ];

    public static ReadOnlySpan<int> Knight =>
    [
        -50, -40, -30, -30, -30, -30, -40, -50,
        -40, -20,   0,   5,   5,   0, -20, -40,
        -30,   5,  10,  15,  15,  10,   5, -30,
        -30,   0,  15,  20,  20,  15,   0, -30,
        -30,   5,  15,  20,  20,  15,   5, -30,
        -30,   0,  10,  15,  15,  10,   0, -30,
        -40, -20,   0,   0,   0,   0, -20, -40,
        -50, -40, -30, -30, -30, -30, -40, -50
    ];

    public static ReadOnlySpan<int> Bishop =>
    [
        -20, -10, -10, -10, -10, -10, -10, -20,
        -10,  10,   0,   0,   0,   0,  10, -10,
        -10,  10,  10,  10,  10,  10,  10, -10,
        -10,   0,  10,  10,  10,  10,   0, -10,
        -10,   5,   5,  10,  10,   5,   5, -10,
        -10,   0,   5,  10,  10,   5,   0, -10,
        -10,   0,   0,   0,   0,   0,   0, -10,
        -20, -10, -10, -10, -10, -10, -10, -20
    ];

    public static ReadOnlySpan<int> Rook =>
    [
          0,   0,   0,   5,   5,   0,   0,   0,
         -5,   0,   0,   0,   0,   0,   0,  -5,
         -5,   0,   0,   0,   0,   0,   0,  -5,
         -5,   0,   0,   0,   0,   0,   0,  -5,
         -5,   0,   0,   0,   0,   0,   0,  -5,
         -5,   0,   0,   0,   0,   0,   0,  -5,
          5,  10,  10,  10,  10,  10,  10,   5,
          0,   0,   0,   0,   0,   0,   0,   0
    ];

    public static ReadOnlySpan<int> Queen =>
    [
        -20, -10, -10,   0,   0, -10, -10, -20,
        -10,   0,   5,   0,   0,   5,   0, -10,
        -10,   0,   5,   5,   5,   5,   0, -10,
         -5,   0,   5,   5,   5,   5,   0,  -5,
         -5,   0,   5,   5,   5,   5,   0,  -5,
        -10,   0,   5,   5,   5,   5,   0, -10,
        -10,   0,   0,   0,   0,   0,   0, -10,
        -20, -10, -10,  -5,  -5, -10, -10, -20
    ];

    public static ReadOnlySpan<int> KingMiddlegame =>
    [
         20,  30,  10,   0,   0,  10,  30,  20,
         20,  20,   0,   0,   0,   0,  20,  20,
        -10, -20, -20, -20, -20, -20, -20, -10,
        -20, -30, -30, -40, -40, -30, -30, -20,
        -30, -40, -40, -50, -50, -40, -40, -30,
        -30, -40, -40, -50, -50, -40, -40, -30,
        -30, -40, -40, -50, -50, -40, -40, -30,
        -30, -40, -40, -50, -50, -40, -40, -30
    ];

    public static ReadOnlySpan<int> KingEndgame =>
    [
        -50, -30, -30, -30, -30, -30, -30, -50,
        -30, -30,   0,   0,   0,   0, -30, -30,
        -30, -10,  20,  30,  30,  20, -10, -30,
        -30, -10,  30,  40,  40,  30, -10, -30,
        -30, -10,  30,  40,  40,  30, -10, -30,
        -30, -10,  20,  30,  30,  20, -10, -30,
        -30, -20, -10,   0,   0, -10, -20, -30,
        -50, -40, -30, -20, -20, -30, -40, -50
    ];
    
}

public readonly record struct PositionalState(int Middlegame, int Endgame, int Phase)
{
    public int Score
    {
        get
        {
            var phase = Math.Min(Phase, 24);

            return (Middlegame * phase +
                    Endgame * (24 - phase)) / 24;
        }
    }
}

public readonly struct PositionalEvaluator : IPositionEvaluator<PositionalState>
{
    
    
    [InlineArray(64)]
    private struct WeightBoard
    {
        private int _first;
    }
   
    private struct PositionalWeight
    {
        public WeightBoard Middlegame;
        public WeightBoard Endgame;
    }
    
    private static ReadOnlySpan<int> TypeWeights => [0, 100, 320, 330, 500, 900, 0];

    private static readonly PositionalWeight[] PositionalWeights = BuildTable();
    
    public static PositionalState Initialize(Position position)
    {
        var midgame = 0;
        var endgame = 0;
        var phase = 0;
        
        foreach (var (square, piece) in position.Board.GetPieces())
        {
            ref readonly var weight = ref PositionalWeights[Board.ToIndex(piece)];
            midgame += weight.Middlegame[square];
            endgame += weight.Endgame[square];
            phase += ToPhase(piece.Type);
        }

        return new PositionalState(midgame, endgame, phase);
    }

    public static PositionalState Update(Position position, PositionalState state, Move move)
    {
        var (middlegame, endgame, phase) = state;

        var piece = position.GetMovingPiece(move);
        ref readonly var weight = ref PositionalWeights[Board.ToIndex(piece)];

        if (move.IsPromotion)
        {
            var promotionPiece = Piece.Create(position.SideToMove, move.Promotion);
            ref readonly var promotionWeight = ref PositionalWeights[Board.ToIndex(promotionPiece)];

            middlegame += promotionWeight.Middlegame[move.To] - weight.Middlegame[move.From];
            endgame += promotionWeight.Endgame[move.To] - weight.Endgame[move.From];
            phase += ToPhase(promotionPiece.Type) - ToPhase(piece.Type);
        }
        else
        {
            middlegame += weight.Middlegame[move.To] - weight.Middlegame[move.From];
            endgame += weight.Endgame[move.To] - weight.Endgame[move.From];
        }
        
        if (move.IsCapture)
        {
            var captureSquare = move.IsEnPassant
                ? new Square(move.To.File, move.From.Rank)
                : move.To;
            var capturePiece = position.Board[captureSquare];
            Debug.Assert(capturePiece != Piece.Empty);
            Debug.Assert(capturePiece.Side != piece.Side);
            ref readonly var captureWeight = ref PositionalWeights[Board.ToIndex(capturePiece)];
            middlegame -= captureWeight.Middlegame[captureSquare];
            endgame -= captureWeight.Endgame[captureSquare];
            phase -= ToPhase(capturePiece.Type);
        }

        if (move.IsKingSideCastling)
        {
            var castlePiece = move.From.Rank == 0 ? Piece.WhiteRook : Piece.BlackRook;
            ref readonly var castleWeight = ref PositionalWeights[Board.ToIndex(castlePiece)];

            middlegame += castleWeight.Middlegame[move.To - 1] - castleWeight.Middlegame[move.To + 1];
            endgame += castleWeight.Endgame[move.To - 1] - castleWeight.Endgame[move.To + 1];
        }
        else if (move.IsQueenSideCastling)
        {
            var castlePiece = move.From.Rank == 0 ? Piece.WhiteRook : Piece.BlackRook;
            ref readonly var castleWeight = ref PositionalWeights[Board.ToIndex(castlePiece)];

            middlegame += castleWeight.Middlegame[move.To + 1] - castleWeight.Middlegame[move.To - 2];
            endgame += castleWeight.Endgame[move.To + 1] - castleWeight.Endgame[move.To - 2];
        }

        return new PositionalState(middlegame, endgame, phase);
    }

    public static int Evaluate(Position position, PositionalState state)
        => position.SideToMove.IsWhite ? state.Score : -state.Score;

    private static int ToPhase(PieceType pieceType)
        => pieceType switch
        {
            PieceType.Bishop or PieceType.Knight => 1,
            PieceType.Rook => 2,
            PieceType.Queen => 4,
            _ => 0
        };

    private static PositionalWeight[] BuildTable()
    {
        var weights = new PositionalWeight[12];

        for (var i = 0; i < 12; i++)
        {
            var piece = Board.ToPiece(i);
            var materialWeight = TypeWeights[(int)piece.Type];

            var midgameTable = piece.Type switch
            {
                PieceType.Pawn   => PieceSquareTables.Pawn,
                PieceType.Knight => PieceSquareTables.Knight,
                PieceType.Bishop => PieceSquareTables.Bishop,
                PieceType.Rook   => PieceSquareTables.Rook,
                PieceType.Queen  => PieceSquareTables.Queen,
                PieceType.King   => PieceSquareTables.KingMiddlegame,
                _ => throw new InvalidOperationException()
            };

            var endgameTable = piece.Type == PieceType.King
                ? PieceSquareTables.KingEndgame
                : midgameTable;

            var sign = piece.Side.IsWhite ? 1 : -1;
            var flip = piece.Side.IsWhite ? 0 : 56;

            foreach (var square in Square.All())
            {
                var index = (int)square ^ flip;

                weights[i].Middlegame[square] =
                    sign * (materialWeight + midgameTable[index]);

                weights[i].Endgame[square] =
                    sign * (materialWeight + endgameTable[index]);
            }
        }

        return weights;
    }
}
