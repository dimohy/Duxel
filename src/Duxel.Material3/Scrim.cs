using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    /// <summary>Fills a bounded layer with the Material scrim.</summary>
    public static UiWidget Scrim(Func<float>? alpha = null) => new ScrimWidget(null, null, alpha, null);

    /// <summary>Fills a bounded layer with a dismissible Material scrim.</summary>
    public static UiWidget Scrim(string contentDescription, Action onClick, Func<float>? alpha = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentDescription);
        ArgumentNullException.ThrowIfNull(onClick);
        return new ScrimWidget(contentDescription, onClick, alpha, null);
    }

    /// <summary>Fills a bounded layer with a custom scrim color and optional dismiss action.</summary>
    public static UiWidget Scrim(UiColor color, Func<float>? alpha = null, string? contentDescription = null, Action? onClick = null)
    {
        if (onClick is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(contentDescription);
        return new ScrimWidget(contentDescription, onClick, alpha, color);
    }

    internal static UiColor ScrimColor(UiTheme theme)
    {
        var role = Material3Theme.Colors(theme).Scrim ?? new UiColor(0, 0, 0);
        return Material3Theme.WithOpacity(new UiColor(role.Rgba | 0xFF000000), .32f);
    }

    private sealed class ScrimWidget(string? description, Action? onClick, Func<float>? alpha, UiColor? color)
        : UiControlWidget, IUiStackPointerBounds
    {
        protected override bool CanRetainMeasurement => true;

        UiRect IUiStackPointerBounds.GetStackPointerBounds(UiImmediateContext ui, UiRect allocation)
            => onClick is null ? default : allocation;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var bounds = context.LayoutConstraints;
            return new(float.IsFinite(bounds.MaxWidth) ? bounds.MaxWidth : bounds.MinWidth,
                float.IsFinite(bounds.MaxHeight) ? bounds.MaxHeight : bounds.MinHeight);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var size = MeasureContent(new UiControlContext(ui));
            if (size.X <= 0 || size.Y <= 0)
                return;
            var origin = ui.GetCursorScreenPos();
            var opacity = alpha?.Invoke() ?? 1;
            if (float.IsNaN(opacity))
                throw new InvalidOperationException("Scrim opacity must be a number.");
            var fill = Material3Theme.WithOpacity(color ?? ScrimColor(ui.GetStyle()), Math.Clamp(opacity, 0, 1));
            if (fill.Rgba >> 24 != 0)
                ui.GetWindowDrawList().AddRectFilled(new(origin.X, origin.Y, size.X, size.Y), fill, ui.WhiteTextureId);

            if (onClick is null)
                ui.Dummy(size);
            else if (ui.Button<UiReleaseButtonBehavior, ScrimDismissPresentation>(description!, size, constrainLayout: true))
                onClick();
        }
    }

    private readonly struct ScrimDismissPresentation : IUiButtonPresentation
    {
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize) => requestedSize;
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
        {
            if (interaction.FocusVisible)
                context.FocusOutline(bounds, 0);
        }
    }
}
