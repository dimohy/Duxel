using Duxel.Core;

namespace Duxel.Material3;

public enum Material3ValueLabel { None, OnInteraction, Always }

public static partial class Material
{
    public static UiWidget Slider(string label, UiBinding<float> value, float minimum, float maximum, float? step = null)
        => CreateSlider(label, value, minimum, maximum, step, vertical: false);

    public static UiWidget Slider(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, Material3ValueLabel valueLabel)
        => CreateSlider(label, value, minimum, maximum, step, vertical: false, valueLabel);

    public static UiWidget Slider(Action onValueChangeFinished, string label, UiBinding<float> value, float minimum,
        float maximum, float? step = null, Material3ValueLabel valueLabel = Material3ValueLabel.None)
        => CreateSlider(label, value, minimum, maximum, step, vertical: false, valueLabel, onValueChangeFinished: onValueChangeFinished);

    public static UiWidget VerticalSlider(string label, UiBinding<float> value, float minimum, float maximum, float? step = null)
        => VerticalSlider(label, value, minimum, maximum, step, Material3ValueLabel.None);

    public static UiWidget VerticalSlider(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, Material3ValueLabel valueLabel)
        => VerticalSlider(label, value, minimum, maximum, step, valueLabel, topToBottom: true);

    public static UiWidget VerticalSlider(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, Material3ValueLabel valueLabel, bool topToBottom)
        => CreateSlider(label, value, minimum, maximum, step, vertical: true, valueLabel, reversed: topToBottom);

    public static UiWidget VerticalSlider(Action onValueChangeFinished, string label, UiBinding<float> value, float minimum,
        float maximum, float? step = null, Material3ValueLabel valueLabel = Material3ValueLabel.None, bool topToBottom = true)
        => CreateSlider(label, value, minimum, maximum, step, vertical: true, valueLabel, reversed: topToBottom, onValueChangeFinished);

    public static UiWidget RangeSlider(string label, UiBinding<UiSliderRange> value, float minimum, float maximum,
        float? step = null, string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => RangeSlider(label, value, minimum, maximum, step, Material3ValueLabel.None, lowerLabel, upperLabel);

    public static UiWidget RangeSlider(string label, UiBinding<UiSliderRange> value, float minimum, float maximum,
        float? step, Material3ValueLabel valueLabel, string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => CreateRangeSlider(label, value, minimum, maximum, step, valueLabel, lowerLabel, upperLabel, null);

    public static UiWidget RangeSlider(Action onValueChangeFinished, string label, UiBinding<UiSliderRange> value,
        float minimum, float maximum, float? step = null, Material3ValueLabel valueLabel = Material3ValueLabel.None,
        string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => CreateRangeSlider(label, value, minimum, maximum, step, valueLabel, lowerLabel, upperLabel, onValueChangeFinished);

    private static UiWidget CreateRangeSlider(string label, UiBinding<UiSliderRange> value, float minimum, float maximum,
        float? step, Material3ValueLabel valueLabel, string lowerLabel, string upperLabel, Action? onValueChangeFinished,
        Material3SliderAppearance? appearance = null, Material3RangeSliderState? state = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ValidateValueLabel(valueLabel);
        appearance?.Validate(range: true);
        if (appearance?.Track is SliderTrackWidget { Style.CenteredTrack: true })
            throw new ArgumentException("A centered track is available for a single-value slider.", nameof(appearance));
        UiRangeSlider<MaterialSliderPresentation> slider = state is null
            ? new UiRangeSlider<MaterialSliderPresentation>(value, SliderOptions(minimum, maximum, step), lowerLabel, upperLabel)
                { UseAxisPointerGesture = true }
            : new StatefulRangeSlider(value, state, lowerLabel, upperLabel) { UseAxisPointerGesture = true };
        slider.OnValueChangeFinished = onValueChangeFinished;
        var labels = valueLabel == Material3ValueLabel.None ? null : new SliderValueLabels(valueLabel, range: true);
        if (appearance is not null)
            slider.AttachInteractionSources(appearance.InteractionSource ?? (appearance.Thumb as SliderThumbWidget)?.Source,
                appearance.UpperInteractionSource ?? (appearance.UpperThumb as SliderThumbWidget)?.Source);
        var composition = new SliderComposition(appearance, labels, range: true);
        slider.AttachDecoration(composition.Decoration, appearance?.Thumb, appearance?.UpperThumb, appearance?.Track, labels?.Content);
        return Dux.Column(new UiFlexOptions(Spacing: 2), Text(label), slider);
    }

    public static UiWidget RangeSlider(string label, UiBinding<float> lower, UiBinding<float> upper,
        float minimum, float maximum, float? step = null, string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => RangeSlider(label, lower, upper, minimum, maximum, step, Material3ValueLabel.None, lowerLabel, upperLabel);

    public static UiWidget RangeSlider(string label, UiBinding<float> lower, UiBinding<float> upper,
        float minimum, float maximum, float? step, Material3ValueLabel valueLabel,
        string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => CreateRangeSlider(label, BindSliderRange(lower, upper), minimum, maximum, step, valueLabel, lowerLabel, upperLabel, null);

    public static UiWidget RangeSlider(Action onValueChangeFinished, string label, UiBinding<float> lower, UiBinding<float> upper,
        float minimum, float maximum, float? step = null, Material3ValueLabel valueLabel = Material3ValueLabel.None,
        string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => CreateRangeSlider(label, BindSliderRange(lower, upper), minimum, maximum, step, valueLabel, lowerLabel, upperLabel,
            onValueChangeFinished);

    private static UiBinding<UiSliderRange> BindSliderRange(UiBinding<float> lower, UiBinding<float> upper)
    {
        ArgumentNullException.ThrowIfNull(lower);
        ArgumentNullException.ThrowIfNull(upper);
        return new(() => new(lower.Value, upper.Value), range =>
        {
            if (range.Lower > upper.Value)
                upper.Value = range.Upper;
            if (lower.Value != range.Lower)
                lower.Value = range.Lower;
            if (upper.Value != range.Upper)
                upper.Value = range.Upper;
        });
    }

    private static UiWidget CreateSlider(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, bool vertical, Material3ValueLabel valueLabel = Material3ValueLabel.None, bool reversed = false,
        Action? onValueChangeFinished = null, Material3SliderAppearance? appearance = null, Material3SliderState? state = null)
        => Dux.Column(new UiFlexOptions(Spacing: 2), Text(label),
            CreateSliderControl(label, value, minimum, maximum, step, vertical, valueLabel, reversed,
                onValueChangeFinished, appearance, state));

    private static UiSliderControl CreateSliderControl(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, bool vertical, Material3ValueLabel valueLabel = Material3ValueLabel.None, bool reversed = false,
        Action? onValueChangeFinished = null, Material3SliderAppearance? appearance = null, Material3SliderState? state = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ValidateValueLabel(valueLabel);
        appearance?.Validate(range: false);
        var source = appearance?.InteractionSource ?? (appearance?.Thumb as SliderThumbWidget)?.Source;
        UiSlider<MaterialSliderBehavior, MaterialSliderPresentation> slider = state is null
            ? new UiSlider<MaterialSliderBehavior, MaterialSliderPresentation>(label, value, minimum, maximum, step)
            : new StatefulSlider(label, value, state, vertical, source);
        slider.Options = (state?.Options ?? SliderOptions(minimum, maximum, step)) with { Vertical = vertical, Reversed = reversed };
        slider.OnValueChangeFinished = onValueChangeFinished;
        var labels = valueLabel == Material3ValueLabel.None ? null : new SliderValueLabels(valueLabel, range: false);
        if (state is null && source is not null)
            slider.AttachInteractionSource(source);
        var composition = new SliderComposition(appearance, labels, range: false);
        slider.AttachDecoration(composition.Decoration, appearance?.Thumb, appearance?.Track, labels?.Content);
        return slider;
    }

    private readonly struct MaterialSliderBehavior : IUiSliderBehavior
    {
        public static UiSliderInteraction Process(UiControlContext context, string id, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, float value) => context.Immediate.ProcessAxisSlider(id, bounds, layout, options, value);
    }

    internal static UiSliderOptions SliderOptions(float minimum, float maximum, float? step) =>
        new(minimum, maximum, step)
        {
            Stepping = UiSliderStepping.IncludeEndpoints,
            AxisKeyboardNavigation = true,
        };

    private static void ValidateValueLabel(Material3ValueLabel valueLabel)
    {
        if (valueLabel is not (Material3ValueLabel.None or Material3ValueLabel.OnInteraction or Material3ValueLabel.Always))
            throw new ArgumentOutOfRangeException(nameof(valueLabel));
    }

    private sealed class SliderValueLabels
    {
        private readonly Material3ValueLabel _mode;
        private readonly ValueLabel _first = new();
        private readonly ValueLabel? _second;

        internal SliderValueLabels(Material3ValueLabel mode, bool range)
        {
            _mode = mode;
            _second = range ? new ValueLabel() : null;
            Content = _second is { } second ? Dux.Column(new UiFlexOptions(), _first.Surface, second.Surface) : _first.Surface;
        }

        internal UiWidget Content { get; }

        internal void Draw(UiImmediateContext ui, UiRect bounds, UiSliderLayout layout, UiSliderOptions options,
            UiSliderInteraction first, UiSliderInteraction? second)
        {
            var rail = layout.Track with { X = layout.Track.X + bounds.X, Y = layout.Track.Y + bounds.Y };
            if ((options.Vertical ? rail.Height : rail.Width) <= 0)
                return;

            DrawThumb(_first, first, layout.PrimaryThumbSize, second?.Control.Held == true, "ValueLabel");
            if (_second is { } secondLabel && second is { } upper)
                DrawThumb(secondLabel, upper, layout.SecondaryThumbSize, first.Control.Held, "UpperValueLabel");

            void DrawThumb(ValueLabel label, UiSliderInteraction interaction, UiVector2? customSize, bool otherHeld, string id)
            {
                var reversed = options.Vertical ? !options.Reversed : options.IsReversedInLayout(ui.RightToLeft);
                var logicalOffset = layout.TrackOffset(options.Fraction(interaction.Value), options.Vertical);
                var length = options.Vertical ? rail.Height : rail.Width;
                var offset = reversed ? length - logicalOffset : logicalOffset;
                var thumb = ThumbBounds(bounds, rail, options.Vertical, offset, interaction, customSize);
                var external = interaction.ExternalInteraction & UiInteractionSource.PointerInteractions;
                if (_mode != Material3ValueLabel.Always && (!ui.IsControlEnabled ||
                    !interaction.Control.Held && external == UiInteraction.None && (otherHeld || !ui.IsControlHovering(thumb))))
                    return;
                label.SetValue(interaction.Value);
                // The slider already exposes this value through the accessible RangeValue pattern.
                ui.QueueAnchoredLabel(label.Surface, label.Surface, id, thumb, accessibleText: null);
            }
        }

        private sealed class ValueLabel
        {
            private readonly UiText<AnchorLabelText> _text = new(string.Empty);
            private float _value = float.NaN;

            internal ValueLabel() => Surface = CreateLabelSurface(_text);

            internal UiWidget Surface { get; }

            internal void SetValue(float value)
            {
                if (_value == value)
                    return;
                _value = value;
                _text.Text = value.ToString(System.Globalization.CultureInfo.CurrentCulture);
            }
        }
    }

    private static bool CompressesThumb(UiSliderInteraction interaction) =>
        interaction.Control.Held || interaction.Control.Focused || CompressesThumb(interaction.ExternalInteraction);

    private static float ThumbWidth(UiSliderInteraction interaction) => CompressesThumb(interaction) ? DefaultThumbWidth / 2 : DefaultThumbWidth;

    private const float DefaultThumbWidth = 4;
    private const float InsetFocusPadding = 4;

    private static UiRect ThumbBounds(UiRect bounds, UiRect rail, bool vertical, float offset,
        UiSliderInteraction interaction, UiVector2? customSize, bool nominal = false)
    {
        var main = customSize is { } size ? (vertical ? size.Y : size.X)
            : nominal ? DefaultThumbWidth : ThumbWidth(interaction);
        var cross = customSize is { } shape ? (vertical ? shape.X : shape.Y) : MathF.Min(44, vertical ? bounds.Width : bounds.Height);
        return vertical
            ? new(bounds.X + (bounds.Width - cross) / 2, rail.Y + offset - main / 2, cross, main)
            : new(rail.X + offset - main / 2, bounds.Y + (bounds.Height - cross) / 2, main, cross);
    }

    private struct SliderFocusEffects
    {
        internal MaterialRipple? Primary;
        internal MaterialRipple? Secondary;
    }

    private readonly struct MaterialSliderPresentation : IUiRangeSliderPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiSliderLayout Measure(UiControlContext context, UiSliderOptions options, UiVector2 requestedSize)
        {
            var maximumWidth = context.LayoutConstraints.MaxWidth;
            var size = options.Vertical
                ? new UiVector2(requestedSize.X > 0 ? requestedSize.X : 48, requestedSize.Y > 0 ? requestedSize.Y : 144)
                : new UiVector2(requestedSize.X > 0 ? requestedSize.X : float.IsFinite(maximumWidth) ? maximumWidth : 240,
                    requestedSize.Y > 0 ? requestedSize.Y : 48);
            return Arrange(context, default, options, size);
        }

        public static UiSliderLayout Arrange(UiControlContext context, UiSliderLayout layout, UiSliderOptions options,
            UiVector2 size)
        {
            var main = options.Vertical ? size.Y : size.X;
            var margin = MathF.Min(2, main / 2);
            var cross = MathF.Min(16, options.Vertical ? size.X : size.Y);
            var track = options.Vertical
                ? new UiRect((size.X - cross) / 2, margin, cross, MathF.Max(0, main - 2 * margin))
                : new UiRect(margin, (size.Y - cross) / 2, MathF.Max(0, main - 2 * margin), cross);
            return new(size, track, 4, 0)
            {
                InteriorTickInset = options.HasDiscreteTicks ? MathF.Min(cross / 2, (main - 2 * margin) / 4) : 0,
            };
        }

        public static void Paint(UiControlContext context, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction interaction)
        {
            SliderFocusEffects focus = default;
            PaintSlider(context, bounds, layout, options, interaction, null, ref focus);
        }

        public static void PaintRange(UiControlContext context, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction lower, UiSliderInteraction upper)
        {
            SliderFocusEffects focus = default;
            PaintSlider(context, bounds, layout, options, upper, lower, ref focus);
        }

        internal static void PaintSlider(UiControlContext context, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction endThumb, UiSliderInteraction? startThumb,
            ref SliderFocusEffects focus, Material3SliderAppearance? appearance = null,
            Material3SliderTrackOptions? trackStyle = null)
        {
            var rail = layout.Track with { X = bounds.X + layout.Track.X, Y = bounds.Y + layout.Track.Y };
            var vertical = options.Vertical;
            var length = vertical ? rail.Height : rail.Width;
            if (rail.Width <= 0 || rail.Height <= 0)
                return;
            var reversed = vertical ? !options.Reversed : options.IsReversedInLayout(context.RightToLeft);
            var inset = MaterialRipple.UsesInsetFocus(context);
            var startFocused = startThumb is { } leadingThumb && ShowFocus(leadingThumb);
            var endFocused = ShowFocus(endThumb);
            var range = startThumb.HasValue;
            var start = startThumb is { } lower ? layout.TrackOffset(options.Fraction(lower.Value), vertical) : 0;
            var end = layout.TrackOffset(options.Fraction(endThumb.Value), vertical);
            var endSize = range ? layout.SecondaryThumbSize : layout.PrimaryThumbSize;
            if (appearance?.Track is { } track and not SliderTrackWidget)
                context.Immediate.RenderLayoutDecoration(track, rail, clipOverflow: true);
            else
                PaintSliderTrack(context, rail, layout, options, start, end, range, reversed, startFocused,
                    endFocused, trackStyle ?? DefaultSliderTrackOptions, appearance?.Colors);
            if (startThumb is { } firstHandle)
                PaintThumb(start, firstHandle, layout.PrimaryThumbSize, appearance?.Thumb);
            PaintThumb(end, endThumb, endSize, range ? appearance?.UpperThumb : appearance?.Thumb);
            if (range)
            {
                PaintFocus(start, startThumb!.Value, layout.PrimaryThumbSize, startFocused, ref focus.Primary);
                PaintFocus(end, endThumb, endSize, endFocused, ref focus.Secondary);
            }
            else
                PaintFocus(end, endThumb, endSize, endFocused, ref focus.Primary);

            bool ShowFocus(UiSliderInteraction input) => context.IsEnabled && context.Immediate.IsHostWindowActive &&
                (input.Control.FocusVisible || (input.ExternalInteraction & UiInteraction.Focus) != 0);

            void PaintThumb(float offset, UiSliderInteraction interaction, UiVector2? size, UiWidget? widget)
            {
                offset = reversed ? length - offset : offset;
                var thumb = ThumbBounds(bounds, rail, vertical, offset, interaction, size, nominal: true);
                if (widget is null)
                    PaintSliderThumb(context, thumb, vertical, CompressesThumb(interaction),
                        SliderThumbColor(context.Theme, context.IsEnabled, appearance?.Colors));
                else if (widget is SliderThumbWidget standard)
                    standard.Paint(context, thumb, vertical, CompressesThumb(interaction), appearance?.Colors);
                else
                    context.Immediate.RenderLayoutDecoration(widget, thumb, clipOverflow: true);
            }

            void PaintFocus(float offset, UiSliderInteraction interaction, UiVector2? size, bool focused, ref MaterialRipple? effect)
            {
                offset = reversed ? length - offset : offset;
                if (inset)
                {
                    var nominal = ThumbBounds(bounds, rail, vertical, offset, interaction, size, nominal: true);
                    var padding = focused ? InsetFocusPadding : 0;
                    var outline = new UiRect(nominal.X - padding, nominal.Y - padding,
                        nominal.Width + 2 * padding, nominal.Height + 2 * padding);
                    var style = new UiRoundedSurfaceStyle(default, default, MathF.Min(outline.Width, outline.Height) / 2, default, default);
                    MaterialRipple.PaintInsetFocus(ref effect, context, outline, style, focused);
                }
                else
                {
                    effect = null;
                    if (!interaction.Control.FocusVisible || !MaterialRipple.UsesLegacyFocus(context))
                        return;
                    var thumb = ThumbBounds(bounds, rail, vertical, offset, interaction, size);
                    var target = !range ? bounds : size.HasValue
                        ? new(thumb.X - 10, bounds.Y, thumb.Width + 20, bounds.Height)
                        : new(rail.X + offset - 12, bounds.Y, 24, bounds.Height);
                    context.FocusOutline(target, 8);
                }
            }
        }

    }
}
