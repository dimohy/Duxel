using System.Globalization;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;
using static Duxel.LiquidGlass.GlassDatePart;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassDateReelControl
{
    // Position and velocity use entries, independent of scale, rendering speed and calendar unit.
    private sealed class Reel
    {
        private readonly GlassDatePart _part;
        private readonly string _name, _id;
        private readonly int _min, _step;
        private readonly string[] _labels;
        private readonly bool _cyclic;
        private int _count, _previous = -1, _digits, _typed;
        private float _pos, _target, _start, _rate, _travel;
        private double _since, _wheelEnd, _wait, _typedAt;
        private bool _external, _focusVisible;
        private UiRect _column;
        private UiSpringMotion _spring;
        private UiAxisDragTracker _drag;
        private Queue<(double Time, float Movement)>? _samples;
        private GlassDateChange? _pending;
        internal readonly float Width;

        internal Reel(GlassDatePart part, string name, int min, int max, int step, float width, DateTimeFormatInfo fmt)
        {
            _part = part;
            _name = name;
            _min = min;
            _step = step;
            Width = width;
            _id = "##" + part;
            _cyclic = part is not (Year or DayPeriod);
            _count = (max - min) / step + 1;
            _labels = new string[Math.Min(_count, 400)];
            for (int i = 0; i < _labels.Length; i++)
            {
                int n = min + i * step;
                _labels[i] = part switch
                {
                    Month => fmt.GetAbbreviatedMonthName(n),
                    DayPeriod => n == 0 ? fmt.AMDesignator.Length == 0 ? "AM" : fmt.AMDesignator :
                        fmt.PMDesignator.Length == 0 ? "PM" : fmt.PMDesignator,
                    _ => n.ToString(part == Minute || part == Hour && min == 0 ? "00" : "0", CultureInfo.InvariantCulture)
                };
            }
        }
        private int Last => _count - 1;
        private int Index(int n)
        {
            int i = (n - _min + _step / 2) / _step;
            return _part == Minute && n < 60 ? Wrap(i) : Math.Clamp(i, 0, Last);
        }
        private int Wrap(int i) => _cyclic ? (i % _count + _count) % _count : Math.Clamp(i, 0, Last);
        private int At(int index) => _min + Wrap(index) * _step;
        private string LabelAt(int index) => index < _labels.Length ? _labels[index] : At(index).ToString(CultureInfo.InvariantCulture);
        private float Limit(float pos) => _cyclic ? pos : Math.Clamp(pos, 0, Last);
        private float Land(float pos) => Limit(MathF.Floor(pos + .5f));
        private float Nearest(int i) => _cyclic ? i + MathF.Round((_pos - i) / _count) * _count : i;
        private int Page => _part switch { Year => 5, Minute when _step == 1 => 15, Day => 7, _ => 3 };

        internal void Update(GlassDateReelControl owner, UiControlContext c, in GlassMotion motion,
            UiRect column, double intro, int first, int order)
        {
            _column = column;
            var ui = c.Immediate;
            var d = owner.Value ?? owner._seed;
            bool lengthChanged = false;
            if (_part == Day)
            {
                int count = DateTime.DaysInMonth(d.Year, d.Month);
                lengthChanged = _count != count;
                _count = count;
            }
            var now = motion.Now;
            int current = Index(owner.Get(d, _part));
            if (_previous < 0)
            {
                _target = current;
                _pos = current;
                if (intro >= 0)
                {
                    int count = 6 + order;
                    _pos = current - count;
                    if (!_cyclic && _pos < 0)
                        _pos = current + count <= Last ? current + count : current == 0 ? Math.Min(1, Last) : 0;
                    _start = _pos;
                    _since = intro;
                    _rate = 3;
                }
                _spring.Reset(_pos, now);
                _wait = intro;
                _previous = current;
            }
            else if (!_drag.IsActive && (current != _previous || lengthChanged))
            {
                Target(Nearest(current), now, null);
                _external = now - owner._lastKey >= .25;
                _wait = now + .07 * owner._stagger++;
                if (!motion.Reduced)
                    _spring.Reset(_pos, _wait, _spring.Velocity);
                _previous = current;
            }
            var options = owner.Options;
            bool editable = c.IsEnabled && !options.ReadOnly;
            var range = new UiSliderOptions(_min, At(Last), _step, Vertical: true);
            float number = At(current);
            int before = ui.LayoutFocusCheckpoint;
            var action = ui.ProcessPlacedRange(owner.InputId + _id, column, range, ref number, out string id, readOnly: options.ReadOnly);
            _focusVisible = action.FocusVisible;
            if (editable)
            {
                if (number != At(current))
                {
                    current = Index((int)number);
                    owner.Change(_part, At(current), GlassDateChange.Accessibility);
                    Target(Nearest(current), now, null);
                    _previous = current;
                }
                if (action.Focused)
                {
                    if (ui.IsKeyPressed(UiKey.LeftArrow) && order > 0)
                        ui.TryFocusLayoutStop(before - 1, true);
                    if (ui.IsKeyPressed(UiKey.RightArrow) && order + 1 < owner._parts.Length)
                        owner._nextFocus = order + 1;
                    if (Keyboard(ui, current, now) is { } next)
                    {
                        _focusVisible = true;
                        ui.SetNavCursorVisible(true);
                        owner._lastKey = now;
                        owner.Change(_part, At(next), GlassDateChange.Keyboard);
                        Target(Nearest(next), now, null);
                        _external = false;
                        _previous = next;
                    }
                }
                else
                    _digits = 0;
                if (_drag.FollowPress(ui, action, horizontal: false) is { } drag)
                    Drag(drag, now, ui.GetMousePos().Y);
                if (!_drag.IsActive)
                {
                    float delta = ui.ConsumeMouseWheel(column);
                    if (delta != 0)
                    {
                        var target = (_wheelEnd > 0 ? _target : _pos) - delta * 100 / 60;
                        Target(Limit(target), now, GlassDateChange.Wheel);
                        _wheelEnd = now + .15;
                    }
                }
            }
            else if (_drag.IsActive || _pending.HasValue)
            {
                _drag = default;
                Target(Nearest(current), now, null);
            }
            if (owner._nextFocus == order)
            {
                ui.TryFocusLayoutStop(first + order, true);
                owner._nextFocus = -1;
            }
            if (!_drag.IsActive)
                Advance(owner, motion);
            int index = Index(owner.Get(owner.Value ?? owner._seed, _part));
            ui.PublishPlacedRange(id, column, _name, range, At(index), Page * _step, true, UiAccessibilityRole.SpinButton,
                owner.Value.HasValue ? LabelAt(index) : "", readOnly: options.ReadOnly, invalid: !owner.Valid, required: options.Required);
        }

        private int? Keyboard(UiImmediateContext ui, int index, double now)
        {
            if (ui.IsKeyPressed(UiKey.Home))
                return 0;
            if (ui.IsKeyPressed(UiKey.End))
                return Last;
            if (ui.IsKeyPressed(UiKey.UpArrow))
                return Wrap(index + 1);
            if (ui.IsKeyPressed(UiKey.DownArrow))
                return Wrap(index - 1);
            if (ui.IsKeyPressed(UiKey.PageUp))
                return Wrap(index + Page);
            if (ui.IsKeyPressed(UiKey.PageDown))
                return Wrap(index - Page);
            int? result = null;
            var chars = ui.PlacedCharacters;
            for (int i = 0; i < chars.Count; i++)
            {
                uint ch = chars[i].CodePoint;
                if (_part == DayPeriod && ch is 'a' or 'A' or 'p' or 'P')
                    return ch is 'a' or 'A' ? 0 : 1;
                if (ch is < '0' or > '9')
                    continue;
                if (_digits == (_part == Year ? 4 : 2) || now - _typedAt > 1.2)
                    _digits = 0;
                _typed = (_digits == 0 ? 0 : _typed * 10) + (int)ch - '0';
                _digits++;
                _typedAt = now;
                if (_typed >= _min || _digits == (_part == Year ? 4 : 2))
                    result = Index(_typed);
            }
            return result;
        }

        private void Target(float target, double now, GlassDateChange? commit)
        {
            _external = commit is null;
            _pending = commit;
            _target = target;
            _since = now;
            _wait = _wheelEnd = _rate = 0;
        }

        private void Drag(UiAxisDrag drag, double now, float y)
        {
            if (drag.Phase == UiDragPhase.Started)
            {
                _start = _pos;
                _travel = 0;
                (_samples ??= new(8)).Clear();
                _samples.Enqueue((now, 0));
                Target(_pos, now, null);
                return;
            }
            if (drag.Phase == UiDragPhase.Cancelled)
            {
                Target(Nearest(_previous), now, null);
                _spring.Reset(_pos, now);
                return;
            }
            float raw = _start - drag.Total / 42;
            float over = raw - Limit(raw);
            _pos = Limit(raw) + over * .5f / (1 + MathF.Abs(over) / 6);
            _travel = Math.Max(_travel, Math.Abs(drag.Total));
            if (drag.Phase != UiDragPhase.Released)
            {
                if (_samples!.Count == 8)
                    _samples.Dequeue();
                _samples.Enqueue((now, drag.Total));
                return;
            }
            if (_travel < 4)
            {
                float rows = MathF.Asin(Math.Clamp((y - Mid(_column).Y) / Radius, -1, 1)) / Angle;
                _spring.Reset(_pos, now);
                Target(Land(_pos + rows), now, GlassDateChange.Pointer);
                return;
            }
            // A release never adds a fresh sample. A pause of 60ms stops
            // momentum even if the last pointer event was very fast.
            while (_samples!.TryPeek(out var sample) && now - sample.Time >= .06)
                _samples.Dequeue();
            float v = 0;
            if (_samples.TryPeek(out var first))
            {
                var last = first;
                foreach (var point in _samples)
                    last = point;
                double span = last.Time - first.Time;
                if (span > .004)
                    v = -(last.Movement - first.Movement) / (42 * (float)span);
            }
            bool glide = over == 0 && MathF.Abs(v) > .5f;
            Target(Land(_pos + (glide ? v / 3 : 0)), now, GlassDateChange.Pointer);
            _spring.Reset(_pos, now, v);
            float rate = v / (_target - _pos);
            if (glide && rate is > 1 and < 8)
            {
                _rate = rate;
                _start = _pos;
            }
        }

        private void Advance(GlassDateReelControl owner, in GlassMotion motion)
        {
            if (motion.Now < _wait && !motion.Reduced)
            {
                motion.Again();
                return;
            }
            bool wheel = _pending == GlassDateChange.Wheel;
            if (_wheelEnd > 0 && motion.Now >= _wheelEnd)
            {
                _target = Land(_target);
                _wheelEnd = 0;
            }
            if (_rate > 0 && !motion.Reduced)
            {
                float left = (_target - _start) * MathF.Exp(-_rate * (float)(motion.Now - _since));
                _pos = _target - left;
                _spring.Reset(_pos, motion.Now, _rate * left);
                if (MathF.Abs(left) > .002f)
                {
                    motion.Again();
                    return;
                }
                _rate = 0;
                _spring.Reset(_target, motion.Now);
            }
            else
            {
                // The reference treats damping ratios above .9995 as critical.
                _pos = motion.Spring(ref _spring, wheel && motion.Reduced ? Land(_target) : _target,
                    wheel ? 52.5f : _external ? 12.75f : 17.5f, 1, precision: .002f);
            }
            if (_wheelEnd > 0)
            {
                motion.Again();
                return;
            }
            if (_spring.IsRunning)
                return;
            int index = Wrap((int)Land(_target));
            if (index != _target)
                _spring.Reset(index, motion.Now);
            _pos = _target = index;
            if (_pending is { } reason)
            {
                _pending = null;
                _previous = index;
                owner.Change(_part, At(index), reason);
            }
        }

        internal void Draw(UiControlContext c, UiRect band, UiColor ink, UiColor active, float alpha, bool hasValue)
        {
            if (_focusVisible)
                c.FocusOutline(Expand(_column, -1), 12, Blue);
            var center = Mid(_column);
            using var clip = c.Clip(_column);
            using var font = Font(c, 18);
            int mid = (int)MathF.Floor(_pos + .5f);
            for (int k = mid - 5; k <= mid + 5; k++)
            {
                float theta = (k - _pos) * Angle;
                if (MathF.Abs(theta) >= MathF.PI / 2 || !_cyclic && (k < 0 || k > Last))
                    continue;
                float cosine = MathF.Cos(theta);
                float perspective = 4 / (5 - cosine);
                float y = center.Y + Radius * MathF.Sin(theta);
                float f = cosine * MathF.Sqrt(cosine) * alpha;
                var text = LabelAt(Wrap(k));
                var size = c.MeasureText(text);
                var scale = new UiVector2(perspective * Math.Min(1, (_column.Width - 1) / Math.Max(1, size.X)), perspective * cosine);
                if (scale.X <= 0 || f < .006f)
                    continue;
                var at = new UiVector2(center.X - size.X * scale.X / 2, y - (size.Y / 2 + 2) * scale.Y);
                if (MathF.Abs(y - center.Y) > 4)
                {
                    var side = y < center.Y ? _column with
                    {
                        Height = band.Y - _column.Y
                    } :
                        _column with
                        {
                            Y = band.Y + band.Height,
                            Height = _column.Y + _column.Height - band.Y - band.Height
                        };
                    using var cut = c.Clip(side);
                    c.ScaledText(text, at, scale, Opacity(ink, f));
                }
                if (MathF.Abs(y - center.Y) > Row)
                    continue;
                using var top = c.Clip(band);
                using var bold = Font(c, 18, true);
                if (!hasValue)
                    text = "–";
                size = c.MeasureText(text);
                at = new(center.X - size.X * scale.X / 2, y - (size.Y / 2 + 2) * scale.Y);
                c.ScaledText(text, at, scale, Opacity(active, f));
            }
        }
    }
    private int _nextFocus = -1;
}
