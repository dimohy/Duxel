using System.Globalization;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

/// <summary>Rolling numeric label used by the range control and available as a presentation helper.</summary>
public sealed class GlassCounter : UiControlWidget
{
    private readonly Func<double> _read;
    private readonly string _format;
    private readonly CultureInfo _culture;
    private readonly float _fontSize;
    private readonly UiColor? _color;
    private readonly GlassAppearance _style;
    private DigitRoll _digits;
    private readonly bool _follow;
    internal override bool AllowsContentOverflow => true;

    public GlassCounter(Func<double> read, string format = "N0", float fontSize = 24,
        UiColor? color = null, CultureInfo? culture = null, bool reducedMotion = false, bool follow = false)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (!(fontSize > 0 && float.IsFinite(fontSize)))
            throw new ArgumentOutOfRangeException(nameof(fontSize));
        _read = read;
        _format = format;
        _culture = culture ?? CultureInfo.InvariantCulture;
        _fontSize = fontSize;
        _color = color;
        _follow = follow;
        _style = new(ReducedMotion: reducedMotion);
    }
    protected override UiVector2 MeasureContent(UiControlContext c)
    {
        using var font = c.BeginTypography<UiSemiboldTypeface>(_fontSize, _fontSize * 1.24f, 0);
        return c.MeasureTextBlock(_read().ToString(_format, _culture)).Size;
    }
    protected override void RenderControl(UiImmediateContext ui)
    {
        var c = new UiControlContext(ui);
        using var font = c.BeginTypography<UiSemiboldTypeface>(_fontSize, _fontSize * 1.24f, 0);
        double value = _read();
        var text = value.ToString(_format, _culture);
        var size = c.ConstrainToLayout(c.MeasureTextBlock(text).Size);
        var origin = ui.AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        _digits.Paint(c, new(c, _style, bounds), bounds, value, text, _color ?? c.Theme.Text, _fontSize, _follow);
        var group = ui.BeginAccessibilityGroup(ui.GetID(PrimaryInputId("counter")), text, bounds,
            false, false, null, role: UiAccessibilityRole.Label);
        ui.EndAccessibilityGroup(group);
    }
}
