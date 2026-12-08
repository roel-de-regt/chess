using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Data;
using Avalonia.Input;
using Chess.Core;
using Chess.Extensions;
using ChessApp.Rendering;

namespace ChessApp.Controls;

public class InteractiveBoardControl : StaticBoardControl
{
    public static readonly StyledProperty<bool> IsWaitingForComputerProperty =
        AvaloniaProperty.Register<InteractiveBoardControl, bool>(nameof(IsWaitingForComputer));

    private readonly PromotionLayer _promotionLayer = new();
    private readonly PointerLayer _pointerLayer = new();
    private IDisposable? _waitCursorOverride;
    private Cursor? _waitCursor;
    
    private Square? _selectedSquare;
    private List<Move>? _possibleMoves;
    
    public event EventHandler? PieceTouched;
    public event EventHandler<Move>? MoveRequested;

    public bool IsWaitingForComputer
    {
        get => GetValue(IsWaitingForComputerProperty);
        set => SetValue(IsWaitingForComputerProperty, value);
    }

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

    public override void Display(Position position, Move? lastMove, Side? timedOutSide = null)
    {
        ResetInteraction();
        base.Display(position, lastMove, timedOutSide);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsWaitingForComputerProperty)
            return;

        _pointerLayer.IsHitTestVisible = !IsWaitingForComputer;
        if (IsWaitingForComputer)
        {
            ResetInteraction();
            RefreshHighlights();
            _waitCursor ??= new Cursor(StandardCursorType.Wait);
            _waitCursorOverride = SetValue(CursorProperty, _waitCursor, BindingPriority.Animation);
        }
        else
        {
            _waitCursorOverride?.Dispose();
            _waitCursorOverride = null;
        }
    }

    private void ResetInteraction()
    {
        _selectedSquare = null;
        _possibleMoves = null;
        _promotionLayer.IsVisible = false;
        _pointerLayer.ResetInteraction();
        PositionLayer.DragCancel();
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
        if (IsWaitingForComputer) return false;
        if (FindMoveTarget(square, out _)) return false;

        var piece = Position[square];
        if (piece.IsEmpty || piece.Side != Position.SideToMove) return false;

        PieceTouched?.Invoke(this, EventArgs.Empty);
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
    
    private bool FindMoveTarget(Square square, out Move move)
    {
        move = _possibleMoves?.FirstOrDefault(move => move.To == square) ?? Move.None;
        return !move.IsNone;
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
