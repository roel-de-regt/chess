using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Chess.Core;
using chess.Rendering;

namespace Chess.Controls;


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
    
    private BoardGeometry _geometry = null!;
    private PointerState _state = PointerState.Idle;
    private Square? _squarePressed;
    private Point? _positionPressed;
    
    public event Func<Square, bool>? SquarePressed;
    
    public event Action<Square>? SquareClicked;

    public event Action<Square, BoardPoint>? DragStarted;

    public event Action<BoardPoint>? DragMoved;

    public event Action<Square>? DragEnded;

    public event Action? DragAborted;
    
    public PointerLayer()
    {
        _dragSize = _tapSize * 1.5;
    }
    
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
        if (_state == PointerState.Dragging)
        {
            // just in case we missed something
            
            DragAborted?.Invoke();
        }

        _state = PointerState.Idle;
        var point = e.GetPosition(this);
        if (_geometry.FindSquare(point, out var square))
        {
            _state = PointerState.PressedPossibleClick;
            _squarePressed = square;
            _positionPressed = point;
            if (SquarePressed?.Invoke(square) ?? false)
            {
                _state |= PointerState.PressedPossibleDrag;
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_state == PointerState.Idle) return;

        var point = e.GetPosition(this);
        if (_state == PointerState.Dragging)
        {
            DragMoved?.Invoke(_geometry.ToBoardPoint(point));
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

        if (_state.HasFlag(PointerState.PressedPossibleClick))
        {
            SquareClicked?.Invoke(_squarePressed!.Value);
        }
        else if (_state == PointerState.Dragging)
        {
            var position = e.GetPosition(this);
            if (_geometry.FindSquare(position, out var square))
            {
                DragEnded?.Invoke(square);
            }
            else
            {
                DragAborted?.Invoke();
            }
        }

        _state = PointerState.Idle;
    }
}