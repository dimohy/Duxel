using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Appearance and marker options for a Material slider track.</summary>
[UiDslOptions]
public sealed record Material3SliderTrackOptions(Material3SliderColors? Colors = null, float TrackThickness = 16,
    float ThumbTrackGap = 6, float? TrackCornerRadius = null, float InsideCornerRadius = 2,
    bool ShowTicks = true, bool ShowStopIndicators = true, bool CenteredTrack = false,
    Material3SliderTrackStyle TrackStyle = Material3SliderTrackStyle.Segmented, bool? ShrinkTrackCorners = null,
    bool Enabled = true)
{
    public Action<UiControlContext, Material3SliderMarker>? DrawTick { get; init; }
    public Action<UiControlContext, Material3SliderMarker>? DrawStopIndicator { get; init; }

    internal Material3SliderTrackOptions Validate(bool range)
    {
        if (!float.IsFinite(TrackThickness) || TrackThickness <= 0)
            throw new ArgumentOutOfRangeException(nameof(TrackThickness));
        if (!float.IsFinite(ThumbTrackGap) || ThumbTrackGap < 0)
            throw new ArgumentOutOfRangeException(nameof(ThumbTrackGap));
        if (TrackCornerRadius is { } radius && (!float.IsFinite(radius) || radius < 0))
            throw new ArgumentOutOfRangeException(nameof(TrackCornerRadius));
        if (!float.IsFinite(InsideCornerRadius) || InsideCornerRadius < 0)
            throw new ArgumentOutOfRangeException(nameof(InsideCornerRadius));
        if (TrackStyle is not (Material3SliderTrackStyle.Segmented or Material3SliderTrackStyle.Legacy))
            throw new ArgumentOutOfRangeException(nameof(TrackStyle));
        if (CenteredTrack && (range || TrackStyle == Material3SliderTrackStyle.Legacy))
            throw new ArgumentException("Centering requires a segmented single-value track.", nameof(CenteredTrack));
        return this;
    }
}

/// <summary>Active interval and explicit tick centers in the normalized range from zero to one.</summary>
[UiDslOptions]
public sealed class Material3SliderPositions
{
    private readonly float[] _ticks;

    public Material3SliderPositions(float startFraction = 0, float endFraction = 1, float[]? tickFractions = null)
    {
        if (!IsFraction(startFraction))
            throw new ArgumentOutOfRangeException(nameof(startFraction));
        if (!IsFraction(endFraction) || endFraction < startFraction)
            throw new ArgumentOutOfRangeException(nameof(endFraction));
        _ticks = tickFractions is { Length: > 0 } ? (float[])tickFractions.Clone() : [];
        foreach (var tick in _ticks)
        {
            if (!IsFraction(tick))
                throw new ArgumentOutOfRangeException(nameof(tickFractions));
        }
        StartFraction = startFraction;
        EndFraction = endFraction;
    }

    public float StartFraction { get; }
    public float EndFraction { get; }
    public ReadOnlySpan<float> TickFractions => _ticks;

    private static bool IsFraction(float value) => value is >= 0 and <= 1;
}

public static partial class Material
{
    private static readonly Material3SliderTrackOptions DefaultSliderTrackOptions = new();
    private static readonly Material3SliderTrackOptions DefaultPositionedTrackOptions = new(TrackStyle: Material3SliderTrackStyle.Legacy);

    /// <summary>Displays a track bound to a single slider value, without handling input.</summary>
    public static UiWidget SliderTrack(Material3SliderState state, Material3SliderTrackOptions? options = null,
        bool vertical = false, bool topToBottom = true, float? length = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateTrackLength(length);
        return new SliderTrackWidget(state, null, (options ?? DefaultSliderTrackOptions).Validate(range: false),
            vertical, topToBottom, length);
    }

    /// <summary>Displays a track bound to a slider range, without handling input.</summary>
    public static UiWidget SliderTrack(Material3RangeSliderState rangeState, Material3SliderTrackOptions? options = null,
        float? length = null)
    {
        ArgumentNullException.ThrowIfNull(rangeState);
        ValidateTrackLength(length);
        return new SliderTrackWidget(null, rangeState, (options ?? DefaultSliderTrackOptions).Validate(range: true),
            false, true, length);
    }

    /// <summary>Displays a classic round-capped track from explicit fractions and tick centers.</summary>
    public static UiWidget SliderTrack(Material3SliderPositions positions, Material3SliderTrackOptions? options = null,
        float? length = null)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ValidateTrackLength(length);
        var style = (options ?? DefaultPositionedTrackOptions) with { TrackStyle = Material3SliderTrackStyle.Legacy };
        return new PositionedSliderTrackWidget(positions, style.Validate(range: true), length);
    }

    private static void ValidateTrackLength(float? length)
    {
        if (length is { } value && (!float.IsFinite(value) || value <= 0))
            throw new ArgumentOutOfRangeException(nameof(length));
    }

    private static float SliderTickInset(float length, float thickness, float? cornerRadius)
        => MathF.Min(cornerRadius ?? thickness / 2, MathF.Min(thickness / 2, length / 4));

    private static UiVector2 MeasureSliderTrack(UiControlContext context, bool vertical, float thickness, float? length)
    {
        var available = vertical ? context.LayoutConstraints.MaxHeight : context.LayoutConstraints.MaxWidth;
        var size = length ?? (float.IsFinite(available) ? available : vertical ? 144 : 240);
        return context.ConstrainToLayout(vertical ? new(thickness, size) : new(size, thickness));
    }

    private sealed class PositionedSliderTrackWidget(Material3SliderPositions positions, Material3SliderTrackOptions style,
        float? length) : UiControlWidget
    {
        protected override bool CanRetainMeasurement => true;

        protected override UiVector2 MeasureContent(UiControlContext context)
            => MeasureSliderTrack(context, vertical: false, style.TrackThickness, length);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var rail = new UiRect(origin.X, origin.Y, size.X, size.Y);
            PaintSliderTrack(context, rail, default, new(0, 1), positions.StartFraction * size.X,
                positions.EndFraction * size.X, range: true, reversed: ui.RightToLeft,
                startFocused: false, endFocused: false, style: style, explicitTicks: positions.TickFractions);
        }
    }

    private sealed class SliderTrackWidget : UiControlWidget
    {
        private readonly Material3SliderState? _state;
        private readonly Material3RangeSliderState? _rangeState;
        private readonly UiSliderOptions _sliderOptions;
        private readonly float? _length;

        internal SliderTrackWidget(Material3SliderState? state, Material3RangeSliderState? rangeState,
            Material3SliderTrackOptions options, bool vertical, bool topToBottom, float? length)
        {
            _state = state;
            _rangeState = rangeState;
            Style = options;
            _sliderOptions = (state?.Options ?? rangeState!.Options) with { Vertical = vertical, Reversed = vertical && topToBottom };
            _length = length;
            if (state is not null)
                state.Changed += RequestFrame;
            if (rangeState is not null)
                rangeState.Changed += RequestFrame;
        }

        internal Material3SliderTrackOptions Style { get; }

        protected override bool CanRetainMeasurement => true;

        protected override UiVector2 MeasureContent(UiControlContext context)
            => MeasureSliderTrack(context, _sliderOptions.Vertical, Style.TrackThickness, _length);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var rail = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var vertical = _sliderOptions.Vertical;
            var length = vertical ? size.Y : size.X;
            var thickness = vertical ? size.X : size.Y;
            var layout = new UiSliderLayout(size, rail, DefaultThumbWidth, 0)
            {
                InteriorTickInset = _sliderOptions.HasDiscreteTicks && Style.TrackStyle == Material3SliderTrackStyle.Segmented
                    ? SliderTickInset(length, thickness, Style.TrackCornerRadius) : 0
            };
            var range = _rangeState;
            var start = range is null ? 0 : layout.TrackOffset(_sliderOptions.Fraction(range.Lower), vertical);
            var end = layout.TrackOffset(_sliderOptions.Fraction(_state?.Value ?? range!.Upper), vertical);
            var reversed = vertical ? !_sliderOptions.Reversed : _sliderOptions.IsReversedInLayout(ui.RightToLeft);
            PaintSliderTrack(context, rail, layout, _sliderOptions, start, end, range is not null, reversed,
                startFocused: false, endFocused: false, style: Style);
        }

        protected override void OnDispose()
        {
            if (_state is { } state)
                state.Changed -= RequestFrame;
            if (_rangeState is { } range)
                range.Changed -= RequestFrame;
            base.OnDispose();
        }
    }

    private static void PaintSliderTrack(UiControlContext context, UiRect rail, UiSliderLayout layout,
        UiSliderOptions options, float start, float end, bool range, bool reversed,
        bool startFocused, bool endFocused, Material3SliderTrackOptions style, Material3SliderColors? inheritedColors = null,
        ReadOnlySpan<float> explicitTicks = default)
    {
        if (rail.Width <= 0 || rail.Height <= 0)
            return;
        var vertical = options.Vertical;
        var length = vertical ? rail.Height : rail.Width;
        var enabled = context.IsEnabled && style.Enabled;
        ref readonly var colors = ref Material3Theme.Colors(context.Theme);
        var forced = context.Theme.ForcedColors;
        var supplied = style.Colors ?? inheritedColors;
        var enabledActive = colors.Primary;
        var enabledInactive = colors.SecondaryContainer ?? colors.SurfaceContainer;
        var disabledActive = Material3Theme.WithOpacity(colors.OnSurface, .38f);
        var disabledInactive = Material3Theme.WithOpacity(colors.OnSurface, .12f);
        var active = enabled
            ? forced?.Highlight ?? supplied?.ActiveTrack ?? enabledActive
            : forced?.GrayText ?? supplied?.DisabledActiveTrack ?? disabledActive;
        var inactive = enabled
            ? forced?.CanvasText ?? supplied?.InactiveTrack ?? enabledInactive
            : forced?.GrayText ?? supplied?.DisabledInactiveTrack ?? disabledInactive;
        var activeTick = enabled
            ? forced?.CanvasText ?? supplied?.ActiveTick ?? enabledInactive
            : forced?.GrayText ?? supplied?.DisabledActiveTick ?? disabledInactive;
        var inactiveTick = enabled
            ? forced?.Highlight ?? supplied?.InactiveTick ?? enabledActive
            : forced?.GrayText ?? supplied?.DisabledInactiveTick ?? disabledActive;
        var crossRadius = (vertical ? rail.Width : rail.Height) / 2;
        if (style.TrackStyle == Material3SliderTrackStyle.Legacy)
        {
            PaintLegacyStroke(0, length, inactive);
            PaintLegacyStroke(start, end, active);
            PaintTicks(start, end, 0, 0, 0, skipStart: false, skipEnd: false);
            if (style.ShowTicks)
            {
                foreach (var fraction in explicitTicks)
                    PaintTickMarker(fraction * length, start, end);
            }
        }
        else
        {
            var outerCorner = MathF.Min(style.TrackCornerRadius ?? crossRadius, crossRadius);
            var innerCorner = style.InsideCornerRadius;
            var inset = MaterialRipple.UsesInsetFocus(context);
            var handleTrackGap = style.ThumbTrackGap;
            var endSize = range ? layout.SecondaryThumbSize : layout.PrimaryThumbSize;
            var startGap = range ? Gap(layout.PrimaryThumbSize, startFocused, inset) : 0;
            var endGap = Gap(endSize, endFocused, inset);
            var centered = style.CenteredTrack;
            var midpoint = length / 2;
            var startBoundary = centered ? MathF.Min(end, midpoint) : start;
            var endBoundary = centered ? MathF.Max(end, midpoint) : end;
            var midpointGap = handleTrackGap + (inset && endFocused ? InsetFocusPadding : 0);
            var leadingGap = centered ? end <= midpoint ? endGap : midpointGap : startGap;
            var trailingGap = centered && end < midpoint ? midpointGap : endGap;
            var activeStart = startBoundary + (centered && end >= midpoint ? 0 : leadingGap);
            var activeEnd = endBoundary - (centered && end <= midpoint ? 0 : trailingGap);
            var shrinkCorners = !options.HasDiscreteTicks && (style.ShrinkTrackCorners ??
                (!range && (vertical || style.TrackCornerRadius is not null || centered)));
            var startInactiveEnd = startBoundary - leadingGap;
            var endInactiveStart = endBoundary + trailingGap;
            var stopsVisible = style.ShowStopIndicators;
            if ((range || centered) && startInactiveEnd > (shrinkCorners ? 0 : outerCorner))
            {
                PaintSegment(0, startInactiveEnd, outerCorner, innerCorner, inactive);
                if (stopsVisible)
                    PaintMarker(outerCorner, active, style.DrawStopIndicator);
            }
            if (length - endInactiveStart > (shrinkCorners ? 0 : outerCorner))
            {
                PaintSegment(endInactiveStart, length, innerCorner, outerCorner, inactive);
                if (stopsVisible)
                    PaintMarker(length - outerCorner, active, style.DrawStopIndicator);
            }
            var activeStartCorner = range || centered ? innerCorner : outerCorner;
            var physicalStartCorner = !vertical && reversed ? innerCorner : activeStartCorner;
            if (activeEnd - activeStart > (shrinkCorners ? 0 : physicalStartCorner))
                PaintSegment(activeStart, activeEnd, activeStartCorner, innerCorner, active);
            PaintTicks(activeStart, activeEnd, startGap, endGap, midpointGap,
                skipStart: stopsVisible && (range || centered), skipEnd: stopsVisible, useGaps: true, centered: centered);
        }

        float Gap(UiVector2? size, bool focused, bool inset)
        {
            var gap = style.ThumbTrackGap + (inset && focused ? InsetFocusPadding : 0);
            return gap == 0 ? 0 : gap + (size is { } custom ? (vertical ? custom.Y : custom.X) : DefaultThumbWidth) / 2;
        }

        void PaintSegment(float from, float to, float nearCorner, float farCorner, UiColor color)
        {
            var offset = reversed ? length - to : from;
            if (reversed)
                (nearCorner, farCorner) = (farCorner, nearCorner);
            var segment = vertical
                ? rail with { Y = rail.Y + offset, Height = to - from }
                : rail with { X = rail.X + offset, Width = to - from };
            var corners = vertical
                ? new UiCornerRadii(nearCorner, nearCorner, farCorner, farCorner)
                : new UiCornerRadii(nearCorner, farCorner, farCorner, nearCorner);
            using var mask = context.RoundedClip(segment, corners);
            context.Frame(segment, color, default, 0, 0);
        }

        void PaintLegacyStroke(float from, float to, UiColor color)
        {
            var offset = reversed ? length - to : from;
            var segment = vertical
                ? rail with { Y = rail.Y + offset - crossRadius, Height = to - from + 2 * crossRadius }
                : rail with { X = rail.X + offset - crossRadius, Width = to - from + 2 * crossRadius };
            context.Frame(segment, color, default, crossRadius, 0);
        }

        void PaintTicks(float activeFrom, float activeTo, float lowerGap, float upperGap, float centerGap,
            bool skipStart, bool skipEnd, bool useGaps = false, bool centered = false)
        {
            if (!options.HasDiscreteTicks || !options.ShowStepMarkers || !style.ShowTicks)
                return;

            var midpoint = length / 2;
            var markerStart = layout.InteriorTickInset;
            var markerSpan = length - 2 * markerStart;
            var interval = options.TickFraction;
            var framebufferScale = context.Immediate.DisplayFramebufferScale;
            var scale = vertical ? framebufferScale.Y : framebufferScale.X;
            // At subpixel densities, visit at most two tick centers per physical pixel.
            var spacing = markerSpan * interval * scale;
            var stride = spacing > 0 ? Math.Max(1, Math.Ceiling(.5 / spacing)) : double.PositiveInfinity;
            var lastInterior = options.LastInteriorTick;
            if (!skipStart)
                PaintTick(markerStart);
            for (var index = 1d; index <= lastInterior; index += stride)
                PaintTick(markerStart + (float)(markerSpan * (index * interval)));
            if (!skipEnd)
                PaintTick(markerStart + markerSpan);

            void PaintTick(float offset)
            {
                if (useGaps && (MathF.Abs(offset - end) <= upperGap || range && MathF.Abs(offset - start) <= lowerGap ||
                    centered && MathF.Abs(offset - midpoint) <= centerGap))
                    return;
                PaintTickMarker(offset, activeFrom, activeTo);
            }
        }

        void PaintTickMarker(float offset, float activeFrom, float activeTo)
            => PaintMarker(offset, offset >= activeFrom && offset <= activeTo ? activeTick : inactiveTick, style.DrawTick);

        void PaintMarker(float offset, UiColor color, Action<UiControlContext, Material3SliderMarker>? draw)
        {
            offset = reversed ? length - offset : offset;
            var center = vertical ? new UiVector2(rail.X + rail.Width / 2, rail.Y + offset)
                : new UiVector2(rail.X + offset, rail.Y + rail.Height / 2);
            if (draw is null)
                context.Circle(center, 2, color);
            else
                draw(context, new(center, 2, color));
        }
    }
}
