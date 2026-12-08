using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Chess.Core;
using ChessApp.Rendering;

namespace ChessApp.Controls;


public class PointerLayer : Control
{
    private const double TapThreshold = 4;
    private const double DragThreshold = 8;
    
    [Flags]
    private enum PointerState
    {
        Idle = 0,
        PressedPossibleClick = 1,
        PressedPossibleDrag = 2,
        Dragging = 4
    };

    private Size _tapSize = new(4, 4);
    private Size _dragSize;
    
    private BoardGeometry? _geometry;
    private PointerState _state = PointerState.Idle;
    private Square? _squarePressed;
    private Point? _positionPressed;

    public event Action<Square, BoardPoint>? SquareHover;
    
    public event Func<Square, BoardPoint, bool>? SquarePressed;
    
    public event Action<Square, BoardPoint>? SquareClicked;

    public event Action<Square, BoardPoint>? DragStarted;

    public event Action<BoardPoint>? DragMoved;

    public event Action<Square, BoardPoint>? DragEnded;

    public event Action? DragAborted;
    
    public PointerLayer()
    {
        _dragSize = _tapSize * 1.5;
    }
    
    internal void ResetInteraction()
        => _state = PointerState.Idle;

    public void SetGeometry(BoardGeometry geometry)
    {
        _geometry = geometry;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.Transparent, Bounds);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _tapSize = this.GetPlatformSettings()?.GetTapSize(PointerType.Mouse) ?? _tapSize;
        _dragSize = _tapSize * 1.5;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_geometry is not { } geometry) return;
        if (e.Pointer.Type == PointerType.Mouse && !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (_state == PointerState.Dragging)
        {
            // just in case we missed something
            
            DragAborted?.Invoke();
        }

        _state = PointerState.Idle;
        var point = e.GetPosition(this);
        if (geometry.FindSquare(point, out var square))
        {
            _state = PointerState.PressedPossibleClick;
            _squarePressed = square;
            _positionPressed = point;
            if (SquarePressed?.Invoke(square, geometry.ToBoardPoint(point)) ?? false)
            {
                _state |= PointerState.PressedPossibleDrag;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_geometry is not { } geometry) return;

        var point = e.GetPosition(this);
        if (_state == PointerState.Dragging)
        {
            DragMoved?.Invoke(geometry.ToBoardPoint(point));
            return;
        }
        else if (_state == PointerState.Idle)
        {
            if (_geometry.FindSquare(point, out var square))
            {
                SquareHover?.Invoke(square, geometry.ToBoardPoint(point));
            }
            return;
        }

        var delta = point - _positionPressed!.Value;
        var deltaX = Math.Abs(delta.X) * 2;
        var deltaY = Math.Abs(delta.Y) * 2;
        if (_state.HasFlag(PointerState.PressedPossibleDrag) && (deltaX > _dragSize.Width || deltaY > _dragSize.Height))
        {
            _state = PointerState.Dragging;
            DragStarted?.Invoke(_squarePressed!.Value, _geometry.ToBoardPoint(point));
        }
        else if (deltaX > _tapSize.Width || deltaY > _tapSize.Height)
        {
            _state &= ~PointerState.PressedPossibleClick;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_geometry is not { } geometry) return;

        var point = e.GetPosition(this);
        var boardPoint = geometry.ToBoardPoint(point);
        
        if (_state.HasFlag(PointerState.PressedPossibleClick))
        {
            SquareClicked?.Invoke(_squarePressed!.Value, boardPoint);
        }
        else if (_state == PointerState.Dragging)
        {
            if (geometry.FindSquare(point, out var square))
            {
                DragEnded?.Invoke(square, boardPoint);
            }
            else
            {
                DragAborted?.Invoke();
            }
        }

        _state = PointerState.Idle;
    }
}