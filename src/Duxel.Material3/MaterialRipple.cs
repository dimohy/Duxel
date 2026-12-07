using Duxel.Core;

namespace Duxel.Material3;

// Timing follows the Material 3 common ripple implementation. Android uses RippleDrawable.
internal sealed class MaterialRipple
{
    private const double ExpansionSeconds = .225;
    private const double FadeInSeconds = .075;
    private const double FadeOutSeconds = .15;
    private const float PressOpacity = .1f;
    private static readonly UiCubicBezier Expansion = new(.4, 0, .2, 1);

    private Wave? _press;
    private List<Wave>? _outgoing;
    private UiFloatTransition _stateOpacity = new(0);
    private MaterialInteractionOrder _layers;
    private double _layerDuration;
    private bool _held;
    private int _lastFrame;
    private MaterialEffectsSpring _buttonFocus;
    private int _buttonFocusFrame;

    internal static void Paint(ref MaterialRipple? state, UiControlContext context, UiRect bounds,
        UiRoundedSurfaceStyle shape, UiColor ink, UiButtonInteraction input, UiInteraction external,
        bool enabled, bool useFocusRing, bool reducedMotion = false, UiVector2? pointerPosition = null,
        UiRect? shapeBounds = null, float? pressRadius = null, bool deferFocusRing = false)
    {
        var ui = context.Immediate;
        if (!enabled || !ui.IsHostWindowActive || bounds.Width <= 0 || bounds.Height <= 0)
        {
            state = null;
            return;
        }

        var focused = input.FocusVisible || (external & UiInteraction.Focus) != 0;
        var hovered = input.Hovered && !ui.IsTouchContact || (external & UiInteraction.Hover) != 0;
        var dragged = (external & UiInteraction.Drag) != 0;
        var held = input.Held || (external & UiInteraction.Press) != 0;
        var theme = context.Theme;
        if (theme.ForcedColors is { } forced)
        {
            if (!deferFocusRing && (focused || hovered || dragged || held))
                Outline(context, bounds, shape, forced.Highlight);
            state = null;
            return;
        }

        if (focused && useFocusRing && !deferFocusRing)
            Outline(context, bounds, shape, Material3Theme.Colors(theme).Primary);
        var activeLayers = (hovered ? UiInteraction.Hover : UiInteraction.None) |
            (focused && !useFocusRing ? UiInteraction.Focus : UiInteraction.None) |
            (dragged ? UiInteraction.Drag : UiInteraction.None);
        if (reducedMotion || ui.HostPrefersReducedMotion)
        {
            state = null;
            var opacity = held ? PressOpacity : dragged ? .16f : focused && !useFocusRing ? .1f : hovered ? .08f : 0;
            if (opacity > 0)
            {
                using var clip = context.Clip(bounds);
                using var outline = shape.ClipContents(context, shapeBounds ?? bounds);
                context.Frame(bounds, Material3Theme.WithOpacity(ink, opacity), default, 0, 0);
            }
            return;
        }

        if (state is null && !held && !input.Activated && activeLayers == UiInteraction.None)
            return;
        (state ??= new()).Advance(ui, context, bounds, shape, ink, input, held, activeLayers, pointerPosition, shapeBounds ?? bounds, pressRadius);
    }

    private void Advance(UiImmediateContext ui, UiControlContext context, UiRect bounds, UiRoundedSurfaceStyle shape,
        UiColor ink, UiButtonInteraction input, bool held, UiInteraction activeLayers, UiVector2? pointerPosition, UiRect shapeBounds,
        float? pressRadius)
    {
        var frame = ui.GetFrameCount();
        if (frame > _lastFrame + 1 || frame < _lastFrame)
        {
            _press = null;
            _outgoing?.Clear();
            _held = false;
            _layers = default;
            _stateOpacity.Reset(0);
        }
        _lastFrame = frame;
        var now = ui.GetTime();
        UpdateLayers(activeLayers);

        if (!_held && (held || input.Activated))
        {
            if (_press is { } previous && previous.EndTime > now)
                (_outgoing ??= []).Add(previous with { Released = previous.Released ?? now });
            var localPointer = input.Hovered && (ui.IsMouseDown((int)UiMouseButton.Left) ||
                ui.IsMouseReleased((int)UiMouseButton.Left));
            var point = pointerPosition ?? ui.GetMousePos();
            var origin = localPointer
                ? new UiVector2(point.X - bounds.X, point.Y - bounds.Y)
                : new UiVector2(bounds.Width * .5f, bounds.Height * .5f);
            _press = new(now, origin, held ? null : now);
        }
        else if (_held && !held && _press is { } released)
            _press = released with { Released = now };
        _held = held;

        var opacity = ui.AnimateFloat(ref _stateOpacity, LayerOpacity(_layers.Current),
            new UiTransitionOptions(_layerDuration, UiAnimationEasing.Linear));
        if (_press is { } current && now >= current.EndTime)
            _press = null;
        if (_outgoing is { } fading)
            for (var i = fading.Count - 1; i >= 0; i--)
                if (now >= fading[i].EndTime)
                    fading.RemoveAt(i);
        if (opacity <= 0 && _press is null && _outgoing is not { Count: > 0 })
            return;

        using var clip = context.Clip(bounds);
        using var outline = shape.ClipContents(context, shapeBounds);
        if (opacity > 0)
            context.Frame(bounds, Material3Theme.WithOpacity(ink, opacity), default, 0, 0);
        if (_outgoing is { Count: > 0 } outgoing)
            foreach (var wave in outgoing)
                DrawWave(ui, context, bounds, ink, wave, now, pressRadius);
        if (_press is { } press)
            DrawWave(ui, context, bounds, ink, press, now, pressRadius);
    }

    private void UpdateLayers(UiInteraction active)
    {
        var previous = _layers.Current;
        var current = _layers.Update(active, [UiInteraction.Hover, UiInteraction.Focus, UiInteraction.Drag]);
        if (current != previous)
            _layerDuration = current switch
            {
                UiInteraction.Focus or UiInteraction.Drag => .045,
                UiInteraction.None when previous == UiInteraction.Drag => .15,
                _ => .015
            };
    }

    private static float LayerOpacity(UiInteraction layer) => layer switch
    {
        UiInteraction.Hover => .08f,
        UiInteraction.Focus => .1f,
        UiInteraction.Drag => .16f,
        _ => 0
    };

    private static void DrawWave(UiImmediateContext ui, UiControlContext context, UiRect bounds, UiColor ink, Wave wave,
        double now, float? pressRadius)
    {
        var age = Math.Max(0, now - wave.Started);
        var linear = (float)Math.Min(age / ExpansionSeconds, 1);
        var fade = wave.Released.HasValue ? Math.Clamp((now - wave.FadeStart) / FadeOutSeconds, 0, 1) : 0;
        var opacity = PressOpacity * (float)((wave.Released.HasValue ? 1 : Math.Min(age / FadeInSeconds, 1)) * (1 - fade));
        if (opacity > 0)
        {
            var center = new UiVector2(bounds.X + float.Lerp(wave.Origin.X, bounds.Width * .5f, linear),
                bounds.Y + float.Lerp(wave.Origin.Y, bounds.Height * .5f, linear));
            var startRadius = MathF.Max(bounds.Width, bounds.Height) * .3f;
            var endRadius = pressRadius ?? float.Hypot(bounds.Width, bounds.Height) * .5f + 10;
            var radius = float.Lerp(startRadius, endRadius, (float)Expansion.Evaluate(linear));
            context.Circle(center, radius, Material3Theme.WithOpacity(ink, opacity));
        }

        var nextBoundary = linear < 1 ? wave.Started + ExpansionSeconds : wave.EndTime;
        if (linear < 1 || wave.Released.HasValue)
            ui.RequestFrameAt(Math.Min(nextBoundary, now + UiTransitionOptions.DefaultFrameIntervalSeconds));
    }

    private static void Outline(UiControlContext context, UiRect bounds, UiRoundedSurfaceStyle style, UiColor ink)
    {
        if (style.Polygon is not null || style.Corners.HasValue)
        {
            style.PaintOutline(context, bounds, ink, style.BorderWidth + 2);
            return;
        }
        var inset = MathF.Min(style.BorderWidth, MathF.Max(0, MathF.Min(bounds.Width, bounds.Height) * .5f - 2));
        var inner = new UiRect(bounds.X + inset, bounds.Y + inset, bounds.Width - 2 * inset, bounds.Height - 2 * inset);
        context.Frame(inner, default, ink, MathF.Max(0, style.FitRadius(bounds) - inset), MathF.Min(2, MathF.Min(inner.Width, inner.Height) * .5f));
    }

    internal static void PaintButtonFocus(ref MaterialRipple? state, UiControlContext context, UiRect bounds,
        UiRoundedSurfaceStyle shape, bool focused)
    {
        var ui = context.Immediate;
        if (!context.IsPresentationPass || !context.IsEnabled || !ui.IsHostWindowActive ||
            bounds.Width <= 0 || bounds.Height <= 0)
            return;

        var forced = context.Theme.ForcedColors;
        var progress = focused ? 1f : 0f;
        if (!forced.HasValue && !context.ReducedToggleMotion && !ui.HostPrefersReducedMotion)
        {
            if (state is null && !focused)
                return;
            progress = (state ??= new()).AdvanceButtonFocus(ui, focused, Material3Theme.IsExpressive(context.Theme));
        }
        if (progress <= 0)
            return;

        var palette = Material3Theme.Colors(context.Theme);
        var outer = forced?.Highlight ?? palette.Secondary ?? palette.Primary;
        var inner = forced?.HighlightText ?? palette.OnSecondary ?? palette.OnPrimary;
        // The inner stroke starts one unit into the shape. The outer stroke covers its inset.
        var maximum = MathF.Min(bounds.Width, bounds.Height) * .5f;
        var scale = ui.ContentScale;
        var outerWidth = MathF.Ceiling(2 * progress * scale) / scale;
        var innerExtent = (MathF.Ceiling(progress * scale) + MathF.Ceiling(3 * progress * scale)) / scale;
        shape.PaintOutline(context, bounds, inner, MathF.Min(innerExtent, maximum));
        shape.PaintOutline(context, bounds, outer, MathF.Min(outerWidth, maximum));
    }

    private float AdvanceButtonFocus(UiImmediateContext ui, bool focused, bool expressive)
    {
        var frame = ui.GetFrameCount();
        var now = ui.GetTime();
        if (_buttonFocusFrame == 0 || frame > _buttonFocusFrame + 1 || frame < _buttonFocusFrame)
            _buttonFocus.Reset(0, now);
        _buttonFocusFrame = frame;
        var damping = focused ? expressive ? .6 : .9 : 1;
        var stiffness = focused ? expressive ? 800 : 1400 : 3800;
        var progress = _buttonFocus.Advance(now, focused ? 1 : 0, false, damping, stiffness, .001, .02);
        if (!_buttonFocus.Settled)
            ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
        return Math.Clamp(progress, 0, 1);
    }

    private readonly record struct Wave(double Started, UiVector2 Origin, double? Released)
    {
        internal double FadeStart => Math.Max(Started + ExpansionSeconds, Released ?? double.PositiveInfinity);
        internal double EndTime => FadeStart + FadeOutSeconds;
    }
}

internal struct MaterialInteractionOrder
{
    private UiInteraction _active, _first, _second, _third, _fourth;
    internal readonly UiInteraction Current => _first;

    internal UiInteraction Update(UiInteraction active, ReadOnlySpan<UiInteraction> kinds)
    {
        if (_active == active)
            return _first;
        var changed = _active ^ active;
        foreach (var kind in kinds)
        {
            if ((changed & kind) == 0)
                continue;
            if ((active & kind) != 0)
                (_first, _second, _third, _fourth) = (kind, _first, _second, _third);
            else if (_first == kind)
                (_first, _second, _third, _fourth) = (_second, _third, _fourth, UiInteraction.None);
            else if (_second == kind)
                (_second, _third, _fourth) = (_third, _fourth, UiInteraction.None);
            else if (_third == kind)
                (_third, _fourth) = (_fourth, UiInteraction.None);
            else if (_fourth == kind)
                _fourth = UiInteraction.None;
        }
        _active = active;
        return _first;
    }
}

internal interface IMaterialRippleHost
{
    ref MaterialRipple? Ripple { get; }
}

internal struct MaterialItemRipples
{
    private (string? Key, MaterialRipple? Ripple)[]? _slots;

    internal bool HasFeedback(UiButtonInteraction input) =>
        _slots is not null || input.Hovered || input.Held || input.FocusVisible || input.Activated;

    internal ref MaterialRipple? ForItem(int count, int index, string key)
    {
        if (_slots?.Length != count)
            Array.Resize(ref _slots, count);
        ref var item = ref _slots![index];
        if (item.Key != key)
            item = (key, null);
        return ref item.Ripple;
    }
}

public static partial class Material
{
    private static void PaintShapedButtonFeedback(UiControlContext context, UiRect bounds,
        UiRoundedSurfaceStyle shape, UiColor ink, UiButtonInteraction input, UiInteraction external)
    {
        var host = (IMaterialRippleHost)context.PaintOwner!;
        PaintShapedButtonFeedback(ref host.Ripple, context, bounds, shape, ink, input, external);
    }

    private static void PaintShapedButtonFeedback(ref MaterialRipple? ripple, UiControlContext context, UiRect bounds,
        UiRoundedSurfaceStyle shape, UiColor ink, UiButtonInteraction input, UiInteraction external)
    {
        MaterialRipple.Paint(ref ripple, context, bounds, shape, ink, input, external, context.IsEnabled,
            useFocusRing: true, reducedMotion: context.ReducedToggleMotion, deferFocusRing: true);
        shape.PaintBorder(context, bounds);
        MaterialRipple.PaintButtonFocus(ref ripple, context, bounds, shape,
            input.FocusVisible || (external & UiInteraction.Focus) != 0);
    }

    private class MaterialPressButton<TPresentation>(string label, Action onClick)
        : UiButton<UiReleaseButtonBehavior, TPresentation>(label, onClick), IMaterialRippleHost
        where TPresentation : IUiButtonPresentation
    {
        private MaterialRipple? _ripple;
        ref MaterialRipple? IMaterialRippleHost.Ripple => ref _ripple;
    }

    private class MaterialPressToggle<TBehavior, TPresentation>(string label, UiBinding<bool> selected)
        : UiToggle<bool, UiBooleanToggleValue, TBehavior, TPresentation>(label, selected), IMaterialRippleHost
        where TBehavior : IUiButtonBehavior
        where TPresentation : IUiTogglePresentation
    {
        private MaterialRipple? _ripple;
        ref MaterialRipple? IMaterialRippleHost.Ripple => ref _ripple;
    }

    private static void PaintOwnedRipple(UiControlContext context, UiRect surface, float radius, UiColor ink,
        UiButtonInteraction interaction, UiRect? shapeBounds = null, float? pressRadius = null)
        => PaintOwnedRipple(context, surface, new UiRoundedSurfaceStyle(default, ink, radius, default, default,
            RoundBottomCorners: true), ink, interaction, shapeBounds, pressRadius);

    private static void PaintOwnedRipple(UiControlContext context, UiRect surface, UiRoundedSurfaceStyle shape, UiColor ink,
        UiButtonInteraction interaction, UiRect? shapeBounds = null, float? pressRadius = null)
    {
        if (context.PaintOwner is not IMaterialRippleHost host)
            return;
        if (context.Theme.ForcedColors.HasValue)
            host.Ripple = null;
        else
            MaterialRipple.Paint(ref host.Ripple, context, surface, shape, ink, interaction, UiInteraction.None, context.IsEnabled, useFocusRing: false,
                reducedMotion: context.ReducedToggleMotion, shapeBounds: shapeBounds, pressRadius: pressRadius);
    }
}

