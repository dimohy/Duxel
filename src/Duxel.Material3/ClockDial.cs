using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget TimePicker(UiBinding<TimeOnly> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => TimePicker(MinutesBinding(value), use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    public static UiWidget TimePicker(UiBinding<int> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
    {
        var (hours, minutes, afternoon) = TimeParts(value, use24Hour);
        var group = new UiState<int>(0);
        var last = (-1, -1);
        var displayTime = "";
        string DisplayTime()
        {
            var current = (hours.Value, minutes.Value);
            if (current != last)
            {
                last = current;
                displayTime = $"{current.Item1:D2}:{current.Item2:D2}";
            }
            return displayTime;
        }

        var top = Text(DisplayTime, Material3TextStyle.DisplayMedium);
        UiWidget header = use24Hour ? top : Dux.Row(new UiFlexOptions(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            top, PeriodButtons(afternoon, morningLabel, afternoonLabel));
        return Dux.Column(new UiFlexOptions(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Center), header,
            SingleChoiceSegmentedButtonRow(hourLabel + " / " + minuteLabel, group.Binding, [hourLabel, minuteLabel], width: 256),
            new ClockDialSwitcher(group.Binding,
                ClockGroup<HoursDial>(hourLabel, hours, use24Hour ? 24 : 12),
                ClockGroup<MinutesDial>(minuteLabel, minutes, 60)));
    }

    private static UiWidget ClockGroup<TMode>(string label, UiBinding<int> value, int count) where TMode : IClockMode
    {
        var options = new UiRadioOption[count];
        for (var index = 0; index < count; index++)
        {
            var number = count == 12 && index == 0 ? 12 : index;
            options[index] = new(number.ToString(CultureInfo.InvariantCulture),
                number.ToString(TMode.Minutes ? "D2" : "D", CultureInfo.CurrentCulture));
        }
        var selected = new UiBinding<string?>(() => options[value.Value % count].Value, next =>
        {
            if (int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                value.Value = number;
        });
        return new UiRadioGroup<ClockDialBehavior<TMode>, ClockDialPresentation<TMode>>(label, selected, options, width: 256);
    }

    private sealed class ClockDialSwitcher(UiBinding<int> mode, UiWidget hours, UiWidget minutes)
        : UiArrangedChildrenWidget([hours, minutes])
    {
        protected override bool ShouldRenderChild(int index) => index == mode.Value;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var first = context.MeasureConstrained(Children[0], context.LayoutConstraints);
            var second = context.MeasureConstrained(Children[1], context.LayoutConstraints);
            bounds[0] = new(0, 0, first.X, first.Y);
            bounds[1] = new(0, 0, second.X, second.Y);
            return context.ConstrainToLayout(new(MathF.Max(first.X, second.X), MathF.Max(first.Y, second.Y)));
        }
    }

    private interface IClockMode { static abstract bool Minutes { get; } }
    private readonly struct HoursDial : IClockMode { public static bool Minutes => false; }
    private readonly struct MinutesDial : IClockMode { public static bool Minutes => true; }

    private readonly struct ClockDialBehavior<TMode> : IUiRadioGroupBehavior where TMode : IClockMode
    {
        public static UiRadioGroupInteraction Process(UiControlContext context, string id, UiRect bounds,
            ReadOnlySpan<UiRadioOption> items, ReadOnlySpan<UiRadioOptionLayout> layouts, string? selected, UiRadioGroupInputState state)
            => context.DragSelectRadioGroup(id, bounds, items, layouts, selected, state, ClockHit);

        private static int ClockHit(UiVector2 point, UiVector2 size, int count)
        {
            var dx = point.X - size.X / 2;
            var dy = point.Y - size.Y / 2;
            var distance = MathF.Sqrt(dx * dx + dy * dy);
            if (distance < 3)
                return -1;
            var marks = TMode.Minutes ? 60 : 12;
            var angle = MathF.Atan2(dx, -dy);
            var index = ((int)MathF.Round(angle / MathF.Tau * marks) + marks) % marks;
            if (count == 24)
            {
                var inner = distance < MathF.Min(size.X, size.Y) * .3f;
                return inner ? (index == 0 ? 0 : index + 12) : (index == 0 ? 12 : index);
            }
            return index;
        }
    }

    private readonly struct ClockDialPresentation<TMode> : IUiRadioGroupPresentation where TMode : IClockMode
    {
        public static bool ReuseLayout => true;
        public static bool HasSelectionUnderlay => true;
        public static UiControlTypographyScope BeginText(UiControlContext context)
            => context.BeginTypography<UiRegularTypeface, BodyLargeScale>();

        public static UiRadioGroupLayout Measure(UiControlContext context, string label, ReadOnlySpan<UiRadioOption> items,
            Span<UiRadioOptionLayout> layouts, float width)
        {
            var size = MathF.Min(width, 256);
            var center = size / 2;
            var selector = size * .1875f;
            var minuteItems = TMode.Minutes;
            for (var index = 0; index < items.Length; index++)
            {
                var inner = items.Length == 24 && (index == 0 || index > 12);
                var angle = MathF.Tau * index / (minuteItems ? 60 : 12);
                var reach = size * (inner ? .24f : .36f);
                var (sin, cos) = MathF.SinCos(angle);
                var x = center + sin * reach - selector / 2;
                var y = center - cos * reach - selector / 2;
                var show = !minuteItems || index % 5 == 0;
                layouts[index] = new(new(x, y, selector, selector), default, new(0, 0, show ? selector : 0, selector),
                    default, items[index].Label, null);
            }
            return new(new(size, size), new(0, 0, size, size), label);
        }

        public static UiRadioGroupLayout Arrange(UiControlContext context, in UiRadioGroupLayout natural,
            UiVector2 allocatedSize) => natural with { Size = allocatedSize };

        public static void PaintLabel(UiControlContext context, UiRadioGroupLayout layout, UiRect bounds)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var diameter = layout.LabelBounds.Width;
            context.Frame(new(bounds.X, bounds.Y, diameter, diameter),
                theme.ForcedColors?.Canvas ?? colors.SurfaceContainerHighest ?? colors.SurfaceContainer,
                theme.ForcedColors?.CanvasText ?? default, diameter / 2, theme.ForcedColors.HasValue ? 1 : 0);
        }

        public static void PaintSelectionUnderlay(UiControlContext context, UiRadioGroupLayout layout, UiRect bounds,
            UiRadioOptionLayout selected)
        {
            var (active, _) = ProgressColors(context);
            var radius = layout.LabelBounds.Width / 2;
            var center = new UiVector2(bounds.X + radius, bounds.Y + radius);
            var end = new UiVector2(bounds.X + selected.Bounds.X + selected.Bounds.Width / 2,
                bounds.Y + selected.Bounds.Y + selected.Bounds.Height / 2);
            context.Line(center, end, active, 2);
            context.Circle(center, 4, active);
            context.Circle(end, selected.Bounds.Width / 2, active);
        }

        public static void PaintOption(UiControlContext context, UiRadioOptionLayout layout, bool selected, UiButtonInteraction interaction)
        {
            if (!selected && layout.LabelBounds.Width <= 0 && !interaction.FocusVisible)
                return;
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var ink = !context.IsEnabled ? theme.ForcedColors?.GrayText ?? Material3Theme.WithOpacity(colors.OnSurface, .38f)
                : selected ? theme.ForcedColors?.HighlightText ?? colors.OnPrimary : theme.ForcedColors?.CanvasText ?? colors.OnSurface;
            context.TypographyButtonText(layout.Label, layout.Bounds, context.MeasureText(layout.Label), ink);
            if (interaction.FocusVisible)
                context.FocusOutline(layout.Bounds, layout.Bounds.Width / 2);
        }
    }
}
