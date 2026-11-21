using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia.Input;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;
using Chess.Painting;

namespace Chess.Controls;

public class InteractiveBoardControl : StaticBoardControl
{
    private Square? _selectedSquare;
    private List<Move>? _possibleMoves;

    public event EventHandler<Move>? MoveRequested;
    
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (Position is not null)
        {
            var point = e.GetPosition(this);

            if (Dimensions.FindSquare(point, out var square))
            {
                if (FindMoveTarget(square, out var move))
                    FinishMove(move);
                else
                    StartMove(square);
            }

            InvalidateVisual();
        }

        base.OnPointerPressed(e);
    }

    protected override void AddHighlights(Action<Highlight> addHighlight)
    {
        base.AddHighlights(addHighlight);
        if (!_selectedSquare.HasValue) return;
        
        addHighlight(new Highlight(_selectedSquare.Value, HighlightType.Selected));
        foreach (var move in _possibleMoves ?? Enumerable.Empty<Move>())
        {
            var piece = Position!.Board[move.To];
            addHighlight(new Highlight(move.To, piece.IsEmpty ? HighlightType.PossibleMove : HighlightType.PossibleCapture));
        }
    }

    private void StartMove(Square from)
    {
        var piece = Position!.Board[from];
        if (piece.IsEmpty || piece.Side != Position.SideToMove) return;

        _selectedSquare = from;
        var moveGenerator = new MoveGenerator(Position);
        _possibleMoves = moveGenerator.GetPossibleValidMoves(from).ToList();
        RefreshHighlights();
    }

    private void FinishMove(Move move)
    {
        MoveRequested?.Invoke(this, move);
        _selectedSquare = null;
        _possibleMoves = null;
        RefreshHighlights();
    }

    private bool FindMoveTarget(Square square, [NotNullWhen(true)] out Move? move)
    {
        move = _possibleMoves?.FirstOrDefault(move => move.To == square);
        return move != null;
    }
}