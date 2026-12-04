using System;
using Chess.Core;
using Chess.Extensions;

namespace Chess.Engine.Evaluators;

public readonly struct MaterialState(int evaluation)
{
    public readonly int Evaluation = evaluation;
}

public readonly struct MaterialEvaluator : IPositionEvaluator<MaterialState>
{
    private static ReadOnlySpan<int> Weights => [0, -900, -500, -330, -320, -100, 100, 320, 330, 500, 900, 0];

    public static MaterialState Initialize(Position position)
    {
        // get the board material balance
        
        Span<int> counts = stackalloc int[12];
        position.Board.CountMaterial(counts);

        var evaluation = 0;
        for (var i = 0; i < 12; i++)
        {
            evaluation += counts[i] * Weights[i];
        }

        return new MaterialState(evaluation);
    }

    public static MaterialState Update(Position position, MaterialState state, Move move)
    {
        static int WeighPromotion(Side side, PieceType pieceType)
            => Weights[Board.ToIndex(Piece.Create(side, pieceType))] -
               Weights[side.IsWhite ? 6 : 5];
        
        var evaluation = state.Evaluation;
        
        var capture = position.Board.GetPiece(move.To);
        if (move.Type == MoveType.EnPassant)
            capture = position.Board.GetPiece(position.EnPassantSquare!.Value);

        if (capture != Piece.Empty)
            evaluation -= Weights[Board.ToIndex(capture)];

        evaluation = move.Type switch
        {
            MoveType.EnPassant => evaluation - Weights[position.SideToMove.IsWhite ? 5 : 6],
            MoveType.PromoteQueen => evaluation + WeighPromotion(position.SideToMove, PieceType.Queen),
            MoveType.PromoteRook => evaluation + WeighPromotion(position.SideToMove, PieceType.Rook),
            MoveType.PromoteBishop => evaluation + WeighPromotion(position.SideToMove, PieceType.Bishop),
            MoveType.PromoteKnight => evaluation + WeighPromotion(position.SideToMove, PieceType.Knight),
            _ => evaluation
        };

        return new MaterialState(evaluation);
    }

    public static int Evaluate(Position position, MaterialState state)
        => position.SideToMove.IsWhite ? state.Evaluation : -state.Evaluation;
}