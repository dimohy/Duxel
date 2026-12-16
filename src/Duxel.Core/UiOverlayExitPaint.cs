using System.Numerics;

namespace Duxel.Core;

internal readonly record struct UiOverlayMotionSample(float Scale, float Opacity, float BackdropOpacity, UiVector2 Translation = default)
{
    internal bool SettlingGesture { get; init; }
    internal UiVector2 TranslationVelocity { get; init; }
}

/// <summary>Owns frozen GPU paint and an optional modal input barrier during an overlay exit.</summary>
internal sealed class UiOverlayExitPaint(UiOverlayInputState owner, UiPaintGroup paint, UiRect body,
    UiColor backdrop, int tier, UiOverlayMotionSample initial, double duration, float targetScale,
    UiCubicBezier surfaceCurve, UiCubicBezier backdropCurve, UiVector2 targetTranslation = default,
    IUiOverlayMotion? motionProfile = null, Matrix3x2? initialSurfaceTransform = null,
    UiPaintGroup? dependentPaint = null, UiOverlayMotionTiming timing = default) : IDisposable
{
    internal UiOverlayInputState Owner => owner;
    internal UiPaintGroup Paint => paint;
    internal UiRect Body => body;
    internal UiColor Backdrop => backdrop;
    internal int Tier => tier;
    internal Matrix3x2 InitialSurfaceTransform => initialSurfaceTransform ?? Matrix3x2.Identity;
    internal Action? OnCompleted { get; set; }
    internal UiOwnedMenuPopupLayout? NativePopup { get; init; }
    internal readonly UiOwnedPopupCapturePolicy CapturePolicy = owner.PaintCapturePolicy;
    internal UiWindowBarAppearance? BarAppearance { get; } = (owner as UiDrawerInputState)?.BarAppearance;
    internal readonly bool BackdropSharesCapture = owner.Parent?.PaintCapturePolicy == owner.PaintCapturePolicy;
    internal UiRect? ReplayViewport { get; init; }
    internal UiPaintGroup? OwnedReplayPaint;
    internal bool FinishImmediately { get; set; }
    internal bool RetainModalInput { get; init; }
    internal (UiRect Bounds, int Frame)? InputRegistration { get; set; }
    internal (string Control, int Tier)? FocusAfterExit { get; set; }
    private double? _started;
    internal void Start(double now) => _started ??= now;
    internal bool Complete(double now) => FinishImmediately || duration <= 0 || _started is { } start && now >= start + duration;
    internal double Next(double now) => Math.Min(_started!.Value + duration, now + 1d / 60);
    internal UiOverlayMotionSample Sample(double now)
    {
        if (motionProfile is not null)
            return motionProfile.Exit(_started is { } motionStart ? Math.Clamp(now - motionStart, 0, duration) : 0,
                initial, targetTranslation, timing);
        var progress = _started is { } start ? Math.Clamp((now - start) / duration, 0, 1) : 0;
        var surface = (float)surfaceCurve.Evaluate(progress);
        return new(initial.Scale + (targetScale - initial.Scale) * surface,
            initial.Opacity * (1 - surface), initial.BackdropOpacity * (1 - (float)backdropCurve.Evaluate(progress)),
            new(initial.Translation.X + (targetTranslation.X - initial.Translation.X) * surface,
                initial.Translation.Y + (targetTranslation.Y - initial.Translation.Y) * surface));
    }
    public void Dispose()
    {
        paint.Dispose();
        dependentPaint?.Dispose();
        OwnedReplayPaint?.Dispose();
    }
}

public sealed partial class UiImmediateContext
{
    private List<UiOverlayExitPaint>? _overlayExits;

    internal void PrepareDialogOpening(UiDialogInputState input)
    {
        input.EntryFrom = ResolveOverlayEntry(input, new(.85f, 0, 0));
    }
    private UiOverlayMotionSample ResolveOverlayEntry(UiOverlayInputState input, UiOverlayMotionSample initial)
        => FindOverlayExit(input)?.Sample(_state.TimeSeconds) ?? initial;

    private UiOverlayExitPaint? FindOverlayExit(UiOverlayInputState input)
    {
        if (_overlayExits is null)
            return null;
        foreach (var exit in _overlayExits)
            if (ReferenceEquals(exit.Owner, input))
                return exit;
        return null;
    }

    internal bool TrySetOverlayExitCompletion(UiOverlayInputState input, Action onCompleted)
    {
        if (FindOverlayExit(input) is not { } exit)
            return false;
        exit.OnCompleted = onCompleted;
        return true;
    }

    internal (UiRect Body, UiVector2 Translation)? SampleOverlayExitPlacement(UiOverlayInputState input)
        => FindOverlayExit(input) is { } exit && !exit.Complete(_state.TimeSeconds)
            ? (exit.Body, exit.Sample(_state.TimeSeconds).Translation) : null;

    internal void PrepareDialogClosing(UiDialogInputState input)
    {
        if (!input.MotionEnabled || input.SurfacePaint is null)
            return;
        PrepareOverlaySurfaceExit(input, ref input.SurfacePaint, input.NaturalBounds, input.BackdropColor,
            input.LastMotion, UiDialogMotion.DurationSeconds, .85f, UiDialogMotion.Exit, UiDialogMotion.Backdrop);
    }
    private void PrepareOverlaySurfaceExit(UiOverlayInputState input, ref UiPaintGroup? surfacePaint,
        UiRect naturalBounds, UiColor backdrop, UiOverlayMotionSample initial, double duration, float targetScale,
        UiCubicBezier surfaceCurve, UiCubicBezier backdropCurve)
    {
        var paint = surfacePaint!;
        surfacePaint = null;
        if (initial.Opacity <= 0 || paint.For(this).Content is null)
        {
            paint.Dispose();
            return;
        }
        CancelOverlayExit(input);
        (_overlayExits ??= []).Add(new(input, paint, naturalBounds, backdrop, input.Tier,
            initial, duration, targetScale, surfaceCurve, backdropCurve));
    }
    private void CancelOverlayExit(UiOverlayInputState owner)
    {
        if (_overlayExits is null)
            return;
        for (var i = _overlayExits.Count - 1; i >= 0; i--)
            if (ReferenceEquals(_overlayExits[i].Owner, owner))
            {
                var exit = _overlayExits[i];
                UnregisterOverlayExitInput(exit);
                exit.Dispose();
                _overlayExits.RemoveAt(i);
            }
    }

    private void RegisterOverlayExitInput(UiOverlayExitPaint exit)
    {
        var frame = GetFrameCount();
        if (!exit.RetainModalInput || exit.InputRegistration?.Frame == frame)
            return;
        var bounds = (exit.Owner as UiDrawerInputState)?.ViewportClip ?? GetOverlayViewport();
        _state.AddPopupBlockingRect(bounds, exit.Tier, UiPopupInputMode.Exclusive, exit.Owner.Surface);
        exit.InputRegistration = (bounds, frame);
        _blockingKeyboardTier = Math.Max(_blockingKeyboardTier, exit.Tier);
    }

    private void UnregisterOverlayExitInput(UiOverlayExitPaint exit)
    {
        if (exit.InputRegistration is { } registration && registration.Frame == GetFrameCount())
        {
            _state.RemoveCurrentPopupBlockingRect(registration.Bounds, exit.Tier);
            _blockingKeyboardTier = Math.Max(_state.PreviousPopupKeyboardTier, _state.CurrentPopupKeyboardTier);
        }
    }

    private void CompleteOverlayExitFocus(UiOverlayExitPaint exit)
    {
        if (exit.FocusAfterExit is not { } focus || focus.Tier < _state.CurrentPopupKeyboardTier ||
            _state.FocusedId is not null && _focusedControlSeen)
            return;
        FocusGroupControl(focus.Control, keyboard: true, preserveFocusIndicator: true);
        _focusedControlSeen = true;
        _focusedControlTier = focus.Tier;
    }
    private void ReleaseOverlayExits()
    {
        if (_overlayExits is null)
            return;
        foreach (var exit in _overlayExits)
            exit.Dispose();
        _overlayExits.Clear();
    }
    private int ResolveOverlayTier(UiOverlayInputState input, int parentTier, bool opened)
    {
        var tier = Math.Max(parentTier + 1, (_overlays?.IndexOf(input) ?? 0) + 1);
        if (!opened)
            return Math.Max(tier, input.Tier);
        if (_overlayExits is not null)
            foreach (var exit in _overlayExits)
                tier = Math.Max(tier, checked(exit.Tier + 1));
        if (_overlays is not null)
            foreach (var owner in _overlays)
                if (!ReferenceEquals(owner, input) && owner.Open)
                    tier = Math.Max(tier, checked(owner.Tier + 1));
        return tier;
    }
    internal UiRect GetOverlayViewport()
    {
        var viewport = GetMainViewport();
        return new(viewport.Pos.X, viewport.Pos.Y, viewport.Size.X, viewport.Size.Y);
    }

    private void EndOverlayExitFrame()
    {
        if (_overlayExits is null)
            return;
        List<Action>? completed = null;
        var now = _state.TimeSeconds;
        for (var i = _overlayExits.Count - 1; i >= 0; i--)
        {
            var exit = _overlayExits[i];
            var ownerPresent = exit.Owner.SeenFrame == GetFrameCount();
            if (!ownerPresent || exit.Complete(now))
            {
                if (ownerPresent && exit.OnCompleted is { } onCompleted)
                    (completed ??= []).Add(onCompleted);
                UnregisterOverlayExitInput(exit);
                if (ownerPresent)
                    CompleteOverlayExitFocus(exit);
                exit.Dispose();
                _overlayExits.RemoveAt(i);
                continue;
            }
            exit.Start(now);
            RegisterOverlayExitInput(exit);
            var motion = exit.Sample(now);
            if (exit.NativePopup is { } native)
            {
                var popup = native.Frame(new(motion.Scale, motion.Opacity, true), TooltipScaleOrigin(exit.Body), null, inputEnabled: false);
                if (popup.Opacity > 0)
                    (_ownedMenuPopups ??= []).Add(popup with { Output = exit.Paint.For(this).Black, Tier = exit.Tier });
                RequestFrameAt(exit.Next(now));
                continue;
            }
            using var screen = BeginWidgetScreenSpace();
            var tier = _popupTierDepth;
            _popupTierDepth = exit.Tier - 1;
            PushPopup();
            var viewport = exit.Owner switch
            {
                UiDrawerInputState drawer => drawer.ViewportClip ?? GetOverlayViewport(),
                UiDialogInputState => GetOverlayViewport(),
                _ => new UiRect(0, 0, _displaySize.X, _displaySize.Y)
            };
            PushClipRect(viewport, false);
            try
            {
                var color = exit.Backdrop;
                color = new((color.Rgba & 0x00ffffff) | ((uint)MathF.Round((color.Rgba >> 24) * motion.BackdropOpacity) << 24));
                if (color.Rgba >> 24 != 0 && (exit.CapturePolicy == UiOwnedPopupCapturePolicy.Inherit || !exit.BackdropSharesCapture))
                    AddRectFilled(viewport, color, _whiteTexture);
                var binding = exit.Paint.For(this);
                var matrix = exit.InitialSurfaceTransform
                    * Matrix3x2.CreateScale(motion.Scale, new Vector2(exit.Body.X + exit.Body.Width / 2, exit.Body.Y + exit.Body.Height / 2))
                    * Matrix3x2.CreateTranslation(motion.Translation.X, motion.Translation.Y);
                var destination = UiWidgetAffineLayout.MapBounds(binding.Content!.Bounds, matrix);
                if (exit.CapturePolicy != UiOwnedPopupCapturePolicy.Inherit && exit.Owner.Surface is { } id)
                {
                    ReplayOwnedSurface(exit.OwnedReplayPaint ??= new(), id, binding, destination,
                        viewport, exit.CapturePolicy, motion.Opacity,
                        backdrop: exit.BackdropSharesCapture ? color : default, preferredBounds: exit.ReplayViewport);
                }
                else if (exit.CapturePolicy == UiOwnedPopupCapturePolicy.Inherit)
                    CompositeInteractivePaintGroup(binding, destination, motion.Opacity);
                RequestFrameAt(exit.Next(now));
            }
            finally { PopClipRect(); PopPopup(); _popupTierDepth = tier; }
        }

        // A callback can reopen or remove overlays. Retire their paint before invoking user code.
        if (completed is not null)
        {
            foreach (var onCompleted in completed)
                onCompleted();
            _requestFrame?.Invoke();
        }
    }
}
