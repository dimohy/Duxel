using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassInputControl
{
    // Repeated submissions cross-fade the old message and the new one. The
    // validity and accessibility description outlive these visual notices.
    private readonly record struct Notice(string Message, double Born, double? Leaving = null);
    private List<Notice>? _notices;
    private bool _shown;
    private double _shakeAt = double.NegativeInfinity;
    private static readonly UiCubicBezier ShakeEase = new(.42, 0, 1, 1);
    private static readonly GlassAppearance ErrorBackground = new(
        Tint: .12f, Blur: 3, Refraction: 0, Light: 0, Shadow: 0, Color: new(206, 44, 60), DarkColor: new(255, 92, 108));

    private float UpdateValidation(UiControlContext c, in GlassMotion motion, in UiInputLayout layout,
        in UiInputEditResult edit, bool invalid)
    {
        var now = motion.Now;
        var message = _message ?? layout.Options.ValidationMessage;
        bool matching = invalid && message != null && (_options.ErrorMatch == null || _options.ErrorMatch == Validity);
        bool failed = _failed || invalid && !_invalid;
        bool changed = matching && (!string.Equals(message, _lastMessage, StringComparison.Ordinal) || !_matched);
        _matched = matching;
        _lastMessage = message;
        _invalid = invalid;
        _failed = false;

        if (failed && now - _shakeAt >= .06)
            _shakeAt = now;
        if (invalid && message != null && (failed || changed))
            c.Announce(message, edit.Id);

        // Native validation and form submission can signal the same failure.
        bool replace = matching && (changed || failed &&
            (_notices is not { Count: > 0 } || now - _notices[^1].Born > .1));
        bool hide = !matching || _shown && _options.HideAfter > 0 &&
            now - _notices![^1].Born >= _options.HideAfter * .001;
        bool was = _shown;
        if (_shown && (hide || replace))
        {
            _notices![^1] = _notices[^1] with
            {
                Leaving = now
            };
            _shown = false;
        }
        if (replace)
        {
            (_notices ??= []).Add(new(message!, now));
            _shown = true;
        }
        if (was != _shown)
            _options.OnShownChange?.Invoke(_shown);
        if (_shown && _options.HideAfter > 0)
            c.RequestFrameAt(_notices![^1].Born + _options.HideAfter * .001);

        double age = now - _shakeAt;
        if (!invalid || !_options.Shake || motion.Reduced || age is < 0 or >= .2)
            return 0;
        motion.Again();
        ReadOnlySpan<float> stops = [0, -2, 2, -2, 2, 0];
        double step = age * 25;
        int i = Math.Min(4, (int)step);
        return stops[i] + (stops[i + 1] - stops[i]) * (float)ShakeEase.Evaluate(step - i);
    }

    private static float Enter(double age, bool reduced)
    {
        if (reduced)
            return GlassMotion.EaseOut((float)(age / .15));
        // A 200ms visual duration and .2 bounce. Settle at 1/1000 of the amplitude.
        const double omega = Math.Tau / .24;
        if (age >= .354)
            return 1;
        double t = omega * age;
        return (float)(1 - Math.Exp(-.8 * t) * (Math.Cos(.6 * t) + 4d / 3 * Math.Sin(.6 * t)));
    }

    private void PaintErrors(UiControlContext c, in GlassMotion motion, UiRect r)
    {
        if (_notices is not { Count: > 0 } notices)
            return;
        bool reduced = motion.Reduced;
        using var layer = c.Immediate.BeginOverlayPaint();
        for (int i = 0; i < notices.Count; i++)
        {
            var item = notices[i];
            float outTime = item.Leaving is { } exit ? (float)((motion.Now - exit) / (reduced ? .15 : .3)) : 0;
            if (outTime >= 1)
            {
                notices.RemoveAt(i--);
                continue;
            }
            double age = (item.Leaving ?? motion.Now) - item.Born;
            if (item.Leaving.HasValue || age < (reduced ? .15 : .354))
                motion.Again();
            float rise = Enter(age, reduced), fade = GlassMotion.EaseOut(outTime);
            float alpha = Math.Clamp(rise * (1 - fade), 0, 1);
            if (alpha <= 0)
                continue;
            float start = (1 - rise) * (1 - fade);
            float scale = reduced ? 1 : 1 - .1f * start + .4f * fade;
            float shift = reduced ? 0 : 20 * (start - fade);
            float blur = reduced ? 0 : Math.Max(0, 4 * start + 12 * fade);
            using var font = GlassWidget.Font(c, MathF.Round(14 * scale * 2) / 2);
            float w = Math.Min(r.Width * scale, c.MeasureText(item.Message).X + 28 * scale);
            var pill = new UiRect(Mid(r).X - w / 2, r.Y + r.Height + 28 + shift - 16 * scale, w, 32 * scale);
            bool dark = Dark(c.Theme.WindowBg);
            var ink = c.Theme.ForcedColors?.HighlightText ?? (dark ? new UiColor(255, 163, 172) : new UiColor(161, 45, 57));
            Draw(c, pill, ErrorBackground, opacity: alpha, tint: dark ? .16f : .12f);
            GlassWidget.Label(c, item.Message, pill, Opacity(ink, alpha), blur: blur);
        }
    }
}
