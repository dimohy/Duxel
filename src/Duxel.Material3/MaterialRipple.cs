using Duxel.Core;

namespace Duxel.Material3;

// Material's common timing is used unless a surface follows Android's patterned touch ripple.
internal sealed class MaterialRipple
{
    private const double ExpansionSeconds = .225;
    private const double FadeInSeconds = .075;
    private const double FadeOutSeconds = .15;
    private const double PatternedEnterSeconds = .45;
    private const double PatternedExitSeconds = .375;
    private const float PressOpacity = .1f;
    private static readonly UiCubicBezier Expansion = new(.4, 0, .2, 1);

    private Wave? _press;
    private List<Wave>? _outgoing;
    private UiFloatTransition _stateOpacity = new(0);
    private MaterialInteractionOrder _layers;
    private double _layerDuration;
    private bool _held;
    private int _lastFrame;
    private MaterialEffectsSpring _insetFocus;
    private int _insetFocusFrame;

    private static Material3RippleOptions? Scope(UiControlContext context) =>
        context.Immediate.ControlFeedback as Material3RippleOptions;

    internal static bool FocusUsesRing(UiControlContext context, bool defaultRing) =>
        context.Theme.ForcedColors.HasValue || (Scope(context)?.Focus switch
        {
            Material3RippleFocus.StateLayer => false,
            Material3RippleFocus.InsetRing => true,
            _ => defaultRing
        });

    internal static bool UsesLegacyFocus(UiControlContext context) =>
        context.Theme.ForcedColors.HasValue || Scope(context) is null or { Enabled: true, Focus: null };

    internal static bool UsesInsetFocus(UiControlContext context) =>
        Scope(context) is { Enabled: true, Focus: Material3RippleFocus.InsetRing };

    internal static void Paint(ref MaterialRipple? state, UiControlContext context, UiRect bounds,
        UiRoundedSurfaceStyle shape, UiColor ink, UiButtonInteraction input, UiInteraction external,
        bool enabled, bool useFocusRing, bool reducedMotion = false, UiVector2? pointerPosition = null,
        UiRect? shapeBounds = null, float? pressRadius = null, bool deferFocusRing = false, bool patternedTouch = false)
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

        var options = Scope(context);
        if (options is { Enabled: false })
        {
            state = null;
            return;
        }

        ink = options?.Color ?? ink;
        var pressOpacity = options?.PressOpacity ?? PressOpacity;
        useFocusRing = FocusUsesRing(context, useFocusRing);
        var paintInsetRing = !deferFocusRing && options?.Focus == Material3RippleFocus.InsetRing;
        if (focused && useFocusRing && !deferFocusRing && !paintInsetRing)
            Outline(context, bounds, shape, Material3Theme.Colors(theme).Primary);
        var activeLayers = (hovered ? UiInteraction.Hover : UiInteraction.None) |
            (focused && !useFocusRing ? UiInteraction.Focus : UiInteraction.None) |
            (dragged ? UiInteraction.Drag : UiInteraction.None);
        if (reducedMotion || ui.HostPrefersReducedMotion)
        {
            state = null;
            var layer = dragged ? UiInteraction.Drag : focused && !useFocusRing ? UiInteraction.Focus :
                hovered ? UiInteraction.Hover : UiInteraction.None;
            var opacity = held && pressOpacity > 0 ? pressOpacity : LayerOpacity(layer, options);
            if (opacity > 0)
            {
                using var clip = context.Clip(bounds);
                using var outline = shape.ClipContents(context, shapeBounds ?? bounds);
                context.Frame(bounds, Material3Theme.WithOpacity(ink, opacity), default, 0, 0);
            }
        }
        else if (state is not null || (pressOpacity > 0 && (held || input.Activated)) || activeLayers != UiInteraction.None)
        {
            (state ??= new()).Advance(ui, context, bounds, shape, ink, input, held, activeLayers, pointerPosition,
                shapeBounds ?? bounds, pressRadius, pressOpacity, options, patternedTouch);
        }

        if (paintInsetRing)
            PaintInsetFocus(ref state, context, shapeBounds ?? bounds, shape, focused, reducedMotion);
    }

    private void Advance(UiImmediateContext ui, UiControlContext context, UiRect bounds, UiRoundedSurfaceStyle shape,
        UiColor ink, UiButtonInteraction input, bool held, UiInteraction activeLayers, UiVector2? pointerPosition, UiRect shapeBounds,
        float? pressRadius, float pressOpacity, Material3RippleOptions? options, bool patternedTouch)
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

        if (pressOpacity <= 0)
        {
            _press = null;
            _outgoing?.Clear();
            held = false;
        }
        else if (!_held && (held || input.Activated))
        {
            if (_press is { } previous && previous.EndTime > now)
                (_outgoing ??= []).Add(previous with { Released = previous.Released ?? now });
            var localPointer = input.Hovered && (ui.IsMouseDown((int)UiMouseButton.Left) ||
                ui.IsMouseReleased((int)UiMouseButton.Left));
            var point = pointerPosition ?? ui.GetMousePos();
            var origin = localPointer
                ? new UiVector2(point.X - bounds.X, point.Y - bounds.Y)
                : new UiVector2(bounds.Width * .5f, bounds.Height * .5f);
            _press = new(now, origin, held ? null : now, patternedTouch && localPointer && ui.IsTouchContact);
        }
        else if (_held && !held && _press is { } released)
            _press = released with { Released = now };
        _held = held;

        var opacity = ui.AnimateFloat(ref _stateOpacity, LayerOpacity(_layers.Current, options),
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
                DrawWave(ui, context, bounds, ink, wave, now, pressRadius, pressOpacity);
        if (_press is { } press)
            DrawWave(ui, context, bounds, ink, press, now, pressRadius, pressOpacity);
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

    private static float LayerOpacity(UiInteraction layer, Material3RippleOptions? options) => layer switch
    {
        UiInteraction.Hover => options?.HoverOpacity ?? .08f,
        UiInteraction.Focus => options?.FocusOpacity ?? .1f,
        UiInteraction.Drag => options?.DragOpacity ?? .16f,
        _ => 0
    };

    private static void DrawWave(UiImmediateContext ui, UiControlContext context, UiRect bounds, UiColor ink, Wave wave,
        double now, float? pressRadius, float pressOpacity)
    {
        var age = Math.Max(0, now - wave.Started);
        if (wave.Patterned)
        {
            var enter = Math.Clamp(age / PatternedEnterSeconds, 0, 1);
            var exit = Math.Clamp((now - wave.FadeStart) / PatternedExitSeconds, 0, 1);
            var progress = (float)(enter < 1 ? Expansion.Evaluate((float)enter) * .5 : .5 + exit * .5);
            var radius = pressRadius ?? float.Hypot(bounds.Width, bounds.Height) * .5f + 10;
            var scale = ui.ContentScale;
            var roundedRadius = MathF.Floor(radius * scale + .5f) / scale;
            var phase = (float)((wave.Started * 1000 % 8000) + Math.Min(age * 1000, 7000) / 214);
            context.PatternedRipple(bounds, wave.Origin, roundedRadius * 2.3f,
                Material3Theme.WithOpacity(ink, pressOpacity), progress, phase);
            if (enter < 1 || wave.Released.HasValue)
            {
                var boundary = enter < 1 ? wave.Started + PatternedEnterSeconds : wave.EndTime;
                ui.RequestFrameAt(Math.Min(boundary, now + UiTransitionOptions.DefaultFrameIntervalSeconds));
            }
            return;
        }
        var linear = (float)Math.Min(age / ExpansionSeconds, 1);
        var fade = wave.Released.HasValue ? Math.Clamp((now - wave.FadeStart) / FadeOutSeconds, 0, 1) : 0;
        var opacity = pressOpacity * (float)((wave.Released.HasValue ? 1 : Math.Min(age / FadeInSeconds, 1)) * (1 - fade));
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

    internal static void PaintInsetFocus(ref MaterialRipple? state, UiControlContext context, UiRect bounds,
        UiRoundedSurfaceStyle shape, bool focused, bool reducedMotion = false)
    {
        var ui = context.Immediate;
        if (!context.IsPresentationPass || !context.IsEnabled || !ui.IsHostWindowActive ||
            bounds.Width <= 0 || bounds.Height <= 0)
            return;

        var forced = context.Theme.ForcedColors;
        var options = Scope(context);
        if (!forced.HasValue && options is { Enabled: false })
            return;
        var progress = focused ? 1f : 0f;
        if (!forced.HasValue && !reducedMotion && !context.ReducedToggleMotion && !ui.HostPrefersReducedMotion)
        {
            if (state is null && !focused)
                return;
            var spring = Material3Theme.Spring(context.Theme, focused ? Material3SpringRole.FastSpatial : Material3SpringRole.FastEffects);
            progress = (state ??= new()).AdvanceInsetFocus(ui, focused, spring);
        }
        if (progress <= 0)
            return;

        var palette = Material3Theme.Colors(context.Theme);
        var outer = forced?.Highlight ?? options?.OuterStrokeColor ?? palette.Secondary ?? palette.Primary;
        var inner = forced?.HighlightText ?? options?.InnerStrokeColor ?? palette.OnSecondary ?? palette.OnPrimary;
        var strokeOptions = forced.HasValue ? null : options;
        var maximum = MathF.Min(bounds.Width, bounds.Height) * .5f;
        var scale = ui.ContentScale;
        PaintStroke(inner, strokeOptions?.InnerStrokeInset ?? 1, strokeOptions?.InnerStrokeWidth ?? 3);
        PaintStroke(outer, strokeOptions?.OuterStrokeInset ?? 0, strokeOptions?.OuterStrokeWidth ?? 2);

        void PaintStroke(UiColor color, float inset, float width)
        {
            var offset = RoundPixels(inset);
            var thickness = MathF.Min(width == 0 ? 1 / scale : RoundPixels(width), maximum - offset);
            if (thickness > 0)
                shape.PaintOutline(context, bounds, color, thickness, offset);
        }

        float RoundPixels(float value) => MathF.Ceiling(value * progress * scale) / scale;
    }

    private float AdvanceInsetFocus(UiImmediateContext ui, bool focused, Material3SpringSpec spring)
    {
        var frame = ui.GetFrameCount();
        var now = ui.GetTime();
        if (_insetFocusFrame == 0 || frame > _insetFocusFrame + 1 || frame < _insetFocusFrame)
            _insetFocus.Reset(0, now);
        _insetFocusFrame = frame;
        var progress = _insetFocus.Advance(now, focused ? 1 : 0, false, spring, .001, .02);
        if (!_insetFocus.Settled)
            ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
        return Math.Clamp(progress, 0, 1);
    }

    private readonly record struct Wave(double Started, UiVector2 Origin, double? Released, bool Patterned)
    {
        internal double FadeStart => Math.Max(Started + (Patterned ? PatternedEnterSeconds : ExpansionSeconds),
            Released ?? double.PositiveInfinity);
        internal double EndTime => FadeStart + (Patterned ? PatternedExitSeconds : FadeOutSeconds);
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
        UiRoundedSurfaceStyle shape, UiColor ink, UiButtonInteraction input, UiInteraction external, bool useFocusRing = true)
    {
        var host = (IMaterialRippleHost)context.PaintOwner!;
        PaintShapedButtonFeedback(ref host.Ripple, context, bounds, shape, ink, input, external, useFocusRing);
    }

    private static void PaintShapedButtonFeedback(ref MaterialRipple? ripple, UiControlContext context, UiRect bounds,
        UiRoundedSurfaceStyle shape, UiColor ink, UiButtonInteraction input, UiInteraction external, bool useFocusRing = true)
    {
        useFocusRing = MaterialRipple.FocusUsesRing(context, useFocusRing);
        MaterialRipple.Paint(ref ripple, context, bounds, shape, ink, input, external, context.IsEnabled,
            useFocusRing, reducedMotion: context.ReducedToggleMotion, deferFocusRing: useFocusRing);
        shape.PaintBorder(context, bounds);
        if (useFocusRing)
            MaterialRipple.PaintInsetFocus(ref ripple, context, bounds, shape,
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

