using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Avalonia;
using Chess.Core;
using Chess.Extensions;
using chess.Rendering;

namespace Chess.Controls;

public class InteractiveBoardControl : StaticBoardControl
{
    private Square? _selectedSquare;
    private List<Move>? _possibleMoves;
    
    public event EventHandler<Move>? MoveRequested;

    protected override bool OnSquarePressed(Square square)
    {
        base.OnSquarePressed(square);
        if (FindMoveTarget(square, out _)) return false;

        var piece = Position.Board[square];
        if (piece.IsEmpty || piece.Side != Position.SideToMove) return false;

        _selectedSquare = square;
        var moveGenerator = new MoveGenerator(Position);
        _possibleMoves = moveGenerator.GetPossibleValidMoves(square).ToList();
        RefreshHighlights();
        return true;
    }

    protected override void OnSquareClicked(Square square)
    {
        base.OnSquareClicked(square);
        if (!FindMoveTarget(square, out var move)) return;
        MoveRequested?.Invoke(this, move);
        _selectedSquare = null;
        _possibleMoves = null;
        RefreshHighlights();
    }

    protected override void OnDragStarted(Square square, BoardPoint point)
    {
        base.OnDragStarted(square, point);
        PositionLayer.DragStart(square, point);
     }

    protected override void OnDragMoved(BoardPoint position)
    {
        base.OnDragMoved(position);
        PositionLayer.DragMove(position);
    }

    protected override void OnDragEnded(Square square)
    {
        base.OnDragEnded(square);
        if (FindMoveTarget(square, out var move))
        {
            PositionLayer.DragFinish(square);
            MoveRequested?.Invoke(this, move);
            _selectedSquare = null;
            _possibleMoves = null;
            RefreshHighlights();
        }
        else
        {
            PositionLayer.DragCancel();
        }
            
    }

    protected override void OnDragAborted()
    {
        base.OnDragAborted();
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

    private bool FindMoveTarget(Square square, [NotNullWhen(true)] out Move? move)
    {
        move = _possibleMoves?.FirstOrDefault(move => move.To == square);
        return move != null;
    }
}