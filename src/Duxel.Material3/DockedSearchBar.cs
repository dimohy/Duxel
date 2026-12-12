using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides the colors and elevation of an expanded search surface.</summary>
[UiDslOptions]
public sealed record Material3SearchSurfaceOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiColor? DividerColor = null, float TonalElevation = 0, float ShadowElevation = 0,
    UiColor? ResultsContainerColor = null, UiColor? ScrimColor = null, UiColor? ResultsContentColor = null)
{
    [UiDslOptions] public Material3SearchOutline? Shape { get; init; }
    [UiDslOptions] public Material3SearchOutline? ResultsShape { get; init; }

    internal void Validate()
    {
        if (!float.IsFinite(TonalElevation) || !float.IsFinite(ShadowElevation) ||
            TonalElevation < 0 || ShadowElevation < 0)
            throw new ArgumentOutOfRangeException(nameof(Material3SearchSurfaceOptions), "Search elevation must be finite and nonnegative.");
        Shape?.Validate();
        ResultsShape?.Validate();
    }
}

/// <summary>A search surface outline in logical reading order.</summary>
[UiDslOptions]
public sealed record Material3SearchOutline(float? CornerRadius = null, Material3SurfaceCorners? Corners = null,
    Material3SurfacePolygon? Polygon = null)
{
    /// <summary>Uses straight cuts for the supplied corner sizes.</summary>
    [UiDslOptions] public bool CutCorners { get; init; }

    internal void Validate()
    {
        if (CornerRadius is { } radius && (!float.IsFinite(radius) || radius < 0))
            throw new ArgumentOutOfRangeException(nameof(CornerRadius));
        if (CornerRadius.HasValue && (Corners is not null || Polygon is not null) ||
            Polygon is not null && (Corners is not null || CutCorners))
            throw new ArgumentException("Specify one search outline.");
        Corners?.Validate();
    }

    internal UiRoundedSurfaceStyle Apply(UiRoundedSurfaceStyle style, UiControlContext context, UiRect bounds)
    {
        var size = new UiVector2(bounds.Width, bounds.Height);
        var radius = CornerRadius ?? 0;
        var corners = Corners?.Resolve(size, context.RightToLeft);
        if (CutCorners)
            corners ??= new UiCornerRadii(radius, radius, radius, radius).Fit(size);
        return style with
        {
            Radius = CutCorners ? 0 : radius,
            Corners = corners,
            Polygon = Polygon?.ForDirection(context.RightToLeft),
            CutCorners = CutCorners
        };
    }
}

public static partial class Material
{
    private const float DefaultDockedSearchWidth = 360;

    // Keep the float signature so existing callers can continue supplying their own height limit.
    private static float? SearchResultsHeightLimit(float height) => float.IsPositiveInfinity(height) ? null : height;

    /// <summary>Shows the input and inline results on one configurable search surface.</summary>
    public static UiWidget DockedSearchBar(string label, UiWidget inputField, UiBinding<bool> expanded,
        Material3SearchSurfaceOptions surface, UiWidget results, float? resultsHeight = null, bool reducedMotion = false)
        => CreateInlineDockedSearch(label, inputField, expanded, results, resultsHeight, reducedMotion,
            surface ?? throw new ArgumentNullException(nameof(surface)));

    private static UiWidget CreateInlineDockedSearch(string label, UiWidget input, UiBinding<bool> expanded,
        UiWidget results, float? resultsHeight, bool reducedMotion, Material3SearchSurfaceOptions? surface = null,
        float width = DefaultDockedSearchWidth)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(results);
        if (resultsHeight is { } height && (!float.IsFinite(height) || height <= 0))
            throw new ArgumentOutOfRangeException(nameof(resultsHeight));
        surface ??= DefaultSearchSurface;
        surface.Validate();
        var outline = surface.Shape;
        var corners = outline?.Corners ?? (outline?.CornerRadius == 0 ? new Material3SurfaceCorners() : null);
        var radius = corners is null && outline?.Polygon is null
            ? outline?.CornerRadius ?? (outline?.CutCorners == true ? 0 : 28) : 0;
        var appearance = new Material3SurfaceOptions(surface.ContainerColor, surface.ContentColor, surface.TonalElevation,
            radius, surface.ShadowElevation, Corners: corners, Polygon: outline?.Polygon)
        {
            CutCorners = outline?.CutCorners ?? false
        };
        var layout = new InlineDockedSearch(input, Dux.ScrollView(results), expanded, width, resultsHeight,
            surface.DividerColor, reducedMotion);
        return CreateSurface(layout, appearance, padding: 0, search: new(null, UseDockedShape: outline is null));
    }

    private static UiRoundedSurfaceStyle ApplyDockedSearchShape(UiRoundedSurfaceStyle style, UiControlContext context, UiRect bounds)
    {
        if (Material3Theme.Shapes(context.Theme)?.ExtraLarge is not { } shape)
            return style;
        var corners = shape.Resolve(new(bounds.Width, bounds.Height), context.RightToLeft);
        var uniform = corners.Uniform && !shape.CutCorners;
        return style with { Radius = uniform ? corners.TopLeft : 0, Corners = uniform ? null : corners, CutCorners = shape.CutCorners };
    }

    private sealed class InlineDockedSearch(UiWidget input, UiScrollView results, UiBinding<bool> expanded,
        float width, float? resultsHeight, UiColor? divider, bool reducedMotion) : UiArrangedChildrenWidget([input, results])
    {
        private static readonly UiTransitionOptions Enter = new(.6) { Curve = new(.05, .7, .1, 1) };
        private static readonly UiTransitionOptions Exit = new(.35) { Curve = new(0, 1, 0, 1) };
        private UiFloatTransition _transition;
        private UiPaintGroup? _resultPaint;
        private object? _clock;
        private bool _targetOpen;
        private double? _start;
        private float _opacity, _shownHeight;

        protected override bool CanRetainPreparedArrangement => false;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var available = context.LayoutConstraints;
            var surfaceWidth = Math.Clamp(width, available.MinWidth, available.MaxWidth);
            var editor = context.MeasureConstrained(input, new(surfaceWidth, surfaceWidth, 0, available.MaxHeight));
            bounds[0] = new(0, 0, editor.X, editor.Y);
            var ui = context.Immediate;
            _opacity = Sample(context);
            if (_opacity <= 0 || editor.X <= 0)
            {
                _shownHeight = 0;
                bounds[1] = default;
                return available.Constrain(editor);
            }

            var cap = MathF.Min(available.MaxHeight - editor.Y, ui.GetMainViewport().Size.Y * (2f / 3f));
            if (resultsHeight is { } maximum)
                cap = MathF.Min(cap, maximum);
            if (cap <= 0)
            {
                _shownHeight = 0;
                bounds[1] = default;
                return available.Constrain(editor);
            }

            var separator = MathF.Min(1, cap);
            var measured = context.MeasureConstrained(results, new(editor.X, editor.X, 0, cap - separator));
            var full = Math.Clamp(measured.Y + separator, MathF.Min(240, cap), cap);
            _shownHeight = full * _opacity;
            bounds[1] = new(0, editor.Y + _shownHeight - full, editor.X, full);
            return available.Constrain(new(editor.X, editor.Y + _shownHeight));
        }

        private float Sample(UiControlContext context)
        {
            var ui = context.Immediate;
            var now = context.TimeSeconds;
            var open = expanded.Value;
            var resources = context.LayoutMeasurementKey.Resources;
            if (!ReferenceEquals(resources, _clock))
            {
                _clock = resources;
                _targetOpen = open;
                _start = null;
                _transition.Reset(open ? 1 : 0);
            }
            if (_targetOpen != open)
            {
                _transition.Reset(_transition.Sample(now));
                _start = now + .1;
                _targetOpen = open;
            }

            var instant = reducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var motion = (open ? Enter : Exit) with { ReducedMotion = instant };
            var target = open ? 1 : 0;
            if (_start is { } start)
            {
                if (!instant && now < start)
                {
                    if (!ui.IsMeasuring)
                        ui.RequestFrameAt(start);
                    return _transition.Sample(now);
                }
                _transition.Update(target, instant ? now : start, motion);
                _start = null;
            }

            var frame = _transition.Update(target, now, motion);
            if (!ui.IsMeasuring && frame.NextFrameTimeSeconds is { } next)
                ui.RequestFrameAt(next);
            return frame.Value;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var focus = ui.LayoutFocusCheckpoint;
            var header = new UiRect(root.X, root.Y, layout[0].Width, layout[0].Height);
            ui.RenderParentDataChild(input, null, header, root);
            if (_shownHeight > 0)
            {
                var placed = layout[1] with { X = root.X, Y = root.Y + layout[1].Y };
                var visible = new UiRect(root.X, root.Y + header.Height, placed.Width, _shownHeight);
                if (_opacity < 1 && ui.IsPresentationPass)
                    ui.PaintInteractiveContent(_resultPaint ??= new(), visible, _opacity,
                        (Owner: this, Ui: ui, Placed: placed, Visible: visible),
                        static args => args.Owner.RenderResults(args.Ui, args.Placed, args.Visible));
                else
                    RenderResults(ui, placed, visible);
            }
            if (expanded.Value && (ui.TryTakeFocusedLayoutEscape(focus) ||
                ui.RegisterLayoutBack(this, withMouse: false, out _, keepOnCommit: false)))
                expanded.Value = false;
        }

        private void RenderResults(UiImmediateContext ui, UiRect placed, UiRect visible)
        {
            var context = new UiControlContext(ui);
            using var clip = context.Clip(visible);
            var thickness = MathF.Min(1, placed.Height);
            var theme = context.Theme;
            var color = theme.ForcedColors?.CanvasText ?? divider ?? Material3Theme.Colors(theme).Outline;
            context.Frame(placed with { Height = thickness }, color, default, 0, 0);
            if (placed.Height > thickness)
                ui.RenderParentDataChild(results, null, placed with { Y = placed.Y + thickness, Height = placed.Height - thickness }, visible);
        }

        protected override void OnDispose()
        {
            _resultPaint?.Dispose();
            base.OnDispose();
        }
    }
}
