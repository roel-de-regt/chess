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
        var evaluation = state.Evaluation;
        if (move.IsCapture)
        {
            var capturedSquare = move.IsEnPassant ? new Square(move.To.File, move.From.Rank) : move.To;
            var capturedPiece = position.Board.GetPiece(capturedSquare);
            evaluation -= Weights[Board.ToIndex(capturedPiece)];
        }

        if (move.IsPromotion)
        {
            var side = position.SideToMove;
            evaluation += Weights[Board.ToIndex(Piece.Create(side, move.Promotion))] -
                          Weights[Board.ToIndex(Piece.Create(side, PieceType.Pawn))];
        }

        return new MaterialState(evaluation);
    }

    public static int Evaluate(Position position, MaterialState state)
        => position.SideToMove.IsWhite ? state.Evaluation : -state.Evaluation;
}