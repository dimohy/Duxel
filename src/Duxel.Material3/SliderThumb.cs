using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Nominal handle dimensions, colors, and an optional interaction source.</summary>
[UiDslOptions]
public sealed record Material3SliderThumbOptions(float MainAxisSize = 4, float CrossAxisSize = 44,
    bool Vertical = false, Material3SliderColors? Colors = null, bool Enabled = true)
{
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
}

public static partial class Material
{
    /// <summary>Creates the standard Material slider handle. An owning slider supplies its orientation and interactions.</summary>
    public static UiWidget SliderThumb(Material3SliderThumbOptions? options = null)
    {
        options ??= new();
        if (!float.IsFinite(options.MainAxisSize) || options.MainAxisSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(options.MainAxisSize));
        if (!float.IsFinite(options.CrossAxisSize) || options.CrossAxisSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(options.CrossAxisSize));
        return new SliderThumbWidget(options);
    }

    private sealed class SliderThumbWidget(Material3SliderThumbOptions options) : UiControlWidget
    {
        private UiControlInteraction? _interaction;

        internal UiInteractionSource? Source => options.InteractionSource;
        internal UiVector2 Size(bool vertical) => vertical
            ? new(options.CrossAxisSize, options.MainAxisSize)
            : new(options.MainAxisSize, options.CrossAxisSize);

        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(Size(options.Vertical));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var hovered = ui.IsHostWindowActive && !ui.IsTouchContact && ui.IsControlHovering(bounds);
            if (hovered)
                ui.SetMouseCursor(UiMouseCursor.Hand);
            if (Source is { } source)
                _interaction ??= new(source, RequestFrame);
            var external = _interaction?.Update(ui, new(false, hovered, false), enabled: true) ?? UiInteraction.None;
            Paint(context, bounds, options.Vertical, CompressesThumb(external));
        }

        internal void Paint(UiControlContext context, UiRect bounds, bool vertical, bool compressed, Material3SliderColors? inherited = null)
        {
            var enabled = context.IsEnabled && options.Enabled;
            var color = SliderThumbColor(context.Theme, enabled, options.Colors ?? inherited);
            PaintSliderThumb(context, bounds, vertical, compressed, color);
        }

        private protected override void ReleaseOwnedResources()
        {
            _interaction?.Dispose();
            _interaction = null;
            base.ReleaseOwnedResources();
        }
    }

    private static bool CompressesThumb(UiInteraction interaction)
        => (interaction & (UiInteraction.Press | UiInteraction.Drag | UiInteraction.Focus)) != 0;

    private static UiColor SliderThumbColor(UiTheme theme, bool enabled, Material3SliderColors? colors)
    {
        ref readonly var palette = ref Material3Theme.Colors(theme);
        return enabled
            ? theme.ForcedColors?.Highlight ?? colors?.Thumb ?? palette.Primary
            : theme.ForcedColors?.GrayText ?? colors?.DisabledThumb ?? Material3Theme.Blend(palette.Surface, palette.OnSurface, .38f);
    }

    private static void PaintSliderThumb(UiControlContext context, UiRect nominal, bool vertical, bool compressed, UiColor color)
    {
        var bounds = !compressed ? nominal
            : vertical ? nominal with { Y = nominal.Y + nominal.Height / 4, Height = nominal.Height / 2 }
            : nominal with { X = nominal.X + nominal.Width / 4, Width = nominal.Width / 2 };
        context.Frame(bounds, color, default, MathF.Min(bounds.Width, bounds.Height) / 2, 0);
    }
}
