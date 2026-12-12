using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3CheckboxStroke DefaultCheckmarkStroke = new();

    private static Material3CheckboxOptions ValidateCheckboxOptions(Material3CheckboxOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!ValidSurfaceDimension(options.MarkWidth))
            throw new ArgumentOutOfRangeException(nameof(options.MarkWidth));
        if (!ValidSurfaceDimension(options.OutlineWidth))
            throw new ArgumentOutOfRangeException(nameof(options.OutlineWidth));
        CheckboxStrokePath.Validate(options.MarkStroke);
        CheckboxStrokePath.Validate(options.OutlineStroke);
        return options;
    }

    private sealed class CheckboxWidget<TValue, TValuePolicy>(string label, UiBinding<TValue> value, Material3CheckboxOptions options)
        : SelectionToggle<TValue, TValuePolicy, CheckPresentation<TValue, TValuePolicy>>(label, value, options.Interaction)
        where TValuePolicy : IUiToggleValue<TValue>
    {
        internal readonly Material3CheckboxOptions Appearance = options;
        internal float FaceSize => Appearance.ModernStyle ? 18 : 20;
        private MaterialColorTransition? _fill, _border, _mark;
        private readonly CheckboxStrokePath _markPath = new(options.MarkStroke ?? DefaultCheckmarkStroke);
        private readonly CheckboxStrokePath? _outlinePath = options.OutlineStroke is { } stroke ? new(stroke) : null;
        private (UiVector2 Join, UiVector2 End, float Width, bool HasJoin) _markKey;
        private CheckboxStrokePath.Geometry _markGeometry;
        private float _outlineWidth = -1;
        private CheckboxStrokePath.Geometry _outlineGeometry;
        private CheckboxMarkMotion _draw, _morph;
        private bool? _lastValue;
        private bool _initialized;

        internal void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction input, bool? value)
        {
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var indicator = Indicator(context, bounds, layout);
            var selected = value != false;
            var external = Feedback.Update(context, input);
            var (fill, border, mark) = Colors(context, in palette, value);
            var snap = SnapSelection(context);
            var colorSnap = snap || !context.IsEnabled;
            var role = value == false ? Material3SpringRole.FastEffects : Material3SpringRole.DefaultEffects;
            fill = AnimateSelectionColor(ref _fill, context, fill, colorSnap, role);
            border = AnimateSelectionColor(ref _border, context, border, colorSnap, role);
            mark = AnimateSelectionColor(ref _mark, context, mark, snap, role);
            var (draw, mixed) = SampleMark(context, value, snap);
            var width = Width(Appearance.OutlineStroke, Appearance.OutlineWidth, context.Immediate.ContentScale, FaceSize / 2);
            PaintBox(context, indicator, fill, border, width);
            var markWidth = Width(Appearance.MarkStroke, Appearance.MarkWidth, context.Immediate.ContentScale, FaceSize);
            if (draw > 0 && markWidth > 0 && mark != default && context.IsPresentationPass)
                PaintMark(context, indicator, mark, draw, mixed, markWidth);
            var rippleInk = selected ? palette.Primary : palette.OnSurface;
            Feedback.Paint(context, indicator, indicator.Height / 4, SelectionCenter(indicator), rippleInk, input, external);
            PaintSelectionLabel(context, text, textSize, bounds, layout, in palette);
        }

        private (UiColor Fill, UiColor Border, UiColor Mark) Colors(UiControlContext context,
            in Material3ColorScheme palette, bool? value)
        {
            var selected = value != false;
            if (context.Theme.ForcedColors is { } forced)
            {
                var edge = !context.IsEnabled ? forced.GrayText : selected ? forced.Highlight : forced.CanvasText;
                return (selected ? edge : default, edge, selected ? forced.HighlightText : default);
            }
            var custom = Appearance.Colors;
            var enabled = context.IsEnabled;
            var state = enabled ? selected ? custom?.Checked : custom?.Unchecked : value switch
            {
                true => custom?.DisabledChecked,
                false => custom?.DisabledUnchecked,
                null => custom?.DisabledMixed,
            };
            var disabledInk = Material3Theme.WithOpacity(palette.OnSurface, .38f);
            var checkedFill = enabled ? palette.Primary : disabledInk;
            var fill = state?.Fill ?? (selected ? checkedFill : default);
            var border = state?.Border ?? (selected ? checkedFill : enabled ? palette.OnSurfaceVariant ?? palette.OnSurface : disabledInk);
            var mark = state?.Mark ?? (selected ? !enabled && Appearance.ModernStyle ? palette.Surface : palette.OnPrimary : default);
            return (fill, border, mark);
        }

        private (float Draw, float Mixed) SampleMark(UiControlContext context, bool? value, bool snap)
        {
            var mixed = value.HasValue ? 0f : 1f;
            if (!context.IsPresentationPass)
                return (value == false ? 0 : 1, mixed);
            var ui = context.Immediate;
            var changed = _lastValue != value;
            var hold = value == false;
            var morphSnap = _lastValue == false && !hold;
            var spring = Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultSpatial);
            snap |= !_initialized;
            var progress = _draw.Advance(ui, hold ? 0 : 1, changed, snap, hold ? CheckboxMarkTransition.DelayedSnap :
                CheckboxMarkTransition.Spring, spring);
            var center = _morph.Advance(ui, mixed, changed, snap, hold ? CheckboxMarkTransition.DelayedSnap :
                morphSnap ? CheckboxMarkTransition.Snap : CheckboxMarkTransition.Spring, spring);
            _initialized = true;
            _lastValue = value;
            return (Math.Clamp(progress, 0, 1), Math.Clamp(center, 0, 1));
        }

        private enum CheckboxMarkTransition { Spring, Snap, DelayedSnap }

        private struct CheckboxMarkMotion
        {
            private UiFloatSpringAnimation _spring;
            private CheckboxMarkTransition _transition;
            private double _snapAt;
            private bool _interruptedSnap;

            internal float Advance(UiImmediateContext ui, float target, bool changed, bool snap,
                CheckboxMarkTransition transition, Material3SpringSpec spring)
            {
                var now = ui.GetTime();
                if (snap)
                {
                    _transition = CheckboxMarkTransition.Snap;
                    _snapAt = 0;
                    _interruptedSnap = false;
                    _spring.Reset(target, now);
                    return target;
                }

                if (_snapAt > 0 && now >= _snapAt)
                {
                    _spring.Reset(0, _snapAt);
                    _snapAt = 0;
                }

                if (changed)
                {
                    // An interrupted Compose snap uses Spring() and keeps the current velocity.
                    _interruptedSnap = transition != CheckboxMarkTransition.Spring &&
                        (now < _snapAt || _spring.IsRunningAt(now));
                    _transition = _interruptedSnap ? CheckboxMarkTransition.Spring : transition;
                    _snapAt = _transition == CheckboxMarkTransition.DelayedSnap ? now + .1 : 0;
                }

                if (now < _snapAt)
                {
                    ui.RequestFrameAt(_snapAt);
                    return _spring.Sample(now);
                }

                var value = _spring.Advance(now, target, _transition != CheckboxMarkTransition.Spring,
                    _interruptedSnap ? new Material3SpringSpec(1, 1500) : spring);
                if (_spring.IsRunning)
                    ui.RequestFrameAt(now + 1d / 60);
                return value;
            }
        }

        private static float Width(Material3CheckboxStroke? stroke, float legacy, float scale, float limit)
            => MathF.Min(limit, stroke?.Width switch
            {
                0 => 1 / scale,
                { } custom => custom,
                null => legacy == 2 ? MathF.Floor(legacy * scale) / scale : legacy,
            });

        private void PaintBox(UiControlContext context, UiRect indicator, UiColor fill, UiColor border, float width)
        {
            if (_outlinePath is null || fill == border || width <= 0)
            {
                context.Frame(indicator, fill, border, 2, fill == border ? 0 : width);
                return;
            }
            if (fill != default)
            {
                var inset = new UiRect(indicator.X + width, indicator.Y + width,
                    indicator.Width - width * 2, indicator.Height - width * 2);
                context.Frame(inset, fill, default, MathF.Max(0, 2 - width), 0);
            }
            if (!context.IsPresentationPass || border == default)
                return;
            if (_outlineWidth != width)
            {
                var side = FaceSize - width;
                var radius = MathF.Max(0, 2 - width / 2);
                var points = UiPopupCaretOutline.RoundedContour(new(side, side), new(radius, radius, radius, radius));
                _outlineGeometry = _outlinePath.Build(points, width, closed: true, rounded: radius > 0);
                _outlineWidth = width;
            }
            _outlineGeometry.Paint(context, indicator with { X = indicator.X + width / 2, Y = indicator.Y + width / 2 }, border);
        }

        private void PaintMark(UiControlContext context, UiRect indicator, UiColor color, float draw, float mixed, float width)
        {
            var modern = Appearance.ModernStyle;
            var left = At(modern ? .25f : .2f, .5f);
            var join = At(float.Lerp(.4f, .5f, mixed), float.Lerp(modern ? .65f : .7f, .5f, mixed));
            var right = At(modern ? .75f : .8f, float.Lerp(.3f, .5f, mixed));
            var firstLength = float.Hypot(join.X - left.X, join.Y - left.Y);
            var secondLength = float.Hypot(right.X - join.X, right.Y - join.Y);
            var length = draw * (firstLength + secondLength);
            var hasJoin = length > firstLength;
            var end = hasJoin ? Along(join, right, (length - firstLength) / secondLength) : Along(left, join, length / firstLength);
            var key = (join, end, width, hasJoin);
            if (_markKey != key)
            {
                _markGeometry = _markPath.Build(hasJoin ? [left, join, end] : [left, end], width, closed: false);
                _markKey = key;
            }
            _markGeometry.Paint(context, indicator, color);

            UiVector2 At(float x, float y) => new(x * indicator.Width, y * indicator.Height);
            static UiVector2 Along(UiVector2 a, UiVector2 b, float t) => new(float.Lerp(a.X, b.X, t), float.Lerp(a.Y, b.Y, t));
        }
    }

    private readonly struct CheckPresentation<TValue, TValuePolicy> : IUiTogglePresentation
        where TValuePolicy : IUiToggleValue<TValue>
    {
        public static bool CanRetainMeasurement => true;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
        {
            var owner = (CheckboxWidget<TValue, TValuePolicy>)context.PaintOwner!;
            return MeasureIndicator(context, textSize, hasLabel, owner.FaceSize, owner.FaceSize, owner.Feedback.Options.ReadOnly);
        }
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout.CenterContent(allocatedSize);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => ((CheckboxWidget<TValue, TValuePolicy>)context.PaintOwner!).Paint(context, text, textSize, bounds, layout, interaction, value);
    }
}
