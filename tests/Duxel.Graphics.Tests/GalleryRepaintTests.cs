using Duxel.Core;
using Duxel.Gallery;
using static PresentationReuseTests;

internal static class GalleryRepaintTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 1440, height = 900;
        using var locale = GalleryText.Use(GalleryLanguage.Korean);
        using var device = new Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height), 4);
        using var full = new Fixture(1, false, PresentationTestPlatform.CreatePixelSized(width, height), 4);
        device.Renderer.ValidationReuseReadback = false;
        using var screen = new ObserverScreen(ObserverServices.CreateWindows(), controlsInTitleBar: true)
        {
            FreezeDiagnosticText = true,
            GalleryTheme = Widget.GetTheme("Liquid Glass"),
            WidgetTheme = Widget.GetTheme("Liquid Glass")
        };
        using var tree = new UiAccessibilityTree();
        var context = device.Context;
        context.SetTheme(UiCompiledDesign.Windows11Dark.Theme);
        context.SetAccessibilityTree(tree);
        var fonts = GalleryText.ConfigureFonts(new());
        context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        context.SetTypographyFonts(fonts.Typography);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        using var log = new StreamWriter(Path.Combine(output, "repairs.csv"));
        log.WriteLine("page,phase,changed,regions,pixels,x,y,width,height,retainedRegions,retainedPixels");
        var surface = new UiSurfaceDamage(stableFillEdges: false);
        byte[] last = [];
        long peak = 0, retainedPeak = 0;
        int frames = 0;
        bool outlineSeen = false;

        void Draw(UiImmediateContext ui)
        {
            ui.SupportsBackdropFilters = true;
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new UiControlContext(ui).Theme.WindowBg, ui.WhiteTextureId);
            screen.Render(ui);
        }

        void Frame(string phase, UiInputState input, float dt = 1f / 60, bool highlight = false)
        {
            // Advance input and animation once. The full path is an independent
            // reference, including the texture updates for cached surfaces.
            using var data = device.Build(Draw, input, deltaTime: dt);
            surface.PlanRepairs(data, default, new(width, height));
            var reference = full.Render(data);
            var pixels = device.Render(highlight ? data with { RepaintHighlights = true } : data);
            var m = device.Renderer.LastFrameMetrics;
            var r = m.RepaintBounds;
            frames++;
            bool outlined = highlight && m.RepaintHighlightActive;
            int changed = 0, green = 0;
            var previous = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(last);
            var current = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(reference);
            var actual = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels);
            for (int i = 0; i < current.Length; i++)
            {
                if (!previous.IsEmpty && previous[i] != current[i]) changed++;
                if (actual[i] == current[i]) continue;
                int x = i % width, y = i / width;
                if (outlined && x >= r.X && x < r.X + r.Width && y >= r.Y && y < r.Y + r.Height &&
                    (x < r.X + 2 || x >= r.X + r.Width - 2 || y < r.Y + 2 || y >= r.Y + r.Height - 2) &&
                    pixels[i * 4 + 1] == 255 && pixels[i * 4] < 40 && pixels[i * 4 + 2] < 100)
                {
                    green++;
                    continue;
                }
                Save("reference", reference);
                Save("partial", pixels);
                throw new InvalidOperationException($"{screen.SelectedPage} {phase} differs at {x},{y} inside {r}.");
            }
            last = reference;
            if (phase == "warm") return;
            peak = Math.Max(peak, m.RepaintPixelCount);
            retainedPeak = Math.Max(retainedPeak, surface.Repairs.Pixels);
            log.WriteLine(FormattableString.Invariant(
                $"{screen.SelectedPage},{phase},{changed},{m.RepaintRegionCount},{m.RepaintPixelCount},{r.X},{r.Y},{r.Width},{r.Height},{surface.Repairs.Count},{surface.Repairs.Pixels}"));
            if (phase is "before" or "down" or "motion5" or "highlight" or "fade2") Save(phase, pixels);
            if (highlight && green > 0) outlineSeen = true;
        }

        void Save(string phase, byte[] pixels) =>
            BrowserPng.Write(Path.Combine(output, $"{screen.SelectedPage?.Replace(" / ", "-")}-{phase}.png"), width, height, pixels);

        foreach (var (page, name, role, limit) in new[]
        {
            ("Liquid Glass / Switch", "Notifications", UiAccessibilityRole.Switch, 16000),
            ("Widget.Switch", "Allow notifications", UiAccessibilityRole.Switch, 16000),
            ("Widget.Checkbox", "Play a sound", UiAccessibilityRole.Checkbox, 600),
            ("Widget.RadioGroup", "Grid", UiAccessibilityRole.RadioButton, 1200),
            ("Widget.Slider", "Notification volume", UiAccessibilityRole.Slider, 24000),
            ("Widget.SegmentedControl", "Grid", UiAccessibilityRole.RadioButton, 24000),
        })
        {
            screen.SelectedPage = page;
            for (int i = 0; i < 6; i++) Frame("warm", idle, .32f);
            if (role == UiAccessibilityRole.Checkbox)
            {
                // Isolate the navigation thumb fade from the content click.
                // Keep the scroll position fixed throughout the opacity transition.
                var menu = screen.NavigationScroll;
                float offset = menu.Offset.Y;
                menu.Offset = new(0,offset > 24 ? offset-24 : offset+24);
                Frame("scroll",idle);
                Frame("reveal",idle,.19f);
                Frame("hold-scroll",idle,.19f);
                peak = retainedPeak = 0;
                for (int i=0;i<14;i++) Frame("fade"+i,idle);
                check(menu.Offset.Y != offset && peak is > 0 and <= 2000 && retainedPeak is > 0 and <= 2000,
                    $"The navigation thumb fades without repainting the full gutter (Vulkan {peak}, retained {retainedPeak})");
            }
            peak = retainedPeak = 0;
            Frame("before", idle);
            var label = GalleryText.Get(name);
            UiAccessibilityNode Find() => tree.CaptureSnapshot().Elements.Select(e => e.Node)
                .Single(n => n.Name == label && n.Role == role && !n.Offscreen);
            var start = Find();
            var b = start.Bounds;
            float x = role switch
            {
                UiAccessibilityRole.Switch when page == "Liquid Glass / Switch" => b.Width - 18,
                UiAccessibilityRole.Checkbox or UiAccessibilityRole.Switch => 9,
                _ => b.Width / 2
            };
            var hover = idle with { MousePosition = new(b.X + x, b.Y + b.Height / 2) };
            var down = hover with { LeftMouseDown = true };
            Frame("hover", hover);
            Frame("down", down with { LeftMousePressed = true });
            Frame("hold", down, .06f);
            if (role is UiAccessibilityRole.Switch or UiAccessibilityRole.Slider)
                Frame("lift", down, .12f);
            if (role == UiAccessibilityRole.Slider)
            {
                hover = hover with { MousePosition = new(hover.MousePosition.X + 20, hover.MousePosition.Y) };
                Frame("drag", hover with { LeftMouseDown = true });
            }
            Frame("release", hover with { LeftMouseReleased = true });
            for (int i = 0; i < 26; i++) Frame("motion" + i, hover);
            Frame("out", idle);
            Frame("settle", idle, .55f);
            for (int i = 0; i < 4; i++) Frame("idle", idle);
            var end = Find();
            check(role switch
            {
                UiAccessibilityRole.Slider => end.Range?.Value != start.Range?.Value,
                UiAccessibilityRole.RadioButton => end.Selected == true && start.Selected != true,
                _ => end.Checked == false && start.Checked == true
            }, $"{page} receives the real pointer change");
            check(device.Renderer.LastFrameMetrics.RepaintPixelCount == 0 && surface.Repairs.Count == 0,
                $"{page} stops repainting after release");
            if (role == UiAccessibilityRole.Checkbox)
            {
                Frame("highlight", down with { LeftMousePressed = true }, highlight: true);
                Frame("clear", hover with { LeftMouseReleased = true });
                check(outlineSeen, "The green outline follows the local checkbox repair and cleans up on disable");
            }
            check(peak > 0 && peak <= limit && retainedPeak > 0 && retainedPeak <= limit,
                $"{page} repairs only the control and its effects (Vulkan {peak}, retained {retainedPeak})");
        }
        Console.WriteLine($"Gallery repairs compared to full rendering on {frames} frames");
    }
}
