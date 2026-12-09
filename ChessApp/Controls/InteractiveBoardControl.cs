using System;
using System.Collections.Generic;
using System.Linq;
using Chess.Core;
using Chess.Extensions;
using Chess.Games;
using ChessApp.Rendering;

namespace ChessApp.Controls;

public class InteractiveBoardControl : StaticBoardControl
{
    private readonly PromotionLayer _promotionLayer = new();
    private readonly PointerLayer _pointerLayer = new();
    private GamePosition? _displayedPosition;
    private bool _waitingForComputer;

    private Square? _selectedSquare;
    private List<Move>? _possibleMoves;
    
    public event EventHandler? PieceTouched;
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

    public override void Display(Position position, Move? lastMove, Side? timedOutSide = null)
    {
        _displayedPosition = null;
        _waitingForComputer = false;
        ResetInteraction();
        base.Display(position, lastMove, timedOutSide);
    }

    public void DisplayTurn(GamePosition position, Side? timedOutSide, bool waitingForComputer, bool canHumanMove)
    {
        var samePosition = ReferenceEquals(position, _displayedPosition);
        var engineReplied = _waitingForComputer && canHumanMove &&
            ReferenceEquals(position.IncomingMove?.From, _displayedPosition);
        var selectedSquare = (waitingForComputer || canHumanMove) && (samePosition || engineReplied)
            ? _selectedSquare
            : null;

        ResetInteraction();
        _displayedPosition = position;
        _waitingForComputer = waitingForComputer;
        IsHitTestVisible = waitingForComputer || canHumanMove;
        base.Display(position.Position, position.IncomingMove?.Move, timedOutSide);

        if (selectedSquare is { } square && IsSelectable(square))
            SelectPiece(square);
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
        if (FindMoveTarget(square, out _)) return false;
        if (!IsSelectable(square))
        {
            if (_waitingForComputer && _selectedSquare is not null)
            {
                _selectedSquare = null;
                RefreshHighlights();
            }
            return false;
        }

        if (!_waitingForComputer)
            PieceTouched?.Invoke(this, EventArgs.Empty);
        SelectPiece(square);
        return !_waitingForComputer;
    }

    private bool IsSelectable(Square square)
    {
        var piece = Position[square];
        var side = _waitingForComputer ? Position.SideToMove.Opponent : Position.SideToMove;
        return !piece.IsEmpty && piece.Side == side;
    }

    private void SelectPiece(Square square)
    {
        _selectedSquare = square;
        _possibleMoves = _waitingForComputer
            ? null
            : MoveGenerator.GetLegalMoves(Position).Where(move => move.From == square).ToList();
        RefreshHighlights();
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
