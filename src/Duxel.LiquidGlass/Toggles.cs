using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassTone
{
    Auto, Light, Dark
}
public enum GlassCheckboxShape
{
    Rounded, Circle
}

[UiDslOptions]
public sealed record GlassToggleOptions(string? Description = null, GlassSize Size = GlassSize.Medium,
    UiColor? Color = null, GlassTone Theme = GlassTone.Auto, bool Disabled = false,
    bool LabelFirst = false, float LensScale = 1.55f, float Refraction = 26, float KnobBounce = .3f,
    GlassCheckboxShape Shape = GlassCheckboxShape.Rounded, float Swell = 1.18f,
    bool ReducedMotion = false, string? AccessibleName = null, string? Name = null);

public static partial class Glass
{
    public static UiWidget Switch(string label, UiBinding<bool> value, GlassToggleOptions? options = null) =>
        new ToggleControl(label, value, options ?? new(), true);
    public static UiWidget Checkbox(string label, UiBinding<bool> value, GlassToggleOptions? options = null) =>
        new ToggleControl(label, value, options ?? new(), false);

    private static bool Night(UiControlContext c, GlassTone tone) =>
        tone == GlassTone.Dark || tone == GlassTone.Auto && Dark(c.Theme.WindowBg);
    private static UiColor TrackColor(bool dark) => dark ? new(52, 53, 59) : new(198, 197, 201);
    private static readonly UiColor Accent = new(50, 145, 255);

    private sealed class ToggleControl : GlassWidget
    {
        private readonly string _text;
        private readonly UiBinding<bool> _value;
        private readonly GlassToggleOptions _options;
        private readonly bool _switch;
        private UiAxisDragTracker _drag;
        private bool _sliding, _cancelled, _onAtPress;
        private float _dragPosition;
        private UiSpringMotion _position, _pressure;
        private Queue<(float Position, double Time)>? _trail;
        private bool _pressedBox, _initialized;

        internal ToggleControl(string label, UiBinding<bool> value, GlassToggleOptions options, bool toggleSwitch) :
            base(new(Tint: 0, ReducedMotion: options.ReducedMotion))
        {
            ArgumentNullException.ThrowIfNull(label);
            if (options.Size == GlassSize.ExtraLarge || options.Swell is not (> 0 and <= float.MaxValue)
                || options.KnobBounce is not (>= 0 and < 1) || options.LensScale is not (> 0 and <= float.MaxValue)
                || options.Refraction is not (>= 0 and <= float.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(options));
            if (options.Name is not null)
                ArgumentException.ThrowIfNullOrWhiteSpace(options.Name);
            _text = label;
            _value = value ?? throw new ArgumentNullException(nameof(value));
            _options = options;
            _switch = toggleSwitch;
        }

        private float H => _options.Size switch
        {
            GlassSize.Small => _switch ? 22 : 18,
            GlassSize.Medium => _switch ? 28 : 22,
            _ => _switch ? 36 : 28
        };
        private float W => _switch ? H * 137 / 60 : H;
        protected override float FontSize => 13;

        protected override UiVector2 Measure(UiControlContext c)
        {
            if (_text.Length == 0)
                return new(W, H);
            using var typography = Font(c, 13);
            float width = c.MeasureText(_text).X;
            bool two = _options.Description is { Length: > 0 };
            if (two)
            {
                using var detail = Font(c, 12);
                width = Math.Max(width, c.MeasureText(_options.Description!).X);
            }
            return new(W + 12 + width, Math.Max(H, two ? 38 : 20));
        }

        private static void CheckMark(UiControlContext c, UiRect r, float progress, UiColor ink)
        {
            float side = r.Height;
            UiVector2 Point(float x, float y) => new(r.X + x * side, r.Y + y * side);
            var a = Point(.23f, .52f);
            var join = Point(.42f, .7f);
            var end = Point(.79f, .3f);
            JoinedStroke(c, a, join, end, ink, side * .13f, progress);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            if (_options.Disabled)
                ui.BeginDisabled();
            try
            {
                string inputId = _options.Name is { } field ? PrimaryInputId(field) : InputId;
                var action = _switch
                    ? ui.ProcessPlacedToggle<UiReleaseButtonBehavior>(c, inputId, r, out var id)
                    : ui.ProcessPlacedToggle<UiSpaceButtonBehavior>(c, inputId, r, out id);
                var name = _options.AccessibleName ?? _text;
                if (name.Length == 0)
                    name = _switch ? "Switch" : "Checkbox";
                var box = new UiRect(_options.LabelFirst ? r.X + r.Width - W : r.X, _switch ? r.Y + (r.Height - H) / 2 : r.Y, W, H);
                if (ui.IsMouseClicked(0))
                    _pressedBox = action.Held && Contains(box, ui.GetMousePos());
                if (!action.Held || !_switch && !Contains(box, ui.GetMousePos()))
                    _pressedBox = false;
                bool value = _value.Value;
                bool? change = null;
                float travel = 47 * H / 60;
                if (_switch && _drag.FollowPress(ui, action) is { } drag)
                {
                    switch (drag.Phase)
                    {
                        case UiDragPhase.Started:
                            _cancelled = _sliding = false;
                            _onAtPress = value;
                            _dragPosition = value ? 1 : 0;
                            (_trail ??= new()).Clear();
                            _trail.Enqueue((0, motion.Now));
                            break;
                        case UiDragPhase.Cancelled:
                            _sliding = false;
                            _cancelled = true;
                            break;
                        default:
                            if (drag.Phase == UiDragPhase.Moved)
                            {
                                _trail!.Enqueue((drag.Total, motion.Now));
                                while (_trail.Count > 2 && motion.Now - _trail.Peek().Time > .08)
                                    _trail.Dequeue();
                            }
                            _sliding |= MathF.Abs(drag.Total) >= 3;
                            _dragPosition = Math.Clamp((_onAtPress ? 1 : 0) + drag.Total / travel, 0, 1);
                            if (drag.Phase == UiDragPhase.Released)
                            {
                                if (_sliding)
                                {
                                    var first = _trail!.Peek();
                                    double span = motion.Now - first.Time;
                                    double speed = span is > 0 and <= .16 ? (drag.Total - first.Position) / span : 0;
                                    change = Math.Abs(speed) >= 110 ? speed > 0 : _dragPosition > .5f;
                                }
                                _sliding = false;
                            }
                            break;
                    }
                }
                if (action.Activated && (!_cancelled || !ui.IsMouseReleased(0)))
                    change ??= !value;
                if (change is { } next && value != next && c.IsEnabled)
                {
                    using var activation = ui.BeginControlActivation(inputId, _value);
                    _value.Value = next;
                    value = _value.Value;
                }
                ui.PublishPlacedToggle<UiReleaseButtonBehavior>(id, name, r,
                    _switch ? UiAccessibilityRole.Switch : UiAccessibilityRole.Checkbox, value);

                float alpha = c.IsEnabled ? 1 : .4f;
                bool dark = Night(c, _options.Theme);
                UiColor color = c.Theme.ForcedColors?.Highlight ?? _options.Color ?? Accent;
                UiColor well = _switch ? TrackColor(dark) : dark ? new(255, 255, 255, 15) : new(0, 0, 0, 14);
                float target = _sliding ? _dragPosition : value ? 1 : 0;
                bool moving = _switch && !_sliding && _initialized && MathF.Abs(target - _position.Value) > .08f;
                _initialized = true;
                float p = motion.Spring(ref _position, target, _switch ? _sliding ? 40 : 15 : 18,
                    !_switch || _sliding ? 1 : 1 - _options.KnobBounce);
                float press = Math.Clamp(motion.Spring(ref _pressure, _pressedBox || moving ? 1 : 0, 16, .6f), -.12f, 1.15f);
                float rad = _switch || _options.Shape == GlassCheckboxShape.Circle ? H / 2 : H * .3f;
                c.Frame(box, Opacity(well, alpha), default, rad, 0);
                if (p > 0)
                    c.Frame(box, Opacity(color, Math.Min(1, p) * alpha), default, rad, 0);
                if (_switch)
                {
                    float k = H / 60, scale = 1 + press * (_options.LensScale - 1);
                    var lens = Move(Center(box, 81 * k * scale, 51 * k * scale), (p - .5f) * travel, 0);
                    if (press < .001f || c.Theme.ForcedColors.HasValue)
                        c.Frame(lens, Opacity(c.Theme.ForcedColors?.HighlightText ?? White, alpha), default, lens.Height / 2, 0);
                    else
                    {
                        float opticalScale = 51 * _options.LensScale / 120;
                        Draw(c, lens, Style, press, alpha, restHeight: 120 * k, radius: Math.Max(0, lens.Height / 2 - k),
                            color: White, tint: 1 - MathF.Min(press, 1),
                            thumb: new(51, opticalScale, _options.Refraction, 6 * opticalScale));
                    }
                }
                else
                {
                    if (p > .02f)
                        CheckMark(c, box, p, Opacity(c.Theme.ForcedColors?.HighlightText ?? White, alpha * p));
                    float scale = 1.2f * (1 + press * (_options.Swell - 1));
                    if (c.Theme.ForcedColors is null)
                        Draw(c, Center(box, H * scale, H * scale), Style, press, alpha, restHeight: H * 1.2f, radius: rad * scale,
                            thumb: new(120, _options.Swell, 37 * _options.Swell, 37 * .55f * _options.Swell));
                }
                Focus(c, box, action.FocusVisible, rad);
                if (_text.Length > 0)
                {
                    const float gap = 12;
                    float width = r.Width - W - gap, x = _options.LabelFirst ? r.X : r.X + W + gap;
                    float cy = Mid(r).Y;
                    var ink = c.Theme.ForcedColors?.HighlightText ?? (dark ? White : new UiColor(23, 23, 23));
                    bool two = _options.Description is { Length: > 0 };
                    using (Font(c, 13))
                        Label(c, _text, new(x, cy - (two ? 18 : 9), width, 18), ink, GlassAlignment.Start);
                    if (two)
                    {
                        using var detail = Font(c, 12);
                        Label(c, _options.Description!, new(x, cy, width, 18), c.Theme.ForcedColors?.HighlightText ?? new UiColor(115, 115, 115), GlassAlignment.Start);
                    }
                }
            }
            finally { if (_options.Disabled) ui.EndDisabled(); }
        }
    }
}
