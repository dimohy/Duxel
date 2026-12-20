using Duxel.Core;

internal static class LegacyGalleryTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var sample = new SampleScreen { UseEmbeddedMenuBar = true };
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        for (var frame = 0; frame < 3; frame++)
        {
            context.NewFrame(new(1f / 60, new(1280, 900), new(1, 1)), idle, new(0, 0, 1280, 900), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding : 0);
                var oldTokens = ui.GetDesignTokens();
                var previous = ui.GetStyle().Button;
                using (ui.UseImmediateStyle(dark: true))
                {
                    var dark = ui.GetStyle().Button;
                    using (ui.UseImmediateStyle(dark: false))
                        check(ui.GetStyle().Button != dark, "Immediate light and dark schemes use distinct accents");
                    check(ui.GetStyle().Button == dark, "Nested style restores the enclosing palette");
                    ui.BeginGroup();
                    ui.Dummy(new(100, 20));
                    ui.BeginGroup();
                    ui.Dummy(new(40, 18));
                    ui.EndGroup();
                    ui.EndGroup();
                    var size = ui.GetItemRectSize();
                    check(size.X == 100 && size.Y == 38 + ui.GetItemSpacing().Y, "Nested group occupies all its children");
                    ui.SameLine(12);
                    ui.BeginGroup();
                    ui.Dummy(new(28, 10));
                    ui.Dummy(new(24, 8));
                    ui.EndGroup();
                    check(ui.GetItemRectMin() == new UiVector2(112, 0) && ui.GetItemRectSize().X == 28 &&
                        ui.GetCursorPos().Y == size.Y + ui.GetItemSpacing().Y,
                        "SameLine aligns two vertical groups and keeps the taller height");
                }
                check(ui.GetDesignTokens() == oldTokens && ui.GetStyle().Button == previous, "Immediate scope restores the host");
                ui.Dummy(new(100, 80));
                ui.BeginTabBar("observer-host");
                if (ui.BeginTabItem("Legacy"))
                {
                    ui.BeginChild("observer-page", new(1200, 700), true);
                    sample.Examples.Single(example => example.Section.Title == "Menu commands").Section.Render(ui);
                    check(ui.GetMainViewport().WorkPos.Y == 0,
                        "embedded Immediate menu does not change the application viewport inset, frame " + frame);
                    ui.EndChild();
                    ui.EndTabItem();
                }
                ui.EndTabBar();
            }));
            using var draw = context.GetDrawData();
        }
    }

    private sealed class Screen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
