using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget TimeScroll(Material3TimePickerState state, Material3TimeScrollOptions options,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM",
        UiWidget? toggle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        var uncontained = toggle is not null;
        var height = uncontained ? 136 : 120;
        const int width = 100;
        var colors = options.Colors is { } palette
            ? new Material3ScrollFieldColors(palette.Container, palette.Content, palette.SelectedContent,
                palette.DisabledContainer, palette.DisabledContent, palette.DisabledSelectedContent)
            : null;
        return new TimeEntryLayout(new StatefulTimePicker(state, use24Hour =>
        {
            var (hours, minutes, _) = TimeParts(state.MinutesSinceMidnight, use24Hour, state);
            UiWidget Wheel(string label, UiBinding<int> part, int low, int high)
            {
                var sequence = new UiIntegerWheelSequence(low, high, wrap: true);
                var descriptions = new string[high - low + 1];
                return new UiWheelPicker<int>(part, sequence,
                    new(label, width, RowHeight: uncontained ? 60 : 52, VisibleRows: 3)
                    {
                        Presentation = new MaterialWheelPresentation(colors, options.Shapes?.TimeField, height)
                    })
                {
                    ItemAccessibleDescription = value => descriptions[value - low] ??= label + " " + sequence.Format(value)
                };
            }

            return new TimeEntryNumbers(Wheel(hourLabel, hours, use24Hour ? 0 : 1, use24Hour ? 23 : 12),
                Wheel(minuteLabel, minutes, 0, 59), width, height, vibrant: true);
        }), TimeEntryPeriod(state, options.Colors?.Period, options.Shapes, true, morningLabel, afternoonLabel),
            toggle, state, vibrant: true, height);
    }

    private sealed class MaterialWheelPresentation(Material3ScrollFieldColors? colors, Material3SurfaceCorners? corners,
        float height) : IUiWheelPresentation
    {
        private static readonly UiSpringCurve GestureSnap = new(1, 400);
        private static readonly UiSpringCurve ScrollToPage = new(1, 1500);
        private readonly Dictionary<string, ItemMotion> _items = new(StringComparer.Ordinal);
        private MaterialRipple? _indication;
        private int _lastFrame = -1;

        private struct ItemMotion
        {
            internal int Frame;
            internal MaterialEffectsSpring Selection;
            internal MaterialColorTransition? Ink;
        }

        public float Height => height;

        public float SettleTarget(float offset, float velocity, float stride)
        {
            // The default pager is limited to one page, so its decay approach distance is zero.
            // Slow releases take the closest center. Fast releases take the next bound in their direction.
            if (MathF.Abs(velocity) < 400 || offset == 0 || Math.Sign(offset) != Math.Sign(velocity))
                return 0;
            return MathF.CopySign(stride, offset);
        }

        public (double Position, double Velocity) SampleSpring(double difference, double velocity, double time, bool afterDrag)
            => (afterDrag ? GestureSnap : ScrollToPage).Sample(difference, velocity, time);

        public void PaintIndication(UiControlContext context, UiRect bounds, UiRoundedSurfaceStyle surface,
            UiButtonInteraction interaction, UiInteraction external, bool dragged)
        {
            if (dragged)
                external |= UiInteraction.Drag;
            MaterialRipple.Paint(ref _indication, context, bounds, surface, Material3Theme.Colors(context.Theme).OnSurface,
                interaction, external, context.IsEnabled, useFocusRing: true);
        }

        public UiRoundedSurfaceStyle Surface(UiControlContext context, UiRect bounds)
        {
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var fill = forced?.Canvas ?? (context.IsEnabled
                ? colors?.Container ?? palette.SurfaceContainerLowest ?? palette.SurfaceContainer
                : colors?.DisabledContainer ?? Material3Theme.WithOpacity(palette.SurfaceContainerLowest ?? palette.SurfaceContainer, .38f));
            var radii = corners?.Resolve(new(bounds.Width, bounds.Height), context.RightToLeft);
            return new(fill, default, radii.HasValue ? 0 : 16, default, default, RoundBottomCorners: true,
                BorderColor: forced?.CanvasText ?? default, BorderWidth: forced.HasValue ? 1 : 0, Corners: radii);
        }

        public void PaintItem(UiControlContext context, UiRect bounds, string key, string label, bool selected)
        {
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var disabled = forced?.GrayText ?? Material3Theme.WithOpacity(palette.OnSurface, .38f);
            var inactive = context.IsEnabled
                ? forced?.CanvasText ?? colors?.Content ?? palette.Outline
                : forced?.GrayText ?? colors?.DisabledContent ?? disabled;
            var active = context.IsEnabled
                ? forced?.CanvasText ?? colors?.SelectedContent ?? palette.OnSurface
                : forced?.GrayText ?? colors?.DisabledSelectedContent ?? disabled;
            var selection = SampleSelection(context.Immediate, key, selected, inactive, active, out var ink);
            using var type = BeginItemTypography(context, selection);
            // Center the full line box on the snap row. The wheel viewport clips the moving labels.
            var lineHeight = MathF.Max(bounds.Height, type.LineHeight);
            var textBounds = bounds with { Y = bounds.Y + (bounds.Height - lineHeight) / 2, Height = lineHeight };
            context.TypographyButtonText(label, textBounds, context.MeasureText(label), ink);
        }

        private float SampleSelection(UiImmediateContext ui, string key, bool selected, UiColor inactive, UiColor active,
            out UiColor ink)
        {
            var frame = ui.GetFrameCount();
            if (frame != _lastFrame)
            {
                foreach (var item in _items)
                    if (item.Value.Frame < frame - 1 || item.Value.Frame > frame)
                        _items.Remove(item.Key);
                _lastFrame = frame;
            }
            _items.TryGetValue(key, out var record);
            var now = ui.GetTime();
            var reducedMotion = ui.HostPrefersReducedMotion;
            var theme = ui.GetStyle();
            var selection = Math.Clamp(record.Selection.Advance(now, selected ? 1 : 0, reducedMotion,
                Material3Theme.Spring(theme, Material3SpringRole.FastSpatial), .003, .08), 0, 1);
            var target = selected ? active : inactive;
            var color = record.Ink ?? new MaterialColorTransition(target, now);
            ink = color.Advance(now, target, Material3Theme.Spring(theme, Material3SpringRole.FastEffects),
                reducedMotion || theme.ForcedColors.HasValue);
            record.Ink = color;
            record.Frame = frame;
            _items[key] = record;
            if (!record.Selection.Settled || !color.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return selection;
        }

        private static UiControlTypographyScope BeginItemTypography(UiControlContext context, float selection)
        {
            if (selection <= 0)
                return context.BeginTypography<UiRegularTypeface, DisplayMediumScale>();
            if (selection >= 1)
                return context.BeginTypography<UiMediumTypeface, DisplayLargeEmphasizedScale>();
            var rest = ToTextDefaults(context.Theme, Material3TextStyle.DisplayMedium);
            var active = ToTextDefaults(context.Theme, Material3TextStyle.DisplayLargeEmphasized);
            var style = (selection < .5f ? rest : active) with
            {
                FontSize = float.Lerp(rest.FontSize!.Value, active.FontSize!.Value, selection),
                LineHeight = float.Lerp(rest.LineHeight!.Value, active.LineHeight!.Value, selection),
                LetterSpacing = float.Lerp(rest.LetterSpacing!.Value, active.LetterSpacing!.Value, selection)
            };
            return context.Immediate.BeginDefaultTypography(style, hasText: true);
        }
    }
}
