namespace Duxel.Core;

/// <summary>Hue in degrees [0, 360]. Saturation, brightness and opacity range from zero to one.</summary>
public readonly record struct UiHsvColor(float Hue, float Saturation, float Value, float Alpha = 1)
{
    internal UiHsvColor Validate()
    {
        if (!(Hue is >= 0 and <= 360 && Saturation is >= 0 and <= 1 && Value is >= 0 and <= 1 && Alpha is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(UiHsvColor));
        return this;
    }

    public UiColor ToColor()
    {
        Validate();
        Ui.ColorConvertHSVtoRGB(Hue / 360, Saturation, Value, out var r, out var g, out var b);
        return Ui.ColorConvertFloat4ToU32(new(r, g, b, Alpha));
    }

    public static UiHsvColor FromColor(UiColor color)
    {
        var rgba = Ui.ColorConvertU32ToFloat4(color);
        Ui.ColorConvertRGBtoHSV(rgba.X, rgba.Y, rgba.Z, out var hue, out var saturation, out var value);
        return new(hue * 360, saturation, value, rgba.W);
    }
}

public sealed record UiColorPickerOptions(float Width = 280, float AreaHeight = 160, bool ShowAlpha = true,
    string SaturationLabel = "Saturation", string ValueLabel = "Brightness", string HueLabel = "Hue",
    string AlphaLabel = "Opacity");

public static partial class Fluent
{
    /// <summary>Composes a saturation/brightness plane and hue and optional opacity sliders.
    /// The HSV binding preserves the last hue even on the white and black edges.</summary>
    public static UiWidget ColorPicker(UiBinding<UiHsvColor> color, UiColorPickerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(color);
        options ??= new();
        var area = ColorArea(color, options);
        var hue = ColorSlider(options.HueLabel, color, options.Width);
        UiWidget[] children = options.ShowAlpha ? [area, hue, AlphaSlider(options.AlphaLabel, color, options.Width)] : [area, hue];
        return Dux.Column(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min), children);
    }

    public static UiWidget ColorArea(UiBinding<UiHsvColor> color, UiColorPickerOptions? options = null)
        => new FluentColorArea(color, options ?? new());

    public static UiFluentSlider ColorSlider(string label, UiBinding<UiHsvColor> color, float width = 280)
        => FluentColorTrack.Create(label, color, width, false);

    public static UiFluentSlider AlphaSlider(string label, UiBinding<UiHsvColor> color, float width = 280)
        => FluentColorTrack.Create(label, color, width, true);
}

internal sealed class FluentColorArea : UiControlWidget
{
    private readonly UiBinding<UiHsvColor> _color;
    private readonly UiColorPickerOptions _options;

    internal FluentColorArea(UiBinding<UiHsvColor> color, UiColorPickerOptions options)
    {
        ArgumentNullException.ThrowIfNull(color);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.SaturationLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ValueLabel);
        if (!float.IsFinite(options.Width) || options.Width < 120 ||
            !float.IsFinite(options.AreaHeight) || options.AreaHeight < 32)
            throw new ArgumentOutOfRangeException(nameof(options));
        _color = color;
        _options = options;
    }

    protected override UiVector2 MeasureContent(UiControlContext context) => new(_options.Width, _options.AreaHeight);

    protected override void RenderControl(UiImmediateContext ui)
    {
        var context = new UiControlContext(ui);
        var size = context.ConstrainToLayout(MeasureContent(context));
        var origin = ui.AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var area = new UiRect(origin.X + 10, origin.Y + 10, size.X - 20, size.Y - 20);
        if (area.Width <= 0 || area.Height <= 0) return;
        using var clip = context.Clip(bounds);
        var color = _color.Value.Validate();
        var x = color.Saturation;
        var y = color.Value;
        var input = ui.ProcessUnitPlane(PrimaryInputId(_options.SaturationLabel), bounds, area,
            _options.SaturationLabel, _options.ValueLabel, ref x, ref y);
        if (color.Saturation != x || color.Value != y)
        {
            _color.Value = color with { Saturation = x, Value = y };
            color = _color.Value.Validate();
        }
        if (!ui.IsPresentationPass) return;
        // The product of horizontal saturation and vertical brightness is bilinear.
        // One four-corner triangle mesh would introduce a diagonal color seam.
        var hue = new UiHsvColor(color.Hue, 1, 1).ToColor();
        var white = new UiColor(255, 255, 255);
        var left = context.RightToLeft ? hue : white;
        var right = context.RightToLeft ? white : hue;
        var top = new UiVector2(area.X, area.Y);
        context.LinearGradient(area, new(top, new(area.X + area.Width, area.Y), left,
            new UiHsvColor(color.Hue, .5f, 1).ToColor(), right), 4);
        context.LinearGradient(area, new(top, new(area.X, area.Y + area.Height), default,
            new(0, 0, 0, 128), new(0, 0, 0)), 4);
        if (!context.IsEnabled) context.Frame(area, new(128, 128, 128, 145), default, 4, 0);
        if (input.FocusVisible) context.FocusOutline(bounds, 6);
        FluentColorTrack.Thumb(context, new(area.X + area.Width * (context.RightToLeft ? 1 - color.Saturation : color.Saturation),
            area.Y + area.Height * (1 - color.Value)), (color with { Alpha = 1 }).ToColor(), input);
    }
}

internal static class FluentColorTrack
{
    internal static UiFluentSlider Create(string label, UiBinding<UiHsvColor> color, float width, bool alpha)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(color);
        if (!float.IsFinite(width) || width < 120) throw new ArgumentOutOfRangeException(nameof(width));
        var binding = color.Map(
            c => alpha ? c.Validate().Alpha * 100 : c.Validate().Hue,
            (c, value) => alpha ? c with { Alpha = value / 100 } : c with { Hue = value });
        var slider = new UiFluentSlider(label, binding, 0, alpha ? 100 : 360, 1) { Size = new(width, 32) };
        slider.AttachDecoration(new((ui, bounds, layout, options, input, _) =>
            Paint(new(ui), bounds, layout, options, input, color.Value, alpha), PaintDefault: false));
        return slider;
    }

    private static void Paint(UiControlContext context, UiRect bounds, UiSliderLayout layout, UiSliderOptions options,
        UiSliderInteraction input, UiHsvColor color, bool alpha)
    {
        if (!context.IsPresentationPass || layout.Track.Width <= 0) return;
        using var clip = context.Clip(bounds);
        var track = new UiRect(bounds.X + layout.Track.X, bounds.Y + (bounds.Height - 12) / 2, layout.Track.Width, 12);
        var rtl = options.IsReversedInLayout(context.RightToLeft);
        var solid = (color with { Alpha = 1 }).ToColor();
        if (alpha)
        {
            for (var i = 0; i * 6 < track.Width; i++)
                for (var row = 0; row < 2; row++)
                    context.Frame(new(track.X + i * 6, track.Y + row * 6, Math.Min(6, track.Width - i * 6), 6),
                        (i + row) % 2 == 0 ? new(255, 255, 255) : new(180, 180, 180), default, 0, 0);
            var clear = new UiColor(solid.Rgba & 0xffffff);
            context.LinearGradient(track, new(new(track.X, track.Y), new(track.X + track.Width, track.Y),
                rtl ? solid : clear, new UiColor(clear.Rgba | 0x80000000), rtl ? clear : solid));
        }
        else
        {
            for (var i = 0; i < 6; i++)
            {
                var part = track with { X = track.X + i * track.Width / 6, Width = track.Width / 6 };
                UiColor Hue(float offset) => new UiHsvColor((rtl ? 6 - (i + offset) : i + offset) * 60, 1, 1).ToColor();
                context.LinearGradient(part, new(new(part.X, part.Y), new(part.X + part.Width, part.Y), Hue(0), Hue(.5f), Hue(1)));
            }
        }
        if (!context.IsEnabled) context.Frame(track, new(128, 128, 128, 145), default, 0, 0);
        if (input.Control.FocusVisible) context.FocusOutline(bounds, 6);
        var fraction = options.Fraction(input.Value);
        Thumb(context, new(track.X + track.Width * (rtl ? 1 - fraction : fraction), track.Y + 6),
            alpha ? color.ToColor() : new UiHsvColor(input.Value, 1, 1).ToColor(), input.Control);
    }

    internal static void Thumb(UiControlContext context, UiVector2 center, UiColor color, UiButtonInteraction input)
    {
        var radius = input.Held ? 7 : input.Hovered ? 10 : 9;
        context.Circle(center, radius, new(0, 0, 0, 200));
        context.Circle(center, radius - 1, new(255, 255, 255));
        context.Circle(center, radius - 3, color);
    }
}
