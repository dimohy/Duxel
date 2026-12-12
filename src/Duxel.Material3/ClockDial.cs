using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3TimePickerOptions DefaultTimePickerOptions = new();

    public static UiWidget TimePicker(UiBinding<TimeOnly> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => TimePicker(MinutesBinding(value), use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    public static UiWidget TimePicker(UiBinding<int> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => CreateTimePicker(value, use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel,
            new UiState<int>(0).Binding, DefaultTimePickerOptions);

    public static UiWidget TimePicker(Material3TimePickerState state,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => TimePicker(state, DefaultTimePickerOptions, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    public static UiWidget TimePicker(Material3TimePickerState state, Material3TimePickerOptions options,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        return new StatefulTimePicker(state, use24Hour => CreateTimePicker(state.MinutesSinceMidnight, use24Hour,
            hourLabel, minuteLabel, morningLabel, afternoonLabel, state.ActivePart, options, state));
    }

    private static UiWidget CreateTimePicker(UiBinding<int> value, bool use24Hour, string hourLabel, string minuteLabel,
        string morningLabel, string afternoonLabel, UiBinding<int> group, Material3TimePickerOptions options,
        Material3TimePickerState? state = null)
    {
        var (hours, minutes, afternoon) = TimeParts(value, use24Hour, state);
        var motion = new ClockDialMotion(group, options);
        var last = new[] { -1, -1 };
        var formatted = new string[2];
        string NumberText(int index)
        {
            var current = index == 0 ? hours.Value : minutes.Value;
            if (last[index] != current)
            {
                last[index] = current;
                formatted[index] = UiPickerText.ShapeDigits(current.ToString("D2", CultureInfo.InvariantCulture),
                    CultureInfo.CurrentCulture);
            }
            return formatted[index];
        }

        ClockChoiceGroup Field(int part, string label) => new(hourLabel + " / " + minuteLabel,
            new(() => motion.Part == part ? "time" : null, next =>
            {
                if (next is not null)
                    motion.SelectPart(part);
            }), [new("time", label)], options, () => NumberText(part));
        var hour = Field(0, hourLabel);
        var minute = Field(1, minuteLabel);
        var period = use24Hour ? null : new ClockChoiceGroup(morningLabel + " / " + afternoonLabel,
            new UiBinding<string?>(() => afternoon.Value ? "1" : "0", next =>
            {
                if (state?.IsHourInputValid != false)
                    afternoon.Value = next == "1";
            }), [new("0", morningLabel), new("1", afternoonLabel)], options);
        return new ClockPickerLayout(hour, minute, period, new ClockDialSwitcher(motion,
            ClockGroup<HoursDial>(hourLabel, hours, use24Hour ? 24 : 12, motion),
            ClockGroup<MinutesDial>(minuteLabel, minutes, 60, motion)), motion, options);
    }

    private static UiWidget ClockGroup<TMode>(string label, UiBinding<int> value, int count, ClockDialMotion motion) where TMode : IClockMode
    {
        var options = new UiRadioOption[TMode.Minutes ? 12 : count];
        for (var index = 0; index < options.Length; index++)
        {
            var number = TMode.Minutes ? index * 5 : count == 12 && index == 0 ? 12 : index;
            var key = number.ToString(CultureInfo.InvariantCulture);
            var digits = UiPickerText.ShapeDigits(key, CultureInfo.CurrentCulture);
            options[index] = new(key, digits, Description: label + " " + digits);
        }
        var selected = new UiBinding<string?>(() =>
        {
            var current = value.Value;
            return options[TMode.Minutes ? NearestMinuteMark(current) : current % count].Value;
        }, next =>
        {
            if (int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                value.Value = number;
        });
        motion.SetMarks(TMode.Minutes, options);
        return new ClockDialGroup<TMode>(label, selected, options, value, motion);
    }

    private static int NearestMinuteMark(int minute) => (minute + 2) / 5 % 12;

    private sealed class ClockDialSwitcher(ClockDialMotion motion, UiWidget hours, UiWidget minutes)
        : UiArrangedChildrenWidget([hours, minutes])
    {
        private int _visiblePart;
        protected override bool ShouldRenderChild(int index) => index == _visiblePart;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var allocation = context.ConstrainToLayout(new(256, 256));
            var side = MathF.Min(allocation.X, allocation.Y);
            bounds[0] = bounds[1] = new((allocation.X - side) / 2, (allocation.Y - side) / 2, side, side);
            return allocation;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            motion.UpdatePart(ui);
            _visiblePart = motion.Part;
            motion.UpdateFace(new(ui));
            base.RenderArrangedChildren(ui, layout, root);
        }
    }

    private sealed class ClockDialMotion(UiBinding<int> part, Material3TimePickerOptions options)
    {
        private UiFloatSpringAnimation _angle;
        private MaterialEffectsSpring _face;
        private readonly UiRadioOption[]?[] _marks = new UiRadioOption[2][];
        private float _minuteOpacity;
        private float _logicalAngle = float.NaN;
        private float _targetAngle;
        private double? _advanceAt;

        internal Material3TimePickerOptions Options { get; } = options;
        internal int Part => part.Value;
        internal UiRect SelectorBounds { get; private set; }
        internal void SetMarks(bool minutes, UiRadioOption[] marks) => _marks[minutes ? 1 : 0] = marks;
        internal ReadOnlySpan<UiRadioOption> Marks(bool minutes) => _marks[minutes ? 1 : 0];
        internal float DigitOpacity(bool minutes) => minutes ? _minuteOpacity : 1 - _minuteOpacity;

        internal void UpdateFace(UiControlContext context)
        {
            if (!context.IsPresentationPass)
                return;
            var ui = context.Immediate;
            var now = ui.GetTime();
            _minuteOpacity = Math.Clamp(_face.Advance(now, Part, Options.ReducedMotion || ui.HostPrefersReducedMotion
                || context.Theme.ForcedColors.HasValue,
                Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects), .001, .02), 0, 1);
            if (!_face.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
        }

        internal void SelectPart(int value)
        {
            _advanceAt = null;
            part.Value = value;
        }

        internal void ScheduleAdvance(UiImmediateContext ui, bool dragged)
        {
            if (dragged)
                SelectPart(1);
            else
            {
                var deadline = ui.GetTime() + .1;
                _advanceAt = deadline;
                ui.RequestFrameAt(deadline);
            }
        }

        internal void UpdatePart(UiImmediateContext ui)
        {
            if (_advanceAt is not { } deadline)
                return;
            if (Part != 0 || ui.IsMouseClicked(0) || ui.HostScreenReaderEnabled)
                _advanceAt = null;
            else if (ui.GetTime() >= deadline)
                SelectPart(1);
            else
                ui.RequestFrameAt(deadline);
        }

        internal UiVector2 MoveSelector(UiControlContext context, UiVector2 center, UiVector2 target, float radius, bool dragging)
        {
            var x = target.X - center.X;
            var y = target.Y - center.Y;
            var turn = MathF.Atan2(x, -y);
            var length = MathF.Sqrt(x * x + y * y);
            if (context.IsPresentationPass)
            {
                var ui = context.Immediate;
                var now = ui.GetTime();
                var snap = Options.ReducedMotion || ui.HostPrefersReducedMotion
                    || context.Theme.ForcedColors.HasValue || dragging;
                if (snap || float.IsNaN(_logicalAngle))
                    _targetAngle = turn;
                else if (_logicalAngle != turn)
                {
                    var current = _angle.Sample(now);
                    var delta = MathF.IEEERemainder(turn - current, MathF.Tau);
                    _targetAngle = current + (delta == MathF.PI ? -MathF.PI : delta);
                }
                _logicalAngle = turn;
                turn = _angle.Advance(now, _targetAngle, snap,
                    Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultSpatial));
                if (_angle.IsRunning)
                    ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            }
            var (sin, cos) = MathF.SinCos(turn);
            var point = new UiVector2(center.X + sin * length, center.Y - cos * length);
            SelectorBounds = new(point.X - radius, point.Y - radius, radius * 2, radius * 2);
            return point;
        }
    }

    private interface IClockMode { static abstract bool Minutes { get; } }
    private readonly struct HoursDial : IClockMode { public static bool Minutes => false; }
    private readonly struct MinutesDial : IClockMode { public static bool Minutes => true; }

    private sealed class ClockDialGroup<TMode>(string label, UiBinding<string?> selected, UiRadioOption[] items,
        UiBinding<int> number, ClockDialMotion motion)
        : UiRadioGroup<ClockDialBehavior<TMode>, ClockDialPresentation<TMode>>(label, selected, items, width: 256)
        where TMode : IClockMode
    {
        private UiVector2 _pressPoint;
        private Func<UiVector2, UiVector2, int, int>? _map;
        private bool _commit;
        internal ClockDialMotion Motion { get; } = motion;
        internal int Number => number.Value;
        internal bool Dragging { get; private set; }

        internal UiRadioGroupInteraction Process(UiControlContext context, string id, UiRect bounds, ReadOnlySpan<UiRadioOption> items,
            ReadOnlySpan<UiRadioOptionLayout> layouts, string? value, UiRadioGroupInputState input)
        {
            var ui = context.Immediate;
            var pointer = ui.GetMousePos();
            if (ui.IsMouseClicked(0))
            {
                _pressPoint = pointer;
                Dragging = false;
            }
            else if (input.PressedValue is not null && (ui.IsMouseDown(0) || ui.IsMouseReleased(0)))
            {
                var dx = pointer.X - _pressPoint.X;
                var dy = pointer.Y - _pressPoint.Y;
                Dragging |= dx * dx + dy * dy >= 36;
            }
            var capturedDrag = Dragging && input.PressedValue is not null;
            var fineMinuteDrag = TMode.Minutes && capturedDrag;
            var interaction = ui.ProcessRadioGroup(id, bounds, items, layouts, value, input, UiButtonActivation.Release,
                suppressPointerActivation: fineMinuteDrag, dragHitTest: _map ??= ClockHit,
                dragSelectionActive: Dragging && !TMode.Minutes, explicitKeyboardSelection: true);
            if (fineMinuteDrag && (interaction.Control.Held || ui.IsMouseReleased(0)))
            {
                var x = pointer.X - bounds.X - bounds.Width / 2;
                var y = pointer.Y - bounds.Y - bounds.Height / 2;
                if (x * x + y * y >= 9)
                {
                    var minute = ClockIndex(x, y, 60);
                    if (minute != number.Value)
                    {
                        number.Value = minute;
                        input.Reconcile(Value.Value);
                        RequestFrame();
                    }
                }
            }
            _commit = !TMode.Minutes && !ui.HostScreenReaderEnabled && ui.IsMouseReleased(0)
                && (capturedDrag || interaction.Control.Activated && input.ActivatedIndex.HasValue);
            return interaction;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            base.RenderControl(ui);
            if (TMode.Minutes && ActivatedOptionIndex is { } index && number.Value != index * 5)
                number.Value = index * 5;
            if (_commit)
                Motion.ScheduleAdvance(ui, Dragging);
        }

        private static int ClockHit(UiVector2 point, UiVector2 size, int count)
        {
            var x = point.X - size.X / 2;
            var y = point.Y - size.Y / 2;
            var distance = MathF.Sqrt(x * x + y * y);
            if (distance < 3)
                return -1;
            var index = ClockIndex(x, y, 12);
            return count == 24 && distance < MathF.Min(size.X, size.Y) * (74f / 256) ? 12 + index : index;
        }

        private static int ClockIndex(float x, float y, int count)
            => ((int)MathF.Round(MathF.Atan2(x, -y) / MathF.Tau * count) + count) % count;
    }

    private readonly struct ClockDialBehavior<TMode> : IUiRadioGroupBehavior where TMode : IClockMode
    {
        public static UiRadioGroupInteraction Process(UiControlContext context, string id, UiRect bounds,
            ReadOnlySpan<UiRadioOption> items, ReadOnlySpan<UiRadioOptionLayout> layouts, string? selected, UiRadioGroupInputState state)
            => ((ClockDialGroup<TMode>)context.PaintOwner!).Process(context, id, bounds, items, layouts, selected, state);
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
            var size = MathF.Min(context.ConstrainToLayout(new(width, width)).Y, width);
            for (var index = 0; index < items.Length; index++)
            {
                var mark = MarkBounds(index, size);
                layouts[index] = new(mark, default, default, default, items[index].Label, null);
            }
            return new(new(size, size), new(0, 0, size, size), label);
        }

        public static UiRadioGroupLayout Arrange(UiControlContext context, in UiRadioGroupLayout natural,
            UiVector2 allocatedSize) => natural with { Size = allocatedSize };

        public static void PaintLabel(UiControlContext context, UiRadioGroupLayout layout, UiRect bounds)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var options = ((ClockDialGroup<TMode>)context.PaintOwner!).Motion.Options;
            var diameter = layout.LabelBounds.Width;
            context.Frame(new(bounds.X, bounds.Y, diameter, diameter),
                theme.ForcedColors?.Canvas ?? options.Colors?.ClockDial ?? (options.Vibrant
                    ? colors.SurfaceContainerLowest ?? colors.SurfaceContainer : colors.SurfaceContainerHighest ?? colors.SurfaceContainer),
                theme.ForcedColors?.CanvasText ?? default, diameter / 2, theme.ForcedColors.HasValue ? 1 : 0);
        }

        public static void PaintSelectionUnderlay(UiControlContext context, UiRadioGroupLayout layout, UiRect bounds,
            UiRadioOptionLayout selected)
        {
            var dial = (ClockDialGroup<TMode>)context.PaintOwner!;
            var active = context.Theme.ForcedColors?.Highlight ?? dial.Motion.Options.Colors?.Selector
                ?? Material3Theme.Colors(context.Theme).Primary;
            var center = new UiVector2(bounds.X + layout.LabelBounds.Width / 2, bounds.Y + layout.LabelBounds.Height / 2);
            var end = new UiVector2(bounds.X + selected.Bounds.X + selected.Bounds.Width / 2,
                bounds.Y + selected.Bounds.Y + selected.Bounds.Height / 2);
            if (TMode.Minutes && dial.Items[NearestMinuteMark(dial.Number)].Label == selected.Label)
            {
                var (sin, cos) = MathF.SinCos(MathF.Tau * dial.Number / 60);
                var reach = layout.LabelBounds.Width * (101f / 256);
                end = new(center.X + sin * reach, center.Y - cos * reach);
            }
            var radius = selected.Bounds.Width / 2;
            end = dial.Motion.MoveSelector(context, center, end, radius, dial.Dragging && context.Immediate.IsMouseDown(0));
            context.Line(center, end, active, 2);
            context.Circle(center, 4, active);
            context.Circle(end, radius, active);
            var previousOpacity = dial.Motion.DigitOpacity(!TMode.Minutes);
            if (previousOpacity > 0)
            {
                var marks = dial.Motion.Marks(!TMode.Minutes);
                for (var index = 0; index < marks.Length; index++)
                {
                    var rect = MarkBounds(index, layout.LabelBounds.Width);
                    PaintDigit(context, marks[index].Label, rect with { X = rect.X + bounds.X, Y = rect.Y + bounds.Y },
                        dial.Motion, previousOpacity);
                }
            }
        }

        public static void PaintOption(UiControlContext context, UiRadioOptionLayout layout, bool selected, UiButtonInteraction interaction)
        {
            var motion = ((ClockDialGroup<TMode>)context.PaintOwner!).Motion;
            PaintDigit(context, layout.Label, layout.Bounds, motion, motion.DigitOpacity(TMode.Minutes));
            if (interaction.FocusVisible)
                context.FocusOutline(layout.Bounds, layout.Bounds.Width / 2);
        }

        private static UiRect MarkBounds(int index, float size)
        {
            var radius = size * .09375f;
            var reach = size * ((index >= 12 ? 69f : 101f) / 256);
            var (sin, cos) = MathF.SinCos(MathF.Tau * (index % 12) / 12);
            var center = size / 2 - radius;
            return new(center + sin * reach, center - cos * reach, radius * 2, radius * 2);
        }

        private static void PaintDigit(UiControlContext context, string label, UiRect bounds, ClockDialMotion motion,
            float opacity)
        {
            if (opacity <= 0)
                return;
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var ink = theme.ForcedColors?.CanvasText ?? motion.Options.Colors?.ClockDialContent ?? colors.OnSurface;
            if (!context.IsEnabled)
                ink = theme.ForcedColors?.GrayText ?? Material3Theme.WithOpacity(ink, .38f);
            var textSize = context.MeasureText(label);
            context.TypographyButtonText(label, bounds, textSize, Material3Theme.WithOpacity(ink, opacity));
            var selector = motion.SelectorBounds;
            if (context.IsEnabled && selector.Width > 0 && selector.X < bounds.X + bounds.Width
                && selector.X + selector.Width > bounds.X && selector.Y < bounds.Y + bounds.Height
                && selector.Y + selector.Height > bounds.Y)
            {
                using var clip = context.RoundedClip(selector, selector.Width / 2);
                var selectedInk = theme.ForcedColors?.HighlightText ?? motion.Options.Colors?.ClockDialSelectedContent ?? colors.OnPrimary;
                context.TypographyButtonText(label, bounds, textSize, Material3Theme.WithOpacity(selectedInk, opacity));
            }
        }
    }
}
