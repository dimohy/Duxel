using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget AssistChip(string label, Action onClick) => CreateActionChip<FlatChip>(label, onClick);
    public static UiWidget ElevatedAssistChip(string label, Action onClick) => CreateActionChip<RaisedChip>(label, onClick);
    public static UiWidget SuggestionChip(string label, Action onClick) => CreateActionChip<FlatChip>(label, onClick);
    public static UiWidget ElevatedSuggestionChip(string label, Action onClick) => CreateActionChip<RaisedChip>(label, onClick);
    public static UiWidget FilterChip(string label, UiBinding<bool> selected) => CreateSelectionChip<FlatChip>(label, selected);
    public static UiWidget ElevatedFilterChip(string label, UiBinding<bool> selected) => CreateSelectionChip<RaisedChip>(label, selected);
    public static UiWidget InputChip(string label, UiBinding<bool> selected) => CreateSelectionChip<FlatChip>(label, selected);

    private static UiWidget CreateActionChip<TStyle>(string label, Action onClick) where TStyle : IChipStyle
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return new MaterialPressButton<ActionChipPresentation<TStyle>>(label, onClick);
    }

    private static UiWidget CreateSelectionChip<TStyle>(string label, UiBinding<bool> selected) where TStyle : IChipStyle
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        return new MaterialPressToggle<UiSpaceButtonBehavior, SelectionChipPresentation<TStyle>>(label, selected);
    }

    private interface IChipStyle { static abstract bool Elevated { get; } }
    private readonly struct FlatChip : IChipStyle { public static bool Elevated => false; }
    private readonly struct RaisedChip : IChipStyle { public static bool Elevated => true; }

    private readonly struct ActionChipPresentation<TStyle> : IUiButtonPresentation where TStyle : IChipStyle
    {
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
            => new(MathF.Max(requestedSize.X, textSize.X + 32), MathF.Max(requestedSize.Y, MathF.Max(48, textSize.Y + 8)));

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiButtonInteraction interaction)
            => PaintChip(context, text, textSize, bounds, interaction, selected: false, TStyle.Elevated, showIndicator: false);
    }

    private readonly struct SelectionChipPresentation<TStyle> : IUiTogglePresentation where TStyle : IChipStyle
    {
        public static bool CanRetainMeasurement => true;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => new(new(textSize.X + 52, MathF.Max(48, textSize.Y + 8)), default, default);

        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 size)
            => layout with { Size = size };

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => PaintChip(context, text, textSize, bounds, interaction, value == true, TStyle.Elevated, showIndicator: true);
    }

    private static void PaintChip(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
        UiButtonInteraction interaction, bool selected, bool elevated, bool showIndicator)
    {
        var theme = context.Theme;
        var colors = Material3Theme.Colors(theme);
        var selectedFill = colors.SecondaryContainer ?? colors.PrimaryContainer;
        var selectedText = colors.OnSecondaryContainer ?? colors.OnPrimaryContainer;
        var foreground = selected ? selectedText : colors.OnSurface;
        var fill = selected ? selectedFill : elevated ? colors.SurfaceContainerLow ?? colors.SurfaceContainer : default;
        var outline = colors.Outline;
        var borderWidth = !selected && !elevated ? 1 : 0;
        var height = MathF.Max(0, bounds.Height - 16);
        var surface = bounds with { Y = bounds.Y + (bounds.Height - height) / 2, Height = height };
        if (theme.ForcedColors is { } forced)
        {
            fill = selected ? forced.Highlight : forced.ButtonFace;
            foreground = !context.IsEnabled ? forced.GrayText : selected ? forced.HighlightText : forced.ButtonText;
            outline = foreground;
            borderWidth = 1;
        }
        else if (!context.IsEnabled)
        {
            foreground = Material3Theme.WithOpacity(colors.OnSurface, .38f);
            fill = selected || elevated ? Material3Theme.WithOpacity(colors.OnSurface, .12f) : default;
            outline = Material3Theme.WithOpacity(colors.OnSurface, .12f);
        }
        else if (elevated)
            context.Frame(surface with { Y = surface.Y + 1 }, new(0, 0, 0, 38), default, 8, 0);
        context.Frame(surface, fill, default, 8, 0);
        PaintOwnedRipple(context, surface, 8, foreground, interaction);
        if (borderWidth > 0)
            context.Frame(surface, default, outline, 8, borderWidth);
        if (interaction.FocusVisible)
            context.FocusOutline(bounds, 12);

        using var clip = context.Clip(bounds);
        var textY = bounds.Y + (bounds.Height - textSize.Y) / 2;
        if (!showIndicator)
        {
            context.Text(text, new(bounds.X + (bounds.Width - textSize.X) / 2, textY), foreground);
            return;
        }
        var rtl = context.RightToLeft;
        var x = rtl ? bounds.X + bounds.Width - 28 : bounds.X + 12;
        var y = bounds.Y + (bounds.Height - 16) / 2;
        if (selected)
        {
            context.Line(new(x + 2, y + 8), new(x + 6, y + 12), foreground, 2);
            context.Line(new(x + 6, y + 12), new(x + 14, y + 4), foreground, 2);
        }
        context.Text(text, new(rtl ? bounds.X + bounds.Width - textSize.X - 38 : bounds.X + 38, textY), foreground);
    }
}
