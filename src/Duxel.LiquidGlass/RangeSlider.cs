using System.Globalization;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassRangeOptions(float Minimum = 0, float Maximum = 100, float Step = 1,
    float Width = 384, GlassSize Size = GlassSize.Medium, bool ShowValue = true, [UiDslIgnore] UiMenuIcon StartIcon = default,
    [UiDslIgnore] UiMenuIcon EndIcon = default, UiColor? Color = null, GlassTone Theme = GlassTone.Auto, float RestFrost = 1,
    float LensScale = 1, float Refraction = 37, float Dispersion = .12f, float RimIntensity = .55f,
    float Magnification = 0, float MotionStretch = 3, float MotionSmoothing = 30, float PressSpeed = 16,
    float PressBounce = .4f, bool ReducedMotion = false, bool Disabled = false, string? AccessibleName = null,
    string? Name = null);

public static partial class Glass
{
    public static UiWidget RangeSlider(string label, UiBinding<float> value, GlassRangeOptions? options = null) =>
        new RangeControl(label, value, options ?? new());

    private sealed class RangeControl : GlassWidget
    {
        private readonly string _label;
        private readonly UiBinding<float> _value;
        private readonly GlassRangeOptions _options;
        private readonly UiSliderOptions _range;
        private UiSpringMotion _fill, _press;
        private float _stretch;
        private double _sample;
        private bool _moved;
        private UiAxisDragTracker _drag;
        private float _start, _before;
        private DigitRoll _counter;

        internal RangeControl(string label, UiBinding<float> value, GlassRangeOptions options)
            : base(new(Tint: 0, Color: White, Magnify: options.Magnification, Dispersion: options.Dispersion,
                Refraction: options.Refraction / 37, ReducedMotion: options.ReducedMotion)
            {
                RimLight = options.RimIntensity / .55f
            })
        {
            _label = label ?? throw new ArgumentNullException(nameof(label));
            _value = value ?? throw new ArgumentNullException(nameof(value));
            if (options.Name is not null)
                ArgumentException.ThrowIfNullOrWhiteSpace(options.Name);
            _options = options;
            _range = new UiSliderOptions(options.Minimum, options.Maximum, options.Step)
            {
                Stepping = UiSliderStepping.IncludeEndpoints
            }.Validate();
            if (options.LensScale is not (>= 68f / 120 and <= 1) || options.RestFrost is not (>= 0 and <= 1)
                || options.PressBounce is not (>= 0 and < 1) || options.PressSpeed is not (> 0 and <= float.MaxValue)
                || options.MotionStretch is not (>= 0 and <= float.MaxValue) || options.MotionSmoothing is not (> 0 and <= float.MaxValue)
                || options.Width is not (> 0 and <= float.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(options));
        }
        private float H => _options.Size switch { GlassSize.Small => 8, GlassSize.Medium => 12, GlassSize.Large => 18, _ => 26 };
        private float Header => _options.ShowValue || _label.Length > 0 ? 26 : 0;
        protected override float FontSize => 13;
        protected override UiVector2 Measure(UiControlContext c) => new(_options.Width, Header + H * 68 / 32 + 8);

        private (float Center, float Half) Placement(float fraction, float pressure, float width, float unit)
        {
            float pc = Math.Clamp(pressure, 0, 1);
            float half = (66 + (122.5f * _options.LensScale - 66) * Math.Clamp(pressure, -.12f, 1.15f)) * unit;
            float inset = Math.Min(width / 2, half * (1 - .44f * pc));
            return (Math.Clamp(fraction * width - 22 * _options.LensScale * unit * pc, inset, width - inset), half);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            float icon = Math.Max(14, H + 4);
            float start = _options.StartIcon.IsEmpty ? 0 : icon + 16;
            float end = _options.EndIcon.IsEmpty ? 0 : icon + 16;
            float width = r.Width - start - end;
            if (width <= 0)
                return;
            float h = H, unit = MathF.Min(h / 32, width / 132);
            var area = new UiRect(r.X + start, r.Y + Header, width, MathF.Max(h, r.Height - Header));
            float lo = _options.Minimum, hi = _options.Maximum, span = hi - lo;
            float value = Math.Clamp(_value.Value, lo, hi);
            float page = MathF.Max(_options.Step, span / 10);
            if (_options.Disabled)
                ui.BeginDisabled();
            try
            {
                var name = _options.AccessibleName ?? (_label.Length == 0 ? "Volume" : _label);
                string id = _options.Name is { } field ? PrimaryInputId(field) : InputId;
                var hit = ui.ProcessPlacedRange(id, area, _range, ref value, out var resolved);
                float fraction = (value - lo) / span;
                if (_drag.FollowPress(ui, hit) is { } drag)
                {
                    if (drag.Phase == UiDragPhase.Started)
                    {
                        float pointer = ui.GetMousePos().X - area.X;
                        // Catch the thumb where it is, also during a rapid second drag.
                        float displayed = _fill.IsRunning ? _fill.Value : fraction;
                        var (center, half) = Placement(displayed, _press.Value, width, unit);
                        _before = value;
                        _moved = false;
                        _start = MathF.Abs(pointer - center) > half + 8 * unit ? pointer / width : fraction;
                    }
                    if (drag.Phase == UiDragPhase.Moved && MathF.Abs(drag.Total) > 3)
                        _moved = true;
                    if (drag.Phase != UiDragPhase.Cancelled)
                        value = _range.Snap(lo + Math.Clamp(_start + drag.Total / width, 0, 1) * span);
                    else if (!_moved)
                        value = _before;
                }
                if (hit.Focused && c.IsEnabled)
                {
                    if (ui.IsKeyPressed(UiKey.Home))
                        value = lo;
                    if (ui.IsKeyPressed(UiKey.End))
                        value = hi;
                    if (ui.IsKeyPressed(UiKey.LeftArrow) || ui.IsKeyPressed(UiKey.DownArrow))
                        value = _range.Snap(value - _options.Step);
                    if (ui.IsKeyPressed(UiKey.RightArrow) || ui.IsKeyPressed(UiKey.UpArrow))
                        value = _range.Snap(value + _options.Step);
                    if (ui.IsKeyPressed(UiKey.PageUp))
                        value = _range.Snap(value + page);
                    if (ui.IsKeyPressed(UiKey.PageDown))
                        value = _range.Snap(value - page);
                }
                if (c.IsEnabled && value != _value.Value)
                {
                    _value.Value = value;
                    value = Math.Clamp(_value.Value, lo, hi);
                    c.RequestFrameAt(motion.Now);
                }
                ui.PublishPlacedRange(resolved, area, name, _range, value, page);
                fraction = Math.Clamp((value - lo) / span, 0, 1);
                bool dark = Night(c, _options.Theme);
                float alpha = c.IsEnabled ? 1 : .4f;
                var ink = Opacity(dark ? White : new UiColor(23, 23, 23), alpha);
                var muted = Opacity(new UiColor(115, 115, 115), alpha);
                using var font = Font(c, 13);
                float room = r.Width - 8;
                if (_options.ShowValue)
                {
                    string number = value.ToString("0.####################", CultureInfo.InvariantCulture);
                    _counter.Paint(c, motion, new(r.X + 4, r.Y, room, 18), value, number, muted, 13, follow: true);
                    room -= c.MeasureText(number).X + 8;
                }
                Label(c, _label, new(r.X + 4, r.Y, room, 18), ink, GlassAlignment.Start);
                float y = Mid(area).Y;
                if (start > 0)
                    _options.StartIcon.Paint(c, new(r.X, y - icon / 2, icon, icon), muted, hit);
                if (end > 0)
                    _options.EndIcon.Paint(c, new(r.X + r.Width - icon, y - icon / 2, icon, icon), muted, hit);
                float f = Math.Clamp(motion.Spring(ref _fill, fraction, _options.MotionSmoothing, 1), 0, 1);
                float press = Math.Clamp(motion.Spring(ref _press, _drag.IsActive ? 1 : 0,
                    _options.PressSpeed, Math.Clamp(1 - _options.PressBounce, .05f, 1)), -.12f, 1.15f);
                float pc = Math.Clamp(press, 0, 1);
                float speed = _fill.Velocity * width / unit;
                float target = Math.Clamp(speed * .00003f * _options.MotionStretch, -.04f, .04f);
                float dt = (float)Math.Max(0, motion.Now - _sample);
                _sample = motion.Now;
                _stretch = motion.Reduced ? 0 : _stretch + (target - _stretch) * Math.Min(1, 18 * dt);
                if (Math.Abs(_stretch) > .0001f)
                    motion.Again();
                var track = new UiRect(area.X, y - h / 2, width, h);
                c.Frame(track, Opacity(TrackColor(dark), alpha), default, h / 2, 0);
                if (f > 0)
                    c.Frame(track with
                    {
                        Width = Math.Min(width, Math.Max(h, width * f))
                    }, Opacity(_options.Color ?? Accent, alpha), default, h / 2, 0);
                float lensScale = _options.LensScale;
                var (centerX, halfWidth) = Placement(f, press, width, unit);
                float height = (68 + (120 * lensScale - 68) * press) * unit;
                var lens = Move(Center(area, 2 * halfWidth * (1 + MathF.Abs(_stretch)), height * (1 - .45f * MathF.Abs(_stretch))),
                    centerX - width / 2 - _stretch * 60 * unit, 0);
                if (pc < .001f && _options.RestFrost == 1 || c.Theme.ForcedColors.HasValue)
                    c.Frame(lens, Opacity(c.Theme.ForcedColors?.HighlightText ?? White, alpha),
                        Opacity(new UiColor(233, 235, 239), alpha), height / 2, 1);
                else
                    Draw(c, lens, Style, press, alpha, restHeight: 120 * unit, tint: _options.RestFrost * (1 - pc),
                        radius: Math.Max(0, lens.Height / 2 - unit),
                        thumb: new(68, lensScale, _options.Refraction * lensScale, 6 * lensScale));
                Focus(c, lens, hit.FocusVisible);
            }
            finally { if (_options.Disabled) ui.EndDisabled(); }
        }
    }
}
