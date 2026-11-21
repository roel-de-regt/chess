using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Media;
using Chess.Core;
using Chess.Painting;
using SkiaSharp;

namespace Chess.Controls;

public class StaticBoardControl : Control
{
    private BoardPainter? _boardPainter;
    private BoardDimensions? _dimensions;
    private HighlightPainter? _highlightPainter;
    private PositionPainter? _positionPainter;

    private readonly Game _game = new Game();
    private readonly List<Highlight> _highlights = new();
    
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        _boardPainter = null;
        _dimensions = null;
        _positionPainter = null;
        _highlightPainter = null;
        base.OnSizeChanged(e);
    }

    protected Game Game => _game;
    
    protected BoardDimensions Dimensions => _dimensions ?? throw new InvalidOperationException();

    protected void Move(Move move)
    {
        _game.Move(move);
        RefreshHighlights();
        InvalidateVisual();
    }

    protected void RefreshHighlights()
    {
        _highlights.Clear();
        AddHighlights(highlight => _highlights.Add(highlight));
    }

    protected virtual void AddHighlights(Action<Highlight> addHighlight)
    {
        var lastMove = _game.LastMove;
        if (lastMove is not null)
        {
            addHighlight(new Highlight(lastMove.From, HighlightType.LastMove));
            addHighlight(new Highlight(lastMove.To, HighlightType.LastMove));
        }

        if (_game.KingIsChecked)
        {
            addHighlight(new Highlight(_game.Position.KingSquare, HighlightType.Check));
        }
    }
    
    public override void Render(DrawingContext context)
    {
        _dimensions ??= new BoardDimensions(Bounds);
        _boardPainter ??= new BoardPainter(_dimensions);
        _positionPainter ??= new PositionPainter(_dimensions);
        _highlightPainter ??= new HighlightPainter(_dimensions);

        _boardPainter.Render(context);
        _highlightPainter.Render(context, _highlights);
        _positionPainter.Render(context, _game.Position.Board);
        
        base.Render(context);
    }
}