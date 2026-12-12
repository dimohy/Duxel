using System.Numerics;

namespace Duxel.Core;

internal readonly record struct UiDrawerBackMotion(float Grow, float Shrink, float Height, bool WithMouse,
    bool ArrangeLayout = false, bool AnimateLayout = true, UiSpringCurve? ReturnSpring = null);
internal readonly record struct UiDrawerBackPreview(float Progress, bool FromLeft, float VerticalDelta);

internal struct UiDrawerBackGesture
{
    private static readonly UiCubicBezier ProgressEasing = new(.1, .1, 0, 1);
    private UiVector2? _origin;
    private bool _fromLeft;
    private bool _claimed;
    private float _progress;
    private float _verticalDelta;
    private UiFloatTransition _return;
    private double _releasedAt;
    internal float Progress => _progress;
    internal bool FromLeft => _fromLeft;
    internal string? KeyboardEditor { get; private set; }

    internal static bool IsBackKey(UiKeyEvent key) => key.IsDown && !key.IsRepeat &&
        (key.Key == UiKey.BrowserBack && key.Modifiers == KeyModifiers.None ||
         key.Key == UiKey.LeftArrow && key.Modifiers == KeyModifiers.Alt);

    internal static bool IsEdgePress(UiImmediateContext ui, UiRect viewport, bool withMouse, out bool fromLeft)
    {
        fromLeft = false;
        var position = ui.ScreenDragPointer;
        if (!ui.DragPointer.LeftMousePressed || !(ui.IsTouchContact || withMouse) ||
            position.X < viewport.X || position.X >= viewport.X + viewport.Width ||
            position.Y < viewport.Y || position.Y >= viewport.Y + viewport.Height)
            return false;

        var edge = MathF.Min(24, viewport.Width / 2);
        fromLeft = position.X < viewport.X + edge;
        return fromLeft || position.X >= viewport.X + viewport.Width - edge;
    }

    internal (bool ConsumesPointer, bool Commit) Read(UiImmediateContext ui, UiRect viewport,
        bool canStart, bool withMouse, bool waitForHorizontalMotion = false, string? keyboardEditor = null)
    {
        var pointer = ui.DragPointer;
        var position = ui.ScreenDragPointer;
        if (_origin is null && canStart && IsEdgePress(ui, viewport, withMouse, out var fromLeft))
        {
            _fromLeft = fromLeft;
            KeyboardEditor = keyboardEditor;
            _origin = position;
            _progress = 0;
            _verticalDelta = 0;
            _claimed = !waitForHorizontalMotion;
            _return.Reset(0);
        }

        if (_origin is not { } origin)
            return default;

        if (canStart && !ui.DirectContactCancelled && (pointer.LeftMouseDown || pointer.LeftMouseReleased))
        {
            var inward = (position.X - origin.X) * (_fromLeft ? 1 : -1);
            _verticalDelta = position.Y - origin.Y;
            var vertical = MathF.Abs(_verticalDelta);
            if (!_claimed && vertical >= 8 && vertical > MathF.Abs(inward))
            {
                _origin = null;
                return default;
            }
            _claimed |= inward >= 8 && inward >= vertical;
            var travel = Math.Clamp(viewport.Width / 4, 80, 200);
            _progress = inward >= vertical ? Math.Clamp((inward - 8) / travel, 0, 1) : 0;
            if (!pointer.LeftMouseReleased)
                return (_claimed, false);
        }

        _origin = null;
        _return.Reset(_progress);
        _releasedAt = ui.GetTime();
        return (_claimed, _claimed && canStart && pointer.LeftMouseReleased && !ui.DirectContactCancelled && _progress >= .5f);
    }

    internal (Matrix3x2 Surface, Matrix3x2 Body) Sample(UiImmediateContext ui, UiDrawerBackMotion motion,
        UiRect viewport, UiRect bounds, bool bottom, bool drawerOnLeft, bool animate)
    {
        if (animate && _origin is null && _progress > 0 && motion.ReturnSpring is { } spring)
        {
            // Material's spring starts from the displayed progress, after applying the gesture's easing.
            var now = ui.GetTime();
            var start = ProgressEasing.Evaluate(_progress);
            var (position, _) = spring.Sample(start, 0, Math.Max(0, now - _releasedAt));
            if (Math.Abs(position) <= .01)
            {
                _progress = 0;
                return (Matrix3x2.Identity, Matrix3x2.Identity);
            }
            ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return TransformEased(motion, viewport, bounds, bottom, drawerOnLeft, _fromLeft, (float)position);
        }
        SampleReturn(ui, animate);
        return Transform(motion, viewport, bounds, bottom, drawerOnLeft, _fromLeft, animate ? _progress : 0);
    }

    internal UiDrawerBackPreview SamplePreview(UiImmediateContext ui, bool animate)
    {
        SampleReturn(ui, animate);
        return new(animate ? (float)ProgressEasing.Evaluate(_progress) : 0, _fromLeft, _verticalDelta);
    }

    private void SampleReturn(UiImmediateContext ui, bool animate)
    {
        if (_origin is null && _progress > 0)
            _progress = ui.AnimateFloat(ref _return, 0, new(.2, ReducedMotion: !animate));
    }

    internal static (Matrix3x2 Surface, Matrix3x2 Body) Transform(UiDrawerBackMotion motion, UiRect viewport,
        UiRect bounds, bool bottom, bool drawerOnLeft, bool fromLeft, float rawProgress)
        => TransformEased(motion, viewport, bounds, bottom, drawerOnLeft, fromLeft, (float)ProgressEasing.Evaluate(rawProgress));

    private static (Matrix3x2 Surface, Matrix3x2 Body) TransformEased(UiDrawerBackMotion motion, UiRect viewport,
        UiRect bounds, bool bottom, bool drawerOnLeft, bool fromLeft, float progress)
    {
        if (progress <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            return (Matrix3x2.Identity, Matrix3x2.Identity);

        var grows = !bottom && fromLeft == drawerOnLeft;
        var distance = MathF.Min(grows ? motion.Grow : motion.Shrink, bounds.Width);
        var scaleX = MathF.Max(.01f, 1 + progress * distance / bounds.Width * (grows ? 1 : -1));
        var scaleY = MathF.Max(.01f, 1 - progress * MathF.Min(motion.Height, bounds.Height) / bounds.Height);
        if (bottom)
        {
            var centerX = bounds.X + bounds.Width / 2;
            var offset = bounds.Y - viewport.Y;
            var pivot = new Vector2(centerX, bounds.Y + offset + bounds.Height);
            return (Matrix3x2.CreateScale(scaleX, scaleY, pivot),
                Matrix3x2.CreateScale(1, scaleX / scaleY, new Vector2(centerX, bounds.Y)));
        }

        var centerY = bounds.Y + bounds.Height / 2;
        var surface = Matrix3x2.CreateScale(scaleX, scaleY, new Vector2(drawerOnLeft ? bounds.X : bounds.X + bounds.Width, centerY));
        var body = Matrix3x2.CreateScale(scaleY / scaleX, 1, new Vector2(drawerOnLeft ? bounds.X + bounds.Width : bounds.X, centerY));
        return (surface, body);
    }
}
