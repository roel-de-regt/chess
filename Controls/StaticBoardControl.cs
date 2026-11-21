using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using Chess.Extensions;
using Chess.Painting;
using SkiaSharp;

namespace Chess.Controls;

public class StaticBoardControl : Control
{
    private Move? _lastMove;
    private bool _kingIsInCheck;
    
    private BoardPainter? _boardPainter;
    private BoardDimensions? _dimensions;
    private HighlightPainter? _highlightPainter;
    private PositionPainter? _positionPainter;

    private readonly List<Highlight> _highlights = new();

    public void Display(Position position, Move? lastMove)
    {
        Position = position;
        _lastMove = lastMove;
        var moveGenerator = new MoveGenerator(position);
        _kingIsInCheck = moveGenerator.IsSquareAttacked(position.KingSquare);
        InvalidateVisual();
    }
    
    protected Position? Position { get; private set; }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        _boardPainter = null;
        _dimensions = null;
        _positionPainter = null;
        _highlightPainter = null;
        base.OnSizeChanged(e);
    }
    
    protected BoardDimensions Dimensions => _dimensions ?? throw new InvalidOperationException();

    protected void RefreshHighlights()
    {
        _highlights.Clear();
        AddHighlights(highlight => _highlights.Add(highlight));
    }

    protected virtual void AddHighlights(Action<Highlight> addHighlight)
    {
        if (Position is null) return;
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
    
    public override void Render(DrawingContext context)
    {
        if (Position is null) return;
        
        _dimensions ??= new BoardDimensions(Bounds);
        _boardPainter ??= new BoardPainter(_dimensions);
        _positionPainter ??= new PositionPainter(_dimensions);
        _highlightPainter ??= new HighlightPainter(_dimensions);

        _boardPainter.Render(context);
        _highlightPainter.Render(context, _highlights);
        _positionPainter.Render(context, Position.Board);
        
        base.Render(context);
    }
}