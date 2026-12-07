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

    public static UiWidget VerticalSlider(string label, UiBinding<float> value, float minimum, float maximum, float? step = null)
        => CreateSlider(label, value, minimum, maximum, step, vertical: true);

    public static UiWidget VerticalSlider(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, Material3ValueLabel valueLabel)
        => CreateSlider(label, value, minimum, maximum, step, vertical: true, valueLabel);

    public static UiWidget RangeSlider(string label, UiBinding<UiSliderRange> value, float minimum, float maximum,
        float? step = null, string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => RangeSlider(label, value, minimum, maximum, step, Material3ValueLabel.None, lowerLabel, upperLabel);

    public static UiWidget RangeSlider(string label, UiBinding<UiSliderRange> value, float minimum, float maximum,
        float? step, Material3ValueLabel valueLabel, string lowerLabel = "Lower value", string upperLabel = "Upper value")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ValidateValueLabel(valueLabel);
        var slider = new UiRangeSlider<MaterialSliderPresentation>(value,
            new(minimum, maximum, step) { Stepping = UiSliderStepping.IncludeEndpoints }, lowerLabel, upperLabel);
        if (valueLabel != Material3ValueLabel.None)
        {
            var labels = new SliderValueLabels(valueLabel, range: true);
            slider.AttachOverlay(labels.Content, labels.Draw);
        }
        return Dux.Column(new UiFlexOptions(Spacing: 2), Text(label), slider);
    }

    public static UiWidget RangeSlider(string label, UiBinding<float> lower, UiBinding<float> upper,
        float minimum, float maximum, float? step = null, string lowerLabel = "Lower value", string upperLabel = "Upper value")
        => RangeSlider(label, lower, upper, minimum, maximum, step, Material3ValueLabel.None, lowerLabel, upperLabel);

    public static UiWidget RangeSlider(string label, UiBinding<float> lower, UiBinding<float> upper,
        float minimum, float maximum, float? step, Material3ValueLabel valueLabel,
        string lowerLabel = "Lower value", string upperLabel = "Upper value")
    {
        ArgumentNullException.ThrowIfNull(lower);
        ArgumentNullException.ThrowIfNull(upper);
        var value = new UiBinding<UiSliderRange>(() => new(lower.Value, upper.Value), range =>
        {
            if (range.Lower > upper.Value)
                upper.Value = range.Upper;
            if (lower.Value != range.Lower)
                lower.Value = range.Lower;
            if (upper.Value != range.Upper)
                upper.Value = range.Upper;
        });
        return RangeSlider(label, value, minimum, maximum, step, valueLabel, lowerLabel, upperLabel);
    }

    private static UiWidget CreateSlider(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, bool vertical, Material3ValueLabel valueLabel = Material3ValueLabel.None)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ValidateValueLabel(valueLabel);
        var slider = new UiSlider<UiFluentSliderBehavior, MaterialSliderPresentation>(label, value, minimum, maximum, step)
        {
            Options = new(minimum, maximum, step, Vertical: vertical) { Stepping = UiSliderStepping.IncludeEndpoints },
        };
        if (valueLabel != Material3ValueLabel.None)
        {
            var labels = new SliderValueLabels(valueLabel, range: false);
            slider.AttachOverlay(labels.Content, labels.Draw);
        }
        return Dux.Column(new UiFlexOptions(Spacing: 2), Text(label), slider);
    }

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

            DrawThumb(_first, first, second?.Control.Held == true, "ValueLabel");
            if (_second is { } secondLabel && second is { } upper)
                DrawThumb(secondLabel, upper, first.Control.Held, "UpperValueLabel");

            void DrawThumb(ValueLabel label, UiSliderInteraction interaction, bool otherHeld, string id)
            {
                var fraction = options.Fraction(interaction.Value);
                var reversed = options.Vertical ? !options.Reversed : options.IsReversedInLayout(ui.RightToLeft);
                var offset = (options.Vertical ? rail.Height : rail.Width) * (reversed ? 1 - fraction : fraction);
                var thumb = ThumbBounds(bounds, rail, options.Vertical, offset, interaction.Control.Held);
                if (_mode != Material3ValueLabel.Always && (!ui.IsControlEnabled ||
                    !interaction.Control.Held && (otherHeld || !ui.IsControlHovering(thumb))))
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

    private static UiRect ThumbBounds(UiRect bounds, UiRect rail, bool vertical, float offset, bool held)
    {
        var width = held ? 2 : 4;
        return vertical
            ? new(bounds.X + 2, rail.Y + offset - width / 2, MathF.Max(0, bounds.Width - 4), width)
            : new(rail.X + offset - width / 2, bounds.Y + 2, width, MathF.Max(0, bounds.Height - 4));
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
            var margin = MathF.Min(8, main / 2);
            var cross = MathF.Min(16, options.Vertical ? size.X : size.Y);
            var track = options.Vertical
                ? new UiRect((size.X - cross) / 2, margin, cross, MathF.Max(0, main - 2 * margin))
                : new UiRect(margin, (size.Y - cross) / 2, MathF.Max(0, main - 2 * margin), cross);
            return new(size, track, 4, 0);
        }

        public static void Paint(UiControlContext context, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction interaction)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var active = forced?.Highlight ?? colors.Primary;
            var trackInk = forced?.CanvasText ?? colors.SecondaryContainer ?? colors.SurfaceContainer;
            if (!context.IsEnabled)
            {
                active = forced?.GrayText ?? Material3Theme.WithOpacity(colors.OnSurface, .38f);
                trackInk = forced?.GrayText ?? Material3Theme.WithOpacity(colors.OnSurface, .12f);
            }
            var rail = layout.Track with { X = bounds.X + layout.Track.X, Y = bounds.Y + layout.Track.Y };
            var length = options.Vertical ? rail.Height : rail.Width;
            if (length <= 0)
                return;
            var lowAtEnd = options.Vertical ? !options.Reversed : options.Reversed ^ context.RightToLeft;
            var fraction = options.Fraction(interaction.Value);
            var at = length * (lowAtEnd ? 1 - fraction : fraction);
            var gap = interaction.Control.Held ? 4 : 6;
            var before = MathF.Max(0, at - gap);
            var after = MathF.Min(length, at + gap);
            PaintSegment(0, before, lowAtEnd ? trackInk : active);
            PaintSegment(after, length, lowAtEnd ? active : trackInk);

            if (options.Step is { } step && options.ShowStepMarkers)
            {
                var pitch = length * ((double)step / ((double)options.Maximum - options.Minimum));
                if (pitch >= 4)
                {
                    for (double offset = pitch; offset < length; offset += pitch)
                    {
                        var tick = lowAtEnd ? length - (float)offset : (float)offset;
                        if (tick < before || tick > after)
                            PaintStop(tick, (tick < at) == lowAtEnd ? active : trackInk);
                    }
                }
            }
            var thumb = ThumbBounds(bounds, rail, options.Vertical, at, interaction.Control.Held);
            context.Frame(thumb, active, default, 2, 0);
            if (interaction.Control.FocusVisible)
                context.FocusOutline(bounds, 8);

            void PaintSegment(float start, float end, UiColor color)
            {
                if (end <= start)
                    return;
                var segment = options.Vertical ? rail with { Y = rail.Y + start, Height = end - start }
                    : rail with { X = rail.X + start, Width = end - start };
                context.Frame(segment, color, default, 8, 0);
            }
            void PaintStop(float position, UiColor color)
                => context.Circle(options.Vertical
                    ? new(rail.X + rail.Width / 2, rail.Y + position)
                    : new(rail.X + position, rail.Y + rail.Height / 2), 1.5f, color);
        }

        public static void PaintRange(UiControlContext context, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction lower, UiSliderInteraction upper)
        {
            var rail = layout.Track with { X = layout.Track.X + bounds.X, Y = layout.Track.Y + bounds.Y };
            if (rail.Width <= 0 || rail.Height <= 0)
                return;
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var (active, inactive) = ProgressColors(context);
            if (!context.IsEnabled)
            {
                active = theme.ForcedColors?.GrayText ?? Material3Theme.WithOpacity(colors.OnSurface, .38f);
                inactive = theme.ForcedColors?.GrayText ?? Material3Theme.WithOpacity(colors.OnSurface, .12f);
            }
            var reverse = options.Reversed ^ context.RightToLeft;
            float Offset(float fraction) => rail.Width * (reverse ? 1 - fraction : fraction);
            var lowAt = Offset(options.Fraction(lower.Value));
            var highAt = Offset(options.Fraction(upper.Value));
            var first = MathF.Min(lowAt, highAt);
            var last = MathF.Max(lowAt, highAt);
            const float gap = 6;
            Track(0, first - gap, inactive);
            Track(first + gap, last - gap, active);
            Track(last + gap, rail.Width, inactive);
            if (options.Step is { } step && options.ShowStepMarkers)
            {
                var pitch = rail.Width * ((double)step / ((double)options.Maximum - options.Minimum));
                if (pitch >= 4)
                    for (double position = pitch; position < rail.Width; position += pitch)
                    {
                        var offset = reverse ? rail.Width - (float)position : (float)position;
                        if (MathF.Abs(offset - first) > gap && MathF.Abs(offset - last) > gap)
                            context.Circle(new(rail.X + offset, rail.Y + rail.Height / 2), 1.5f,
                                offset > first && offset < last ? inactive : active);
                    }
            }
            Thumb(lowAt, lower.Control);
            Thumb(highAt, upper.Control);

            void Track(float start, float end, UiColor color)
            {
                if (end > start)
                    context.Frame(rail with { X = rail.X + start, Width = end - start }, color, default, rail.Height / 2, 0);
            }
            void Thumb(float offset, UiButtonInteraction interaction)
            {
                var x = rail.X + offset;
                var thumb = ThumbBounds(bounds, rail, vertical: false, offset, interaction.Held);
                context.Frame(thumb, active, default, 2, 0);
                if (interaction.FocusVisible)
                    context.FocusOutline(new(x - 12, bounds.Y, 24, bounds.Height), 8);
            }
        }
    }
}
