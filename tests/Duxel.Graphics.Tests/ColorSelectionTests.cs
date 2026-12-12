using Duxel.Core;
using Duxel.Gallery;

internal static class ColorSelectionTests
{
    internal static void Run(Action<bool, string> check)
    {
        var red = new UiColor(255, 0, 0);
        check(Ui.ColorConvertU32ToFloat4(red) == new UiVector4(1, 0, 0, 1)
            && Ui.ColorConvertFloat4ToU32(new(0, 0, 1, 1)) == new UiColor(0, 0, 255),
            "float conversion agrees with the UiColor byte constructor");
        check(new UiHsvColor(0, 1, 1).ToColor() == red && new UiHsvColor(360, 1, 1).ToColor() == red
            && new UiHsvColor(240, 1, 1, .5f).ToColor() == new UiColor(0, 0, 255, 128), "HSV endpoints and alpha");
        var sample = new UiColor(162, 54, 201, 113);
        check(UiHsvColor.FromColor(sample).ToColor() == sample, "RGBA round trip");
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        string? key = "a";
        var accept = true;
        UiColorSwatch[] colors = [new("a", "Red", red), new("b", "Locked", red, false),
            new("c", "Blue", new(0, 0, 255)), new("d", "White", new(255, 255, 255)), new("e", "Black", new(0, 0, 0))];
        using var palette = Fluent.SwatchPicker("Palette", new(() => key, value => { if (accept) key = value; }),
            colors, new(Columns: 3));
        var color = new UiState<UiHsvColor>(new(120, .5f, .5f, .75f));
        using var picker = Fluent.ColorPicker(color.Binding);
        var screen = new Screen(palette);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Frame(UiInputState? input = null, int width = 320)
        {
            context.NewFrame(new(1f / 60, new(width, 320), new(1, 1)), input ?? idle, new(0, 0, width, 320), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name);
        void Focus(string name)
        {
            var node = Find(name);
            tree.RequestAction(node.Node.Id, node.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            Frame();
            Frame();
        }
        void Press(UiKey key)
        {
            Frame(idle with { KeyEvents = [new(key, true, default)] });
            Frame(idle with { KeyEvents = [new(key, false, default)] });
        }
        void Click(UiVector2 at)
        {
            Frame(idle with { MousePosition = at, LeftMouseDown = true, LeftMousePressed = true });
            Frame(idle with { MousePosition = at, LeftMouseReleased = true });
            Frame();
        }
        Frame();
        Focus("Red");
        Press(UiKey.RightArrow);
        check(key == "a" && Find("Blue").Node.Focused, "arrows skip disabled colors and only move focus");
        Press(UiKey.DownArrow);
        check(Find("Blue").Node.Focused, "a short last row does not trap vertical navigation");
        Press(UiKey.Home);
        Press(UiKey.DownArrow);
        Press(UiKey.Enter);
        check(key == "d" && Find("White").Node.Selected == true, "Enter commits the next row");
        Press(UiKey.End);
        Press(UiKey.Space);
        check(key == "e", "End and Space choose the last swatch");
        var box = Find("Red").Node.Bounds;
        accept = false;
        Click(new(box.X + 8, box.Y + 8));
        check(key == "e" && Find("Black").Node.Selected == true, "rejected selection stays in sync");
        accept = true;
        Click(new(box.X + 8, box.Y + 8));
        check(key == "a", "pointer selects the clicked color");
        Frame(width: 80);
        check(Find("Blue").Node.Bounds.Y > Find("Red").Node.Bounds.Y, "palette reflows in a narrow window");
        screen.Content = picker;
        Frame();
        var plane = Find("Saturation").Node.Bounds;
        Click(new(plane.X + 10, plane.Y + plane.Height - 10));
        check(color.Value == new UiHsvColor(120, 0, 0, .75f), "black corner retains hue and opacity");
        Press(UiKey.UpArrow);
        Press(UiKey.RightArrow);
        check(color.Value is { Saturation: .01f, Value: .01f }, "arrow keys change both plane coordinates");
        var hue = Find("Hue").Node.Bounds;
        Click(new(hue.X + hue.Width / 2, hue.Y + hue.Height / 2));
        check(color.Value.Hue == 180, "hue slider position matches the spectrum");
        var opacity = Find("Opacity").Node.Bounds;
        Click(new(opacity.X + 10, opacity.Y + opacity.Height / 2));
        check(color.Value.Alpha == 0 && color.Value.Hue == 180, "opacity is independent from hue");
        foreach (var language in Enum.GetValues<GalleryLanguage>())
        {
            using var locale = GalleryText.Use(language);
            using var palettePage = new ColorSelectionPage(true);
            using var pickerPage = new ColorSelectionPage(false);
            using var info = new GuidancePage(false);
            using var guide = new GuidancePage(true);
            foreach (var page in new IGallerySourcePage[] { palettePage, pickerPage, info, guide })
            foreach (var example in page.Samples)
            {
                example.SynchronizeSource();
                var title = ((IObserverPage)page).Title;
                check(example.Source.Contains("Fluent." + title) && !example.Source.Contains("GalleryText"),
                    $"localizable source for {title} ({language})");
            }
            check(guide.Samples[0].Source.Contains(GalleryText.Get("Explore the gallery"))
                && info.Samples[0].Source.Contains(GalleryText.Get("Show more information")),
                $"Guidance examples use the active language ({language})");
        }
    }

    private sealed class Screen(UiWidget content) : UiScreen
    {
        internal UiWidget Content = content;
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            Content.Render(ui);
        }
    }
}
