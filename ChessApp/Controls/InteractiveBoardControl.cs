using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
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
    private GamePosition? _dropSource;
    private readonly Queue<(GameMove Move, bool Reverse)> _slides = new();
    private Action<double>? _slide;
    private TimeSpan? _startedAt;
    private bool _framePending;

    public TimeSpan MoveDuration { get; set; } = TimeSpan.FromMilliseconds(175);

    private Square? _selectedSquare;
    private List<Move>? _possibleMoves;
    
    public event EventHandler? PieceTouched;
    public event EventHandler<Move>? MoveRequested;

    public InteractiveBoardControl()
    {
        DetachedFromVisualTree += (_, _) =>
        {
            FinishAnimation();
            _framePending = false;
        };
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
        CancelSlides();
        _displayedPosition = null;
        _waitingForComputer = false;
        ResetInteraction();
        base.Display(position, lastMove, timedOutSide);
    }

    public void DisplayTurn(GamePosition position, Side? timedOutSide, bool waitingForComputer, bool canHumanMove,
        bool animate = true)
    {
        var previous = _displayedPosition;
        var samePosition = ReferenceEquals(position, previous);
        var engineReplied = _waitingForComputer && canHumanMove &&
            ReferenceEquals(position.IncomingMove?.From, _displayedPosition);
        var selectedSquare = (waitingForComputer || canHumanMove) && (samePosition || engineReplied)
            ? _selectedSquare
            : null;

        ResetInteraction();
        _displayedPosition = position;
        _waitingForComputer = waitingForComputer;
        IsHitTestVisible = waitingForComputer || canHumanMove;
        _selectedSquare = selectedSquare;

        if (animate && previous is not null && previous != _dropSource && timedOutSide is null &&
            MoveDuration > TimeSpan.Zero && TopLevel.GetTopLevel(this) is { } window)
        {
            if (samePosition && _slide is not null) return;
            if (!samePosition && QueueTransition(previous, position))
            {
                if (_slide is null) StartSlide(window);
                return;
            }
        }

        ShowPosition(position, timedOutSide);
    }

    private bool QueueTransition(GamePosition from, GamePosition to)
    {
        var reverse = from.Ply > to.Ply;
        var earlier = reverse ? to : from;
        var later = reverse ? from : to;
        if (later.IncomingMove is not { } last) return false;

        // Only a consecutive forward move (e.g. an instant book reply) queues behind a live slide.
        if (reverse || last.From != earlier)
            CancelSlides();

        if (last.From == earlier)
        {
            _slides.Enqueue((last, reverse));
            return true;
        }

        // Undo and redo can traverse a full turn.
        if (last.From.IncomingMove is not { } first || first.From != earlier)
            return false;

        _slides.Enqueue((reverse ? last : first, reverse));
        _slides.Enqueue((reverse ? first : last, reverse));
        return true;
    }

    private void StartSlide(TopLevel window)
    {
        var (move, reverse) = _slides.Dequeue();
        var source = reverse ? move.To : move.From;
        base.Display(source.Position, move.Move);
        _slide = PositionLayer.PrepareSlide(move.Move, reverse);
        _startedAt = null;
        RequestFrame(window);
    }

    private void RequestFrame(TopLevel window)
    {
        if (_framePending) return;
        _framePending = true;
        window.RequestAnimationFrame(AdvanceSlide);
    }

    private void AdvanceSlide(TimeSpan timestamp)
    {
        _framePending = false;
        if (_slide is null || TopLevel.GetTopLevel(this) is not { } window) return;

        _startedAt ??= timestamp;
        var t = (timestamp - _startedAt.Value) / MoveDuration;
        if (t < 1)
        {
            _slide(t * t * (3 - 2 * t));
            RequestFrame(window);
        }
        else if (_slides.Count > 0)
            StartSlide(window);
        else
            FinishAnimation();
    }

    private void CancelSlides()
    {
        _slide = null;
        _slides.Clear();
    }

    internal void FinishAnimation()
    {
        if (_slide is not null && _displayedPosition is { } position)
            ShowPosition(position, null);
    }

    private void ShowPosition(GamePosition position, Side? timedOutSide)
    {
        CancelSlides();
        var selected = _selectedSquare;
        _selectedSquare = null;
        base.Display(position.Position, position.IncomingMove?.Move, timedOutSide);
        if (selected is { } square && IsSelectable(square))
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
        // Hit-test against the live position even during a queued reply.
        FinishAnimation();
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
        _dropSource = PositionLayer.IsDragging ? _displayedPosition : null;
        PositionLayer.DragFinish(move.To);
        try
        {
            MoveRequested?.Invoke(this, move);
        }
        finally
        {
            _dropSource = null;
        }
        _selectedSquare = null;
        _possibleMoves = null;
        RefreshHighlights();
    }
}
