using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;
using chess.Rendering;

namespace Chess.Controls;

public class StaticBoardControl : Panel
{
    private Move? _lastMove;
    private bool _kingIsInCheck;

    private readonly PointerLayer _pointerLayer = new() { IsHitTestVisible = true };
    private readonly BoardLayer _boardLayer = new() { IsHitTestVisible = false };
    private readonly HighlightLayer _highlightLayer = new() { IsHitTestVisible = false };
    private readonly PositionLayer _positionLayer = new() { IsHitTestVisible = false };

    private readonly List<Highlight> _highlights = new();

    public StaticBoardControl()
    {
        Background = Brushes.Transparent;
        Children.Add(_pointerLayer);
        Children.Add(_boardLayer);
        Children.Add(_highlightLayer);
        Children.Add(_positionLayer);

        _pointerLayer.SquarePressed += OnSquarePressed;
        _pointerLayer.SquareClicked += OnSquareClicked;
        _pointerLayer.DragStarted += OnDragStarted;
        _pointerLayer.DragMoved += OnDragMoved;
        _pointerLayer.DragEnded += OnDragEnded;
        _pointerLayer.DragAborted += OnDragAborted;
    }
    
    public void Display(Position position, Move? lastMove)
    {
        Position = position;
        _lastMove = lastMove;
        var moveGenerator = new MoveGenerator(position);
        _kingIsInCheck = moveGenerator.IsSquareAttacked(position.KingSquare);
        _positionLayer.SetBoard(Position.Board);
        RefreshHighlights();
    }

    protected Position Position { get; private set; } = null!;
    protected BoardGeometry Geometry { get; private set; } = null!;
    protected PositionLayer PositionLayer => _positionLayer;

    protected virtual bool OnSquarePressed(Square square)
    {
        return false;
    }

    protected virtual void OnSquareClicked(Square square)
    { }
    
    protected virtual void OnDragStarted(Square square, BoardPoint point)
    { }
    
    protected virtual void OnDragMoved(BoardPoint position)
    { }
    
    protected virtual void OnDragEnded(Square square)
    { }
    
    protected virtual void OnDragAborted()
    { }
    
    protected override Size ArrangeOverride(Size finalSize)
    {
        var boardSize = Math.Min(finalSize.Width, finalSize.Height);

        var bounds = new Rect(
            (finalSize.Width - boardSize) / 2,
            (finalSize.Height - boardSize) / 2,
            boardSize,
            boardSize);

        if (Geometry?.BoardBounds != bounds)
        {
            Geometry = new BoardGeometry(bounds);
            _pointerLayer.SetGeometry(Geometry);
            _boardLayer.SetGeometry(Geometry);
            _highlightLayer.SetGeometry(Geometry);
            _positionLayer.SetGeometry(Geometry);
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
        if (_lastMove is not null)
        {
            addHighlight(new Highlight(_lastMove.From, HighlightType.LastMove));
            addHighlight(new Highlight(_lastMove.To, HighlightType.LastMove));
        }

        if (_kingIsInCheck)
        {
            addHighlight(new Highlight(Position.KingSquare, HighlightType.Check));
        }
    }
}