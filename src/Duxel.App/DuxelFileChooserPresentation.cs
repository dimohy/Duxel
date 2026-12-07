using Duxel.Core;

namespace Duxel.App;

internal readonly struct ChooserDialogPresentation : IUiDialogPresentation
{
    public static UiDialogMetrics Metrics => new(20, 8, 8, 1, 32);
    public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;
    public static UiVector2 MeasureTitle(UiControlContext context, string title)
        => context.MeasureTypography<UiSemiboldTypeface, Title>(title, wrap: true);
    public static void PaintTitle(UiControlContext context, string title, UiColor? color)
        => context.TypographyWrapped<UiSemiboldTypeface, Title>(title, color);
    public static UiBoxShadowOptions Shadow(UiControlContext context) => new(new(new(0, 4), 20, new(0, 0, 0, 80)));
    public static UiColor Background(UiControlContext context) => context.Theme.PopupBg;
    public static UiColor Foreground(UiControlContext context) => context.Theme.Text;
    public static UiColor Backdrop(UiControlContext context) => new(0, 0, 0, 102);

    public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction)
    {
        var x = bounds.X + bounds.Width / 2;
        var y = bounds.Y + bounds.Height / 2;
        var color = Foreground(context);
        context.Line(new(x - 4, y - 4), new(x + 4, y + 4), color, 2);
        context.Line(new(x + 4, y - 4), new(x - 4, y + 4), color, 2);
        if (interaction.FocusVisible)
            context.FocusOutline(bounds, 4);
    }

    private readonly struct Title : IUiTypographyMetrics
    {
        public static float FontSize => 20;
        public static float LineHeight => 28;
    }
}

internal readonly struct ChooserSelectPresentation : IUiDropdownPresentation
{
    public static bool CanRetainMeasurement => true;
    public static UiVector2 Measure(UiControlContext context, UiDropdownOptions options)
        => new(options.Width, MathF.Max(32, context.TypographyLineHeight + 12));

    public static UiRect ExpandBounds(UiRect bounds, UiDropdownOptions options)
        => new(options.RightToLeft ? bounds.X : bounds.X + bounds.Width - 32, bounds.Y, 32, bounds.Height);

    public static UiVector2 MeasureTrigger(UiControlContext context, string label) => Measure(context, new());
    public static void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction)
        => Paint(context, bounds, label, false, new(), interaction, false, "");

    public static void Paint(UiControlContext context, UiRect bounds, string text, bool placeholder,
        UiDropdownOptions options, UiButtonInteraction interaction, bool open, string countText)
    {
        var theme = context.Theme;
        context.Frame(bounds, theme.InputBg, open ? theme.InputBorderActive : theme.InputBorder, 4, 1);
        var arrow = ExpandBounds(bounds, options);
        var x = arrow.X + arrow.Width / 2;
        var y = arrow.Y + arrow.Height / 2;
        context.PaintDisclosure(new(x, y), theme.Text, open, 0, 180);
        var field = new UiRect(bounds.X + (options.RightToLeft ? arrow.Width : 8), bounds.Y,
            MathF.Max(0, bounds.Width - arrow.Width - 8), bounds.Height);
        var textSize = context.MeasureText(text);
        using (context.Clip(field))
            context.Text(text, new(options.RightToLeft ? field.X + field.Width - textSize.X : field.X,
                bounds.Y + (bounds.Height - textSize.Y) / 2), theme.Text);
        if (interaction.FocusVisible)
            context.FocusOutline(bounds, 4);
    }

    public static float MeasureItem(UiControlContext context, string label) => context.MeasureText(label).X + 16;
    public static float MeasureItem(UiControlContext context, UiMenuItemContent content) => MeasureItem(context, content.Label);
    public static void PaintSurface(UiControlContext context, UiRect bounds)
        => context.Frame(bounds, context.Theme.PopupBg, context.Theme.Border, 4, 1);
    public static void PaintItem(UiControlContext context, string label, UiRect bounds,
        UiButtonInteraction interaction, UiMenuOptions options)
        => PaintItem(context, new UiMenuItemContent(label, null, false), bounds, interaction, options);

    public static void PaintItem(UiControlContext context, UiMenuItemContent content, UiRect bounds,
        UiButtonInteraction interaction, UiMenuOptions options)
    {
        var theme = context.Theme;
        if (content.Checked == true || interaction.Hovered || interaction.FocusVisible)
            context.Frame(bounds, content.Checked == true ? theme.Header : theme.HeaderHovered, default, 4, 0);
        var text = context.MeasureText(content.Label);
        context.Text(content.Label, new(options.RightToLeft ? bounds.X + bounds.Width - text.X - 8 : bounds.X + 8,
            bounds.Y + (bounds.Height - text.Y) / 2), context.IsEnabled ? theme.Text : theme.TextDisabled);
    }
}
