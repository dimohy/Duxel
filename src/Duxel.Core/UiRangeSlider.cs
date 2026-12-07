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
    private UiSliderOverlay? _overlay;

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

    protected override bool CanRetainMeasurement => TPresentation.CanRetainMeasurement;
    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.MeasureSlider<TPresentation>(_options, default);

    internal void AttachOverlay(UiWidget content, UiSliderOverlay draw)
    {
        OwnChild("SliderOverlay", content);
        _overlay = draw;
    }

    protected override void RenderControl(UiImmediateContext ui)
    {
        var input = _value!.Value;
        var next = ui.RenderRangeSlider<TPresentation>(PrimaryControlId, _lowerLabel, _upperLabel, _options, input, _overlay);
        if (next != input)
            _value.Value = next;
    }

    private protected override void ReleaseOwnedResources()
    {
        _value = null;
        _overlay = null;
        base.ReleaseOwnedResources();
    }
}

public sealed partial class UiImmediateContext
{
    internal UiSliderRange RenderRangeSlider<TPresentation>(string id, string lowerLabel, string upperLabel,
        UiSliderOptions options, UiSliderRange input, UiSliderOverlay? overlay = null) where TPresentation : IUiRangeSliderPresentation
    {
        if (!(input.Lower >= options.Minimum && input.Upper <= options.Maximum && input.Lower <= input.Upper))
            throw new ArgumentOutOfRangeException(nameof(input), "Range endpoints must be ordered and inside the slider range.");
        var context = new UiControlContext(this);
        var layout = MeasureSliderLocal<TPresentation>(context, options, default, constrainLayout: true);
        var cursor = AdvanceCursor(layout.Size);
        var bounds = new UiRect(cursor.X, cursor.Y, layout.Size.X, layout.Size.Y);
        var reversed = options.IsReversedInLayout(RightToLeft);
        var center = (options.Fraction(input.Lower) + options.Fraction(input.Upper)) / 2;
        var split = Math.Clamp(layout.Track.X + layout.Track.Width * (reversed ? 1 - center : center), 0, bounds.Width);
        var left = bounds with { Width = split };
        var right = bounds with { X = bounds.X + split, Width = bounds.Width - split };
        var lowerHit = reversed ? right : left;
        var upperHit = reversed ? left : right;
        var lowerId = id + "-lower";
        var upperId = id + "-upper";
        var lower = ReadThumb(lowerId, lowerHit, input.Lower, options.Minimum, input.Upper);
        var upper = ReadThumb(upperId, upperHit, input.Upper, lower.Value, options.Maximum);

        var clip = IntersectRect(CurrentClipRect, bounds);
        if (clip.Width > 0 && clip.Height > 0)
        {
            TPresentation.PaintRange(context, bounds, layout, options, lower, upper);
            overlay?.Invoke(this, bounds, layout, options, lower, upper);
        }
        PublishThumb(lowerId, lowerLabel, lowerHit, lower.Value, options.Minimum, upper.Value);
        PublishThumb(upperId, upperLabel, upperHit, upper.Value, lower.Value, options.Maximum);
        _lastItemEdited = lower.Changed || upper.Changed;
        return new(lower.Value, upper.Value);

        UiSliderInteraction ReadThumb(string thumbId, UiRect hit, float oldValue, float minimum, float maximum)
        {
            var interaction = ProcessSlider(thumbId, bounds, layout, options, oldValue, hit);
            var value = Math.Clamp(interaction.Value, minimum, maximum);
            if (TakeAccessibilityRangeValue(ResolveId(thumbId), hit, minimum, maximum) is { } request)
            {
                var amount = request.RangeValue!.Value;
                value = amount == value ? value : Math.Clamp(options.Snap(amount), minimum, maximum);
                request.Result = UiAccessibilityResult.Success;
                if (value != oldValue)
                    _requestFrame?.Invoke();
            }
            return interaction with { Value = value, Changed = value != oldValue };
        }

        void PublishThumb(string thumbId, string label, UiRect hit, float value, float minimum, float maximum)
        {
            var resolved = ResolveId(thumbId);
            ClaimAccessibilityField(resolved);
            ExposeAccessibility(resolved, _accessibilityParent, UiAccessibilityRole.Slider, label, hit, valuePattern: false,
                range: new UiAccessibilityRangeInfo(value, minimum, maximum, options.SmallChange,
                    ((double)options.Maximum - options.Minimum) / 10));
        }
    }
}
