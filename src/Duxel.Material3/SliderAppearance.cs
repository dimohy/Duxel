using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Optional overrides for the enabled and disabled Material slider color roles.</summary>
[UiDslOptions]
public sealed record Material3SliderColors(UiColor? Thumb = null, UiColor? ActiveTrack = null, UiColor? InactiveTrack = null,
    UiColor? ActiveTick = null, UiColor? InactiveTick = null, UiColor? DisabledThumb = null,
    UiColor? DisabledActiveTrack = null, UiColor? DisabledInactiveTrack = null,
    UiColor? DisabledActiveTick = null, UiColor? DisabledInactiveTick = null);

/// <summary>The position and resolved paint of a slider tick or end marker.</summary>
public readonly record struct Material3SliderMarker(UiVector2 Center, float Radius, UiColor Color);

public enum Material3SliderTrackStyle
{
    Segmented,
    Legacy
}

/// <summary>Geometry, colors and optional decorative child widgets for a Material slider.</summary>
[UiDslOptions]
public sealed record Material3SliderAppearance(Material3SliderColors? Colors = null, float? TrackThickness = null,
    float ThumbTrackGap = 6, float? TrackCornerRadius = null, float InsideCornerRadius = 2,
    bool ShowTicks = true, bool ShowStopIndicators = true, bool CenteredTrack = false)
{
    /// <summary>Chooses the segmented Material track or the earlier round-capped stroke.</summary>
    [UiDslOptions] public Material3SliderTrackStyle TrackStyle { get; init; }
    /// <summary>Shows short continuous track segments by fitting their corners to the remaining space.</summary>
    [UiDslOptions] public bool? ShrinkTrackCorners { get; init; }
    /// <summary>The slider's handle, or the lower handle on a range slider.</summary>
    [UiDslOptions] public UiWidget? Thumb { get; init; }
    /// <summary>The upper handle on a range slider.</summary>
    [UiDslOptions] public UiWidget? UpperThumb { get; init; }
    /// <summary>A decoration stretched between the first and last reachable handle positions.</summary>
    [UiDslOptions] public UiWidget? Track { get; init; }
    /// <summary>Shares the slider's interaction state, or the lower handle's state for a range.</summary>
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
    /// <summary>Shares the upper handle's interaction state on a range slider.</summary>
    [UiDslOptions] public UiInteractionSource? UpperInteractionSource { get; init; }
    public Action<UiControlContext, Material3SliderMarker>? DrawTick { get; init; }
    public Action<UiControlContext, Material3SliderMarker>? DrawStopIndicator { get; init; }

    internal Material3SliderTrackOptions ToTrackOptions() => new(Colors, TrackThickness ?? 16, ThumbTrackGap,
        TrackCornerRadius, InsideCornerRadius, ShowTicks, ShowStopIndicators, CenteredTrack, TrackStyle, ShrinkTrackCorners)
    {
        DrawTick = DrawTick,
        DrawStopIndicator = DrawStopIndicator
    };

    internal void Validate(bool range)
    {
        if (TrackStyle is not (Material3SliderTrackStyle.Segmented or Material3SliderTrackStyle.Legacy))
            throw new ArgumentOutOfRangeException(nameof(TrackStyle));
        if (TrackThickness is { } thickness && (!float.IsFinite(thickness) || thickness <= 0))
            throw new ArgumentOutOfRangeException(nameof(TrackThickness));
        if (!float.IsFinite(ThumbTrackGap) || ThumbTrackGap < 0)
            throw new ArgumentOutOfRangeException(nameof(ThumbTrackGap));
        if (TrackCornerRadius is { } radius && (!float.IsFinite(radius) || radius < 0))
            throw new ArgumentOutOfRangeException(nameof(TrackCornerRadius));
        if (!float.IsFinite(InsideCornerRadius) || InsideCornerRadius < 0)
            throw new ArgumentOutOfRangeException(nameof(InsideCornerRadius));
        if (!range && UpperThumb is not null)
            throw new ArgumentException("Only a range slider has an upper thumb.", nameof(UpperThumb));
        if (!range && UpperInteractionSource is not null)
            throw new ArgumentException("Only a range slider has an upper interaction source.", nameof(UpperInteractionSource));
        if (range && CenteredTrack)
            throw new ArgumentException("A centered track is available for a single-value slider.", nameof(CenteredTrack));
        if (CenteredTrack && TrackStyle == Material3SliderTrackStyle.Legacy)
            throw new ArgumentException("Centering requires a segmented track.", nameof(CenteredTrack));
    }
}

public static partial class Material
{
    public static UiWidget Slider(Material3SliderAppearance appearance, string label, UiBinding<float> value, float minimum,
        float maximum, float? step = null, Material3ValueLabel valueLabel = Material3ValueLabel.None,
        Action? onValueChangeFinished = null)
        => CreateSlider(label, value, minimum, maximum, step, vertical: false, valueLabel,
            onValueChangeFinished: onValueChangeFinished, appearance: appearance);

    public static UiWidget VerticalSlider(Material3SliderAppearance appearance, string label, UiBinding<float> value,
        float minimum, float maximum, float? step = null, Material3ValueLabel valueLabel = Material3ValueLabel.None,
        bool topToBottom = true, Action? onValueChangeFinished = null)
        => CreateSlider(label, value, minimum, maximum, step, vertical: true, valueLabel,
            reversed: topToBottom, onValueChangeFinished: onValueChangeFinished, appearance: appearance);

    public static UiWidget RangeSlider(Material3SliderAppearance appearance, string label, UiBinding<UiSliderRange> value,
        float minimum, float maximum, float? step = null, Material3ValueLabel valueLabel = Material3ValueLabel.None,
        string lowerLabel = "Lower value", string upperLabel = "Upper value", Action? onValueChangeFinished = null)
        => CreateRangeSlider(label, value, minimum, maximum, step, valueLabel, lowerLabel, upperLabel, onValueChangeFinished, appearance);

    public static UiWidget RangeSlider(Material3SliderAppearance appearance, string label, UiBinding<float> lower,
        UiBinding<float> upper, float minimum, float maximum, float? step = null,
        Material3ValueLabel valueLabel = Material3ValueLabel.None, string lowerLabel = "Lower value",
        string upperLabel = "Upper value", Action? onValueChangeFinished = null)
        => CreateRangeSlider(label, BindSliderRange(lower, upper), minimum, maximum, step, valueLabel, lowerLabel, upperLabel,
            onValueChangeFinished, appearance);

    private sealed class SliderComposition(Material3SliderAppearance? appearance, SliderValueLabels? labels, bool range)
    {
        private SliderFocusEffects _focus;
        private readonly SliderTrackWidget? _standardTrack = appearance?.Track as SliderTrackWidget;
        private readonly Material3SliderTrackOptions? _trackStyle = (appearance?.Track as SliderTrackWidget)?.Style ?? appearance?.ToTrackOptions();

        internal UiSliderDecoration Decoration => new(Draw,
            appearance is { } style && (style.Thumb is not null || style.UpperThumb is not null || style.Track is not null ||
            style.TrackThickness.HasValue || style.TrackCornerRadius.HasValue ||
            style.TrackStyle == Material3SliderTrackStyle.Legacy) ? Measure : null,
            PaintDefault: false, AllowsVisualOverflow: true, ThumbHover: IsThumbHovered, ReadDisabledThumbInteractions: true);

        private static bool IsThumbHovered(UiImmediateContext ui, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction interaction, UiVector2? size, bool canHover)
        {
            if (!canHover || !ui.IsControlEnabled || !ui.IsHostWindowActive || ui.IsTouchContact)
                return false;
            var vertical = options.Vertical;
            var rail = layout.Track with { X = bounds.X + layout.Track.X, Y = bounds.Y + layout.Track.Y };
            var offset = layout.TrackOffset(options.Fraction(interaction.Value), vertical);
            if (vertical ? !options.Reversed : options.IsReversedInLayout(ui.RightToLeft))
                offset = (vertical ? rail.Height : rail.Width) - offset;
            var hovered = ui.IsControlHovering(ThumbBounds(bounds, rail, vertical, offset, interaction, size, nominal: true));
            if (hovered)
                ui.SetMouseCursor(UiMouseCursor.Hand);
            return hovered;
        }

        private void Draw(UiImmediateContext ui, UiRect bounds, UiSliderLayout layout, UiSliderOptions options,
            UiSliderInteraction primary, UiSliderInteraction? secondary)
        {
            MaterialSliderPresentation.PaintSlider(new(ui), bounds, layout, options, secondary ?? primary,
                secondary.HasValue ? primary : null, ref _focus, appearance, _trackStyle);
            labels?.Draw(ui, bounds, layout, options, primary, secondary);
        }

        private UiSliderLayout Measure(UiControlContext context, UiSliderOptions options, UiVector2 requested, bool constrainLayout)
        {
            var vertical = options.Vertical;
            var size = MaterialSliderPresentation.Measure(context, options, requested).Size;
            var constraints = context.LayoutConstraints;
            var mainLimit = Main(size);
            var crossLimit = vertical ? constraints.MaxWidth : constraints.MaxHeight;
            var style = appearance!;
            var primary = MeasureChild(style.Thumb, mainLimit, crossLimit, isThumb: true);
            var secondary = MeasureChild(style.UpperThumb, mainLimit, crossLimit, isThumb: true);
            var leading = primary is { } first ? Main(first) / 2 : 2;
            var trailing = range ? secondary is { } last ? Main(last) / 2 : 2 : leading;
            var track = _standardTrack is null
                ? MeasureChild(style.Track, MathF.Max(0, mainLimit - leading - trailing), crossLimit) : null;
            var trackCross = style.TrackThickness ?? _standardTrack?.Style.TrackThickness ??
                (track is { } custom && Cross(custom) > 0 ? Cross(custom) : 16);
            var cross = MathF.Max(Cross(size), trackCross);
            if (primary is { } primarySize)
                cross = MathF.Max(cross, Cross(primarySize));
            if (secondary is { } secondarySize)
                cross = MathF.Max(cross, Cross(secondarySize));

            size = MakeSize(mainLimit, cross);
            if (constrainLayout)
                size = context.ConstrainToLayout(size);
            var main = Main(size);
            if (leading + trailing > main)
            {
                var scale = main / (leading + trailing);
                leading *= scale;
                trailing *= scale;
            }
            if (vertical ^ options.IsReversedInLayout(context.RightToLeft))
                (leading, trailing) = (trailing, leading);
            var length = MathF.Max(0, main - leading - trailing);
            var thickness = MathF.Min(trackCross, Cross(size));
            var crossStart = (Cross(size) - thickness) / 2;
            var rail = vertical
                ? new UiRect(crossStart, leading, thickness, length)
                : new UiRect(leading, crossStart, length, thickness);
            var radius = _trackStyle?.TrackCornerRadius ?? (style.Track is null || _standardTrack is not null ? thickness / 2 : 0);
            var trim = SliderTickInset(length, thickness, radius);
            var allocation = UiBoxConstraints.Loose(size);
            return new(size, rail, 4, 0)
            {
                InteriorTickInset = options.HasDiscreteTicks && _trackStyle?.TrackStyle != Material3SliderTrackStyle.Legacy ? trim : 0,
                PrimaryThumbSize = primary is { } measuredPrimary ? allocation.Constrain(measuredPrimary) : null,
                SecondaryThumbSize = secondary is { } measuredSecondary ? allocation.Constrain(measuredSecondary) : null,
            };

            float Main(UiVector2 value) => vertical ? value.Y : value.X;
            float Cross(UiVector2 value) => vertical ? value.X : value.Y;
            UiVector2 MakeSize(float along, float across) => vertical ? new(across, along) : new(along, across);
            UiVector2? MeasureChild(UiWidget? child, float maxMain, float maxCross, bool isThumb = false)
            {
                var max = MakeSize(maxMain, maxCross);
                var limit = new UiBoxConstraints(0, max.X, 0, max.Y);
                return child switch
                {
                    null => null,
                    SliderThumbWidget thumb when isThumb => limit.Constrain(thumb.Size(vertical)),
                    _ => context.Immediate.MeasureClippedLayoutDecoration(child, limit)
                };
            }
        }
    }
}
