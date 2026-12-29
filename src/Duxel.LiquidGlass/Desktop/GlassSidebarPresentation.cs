using Duxel.Core;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassWidgetSet : IUiSidebarStyle
{
    private readonly struct Caption : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static float FontSize => 11;
        public static float LineHeight => 14;
    }
    private readonly struct Row : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static float FontSize => 13;
        public static float LineHeight => 16;
    }

    UiSidebarMetrics IUiSidebarStyle.SidebarMetrics => new(28, 6, 11, 16, 6, 7, 4);

    UiControlTypographyScope IUiSidebarStyle.SidebarFont(UiControlContext c, UiSidebarText role) => role switch
    {
        UiSidebarText.Section => c.BeginTypography<UiSemiboldTypeface, Caption>(),
        UiSidebarText.Category => c.BeginTypography<UiSemiboldTypeface, Row>(),
        UiSidebarText.Detail => c.BeginTypography<UiRegularTypeface, Caption>(),
        UiSidebarText.Selected => c.BeginTypography<UiSemiboldTypeface, Row>(),
        _ => c.BeginTypography<UiRegularTypeface, Row>()
    };

    UiSidebarInk IUiSidebarStyle.SidebarInk(UiControlContext c, bool current, bool caption, UiButtonInteraction hit)
    {
        var p = MacPalette.For(c);
        var fill = current ? p.Inactive ? p.Pressed : p.Accent : hit.Held ? p.Pressed : hit.Hovered ? p.Hover : default;
        var ink = !c.IsEnabled ? p.Disabled : current && !p.Inactive ? p.OnAccent : caption ? p.Secondary : p.Ink;
        return new(fill, ink, c.IsEnabled ? p.Secondary : p.Disabled, current || !c.IsEnabled ? ink : p.Accent,
            current ? MacPalette.Tint(ink, 35) : p.Selection, ink);
    }
}
