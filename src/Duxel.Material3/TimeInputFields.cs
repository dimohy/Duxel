using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3TimeInputMessages DefaultTimeInputMessages = new();

    public static UiWidget TimeInput(Material3TimePickerState state, Material3TimeInputOptions options,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM",
        UiWidget? toggle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        var vibrant = options.Vibrant || toggle is not null;
        var height = toggle is not null ? 136 : vibrant ? 120 : 72;
        var width = vibrant ? 100 : 96;
        var style = new TimeInputStyle(options, vibrant, width, height);
        var messages = options.Messages ?? DefaultTimeInputMessages;
        return new TimeEntryLayout(new StatefulTimePicker(state, use24Hour =>
        {
            TimeInputCell Cell(string label, bool hour) => vibrant
                ? TimeCell<DisplayLargeScale>(state, style, label, hour, use24Hour, messages)
                : TimeCell<DisplayMediumScale>(state, style, label, hour, use24Hour, messages);
            return new TimeEntryNumbers(Cell(hourLabel, true), Cell(minuteLabel, false), width, height, vibrant, state);
        }), TimeEntryPeriod(state, options.Colors?.Period, options.Shapes, vibrant, morningLabel, afternoonLabel),
            toggle, state, vibrant, height);
    }

    private static TimeInputCell TimeCell<TScale>(Material3TimePickerState state, TimeInputStyle style, string label, bool hour,
        bool use24Hour, Material3TimeInputMessages messages) where TScale : IUiTypographyMetrics
    {
        var part = hour ? Material3TimePickerSelection.Hour : Material3TimePickerSelection.Minute;
        Func<string> read = hour ? state.GetHourText : state.GetMinuteText;
        Func<bool> valid = hour ? () => state.IsHourInputValid : () => state.IsMinuteInputValid;
        var message = hour ? use24Hour ? messages.Hour24 : messages.Hour12 : messages.Minute;
        var editor = new TimeNumericEditor<TScale>(state, style, label, part, read, valid);
        var selector = new TimeInputSelector<TScale>(label,
            new(() => state.Selection == part, value => { if (value) state.Selection = part; }), style, read, valid);
        return new TimeInputCell(editor, selector, new TimeInputSupport(label, message), style, valid, message, editor.Prepare);
    }

    private sealed class TimeInputCell(UiWidget editor, UiWidget selector, TimeInputSupport supportingText,
        TimeInputStyle style, Func<bool> valid, string message, Action<UiImmediateContext, bool, string?> prepare)
        : UiArrangedChildrenWidget([editor, selector, supportingText])
    {
        private bool _wasSelected, _wasVisible, _announcedError;
        internal bool Selected { get; set; }
        protected override bool CanRetainPreparedArrangement => false;
        protected override bool ShouldRenderChild(int index) => index switch
        {
            0 => Selected,
            1 => !Selected,
            _ => !style.Vibrant || !valid()
        };

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var showSupport = !style.Vibrant || !valid();
            var size = context.ConstrainToLayout(new(style.Width, style.Height + (showSupport ? 39 : 0)));
            var height = MathF.Min(style.Height, size.Y);
            var supportY = MathF.Min(size.Y, height + 7);
            bounds[0] = bounds[1] = new(0, 0, size.X, height);
            bounds[2] = new(0, supportY, size.X, size.Y - supportY);
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var error = !valid();
            var inputBounds = new UiRect(root.X, root.Y, layout[0].Width, layout[0].Height);
            var clip = new UiControlContext(ui).ClipRect;
            var visible = inputBounds.Width > 0 && inputBounds.Height > 0
                && inputBounds.X < clip.X + clip.Width && inputBounds.X + inputBounds.Width > clip.X
                && inputBounds.Y < clip.Y + clip.Height && inputBounds.Y + inputBounds.Height > clip.Y;
            prepare(ui, Selected && visible && (!_wasSelected || !_wasVisible), error ? message : null);
            supportingText.Invalid = error;
            base.RenderArrangedChildren(ui, layout, root);
            if (error && !_announcedError && visible && ui.HostScreenReaderEnabled)
                ui.Announce(message, ui.GetID("time-input-error"));
            _announcedError = error && visible;
            _wasSelected = Selected;
            _wasVisible = visible;
        }
    }

    private sealed class TimeNumericEditor<TScale> : UiInput<UiFluentTextInputBehavior, TimeNumericPresentation<TScale>>
        where TScale : IUiTypographyMetrics
    {
        private readonly Material3TimePickerState _state;
        private readonly Func<bool> _valid;
        private readonly bool _hour;
        private bool _typedDigit, _screenReader;

        internal TimeNumericEditor(Material3TimePickerState state, TimeInputStyle style, string label,
            Material3TimePickerSelection part, Func<string> read, Func<bool> valid)
            : base(label, NumericTimeBinding(state, part, read), 2, style.Width)
        {
            _state = state;
            _valid = valid;
            _hour = part == Material3TimePickerSelection.Hour;
            Options = new(UiInputTextFlags.AutoSelectAll)
            {
                InputRules = new(UiTextInputCharacters.Digits),
                InputTransformation = TransformEdit,
                PublishDisplayText = true,
                ImeOwnsSearchKeys = true,
                PresentationData = style,
                ValidationState = new(() => !_valid(), static _ => { }),
                Submit = SubmitTime
            };
        }

        internal void Prepare(UiImmediateContext ui, bool focus, string? error)
        {
            _screenReader = ui.HostScreenReaderEnabled;
            _typedDigit = false;
            Options = Options with { BeginEditing = focus, ValidationMessage = error };
        }

        private UiTextInputResult? TransformEdit(in UiTextInputChange change)
        {
            var text = change.ProposedText;
            var selection = change.ProposedSelection;
            if (text.Length == 3 && change.OriginalText.Length == 2 && !change.ReplacedRange.HasSelection
                && change.Replacement.Length == 1 && !selection.HasSelection)
            {
                text = selection.End == 2 ? text[1..] : change.Replacement;
                selection = new(1, 1);
            }
            if (text.Length > 2)
                return null;
            _typedDigit = change.Replacement.Length > 0;
            return new(text, selection);
        }

        protected override void OnChanged(string value)
        {
            base.OnChanged(value);
            if (_hour && !_screenReader && _typedDigit && _valid()
                && (value.Length == 2 || !_state.Is24Hour && TryReadTimePart(value, out var hour) && hour is >= 2 and <= 9))
                _state.Selection = Material3TimePickerSelection.Minute;
        }

        private bool SubmitTime()
        {
            if (!_valid())
                return false;
            if (_hour)
                _state.Selection = Material3TimePickerSelection.Minute;
            return true;
        }
    }

    private static UiBinding<string> NumericTimeBinding(Material3TimePickerState state, Material3TimePickerSelection part,
        Func<string> read) => new(read, next =>
    {
        var number = 0;
        if (next.Length > 0 && !TryReadTimePart(next, out number))
            return;
        if (part == Material3TimePickerSelection.Hour)
            state.EditHour(next, number);
        else
            state.EditMinute(next, number);
    });

    private sealed class TimeInputSelector<TScale>(string label, UiBinding<bool> value, TimeInputStyle style, Func<string> read,
        Func<bool> valid) : UiToggle<bool, RadioValue, UiReleaseButtonBehavior, TimeInputSelectorPresentation<TScale>>(label, value)
        where TScale : IUiTypographyMetrics
    {
        internal TimeInputStyle Style { get; } = style;
        internal string Text => read();
        internal bool Invalid => !valid();
    }

    private readonly struct TimeInputSelectorPresentation<TScale> : IUiTogglePresentation where TScale : IUiTypographyMetrics
    {
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.RadioButton;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiRegularTypeface, TScale>();

        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
        {
            var style = ((TimeInputSelector<TScale>)context.PaintOwner!).Style;
            return new(new(style.Width, style.Height), default, default);
        }

        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout with { Size = allocatedSize };

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
        {
            var selector = (TimeInputSelector<TScale>)context.PaintOwner!;
            var face = selector.Style.Surface(context, bounds, focused: false, selector.Invalid, editing: false);
            face.Paint(context, bounds);
            face.PaintBorder(context, bounds);
            if (interaction.FocusVisible)
                face.PaintOutline(context, bounds, context.Theme.ForcedColors?.Highlight ?? Material3Theme.Colors(context.Theme).Primary, 2);
            using var clip = face.ClipContents(context, bounds);
            var digit = selector.Text;
            context.TypographyButtonText(digit, bounds, context.MeasureText(digit), face.Foreground);
        }
    }

    private readonly struct TimeNumericPresentation<TScale> : IUiInputPresentation where TScale : IUiTypographyMetrics
    {
        public static UiControlTypographyScope BeginText(UiControlContext context) => context.BeginTypography<UiRegularTypeface, TScale>();

        public static UiInputLayout Measure(UiControlContext context, string label, float width)
            => new(new(width, 72), default, default, default, context.TypographyLineHeight);

        public static UiInputLayout MeasureContent(UiControlContext context, in UiInputLayout local, UiInputOptions options)
            => Arrange(context, local, options, new(local.Size.X, ((TimeInputStyle)options.PresentationData!).Height));

        public static UiInputLayout Arrange(UiControlContext context, in UiInputLayout local, UiInputOptions options, UiVector2 size)
        {
            var inset = MathF.Min(4, size.X / 2);
            return local with
            {
                Size = size,
                Field = new(0, 0, size.X, size.Y),
                Content = new(inset, MathF.Max(0, (size.Y - local.LineHeight) / 2), size.X - 2 * inset, local.LineHeight),
                CenterText = true
            };
        }

        public static void Paint(UiControlContext context, string label, in UiInputLayout layout, in UiInputEditResult edit)
        {
            var style = (TimeInputStyle)layout.Options.PresentationData!;
            var face = style.Surface(context, layout.Field, edit.Active, layout.Options.Invalid, editing: true);
            face.Paint(context, layout.Field);
            face.PaintBorder(context, layout.Field);
            using var clip = face.ClipContents(context, layout.Field);
            var palette = Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            context.PaintEditableText(layout, edit, new(face.Foreground, forced?.Highlight ?? palette.SecondaryContainer ?? palette.PrimaryContainer,
                forced?.CanvasText ?? palette.Primary) { Typography = true });
        }
    }

    private sealed record TimeInputStyle(Material3TimeInputOptions Options, bool Vibrant, float Width, float Height)
        : IUiInputPresentationData
    {
        internal UiRoundedSurfaceStyle Surface(UiControlContext context, UiRect bounds, bool focused, bool invalid, bool editing)
        {
            var custom = Options.Colors;
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var low = palette.SurfaceContainerLowest ?? palette.SurfaceContainer;
            var fill = invalid ? custom?.ErrorContainer ?? palette.ErrorContainer ?? palette.SurfaceContainer
                : focused ? custom?.FocusedContainer ?? (Vibrant ? low : palette.PrimaryContainer)
                : custom?.Container ?? (Vibrant ? low : palette.SurfaceContainerHighest ?? palette.SurfaceContainer);
            var ink = invalid ? custom?.ErrorContent ?? palette.Error ?? palette.OnSurface
                : focused ? custom?.FocusedContent ?? (Vibrant ? palette.Primary : palette.OnPrimaryContainer)
                : custom?.Content ?? palette.OnSurface;
            var border = invalid ? custom?.ErrorBorder ?? palette.Error
                : focused ? custom?.FocusedBorder ?? (Vibrant ? palette.Primary : palette.Outline)
                : custom?.Border ?? (!Vibrant ? palette.Outline : null);
            var forced = context.Theme.ForcedColors;
            if (forced is { } system)
            {
                fill = system.Canvas;
                ink = context.IsEnabled ? system.CanvasText : system.GrayText;
                border = focused || invalid ? system.Highlight : system.CanvasText;
            }
            var width = border is not null && (editing || invalid || custom?.Border is not null || forced.HasValue)
                ? focused ? 2 : 1 : 0;
            var shape = Options.Shapes?.TimeField;
            var themeShapes = shape is null ? Material3Theme.Shapes(context.Theme) : null;
            var themeShape = Vibrant ? themeShapes?.Large : themeShapes?.Small;
            var size = new UiVector2(bounds.Width, bounds.Height);
            var corners = shape?.Resolve(size, rightToLeft: false) ?? themeShape?.Resolve(size, rightToLeft: false);
            return new(fill, ink, corners.HasValue ? 0 : Vibrant ? 16 : 8, default, default, RoundBottomCorners: true,
                BorderColor: border.GetValueOrDefault(), BorderWidth: width, Corners: corners,
                CutCorners: themeShape?.CutCorners == true);
        }
    }

    private sealed class TimeInputSupport(string label, string error) : UiControlWidget
    {
        internal bool Invalid { get; set; }
        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(new(96, 32));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var ink = context.Theme.ForcedColors?.CanvasText ?? (Invalid
                ? palette.Error ?? palette.OnSurface : palette.OnSurfaceVariant ?? palette.OnSurface);
            using var type = context.BeginTypography<UiRegularTypeface, BodySmallScale>();
            using var clip = context.Clip(bounds);
            if (size.X > 0)
                context.TypographyTextBlock(context.MeasureTextBlock(context.WrapText(Invalid ? error : label, size.X)), bounds, ink);
            ui.FinishLayoutBox(origin, size);
        }
    }
}
