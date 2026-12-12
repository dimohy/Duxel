namespace Duxel.Core;

public readonly record struct UiSliderRange(float Lower, float Upper);

public interface IUiRangeSliderPresentation : IUiSliderPresentation
{
    static abstract void PaintRange(UiControlContext context, UiRect bounds, UiSliderLayout layout,
        UiSliderOptions options, UiSliderInteraction lower, UiSliderInteraction upper);
}

/// <summary>Two independently focusable endpoints sharing a track, a step grid and an atomic value.</summary>
public class UiRangeSlider<TPresentation> : UiControlWidget where TPresentation : IUiRangeSliderPresentation
{
    private UiBinding<UiSliderRange>? _value;
    private readonly UiSliderOptions _options;
    private readonly string _lowerLabel, _upperLabel;
    private UiSliderDecoration? _decoration;
    private UiControlInteraction? _lowerInteraction, _upperInteraction;

    public UiRangeSlider(UiBinding<UiSliderRange> value, UiSliderOptions options, string lowerLabel, string upperLabel)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentException.ThrowIfNullOrWhiteSpace(lowerLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(upperLabel);
        _options = options.Validate();
        if (options.Vertical)
            throw new ArgumentException("A range slider has a horizontal track.", nameof(options));
        _value = value;
        _lowerLabel = lowerLabel;
        _upperLabel = upperLabel;
    }

    protected override bool CanRetainMeasurement => TPresentation.CanRetainMeasurement && _decoration?.Measure is null;
    internal override bool AllowsVisualOverflow => base.AllowsVisualOverflow || _decoration?.AllowsVisualOverflow == true;
    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.Immediate.MeasureSlider<TPresentation>(_options, default, _decoration);

    internal void AttachInteractionSources(UiInteractionSource? lower, UiInteractionSource? upper)
    {
        _lowerInteraction = lower is null ? null : new(lower, RequestFrame);
        _upperInteraction = upper is null ? null : new(upper, RequestFrame);
    }

    internal void AttachDecoration(UiSliderDecoration decoration, params UiWidget?[] children)
    {
        for (var i = 0; i < children.Length; i++)
            if (children[i] is { } child)
                OwnChild($"SliderDecoration{i}", child);
        _decoration = decoration;
    }

    /// <summary>Runs after the range binding update when an endpoint finishes changing.</summary>
    public Action? OnValueChangeFinished { get; set; }
    internal bool UseAxisPointerGesture { get; init; }

    protected override void RenderControl(UiImmediateContext ui)
    {
        var input = _value!.Value;
        var next = ui.RenderRangeSlider<TPresentation>(PrimaryControlId, _lowerLabel, _upperLabel, _options, input, _decoration,
            _lowerInteraction, _upperInteraction, UseAxisPointerGesture, out var completedChanges);
        if (next != input)
            _value.Value = next;
        for (var i = 0; i < completedChanges; i++)
            OnValueChangeFinished?.Invoke();
    }

    private protected override void ReleaseOwnedResources()
    {
        _lowerInteraction?.Dispose();
        _upperInteraction?.Dispose();
        _lowerInteraction = _upperInteraction = null;
        _value = null;
        _decoration = null;
        OnValueChangeFinished = null;
        base.ReleaseOwnedResources();
    }
}

public sealed partial class UiImmediateContext
{
    internal UiSliderRange RenderRangeSlider<TPresentation>(string id, string lowerLabel, string upperLabel,
        UiSliderOptions options, UiSliderRange input, UiSliderDecoration? decoration,
        UiControlInteraction? lowerInteraction, UiControlInteraction? upperInteraction, bool useAxisPointerGesture,
        out int completedChanges)
        where TPresentation : IUiRangeSliderPresentation
    {
        if (!(input.Lower >= options.Minimum && input.Upper <= options.Maximum && input.Lower <= input.Upper))
            throw new ArgumentOutOfRangeException(nameof(input), "Range endpoints must be ordered and inside the slider range.");
        var context = new UiControlContext(this);
        var layout = MeasureSliderLocal<TPresentation>(context, options, default, constrainLayout: true, decoration);
        var cursor = AdvanceCursor(layout.Size);
        var bounds = new UiRect(cursor.X, cursor.Y, layout.Size.X, layout.Size.Y);
        var reversed = options.IsReversedInLayout(RightToLeft);
        var lowerOffset = layout.TrackOffset(options.Fraction(input.Lower), vertical: false);
        var upperOffset = layout.TrackOffset(options.Fraction(input.Upper), vertical: false);
        var center = (lowerOffset + upperOffset) / 2;
        var split = Math.Clamp(layout.Track.X + (reversed ? layout.Track.Width - center : center), 0, bounds.Width);
        var left = bounds with { Width = split };
        var right = bounds with { X = bounds.X + split, Width = bounds.Width - split };
        var lowerHit = reversed ? right : left;
        var upperHit = reversed ? left : right;
        var lowerId = id + "-lower";
        var upperId = id + "-upper";
        var pointer = useAxisPointerGesture
            ? ReadAxisSliderPointer(id, bounds, layout.Track, vertical: false, reversed,
                new RangeThumbs(lowerId, upperId, lowerOffset, upperOffset))
            : null;
        var lower = ReadThumb(lowerId, lowerHit, input.Lower, options.Minimum, input.Upper, isLower: true);
        var upper = ReadThumb(upperId, upperHit, input.Upper, lower.Value, options.Maximum, isLower: false);
        // The second thumb can take focus after the first interaction was read.
        if (lower.Control.Focused && upper.Control.Focused)
            lower = lower with { Control = lower.Control with { Focused = false, FocusVisible = false } };
        var hover = decoration?.ThumbHover;
        var canHover = lower.Control.Hovered || upper.Control.Hovered;
        // The upper decoration is painted last. Its hover area can cross the input split when thumbs overlap.
        var upperHovered = hover?.Invoke(this, bounds, layout, options, upper, layout.SecondaryThumbSize, canHover);
        var lowerHovered = upperHovered == true ? false
            : hover?.Invoke(this, bounds, layout, options, lower, layout.PrimaryThumbSize, canHover);
        var readDisabledThumbInteractions = decoration?.ReadDisabledThumbInteractions == true;
        lower = lower.Publish(this, lowerInteraction, lowerHovered, readDisabledThumbInteractions);
        upper = upper.Publish(this, upperInteraction, upperHovered, readDisabledThumbInteractions);

        var clip = IntersectRect(CurrentClipRect, bounds);
        if (clip.Width > 0 && clip.Height > 0)
        {
            if (decoration?.PaintDefault != false)
                TPresentation.PaintRange(context, bounds, layout, options, lower, upper);
            decoration?.Draw(this, bounds, layout, options, lower, upper);
        }
        PublishThumb(lowerId, lowerLabel, lowerHit, lower.Value, options.Minimum, upper.Value);
        PublishThumb(upperId, upperLabel, upperHit, upper.Value, lower.Value, options.Maximum);
        _lastItemEdited = lower.Changed || upper.Changed;
        completedChanges = lower.CompletedChanges + upper.CompletedChanges;
        return new(lower.Value, upper.Value);

        UiSliderInteraction ReadThumb(string thumbId, UiRect hit, float oldValue, float minimum, float maximum, bool isLower)
        {
            UiSliderPointerInput? thumbPointer = useAxisPointerGesture ? SliderPointerForThumb(thumbId, hit, pointer, isLower) : null;
            var interaction = ProcessSlider(thumbId, bounds, layout, options, oldValue, hit, (minimum, maximum), thumbPointer);
            var value = interaction.Value;
            if (TakeAccessibilityRangeValue(ResolveId(thumbId), hit, minimum, maximum) is { } request)
            {
                var amount = request.RangeValue!.Value;
                var requested = amount == value ? value : Math.Clamp(options.Snap(amount), minimum, maximum);
                request.Result = UiAccessibilityResult.Success;
                if (requested != value)
                {
                    value = requested;
                    interaction = interaction with { CompletedChanges = interaction.CompletedChanges + 1 };
                    _requestFrame?.Invoke();
                }
            }
            return interaction with { Value = value, Changed = value != oldValue };
        }

        void PublishThumb(string thumbId, string label, UiRect hit, float value, float minimum, float maximum)
        {
            var resolved = ResolveId(thumbId);
            ClaimAccessibilityField(resolved);
            ExposeAccessibility(resolved, _accessibilityParent, UiAccessibilityRole.Slider, label, hit, valuePattern: false,
                range: new UiAccessibilityRangeInfo(value, minimum, maximum, options.SmallChange,
                    options.KeyboardPageChange));
        }
    }
}
