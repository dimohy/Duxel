using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassSlideOptions(string? PendingLabel = null, string? SuccessLabel = null,
    string? ErrorLabel = null, float Threshold = .9f, int ResetAfter = 0, bool Hint = true, bool Shimmer = true,
    [UiDslIgnore] UiMenuIcon Icon = default, GlassSize Size = GlassSize.Medium, UiColor? Color = null, UiColor? Foreground = null,
    bool Fill = true, bool Mirror = false, bool Disabled = false, float Width = 320, bool ReducedMotion = false,
    [UiDslIgnore] GlassActionSweep? Sweep = null, UiColor? DarkColor = null, UiColor? DarkForeground = null);

public static partial class Glass
{
    public static UiWidget SlideToConfirm(string label, Action onConfirm, GlassSlideOptions? options = null) =>
        SlideToConfirm(label, CompletedAction(onConfirm), options);

    public static UiWidget SlideToConfirm(string label, Func<Task> onConfirm, GlassSlideOptions? options = null,
        Action<Exception>? onConfirmError = null, Func<int>? resetKey = null) =>
        new SlideControl(label, onConfirm, options ?? new(), onConfirmError, resetKey);

    private sealed class SlideControl : GlassWidget
    {
        private static readonly UiSliderOptions Scale = new(0, 100, 10);
        private readonly GlassOperation _operation = new();
        private readonly Func<Task> _action;
        private readonly Func<int>? _reset;
        private readonly Action<Exception>? _error;
        private readonly GlassSlideOptions _options;
        private readonly string _label;
        private UiAxisDragTracker _drag;
        private UiSpringMotion _position, _tail, _swell, _done, _press;
        private UiSpringMotion _collapse, _spin, _mark, _popX, _popY;
        private bool _committed, _greeted, _reopening, _homing;
        private string? _status;
        private double _holdStart, _hintAt;
        private bool _nudged, _holding;
        private IDisposable? _pull;
        private protected override void ReleaseOwnedResources()
        {
            _operation.Reset();
            _pull?.Dispose();
            base.ReleaseOwnedResources();
        }
        private float _target, _grab;

        internal SlideControl(string label, Func<Task> action, GlassSlideOptions options,
            Action<Exception>? error, Func<int>? reset)
            : base(new(Tint: 0, Color: White, ReducedMotion: options.ReducedMotion))
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            _label = label;
            _action = action ?? throw new ArgumentNullException(nameof(action));
            _error = error;
            _reset = reset;
            _options = options;
            if (options.Threshold is not (> 0 and <= 1) || options.ResetAfter < 0 ||
                !(options.Width > H && float.IsFinite(options.Width)))
                throw new ArgumentOutOfRangeException(nameof(options));
        }

        private float H => _options.Size switch
        {
            GlassSize.Small => 40,
            GlassSize.Medium => 48,
            GlassSize.Large => 56,
            _ => 96
        };
        protected override float FontSize => _options.Size switch
        {
            GlassSize.Small => 13,
            GlassSize.Medium => 14,
            GlassSize.Large => 15,
            _ => 20
        };
        protected override UiVector2 Measure(UiControlContext c) => new(_options.Width, H);

        private bool Locked => _committed || _operation.Locked || _reopening;

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            var wasLocked = _operation.Locked;
            _operation.Step(c, _reset?.Invoke() ?? 0, _options.ResetAfter, _error);
            if (wasLocked && !_operation.Locked)
                _reopening = true;
            float travel = Math.Max(1, r.Width - r.Height);
            float thumb = Math.Max(1, r.Height - 8);
            // The parent can become disabled between release and thumb arrival.
            // Distinguish that cancellation from our own lock while the thumb travels.
            bool enabledByParent = c.IsEnabled;
            bool disabled = !enabledByParent || _options.Disabled || r.Width <= r.Height || _options.Sweep?.Controller.IsPlaying == true;
            bool blocked = disabled || Locked;
            var pointer = r with
            {
                X = r.X - 6 + _position.Value * travel,
                Width = thumb + 20
            };
            if (blocked && enabledByParent)
                ui.BeginDisabled();
            UiButtonInteraction hit;
            try
            {
                float requested = 100 * _target;
                hit = ui.ProcessPlacedRange(InputId, r, Scale, ref requested, out var id, pointer, Locked);
                if (!blocked && requested != 100 * _target)
                {
                    _nudged = true;
                    _target = requested / 100;
                }
                if (!blocked)
                {
                    if (ProcessInput(ui, hit, travel, thumb, motion) || _target >= .9999f)
                    {
                        _committed = true;
                        _holding = false;
                        _drag = default;
                        _target = 1;
                        InvalidateState();
                    }
                }
                else
                {
                    if (disabled && !_operation.Locked)
                        _committed = false;
                    _holding = false;
                    _drag = default;
                    _target = Locked ? 1 : 0;
                }

                Advance(c, r, motion, thumb, travel);
                var status = _operation.Label(_label, _options.PendingLabel, _options.SuccessLabel, _options.ErrorLabel);
                ui.PublishPlacedRange(id, r, _label, Scale, MathF.Round(Math.Clamp(_position.Value, 0, 1) * 100), 25,
                    text: status, busy: _operation.Pending, retainFocusWhenDisabled: Locked);
                _operation.Announce(c, InputId, status);
            }
            finally { if (blocked && enabledByParent) ui.EndDisabled(); }

            if (_options.Sweep is { } sweep)
            {
                if (_drag.IsActive || _holding)
                    _pull ??= sweep.Controller.PullPage(ui.WidgetScreenBounds(r), () => Math.Clamp(_target, 0, 1), sweep.From);
                else if (!_committed)
                {
                    _pull?.Dispose();
                    _pull = null;
                }
            }
            using var above = _operation.KeepAboveWave(ui, ref r);
            PaintTrack(c, r, motion, thumb, travel, hit);
            Focus(c, r, hit.FocusVisible);
        }

        private void Advance(UiControlContext c, UiRect r, in GlassMotion motion, float thumb, float travel)
        {
            if (!_nudged && _options.Hint && !motion.Reduced && !_options.Disabled && c.IsEnabled)
            {
                if (_hintAt == 0)
                    _hintAt = motion.Now + 4.2;
                if (motion.Now >= _hintAt)
                {
                    _position.Reset(_position.Value, motion.Now, 8 * thumb / travel);
                    _hintAt = motion.Now + 4.2;
                }
                c.RequestFrameAt(_hintAt);
            }
            bool following = _drag.IsActive || _holding;
            if (following || _target > 0)
                _homing = false;
            float x = motion.Spring(ref _position, _target, following ? 40 : _homing ? 22 : 14, following ? .999f : .75f);
            if (!_position.IsRunning)
                _homing = false;
            float near = thumb * .06f;
            bool open = following || MathF.Abs(x - _target) * travel > near;
            motion.Spring(ref _press, open && !motion.Reduced ? 1 : 0, 16, .6f);
            motion.Spring(ref _tail, x, 17, .8f);
            motion.Spring(ref _swell, following && !motion.Reduced ? 1 : 0, 24, .32f);

            // Reaching the pointer threshold commits the gesture. Only the visual landing runs the action.
            if (_committed && MathF.Abs(x - 1) * travel <= near)
            {
                _committed = false;
                _operation.Start(_action, RequestFrame, motion.Now);
                _operation.AttachSweep(c, r, _options.Sweep, false, slide: true);
                InvalidateState();
            }
            if (_operation.Locked)
                _status = _operation.Pending ? _options.PendingLabel : _options.SuccessLabel;
            float close = motion.Spring(ref _collapse, _operation.Locked ? 1 : 0, 13.4f, 1);
            if (_reopening && close <= .09f)
            {
                _reopening = false;
                _homing = true;
                _target = 0;
                motion.Again();
            }

            bool confirmed = _operation.Completed && close > .99f;
            if (confirmed && !_greeted && !motion.Reduced)
            {
                _popX.Reset(_popX.Value, motion.Now, _popX.Velocity + 29);
                _popY.Reset(_popY.Value, motion.Now, _popY.Velocity + 18.7f);
            }
            _greeted = confirmed;
            bool spin = _operation.Pending && close > .6f;
            bool done = confirmed || (!_operation.Completed && _done.Value > .5f && close > .75f);
            motion.Spring(ref _spin, spin ? 1 : 0, spin ? 18 : 40, 1);
            motion.Spring(ref _done, done ? 1 : 0, 40, 1);
            motion.Spring(ref _mark, _options.Icon.IsEmpty ? (confirmed ? 1 : 0) : (done ? 1 : 0),
                _options.Icon.IsEmpty ? 20 : 30, 1);
            motion.Spring(ref _popX, 0, 17, .42f);
            motion.Spring(ref _popY, 0, 12, .34f);
        }

        private void PaintTrack(UiControlContext c, UiRect r, in GlassMotion motion, float thumb, float travel, UiButtonInteraction hit)
        {
            var dark = Dark(c.Theme.WindowBg);
            float alpha = !_options.Disabled && c.IsEnabled ? 1 : .4f;
            var ink = Opacity(c.Theme.Text, alpha);
            var color = c.Theme.ForcedColors?.Highlight ?? (dark ? _options.DarkColor : null) ?? _options.Color ?? new(50, 145, 255);
            var other = c.Theme.ForcedColors?.HighlightText ?? (dark ? _options.DarkForeground : null) ?? _options.Foreground ?? White;
            float x = _position.Value * travel;
            float progress = Math.Clamp(_position.Value, 0, 1);
            float close = Math.Clamp(_collapse.Value, 0, 1);
            float offset = close * travel;
            float speed = Math.Min(1, Math.Abs(_position.Velocity * travel) / (22 * thumb));
            float squash = _drag.IsActive ? 0 : Math.Clamp(-x * 1.15f / thumb, 0, .2f);
            float at = MathF.Max(x, -(4 + thumb * .5f * squash));
            float back = MathF.Min(0, at + thumb * .5f * squash);
            float lead = .75f * Math.Clamp(-at, 0, 4);
            float stretch = Math.Clamp(.78f * (at - travel), 0, 16);
            float center = r.X + r.Height / 2 + at;
            float rise = MathF.Max(0, _swell.Value) * .043f * r.Height * (1 + .8f * speed);
            float done = Math.Clamp(_done.Value, 0, 1);
            var track = r with
            {
                X = r.X + offset - lead,
                Width = r.Width - offset + lead + stretch
            };
            Membrane(c, track, Opacity(ink, (dark ? .1f : .06f) * (1 - done)), center, thumb, rise);
            float fade = (1 - .7f * progress) * (1 - GlassMotion.Smooth(3 * close));
            var textRect = new UiRect(r.X + r.Height + 12 * progress, r.Y, travel, r.Height);
            float head = Math.Max(0, at - offset - back);
            float tail = Math.Max(0, _tail.Value * travel - offset - back);
            float p = Math.Clamp(_press.Value, 0, 1);
            float extent = Math.Max(tail, head);
            float fill = _options.Fill ? p + (1 - p) * Math.Clamp((extent - .5f) / 6, 0, 1) : 0;
            var band = new UiRect(r.X + 4 + offset + back, r.Y + 4, extent + thumb, thumb);
            if (fade > .001f)
            {
                using var clip = c.Clip(r);
                Instruction(c, textRect, motion, Opacity(ink, fade));
            }
            if (fill > .01f)
            {
                Membrane(c, band, Opacity(color, alpha * fill), center, thumb, .8f * rise, head - tail);
                if (fade > .001f)
                {
                    using var clip = c.RoundedClip(band, thumb / 2);
                    Label(c, _label, textRect, Opacity(other, alpha * fade * fill));
                }
            }
            if (close > .5f && _status is not null && offset > 12)
            {
                var region = new UiRect(r.X, r.Y, offset - 12, r.Height);
                Label(c, _status, region, Opacity(ink, GlassMotion.Smooth(2 * close - 1)), GlassAlignment.End);
            }
            float swell = 1 + .12f * Math.Clamp(_press.Value, -.12f, 1.15f);
            float width = thumb * swell * (1 + .2f * speed) * (1 - squash) * (1 + .12f * _popX.Value);
            float height = thumb * swell * (1 - .12f * speed) * (1 + .6f * squash) * (1 + .12f * _popY.Value);
            var lens = new UiRect(center - width / 2, Mid(r).Y - height / 2, width, height);
            float refract = 1.35f * (6 + 31 * p) * (.06f + .94f * p) / (44 - 7 * p);
            Draw(c, lens, Style, p, alpha, restHeight: thumb, tint: 1 - p, color: Mix(White, color, done),
                light: new(Mid(lens), p * .55f), magnification: .12f * p, refraction: refract, mirror: _options.Mirror);

            float size = _options.Size switch
            {
                GlassSize.Small => 16,
                GlassSize.Medium => 18,
                GlassSize.Large => 20,
                _ => 32
            };
            var glyph = Center(lens, size, size);
            var lightInk = _options.Fill ? other : dark ? White : Black;
            var icon = Opacity(Mix(Mix(Black, lightInk, p), other, done), alpha);
            PaintMark(c, glyph, motion, icon, hit);
        }

        private void PaintMark(UiControlContext c, UiRect glyph, in GlassMotion motion, UiColor ink, UiButtonInteraction hit)
        {
            float spin = Math.Clamp(_spin.Value, 0, 1);
            if (spin > .001f)
                GlassOperation.Spinner(c, glyph, motion, Opacity(ink, spin));
            if (spin >= .999f)
                return;
            ink = Opacity(ink, 1 - spin);
            float t = Math.Clamp(_mark.Value, 0, 1);
            if (_options.Icon.IsEmpty)
            {
                Tick(c, glyph, ink, morph: t, weight: 2.25f);
                return;
            }
            if (t < 1)
            {
                float size = glyph.Width * (1 - .75f * t);
                _options.Icon.Paint(c, Center(glyph, size, size), Opacity(ink, 1 - t), hit);
            }
            if (t > 0)
            {
                float size = glyph.Width * (.25f + .75f * t);
                Tick(c, Center(glyph, size, size), Opacity(ink, t));
            }
        }

        // The bed and the fill share the moving bulge. Only the fill narrows between its tail and the thumb.
        private static void Membrane(UiControlContext c, UiRect r, UiColor color, float center, float thumb, float rise, float gap = 0)
        {
            if (!c.IsPresentationPass)
                return;
            float radius = r.Height / 2;
            if (rise < .05f && gap <= .5f)
            {
                c.Frame(r, color, default, radius, 0);
                return;
            }
            float left = r.X + radius;
            float right = MathF.Max(left, r.X + r.Width - radius);
            float tail = right - Math.Clamp(gap, 0, right - left);
            float waist = Math.Min(.2f * gap, .74f * radius);
            float mid = r.Y + radius;
            float HalfHeight(float at)
            {
                float k = (at - center) / (.675f * thumb);
                return radius + rise * MathF.Exp(-k * k);
            }

            // Ordered strips avoid overlapping translucent triangles at the neck and the end caps.
            var top = new UiVector2(r.X, mid);
            var bottom = top;
            void Strip(float at, float half)
            {
                var a = new UiVector2(at, mid - half);
                var b = new UiVector2(at, mid + half);
                c.Triangle(top, a, b, color);
                c.Triangle(top, b, bottom, color);
                top = a;
                bottom = b;
            }
            float start = HalfHeight(left), end = HalfHeight(right);
            int steps = (int)MathF.Ceiling(radius * .4f);
            for (int i = 1; i <= steps; i++)
            {
                float angle = i * MathF.PI / (2 * steps);
                Strip(left - radius * MathF.Cos(angle), start * MathF.Sin(angle));
            }
            int sections = (int)MathF.Ceiling((tail - left) / 6);
            for (int i = 1; i <= sections; i++)
            {
                float at = left + (tail - left) * i / sections;
                Strip(at, HalfHeight(at));
            }
            if (tail < right)
            {
                start = HalfHeight(tail);
                for (int i = 1; i <= 12; ++i)
                {
                    float t = i / 12f, u = 1 - t;
                    Strip(tail + (right - tail) * (t * t * t + 1.5f * t * u),
                        start * u * u * u + end * t * t * t + (radius - waist) * 3 * t * u);
                }
            }
            for (int i = 1; i <= steps; i++)
            {
                float angle = i * MathF.PI / (2 * steps);
                Strip(right + radius * MathF.Sin(angle), end * MathF.Cos(angle));
            }
        }

        private bool ProcessInput(UiImmediateContext ui, UiButtonInteraction hit, float travel, float thumb, in GlassMotion motion)
        {
            if (_drag.FollowPress(ui, hit) is { } drag)
            {
                _nudged = true;
                _holding = false;
                if (drag.Phase == UiDragPhase.Started)
                    _grab = _position.Value;
                float distance = _grab * travel + drag.Total;
                _target = distance < 0 ? 4 * distance / ((thumb * .5f - distance) * travel) : Math.Min(1, distance / travel);
                if (drag.Phase == UiDragPhase.Cancelled)
                    _target = 0;
                if (drag.Phase == UiDragPhase.Released)
                {
                    if (_target >= _options.Threshold || _target >= .5f && drag.Velocity >= 600)
                        return true;
                    _target = 0;
                }
            }
            if (_drag.IsActive)
                return false;
            if (!hit.Focused || !ui.IsHostWindowActive)
            {
                _holding = false;
                _target = 0;
                return false;
            }
            if (ui.IsKeyPressed(UiKey.Space, false) || ui.IsKeyPressed(UiKey.Enter, false))
            {
                _holding = _nudged = true;
                _holdStart = motion.Now - .9 * Math.Clamp(_position.Value, 0, 1);
            }
            if (_holding)
            {
                if (!ui.IsKeyDown(UiKey.Space) && !ui.IsKeyDown(UiKey.Enter))
                {
                    _holding = false;
                    _target = 0;
                }
                else
                    _target = motion.Phase(_holdStart, .9);
                return false;
            }
            float delta = ui.IsKeyPressed(UiKey.RightArrow) || ui.IsKeyPressed(UiKey.UpArrow) ? .1f :
                ui.IsKeyPressed(UiKey.LeftArrow) || ui.IsKeyPressed(UiKey.DownArrow) ? -.1f :
                ui.IsKeyPressed(UiKey.PageUp) ? .25f : ui.IsKeyPressed(UiKey.PageDown) ? -.25f : 0;
            if (delta != 0 || ui.IsKeyPressed(UiKey.Home) || ui.IsKeyPressed(UiKey.End))
            {
                _nudged = true;
                _target = ui.IsKeyPressed(UiKey.End) ? 1 : ui.IsKeyPressed(UiKey.Home) ? 0 : Math.Clamp(_target + delta, 0, 1);
            }
            return false;
        }

        private void Instruction(UiControlContext c, UiRect rect, in GlassMotion motion, UiColor ink)
        {
            if (_operation.Phase == OperationPhase.Failed)
            {
                Label(c, _options.ErrorLabel ?? _label, rect, Opacity(Dark(c.Theme.WindowBg) ? new(248, 113, 113) : new(220, 38, 38), (ink.Rgba >> 24) / 255f));
                return;
            }
            bool shimmer = _options.Shimmer && !motion.Reduced && !_options.Disabled;
            Label(c, _label, rect, Opacity(ink, shimmer ? .33f : .7f));
            if (!shimmer)
                return;
            motion.Again();
            float width = c.MeasureText(_label).X;
            float mid = Mid(rect).X + ((float)(motion.Now % 2) * .75f - .75f) * width;
            float step = Math.Max(1, _label.Length * (2f / 3));
            for (int i = -3; i <= 3; i++)
            {
                using var clip = c.Clip(new(mid + (i - .5f) * step, rect.Y, step, rect.Height));
                Label(c, _label, rect, Opacity(ink, .9f - .24f * Math.Abs(i)));
            }
        }
    }
}
