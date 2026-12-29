using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

// Keep the units column at index zero so grouping separators, signs and new
// leading digits do not interrupt the other reels. Reuse storage during drags.
internal struct DigitRoll
{
    private static readonly string[] Digits = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];
    private static readonly UiCubicBezier Ease = new(.35, -.02, .43, 1);
    private static readonly float Trough = WaveDepth();
    private Column[]? _columns;
    private string? _text;
    private int _count;
    private double _value;
    private bool _rolling;

    private static float Wave(float t) => t >= 1 ? 0 : MathF.Exp(-3 * t) * MathF.Cos(3 * MathF.PI * t) * (1 - t);
    private static float WaveDepth()
    {
        float depth = 0;
        for (int i = 1; i < 400; i++)
            depth = Math.Max(depth, -Wave(i / 400f));
        return depth;
    }

    private void Update(double now, double value, string text, bool follow, bool reduced)
    {
        int direction = follow && value < _value ? -1 : 1;
        _value = value;
        if (_text == text && (!reduced || !_rolling))
            return;
        bool instant = reduced || _text is null;
        _text = text;
        int count = 0;
        foreach (char ch in text)
            if (char.IsAsciiDigit(ch))
                ++count;
        if (_columns is null || count > _columns.Length)
            Array.Resize(ref _columns, Math.Max(8, count));
        int index = 0;
        _rolling = false;
        for (int i = text.Length - 1; i >= 0; --i)
        {
            if (!char.IsAsciiDigit(text[i]))
                continue;
            ref var column = ref _columns[index];
            if (index >= _count)
                column = default;
            int digit = text[i] - '0';
            column.Turn(now, digit, direction, count - index - 1, instant);
            _rolling |= column.Rolling;
            index++;
        }
        _count = count;
    }

    internal void Paint(UiControlContext c, in GlassMotion motion, UiRect r, double number,
        string text, UiColor ink, float em, bool follow)
    {
        Update(motion.Now, number, text, follow, motion.Reduced);
        var size = c.MeasureText(text);
        float x = r.X + r.Width - size.X;
        // Use one digit as the baseline reference. Changing values and separators
        // must not move the other columns or require a new mask for every value.
        float centerY = r.Y + r.Height * .5f;
        float y = c.IndicatorLabelY(Digits[0], centerY, ink);
        if (!_rolling)
        {
            c.Text(text, new(x, y), ink);
            return;
        }

        // The side digits travel beyond the nominal line box, like a drum.
        // Keep the parent viewport clip and avoid cutting the digits in half.
        int index = _count;
        _rolling = false;
        foreach (var ch in text)
        {
            bool digit = char.IsAsciiDigit(ch);
            string cell = digit ? Digits[ch - '0'] : ch.ToString();
            float width = c.MeasureText(cell).X;
            if (digit && _columns![--index].Rolling)
            {
                ref var column = ref _columns![index];
                column.Draw(c, motion.Now, new(x + width / 2, centerY), y - centerY, ink, em);
                _rolling |= column.Rolling;
            }
            else
                c.Text(cell, new(x, y), ink);
            x += width;
        }
        if (_rolling)
            motion.Again();
    }

    private struct Column
    {
        private const float Step = MathF.PI * 50 / 180;
        private int _digit, _direction;
        private float _position, _start, _distance;
        private double _since, _landing;
        private float _startScale, _startOpacity;
        private bool _carried;
        internal bool Rolling;

        private static float Cycle(float n) => n - MathF.Floor(n / 10) * 10;

        internal void Turn(double time, int digit, int direction, int delay, bool instant)
        {
            if (!instant && Rolling && digit == _digit && time >= _since)
                return;
            _carried = Rolling;
            _start = Rolling ? Cycle(_position) : _digit;
            _digit = digit;
            _direction = direction;
            _distance = Cycle((digit - _start) * direction);
            // A reversal a fraction of a turn from its goal must not add a full lap.
            if (_carried && _distance > 9.5f)
            {
                _direction = -direction;
                _distance = 10 - _distance;
            }
            _since = time + (Rolling ? 0 : .09 * delay);
            _landing = double.NaN;
            Rolling = !instant && (_carried || _distance != 0);
            _position = Rolling ? _start : digit;
        }

        private static (float Scale, float Opacity) Look(float d, float middle)
        {
            float facing = (MathF.Cos(Math.Min(d * Step, MathF.PI / 2)) - MathF.Cos(Step)) / (1 - MathF.Cos(Step));
            return (.7f + (middle - .7f) * facing, d <= 1 ? 1 - .83f * d : .17f * (1 - (d - 1) / .8f));
        }

        internal void Draw(UiControlContext c, double time, UiVector2 center, float originY, UiColor ink, float em)
        {
            float elapsed = (float)(time - _since);
            float share = _distance > 0 ? Math.Clamp(elapsed / (.13f * _distance), 0, 1) : 1;
            float remaining = _distance * (1 - (_carried ? share : (float)Ease.Evaluate(share)));
            _position = _start + _direction * (_distance - remaining);
            float enter = _carried ? 1 : Math.Clamp(elapsed / .12f, 0, 1);
            float middle = 1 - .1f * enter;
            if (elapsed > 0 && double.IsNaN(_landing) && remaining < .6f)
            {
                _landing = time;
                (_startScale, _startOpacity) = Look(remaining, middle);
            }
            float seconds = (float)(time - _landing);
            float spread = enter;
            if (seconds >= .84f)
            {
                _position = _digit;
                Rolling = false;
                Write(c, _digit, center, ink, 1, originY, 1, 0);
                return;
            }
            if (seconds >= .1f)
                spread = Math.Max(0, 1 - (seconds - .1f) / .2f);

            // At most four faces are visible. Paint the nearer faces last.
            int nearest = (int)MathF.Round(_position);
            ReadOnlySpan<int> offsets = [-2, 2, -1, 1, 0];
            foreach (var offset in offsets)
            {
                int n = nearest + offset;
                float distance = MathF.Abs(n - _position);
                if (distance >= 1.8f)
                    continue;
                int digit = (n % 10 + 10) % 10;
                float y = -.52f * MathF.Sin(Math.Clamp((n - _position) * Step, -MathF.PI / 2, MathF.PI / 2)) / MathF.Sin(Step);
                float blur = spread * (.042f * em + (Math.Max(.067f * em, .171f * em - 2.1f) - .042f * em) * Math.Min(1, distance));
                var (scale, opacity) = Look(distance, middle);
                opacity *= 1 - (1 - spread) * Math.Clamp((distance - .3f) / .5f, 0, 1);
                if (digit == _digit && seconds >= 0)
                {
                    y *= 1 - GlassMotion.Smooth(seconds / (.1f + .74f * .29f));
                    if (seconds < .1f)
                    {
                        float t = GlassMotion.Smooth(seconds / .1f);
                        scale = _startScale + (.94f - _startScale) * t;
                        opacity = _startOpacity + (1 - _startOpacity) * t;
                        y -= .125f * t;
                    }
                    else
                    {
                        float t = (seconds - .1f) / .74f;
                        float wave = Wave(t);
                        scale = t < 1f / 6 ? 1 - .06f * wave : 1 - .03f * wave / Trough;
                        opacity = 1;
                        y -= .125f * wave;
                    }
                }
                if (opacity > .001f)
                    Write(c, digit, center, ink, scale, originY * scale + em * y, opacity, blur);
            }
        }

        private static void Write(UiControlContext c, int digit, UiVector2 center, UiColor ink, float scale,
            float offset, float opacity, float blur)
        {
            var text = Digits[digit];
            var size = c.MeasureText(text);
            var at = new UiVector2(center.X - size.X * scale / 2, center.Y + offset);
            c.Immediate.PaintSoftLabel(text, at, Opacity(ink, opacity), blur, scale);
        }
    }
}
