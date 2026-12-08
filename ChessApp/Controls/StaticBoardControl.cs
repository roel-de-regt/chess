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
    public static readonly StyledProperty<bool> IsFlippedProperty =
        AvaloniaProperty.Register<StaticBoardControl, bool>(nameof(IsFlipped));

    static StaticBoardControl() => AffectsArrange<StaticBoardControl>(IsFlippedProperty);

    public bool IsFlipped
    {
        get => GetValue(IsFlippedProperty);
        set => SetValue(IsFlippedProperty, value);
    }

    private Move? _lastMove;
    private bool _kingIsInCheck;
    private BoardGeometry? _geometry;
    
    private readonly BoardLayer _boardLayer = new() { IsHitTestVisible = false };
    private readonly HighlightLayer _highlightLayer = new() { IsHitTestVisible = false };
    private readonly PositionLayer _positionLayer = new() { IsHitTestVisible = false };
    private readonly MarkerLayer _markerLayer = new();

    private readonly List<Highlight> _highlights = new();

    public StaticBoardControl()
    {
        Background = Brushes.Transparent;
        Children.Add(_boardLayer);
        Children.Add(_highlightLayer);
        Children.Add(_positionLayer);
        Children.Add(_markerLayer);
    }
    
    public virtual void Display(Position position, Move? lastMove, Side? timedOutSide = null)
    {
        Position = position;
        _lastMove = lastMove;
        var state = position.State;
        _kingIsInCheck = state is PositionState.InCheck or PositionState.Checkmate;
        _positionLayer.SetPosition(position);
        RefreshHighlights();
        _markerLayer.Show(timedOutSide is { } loser
            ? [new(loser == position.SideToMove ? position.KingSquare : position.OpposingKingSquare, MarkerType.Timer)]
            : state switch
        {
            PositionState.Checkmate =>
                [new(position.OpposingKingSquare, MarkerType.Crown), new(position.KingSquare, MarkerType.Flag)],
            PositionState.Stalemate =>
                [new(position.KingSquare, MarkerType.Equal), new(position.OpposingKingSquare, MarkerType.Equal)],
            _ => []
        });
    }

    public void SetPositionVisible(bool visible)
    {
        _positionLayer.IsVisible = visible;
        _highlightLayer.IsVisible = visible;
        _markerLayer.IsVisible = visible;
    }

    protected Position Position { get; private set; } = null!;
    
    protected PositionLayer PositionLayer => _positionLayer;

    protected virtual void OnGeometryChanged(BoardGeometry geometry)
    {
        _boardLayer.SetGeometry(geometry);
        _positionLayer.SetGeometry(geometry);
        _highlightLayer.SetGeometry(geometry);
        _markerLayer.SetGeometry(geometry);
    }
    
    protected override Size ArrangeOverride(Size finalSize)
    {
        var boardSize = Math.Min(finalSize.Width, finalSize.Height);
        if (boardSize <= 0)
            return base.ArrangeOverride(finalSize);

        var bounds = new Rect(
            (finalSize.Width - boardSize) / 2,
            (finalSize.Height - boardSize) / 2,
            boardSize,
            boardSize);

        if (_geometry?.BoardBounds != bounds || _geometry.IsFlipped != IsFlipped)
        {
            _geometry = new BoardGeometry(bounds, IsFlipped);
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
