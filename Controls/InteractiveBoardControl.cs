using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Chess.Core;
using Chess.Extensions;
using chess.Rendering;

namespace Chess.Controls;

public class InteractiveBoardControl : StaticBoardControl
{
    private readonly PromotionLayer _promotionLayer = new();
    private readonly PointerLayer _pointerLayer = new();
    
    private Square? _selectedSquare;
    private List<Move>? _possibleMoves;
    
    public event EventHandler<Move>? MoveRequested;

    public InteractiveBoardControl()
    {
        Children.Add(_promotionLayer);
        _promotionLayer.PromotionSelected += OnPromotionSelected;
        _promotionLayer.PromotionCancelled += OnPromotionCancelled;
        
        Children.Add(_pointerLayer);
        _pointerLayer.SquareHover += OnSquareHover;
        _pointerLayer.SquarePressed += OnSquarePressed;
        _pointerLayer.SquareClicked += OnSquareClicked;
        _pointerLayer.DragStarted += OnDragStarted;
        _pointerLayer.DragMoved += OnDragMoved;
        _pointerLayer.DragEnded += OnDragEnded;
    }

    public override void Display(Position position, Move? lastMove)
    {
        _selectedSquare = null;
        _possibleMoves = null;
        _promotionLayer.IsVisible = false;
        _pointerLayer.ResetInteraction();
        PositionLayer.DragCancel();
        base.Display(position, lastMove);
    }

    protected override void OnGeometryChanged(BoardGeometry geometry)
    {
        base.OnGeometryChanged(geometry);
        _promotionLayer.SetGeometry(geometry);
        _pointerLayer.SetGeometry(geometry);
    }

    protected override void AddHighlights(Action<Highlight> addHighlight)
    {
        base.AddHighlights(addHighlight);
        if (!_selectedSquare.HasValue) return;
        
        addHighlight(new Highlight(_selectedSquare.Value, HighlightType.Selected));
        foreach (var move in _possibleMoves ?? Enumerable.Empty<Move>())
        {
            var piece = Position![move.To];
            addHighlight(new Highlight(move.To, piece.IsEmpty ? HighlightType.PossibleMove : HighlightType.PossibleCapture));
        }
    }

    private void OnSquareHover(Square square, BoardPoint point)
    {
        if (_promotionLayer.IsVisible)
        {
            _promotionLayer.OnHover(point);
        }
    }
    
    private bool OnSquarePressed(Square square, BoardPoint point)
    {
        if (FindMoveTarget(square, out _)) return false;

        var piece = Position[square];
        if (piece.IsEmpty || piece.Side != Position.SideToMove) return false;

        _selectedSquare = square;
        _possibleMoves = MoveGenerator.GetLegalMoves(Position).Where(m => m.From == square).ToList();
        //var moveGenerator = new MoveGenerator(Position);
        //_possibleMoves = moveGenerator.GetPossibleValidMoves(square).ToList();
        RefreshHighlights();
        return true;
    }

    private void OnSquareClicked(Square square, BoardPoint point)
    {
        if (_promotionLayer.IsVisible)
        {
            _promotionLayer.OnClick(point);
            return;
        }
        if (!FindMoveTarget(square, out var move)) return;
        if (move.IsPromotion)
        {
            _promotionLayer.Show(move, point);
        }
        else
        {
            MakeMove(move);
        }
    }

    private void OnDragStarted(Square square, BoardPoint point)
    {
        PositionLayer.DragStart(square, point);
     }

    private void OnDragMoved(BoardPoint position)
    {
        PositionLayer.DragMove(position);
    }

    private void OnDragEnded(Square square, BoardPoint point)
    {
        if (FindMoveTarget(square, out var move))
        {
            if (move.IsPromotion)
            {
                _promotionLayer.Show(move, point);
            }
            else
            {
                MakeMove(move);
            }
        }
        else
        {
            PositionLayer.DragCancel();
        }
    }

    private void OnPromotionSelected(Move move)
    {
        MakeMove(move);
    }

    private void OnPromotionCancelled()
    {
        PositionLayer.DragCancel();
    }
    
    private bool FindMoveTarget(Square square, [NotNullWhen(true)] out Move? move)
    {
        move = _possibleMoves?.FirstOrDefault(move => move.To == square);
        return move != null;
    }

    private void MakeMove(Move move)
    {
        PositionLayer.DragFinish(move.To);
        MoveRequested?.Invoke(this, move);
        _selectedSquare = null;
        _possibleMoves = null;
        RefreshHighlights();
    }
}