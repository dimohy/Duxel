using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget ScrollField(string label, UiBinding<int> value, int minimum, int maximum, bool wrap = false,
        float width = 84, int visibleRows = 3)
    {
        if (visibleRows is < 3 or > 15 || visibleRows % 2 == 0)
            throw new ArgumentOutOfRangeException(nameof(visibleRows));
        const int pitch = 52;
        var height = 120 + (visibleRows - 3) * pitch;
        return Dux.WheelPicker(value, new UiIntegerWheelSequence(minimum, maximum, wrap: wrap),
            new UiWheelOptions(label, width, RowHeight: pitch, VisibleRows: visibleRows)
            {
                Presentation = new MaterialWheelPresentation(null, null, height)
            });
    }

    public static UiWidget ScrollField(string label, Material3ScrollFieldState state, Material3ScrollFieldOptions? options = null)
        => CreateScrollField(label, state, options, null, null);

    public static UiWidget ScrollField(string label, Material3ScrollFieldState state, Material3ScrollFieldOptions? options,
        Func<int, string> itemAccessibleName)
    {
        ArgumentNullException.ThrowIfNull(itemAccessibleName);
        return CreateScrollField(label, state, options, itemAccessibleName, null);
    }

    public static UiWidget ScrollField(string label, Material3ScrollFieldItems items, Material3ScrollFieldState state,
        Material3ScrollFieldOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return CreateScrollField(label, state, options, items.AccessibilityDescription, items);
    }

    private static UiWidget CreateScrollField(string label, Material3ScrollFieldState state, Material3ScrollFieldOptions? options,
        Func<int, string>? itemAccessibleName, Material3ScrollFieldItems? items)
    {
        ArgumentNullException.ThrowIfNull(state);
        options ??= new();
        options.Validate();
        return new StatefulScrollField(label, state, options, items) { ItemAccessibleName = itemAccessibleName };
    }

    private sealed class StatefulScrollField : UiWheelPicker<int>
    {
        private const float Pitch = 52;
        private readonly Material3ScrollFieldState _state;
        private readonly bool _enabled;
        private readonly Material3ScrollFieldItems? _items;
        private readonly Dictionary<string, RealizedItem>? _realized;
        private int _generation;

        private sealed class RealizedItem(Material3ScrollFieldItem item, UiWidget content)
        {
            internal Material3ScrollFieldItem Item { get; } = item;
            internal UiWidget Content { get; } = content;
            internal int Generation { get; set; }
        }

        internal StatefulScrollField(string label, Material3ScrollFieldState state, Material3ScrollFieldOptions options,
            Material3ScrollFieldItems? items)
            : base(state.Value, new UiIntegerWheelSequence(0, state.ItemCount - 1, wrap: options.Wrap),
                new(label, options.Width, RowHeight: Pitch, VisibleRows: VisibleRows(options.Height))
                {
                    Presentation = new MaterialWheelPresentation(options.Colors, null, options.Height)
                })
        {
            _state = state;
            _enabled = options.Enabled;
            _items = items;
            if (items is not null)
                _realized = new(StringComparer.Ordinal);
            state.Attach(RequestRebuild);
            if (options.InteractionSource is { } source)
                TrackInteractions(source);
        }

        private static int VisibleRows(float height)
            => 2 * (int)Math.Clamp(MathF.Ceiling(height / (2 * Pitch) - .5f), 1, 7) + 1;

        protected override void RenderControl(UiImmediateContext ui)
        {
            _generation++;
            var previous = _state.SelectedOption;
            if (_state.TakeRequest() is { } request)
                Paging.RequestPosition(request.Value, request.Animate);
            if (!_enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try { base.RenderControl(ui); }
            finally { if (!_enabled) ui.PopItemFlag(); }
            if (_realized is not null)
                foreach (var entry in _realized)
                    if (entry.Value.Generation != _generation)
                    {
                        ReleaseOwnedChild(entry.Key, entry.Value.Content);
                        _realized.Remove(entry.Key);
                    }
            _state.Observe(previous, Paging.TargetValue(Pitch), Paging.IsScrolling);
        }

        private protected override bool RenderWheelItem(UiControlContext context, int value, string key, UiRect row,
            UiRect viewport, bool selected)
        {
            if (_items is null || _realized is null)
                return false;
            if (!_realized.TryGetValue(key, out var realized))
            {
                var item = new Material3ScrollFieldItem(value, selected, context.IsEnabled);
                var content = _items.Create(item)
                    ?? throw new InvalidOperationException("The scroll field item factory returned no content.");
                OwnChild(key, content);
                realized = new(item, content);
                _realized.Add(key, realized);
            }
            realized.Item.Update(selected, context.IsEnabled);
            realized.Generation = _generation;
            var ui = context.Immediate;
            var size = realized.Content.MeasureConstrained(ui, new UiBoxConstraints(0, row.Width, 0, float.PositiveInfinity));
            var bounds = new UiRect(row.X + (row.Width - size.X) * .5f, row.Y + (row.Height - size.Y) * .5f,
                size.X, size.Y);
            ui.RenderLayoutDecoration(realized.Content, bounds, paintClip: viewport);
            return true;
        }

        private protected override void ReleaseOwnedResources()
        {
            _state.Detach();
            _realized?.Clear();
            base.ReleaseOwnedResources();
        }
    }

    public static UiWidget TimeScroll(UiBinding<TimeOnly> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => TimeScroll(MinutesBinding(value), use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    /// <summary>The bound value is minutes since midnight, from 0 to 1439.</summary>
    public static UiWidget TimeScroll(UiBinding<int> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => CreateTimeScroll(value, use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    public static UiWidget TimeScroll(Material3TimePickerState state,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM",
        UiWidget? toggle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        UiWidget picker = new StatefulTimePicker(state, use24Hour => CreateTimeScroll(state.MinutesSinceMidnight, use24Hour,
            hourLabel, minuteLabel, morningLabel, afternoonLabel, state));
        return WithTimeModeToggle(picker, toggle);
    }

    private static UiWidget CreateTimeScroll(UiBinding<int> value, bool use24Hour, string hourLabel, string minuteLabel,
        string morningLabel, string afternoonLabel, Material3TimePickerState? state = null)
    {
        var (hours, minutes, period) = TimeParts(value, use24Hour, state);
        return TimeRow(ScrollField(hourLabel, hours, use24Hour ? 0 : 1, use24Hour ? 23 : 12, wrap: true),
            ScrollField(minuteLabel, minutes, 0, 59, wrap: true),
            use24Hour ? null : PeriodButtons(period, morningLabel, afternoonLabel));
    }

    public static UiWidget TimeInput(UiBinding<TimeOnly> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => TimeInput(MinutesBinding(value), use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    /// <summary>Text entry edits the hour and minute parts of the bound minutes since midnight.</summary>
    public static UiWidget TimeInput(UiBinding<int> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
    {
        var (hours, minutes, period) = TimeParts(value, use24Hour);
        return TimeRow(CreateTimeField(hourLabel, hours, use24Hour ? 0 : 1, use24Hour ? 23 : 12),
            CreateTimeField(minuteLabel, minutes, 0, 59),
            use24Hour ? null : PeriodButtons(period, morningLabel, afternoonLabel));
    }

    public static UiWidget TimeInput(Material3TimePickerState state,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM",
        UiWidget? toggle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        UiWidget picker = new StatefulTimePicker(state, use24Hour =>
        {
            var (_, _, period) = TimeParts(state.MinutesSinceMidnight, use24Hour, state);
            return TimeRow(
                CreateStateTimeField(hourLabel, state.GetHourText, state.EditHour, () => state.IsHourInputValid),
                CreateStateTimeField(minuteLabel, state.GetMinuteText, state.EditMinute, () => state.IsMinuteInputValid),
                use24Hour ? null : PeriodButtons(period, morningLabel, afternoonLabel));
        });
        return WithTimeModeToggle(picker, toggle);
    }

    private static UiWidget WithTimeModeToggle(UiWidget picker, UiWidget? toggle)
        => toggle is null ? picker : Dux.Row(new UiFlexOptions(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            picker, toggle);

    private sealed class StatefulTimePicker(Material3TimePickerState state, Func<bool, UiWidget> create) : UiWidget
    {
        protected override IUiView Build(UiBuildContext context)
        {
            var use24Hour = context.Watch(state.Values).Is24Hour;
            return context.Child(use24Hour ? "24-hour" : "12-hour", () => create(use24Hour));
        }
    }

    private static UiBinding<int> MinutesBinding(UiBinding<TimeOnly> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(() => value.Value.Hour * 60 + value.Value.Minute,
            minutes => value.Value = new(minutes / 60, minutes % 60));
    }

    private static (UiBinding<int> Hour, UiBinding<int> Minute, UiBinding<bool> Afternoon) TimeParts(UiBinding<int> value,
        bool use24Hour, Material3TimePickerState? state = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        int Read()
        {
            var current = value.Value;
            if ((uint)current >= 1440)
                throw new ArgumentOutOfRangeException(nameof(value), "Time must be between 0 and 1439 minutes from midnight.");
            return current;
        }
        void SetHour(int hour)
        {
            if (state is null)
                value.Value = hour * 60 + Read() % 60;
            else
                state.Hour = hour;
        }

        void SetMinute(int minute)
        {
            if (state is null)
                value.Value = Read() / 60 * 60 + minute;
            else
                state.Minute = minute;
        }

        var hour = new UiBinding<int>(() =>
        {
            var current = Read() / 60;
            return use24Hour ? current : (current + 11) % 12 + 1;
        }, part =>
        {
            SetHour(use24Hour ? part : part % 12 + Read() / 720 * 12);
        });
        var minute = new UiBinding<int>(() => Read() % 60, SetMinute);
        var afternoon = new UiBinding<bool>(() => Read() >= 720, part => SetHour(Read() / 60 % 12 + (part ? 12 : 0)));
        return (hour, minute, afternoon);
    }

    private static UiWidget PeriodButtons(UiBinding<bool> period, string morningLabel, string afternoonLabel)
        => SingleChoiceSegmentedButtonRow(morningLabel + " / " + afternoonLabel,
            new UiBinding<int>(() => period.Value ? 1 : 0, value => period.Value = value == 1),
            [morningLabel, afternoonLabel], width: 116, reducedMotion: true);

    private static UiWidget TimeRow(UiWidget hours, UiWidget minutes, UiWidget? period)
    {
        var options = new UiFlexOptions(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center);
        var separator = Text(":", Material3TextStyle.HeadlineMedium);
        return period is null ? Dux.Row(options, hours, separator, minutes)
            : Dux.Row(options, hours, separator, minutes, period);
    }

    private static UiWidget CreateTimeField(string label, UiBinding<int> part, int minimum, int maximum)
    {
        int? lastTime = null;
        var draft = "";
        UiInput<UiFluentTextInputBehavior, TextFieldPresentation<OutlinedField>> field = null!;
        var text = new UiBinding<string>(() =>
        {
            var current = part.Value;
            if (current != lastTime)
            {
                lastTime = current;
                draft = current.ToString("D2", CultureInfo.InvariantCulture);
            }
            return draft;
        }, next =>
        {
            draft = next;
            var valid = TryReadTimePart(next, out var number) && number >= minimum && number <= maximum;
            if (valid)
            {
                part.Value = number;
                lastTime = part.Value;
            }
            field.Options = field.Options with { Invalid = !valid && next.Length > 0 };
        });
        field = CreateEditableField<OutlinedField>(label, text, 2, 96, null, false, false, false, new(DefaultFieldOptions));
        return field;
    }

    private static UiWidget CreateStateTimeField(string label, Func<string> read, Action<string, int> edit, Func<bool> isValid)
    {
        var text = new UiBinding<string>(read, next =>
        {
            if (next.Length == 0)
                edit(next, 0);
            else if (TryReadTimePart(next, out var value))
                edit(next, value);
        });
        var options = DefaultFieldOptions with
        {
            InputRules = new(UiTextInputCharacters.Digits),
            InvalidState = new(() => !isValid(), static _ => { })
        };
        return CreateEditableField<OutlinedField>(label, text, 2, 96, null, false, false, false, new(options));
    }

    private static bool TryReadTimePart(string text, out int number)
    {
        number = 0;
        if (text.Length is 0 or > 2)
            return false;
        foreach (var character in text)
        {
            var digit = CharUnicodeInfo.GetDecimalDigitValue(character);
            if (digit < 0)
                return false;
            number = number * 10 + digit;
        }
        return true;
    }

}
