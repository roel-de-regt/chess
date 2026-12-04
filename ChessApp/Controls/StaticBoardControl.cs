using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;
using ChessApp.Rendering;

namespace ChessApp.Controls;

public class StaticBoardControl : Panel
{
    private Move? _lastMove;
    private bool _kingIsInCheck;
    private BoardGeometry? _geometry;
    
    private readonly BoardLayer _boardLayer = new() { IsHitTestVisible = false };
    private readonly HighlightLayer _highlightLayer = new() { IsHitTestVisible = false };
    private readonly PositionLayer _positionLayer = new() { IsHitTestVisible = false };

    private readonly List<Highlight> _highlights = new();

    public StaticBoardControl()
    {
        Background = Brushes.Transparent;
        Children.Add(_boardLayer);
        Children.Add(_highlightLayer);
        Children.Add(_positionLayer);
    }
    
    public virtual void Display(Position position, Move? lastMove)
    {
        Position = position;
        _lastMove = lastMove;
        _kingIsInCheck = MoveGenerator.IsSquareAttacked(position.Board, position.KingSquare, position.SideToMove.Opponent);
        _positionLayer.SetPosition(position);
        RefreshHighlights();
    }

    protected Position Position { get; private set; } = null!;
    
    protected PositionLayer PositionLayer => _positionLayer;

    protected virtual void OnGeometryChanged(BoardGeometry geometry)
    {
        _boardLayer.SetGeometry(geometry);
        _positionLayer.SetGeometry(geometry);
        _highlightLayer.SetGeometry(geometry);
    }
    
    protected override Size ArrangeOverride(Size finalSize)
    {
        var boardSize = Math.Min(finalSize.Width, finalSize.Height);

        var bounds = new Rect(
            (finalSize.Width - boardSize) / 2,
            (finalSize.Height - boardSize) / 2,
            boardSize,
            boardSize);

        if (_geometry?.BoardBounds != bounds)
        {
            _geometry = new BoardGeometry(bounds);
            OnGeometryChanged(_geometry);
        }

        return base.ArrangeOverride(finalSize);
    }
    
    protected void RefreshHighlights()
    {
        _highlights.Clear();
        AddHighlights(highlight => _highlights.Add(highlight));
        _highlightLayer.Show(_highlights);
    }

    protected virtual void AddHighlights(Action<Highlight> addHighlight)
    {
        if (_lastMove is { } lastMove)
        {
            addHighlight(new Highlight(lastMove.From, HighlightType.LastMove));
            addHighlight(new Highlight(lastMove.To, HighlightType.LastMove));
        }

        if (_kingIsInCheck)
        {
            addHighlight(new Highlight(Position.KingSquare, HighlightType.Check));
        }
    }
}