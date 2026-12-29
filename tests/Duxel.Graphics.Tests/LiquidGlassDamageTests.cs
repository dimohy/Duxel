using Duxel.Core;
using Duxel.LiquidGlass;
using static PresentationReuseTests;

internal static class LiquidGlassDamageTests
{
    public static void Run(string output, Action<bool, string> check)
    {
        ReprojectOnResize(check);
        PreviewOverflow(output, check);
        Compare(output, 1, check);
        Compare(output, 4, check);
        CheckMarks(output, check);
        GalleryRepaintTests.Run(output, check);
    }

    private static void ReprojectOnResize(Action<bool, string> check)
    {
        const int width = 320, height = 180;
        using var device = new Fixture(2, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var full = new Fixture(2, false, PresentationTestPlatform.CreatePixelSized(width, height));
        device.Renderer.ValidationReuseReadback = false;
        bool visible = true;
        void Draw(UiImmediateContext ui)
        {
            var list = ui.GetWindowDrawList();
            list.AddRectFilled(new(8, 8, 16, 12), new(80, 80, 80), ui.WhiteTextureId);
            if (visible)
                list.AddRectFilledRounded(new(160, 80, 16, 8), new(0, 122, 255), ui.WhiteTextureId, 3, new(150, 70, 40, 40));
        }

        // Keep the same draw command while changing its screen projection. Warm
        // every swapchain image before removing the mark, so the removal is local.
        void Frame(float scale)
        {
            using var data = device.Build(Draw);
            var projected = data with { DisplaySize = new(width / scale, height / scale), FramebufferScale = new(scale, scale) };
            var reference = full.Render(projected);
            var actual = device.Render(projected);
            check(actual.AsSpan().SequenceEqual(reference), $"Vulkan repairs after a scale change match a full draw, scale={scale}, visible={visible}");
        }
        Frame(1.25f);
        for (int i = 0; i < 10; ++i) Frame(1);
        check(device.Renderer.LastFrameMetrics.RepaintBounds == default, "Unchanged frames settle after a display scale change");
        visible = false;
        Frame(1);
        var repaint = device.Renderer.LastFrameMetrics.RepaintBounds;
        check(repaint == new UiRect(158, 78, 20, 12), $"The removed mark uses its new pixel bounds, got {repaint}");
    }

    private static void PreviewOverflow(string output, Action<bool, string> check)
    {
        const int width = 420, height = 220;
        using var device = new Fixture(2, true, PresentationTestPlatform.CreatePixelSized(width, height), 4);
        device.Context.SetTheme(UiCompiledDesign.Windows11.Theme);
        // Use the same nesting as the editable Gallery preview. The button has
        // 12px of padding below its 48px face. That is a layout boundary, not
        // a scissor. Only the edge of the actual scroll viewport can crop it.
        using var preview = Dux.SizedBox(Dux.ScrollView(Dux.Padding(
            Dux.Column(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Glass.ActionButton("Deploy", () => { }, new(SuccessLabel: "Deployed", Size: GlassSize.Large,
                    Appearance: new(GlassMaterial.Tinted, Color: new(10, 108, 255))))), new(12))), 360, 152);
        void Draw(UiImmediateContext ui)
        {
            ui.SupportsBackdropFilters = true;
            ui.EnableRootViewportContentLayout();
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(255, 255, 255), ui.WhiteTextureId);
            ui.SetCursorScreenPos(new(30, 32));
            preview.Render(ui);
        }

        var down = new UiInputState(new(210, 68), true, false, false, false, false, false, 0, 0, [], [], default, default);
        device.Capture(Draw);
        device.Capture(Draw, down with { LeftMousePressed = true });
        var held = device.Capture(Draw, down, deltaTime: .21f);
        CheckShadow(held, "press");
        var up = down with { LeftMouseDown = false };
        device.Capture(Draw, up with { LeftMouseReleased = true });
        device.Capture(Draw, up);
        var success = device.Capture(Draw, up, deltaTime: .57f);
        CheckShadow(success, "success");
        preview.Options = new(360, 72);
        var clipped = device.Capture(Draw, up);
        check(Red(clipped, 103) < 246 && Red(clipped, 104) == 255,
            "A shorter viewport still clips the shadow at its exact edge");

        static int Red(byte[] frame, int y) => frame[(y * width + 210) * 4];
        void CheckShadow(byte[] frame, string state)
        {
            BrowserPng.Write(Path.Combine(output, $"preview-{state}.png"), width, height, frame);
            // Two overlapping 12% shadows transmit 76% of the light. On white
            // this is about 225 in sRGB. A hard cut or linear alpha gives 255 or 194.
            int peak = Red(frame, 106);
            check(peak is >= 220 and <= 232 && Math.Abs(Red(frame, 103) - peak) <= 6 &&
                Red(frame, 117) > peak && Red(frame, 117) < 255 && Red(frame, 144) == 255,
                $"The {state} shadow fades past the padded column ({Red(frame, 103)}, {peak}, {Red(frame, 117)}, {Red(frame, 144)})");
        }
    }

    private static void CheckMarks(string output, Action<bool, string> check)
    {
        const int width = 720, height = 720;
        using var device = new Fixture(2, true, PresentationTestPlatform.CreatePixelSized(width, height), 4);
        device.Context.SetTheme(UiCompiledDesign.Windows11Dark.Theme);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        int calls = 0;
        UiWidget Slider(GlassSize size) => Glass.SlideToConfirm("Slide", () => { calls++; },
            new(Hint: false, Shimmer: false, Size: size, Color: new(255, 255, 255), Foreground: new(0, 0, 0)));
        using var small = Slider(GlassSize.Small);
        using var medium = Slider(GlassSize.Medium);
        using var large = Slider(GlassSize.Large);
        using var extra = Slider(GlassSize.ExtraLarge);
        (UiWidget Widget, int Y, int H, int Icon)[] controls =
            [(small, 20, 40, 16), (medium, 82, 48, 18), (large, 152, 56, 20), (extra, 230, 96, 32)];

        void Draw(UiImmediateContext ui)
        {
            ui.SupportsBackdropFilters = true;
            ui.EnableRootViewportContentLayout();
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(24, 25, 30), ui.WhiteTextureId);
            foreach (var row in controls)
            {
                ui.SetCursorScreenPos(new(16, row.Y));
                row.Widget.Render(ui);
            }
        }

        void Advance(UiInputState input, float delta = 1f / 60)
        {
            using var frame = device.Build(Draw, input, deltaTime: delta);
            // Texture creation (including the first white texel) is one-shot.
            // Never discard uploads while advancing to a later animation frame.
            if (frame.TextureUpdates.Count > 0)
                device.Render(frame);
        }

        check(!Connected(new byte[width * height * 4], 100, 100, 16),
            "A blank black frame cannot be mistaken for a check");
        Advance(idle);
        foreach (var row in controls)
        {
            int before = calls;
            var start = new UiVector2(16 + row.H / 2, row.Y + row.H / 2);
            var finish = start with { X = 336 - row.H / 2 };
            Advance(idle with { MousePosition = start, LeftMouseDown = true, LeftMousePressed = true });
            Advance(idle with { MousePosition = finish, LeftMouseDown = true });
            Advance(idle with { MousePosition = finish, LeftMouseDown = true }, .1f);
            Advance(idle with { MousePosition = finish, LeftMouseReleased = true });
            for (int i = 0; calls == before && i < 20; i++)
                Advance(idle);
            check(calls == before + 1, $"The {row.H}px thumb reaches its destination once");

            // Anchor the clock to the landing. The flight time depends on thumb size.
            // Sample the bend while the chevron turns into the check.
            for (int i = 0; i < 30; i++)
                Advance(idle);
            var turning = device.Capture(Draw, idle, deltaTime: .065f);
            BrowserPng.Write(Path.Combine(output, $"turning-{row.H}.png"), width, height, turning);
            check(Connected(turning, finish.X, finish.Y, row.Icon, complete: false),
                $"The {row.H}px mark stays connected during the turn");
            for (int i = 0; i < 10; i++)
                Advance(idle, .1f);
        }
        check(calls == controls.Length, "Each size can be dragged into its completed state");
        foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
        {
            using var data = device.Build(Draw, idle);
            var pixels = device.Render(data with
            {
                DisplaySize = new(width / scale, height / scale),
                FramebufferScale = new(scale, scale)
            });
            BrowserPng.Write(Path.Combine(output, $"checks-{(int)(scale * 100)}.png"), width, height, pixels);
            foreach (var row in controls)
                check(Connected(pixels, (336 - row.H / 2) * scale, (row.Y + row.H / 2) * scale, row.Icon * scale),
                    $"The {row.H}px thumb has a connected check at {scale:P0}");
        }

        static bool Connected(byte[] rgba, float cx, float cy, float size, bool complete = true)
        {
            // Both arms and their corner must be one ink island on the white disc.
            var ink = new HashSet<int>();
            for (int y = (int)(cy - size / 2); y < cy + size / 2; y++)
                for (int x = (int)(cx - size / 2); x < cx + size / 2; x++)
                    if (rgba[(y * width + x) * 4] < 128)
                        ink.Add(y * width + x);
            // A valid mark has two distinct tips, a lower elbow, and visible
            // white material around the path. Solid discs and missing uploads
            // must fail even when all their dark pixels form one component.
            if (ink.Count < (complete ? size : size / 2) || ink.Count > size * size * .32f)
                return false;
            if (complete && (
                !ink.Any(p => p % width + .5f < cx - size / 4 && p / width + .5f < cy + size / 8) ||
                !ink.Any(p => p % width + .5f > cx + size / 4 && p / width + .5f < cy - size / 5) ||
                !ink.Any(p => p / width + .5f > cy + size / 5 && MathF.Abs(p % width + .5f - cx) < size / 6) ||
                rgba[((int)(cy - size * .35f) * width + (int)cx) * 4] < 190))
                return false;
            var work = new Stack<int>();
            work.Push(ink.First());
            while (work.TryPop(out int p))
                if (ink.Remove(p))
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if (ink.Contains(p + dy * width + dx))
                                work.Push(p + dy * width + dx);
            return ink.Count == 0;
        }
    }

    private static void Compare(string output, int samples, Action<bool, string> check)
    {
        const int width = 768, height = 458;
        using var device = new Fixture(2, true, PresentationTestPlatform.CreatePixelSized(width, height), samples);
        using var full = new Fixture(2, false, PresentationTestPlatform.CreatePixelSized(width, height), samples);
        // Acquire all images, even if their previous presentation could be reused.
        device.Renderer.ValidationReuseReadback = false;
        using var lens = Glass.Button("First", () => { }, new(Width: 114,
            Appearance: new(Blur: 3, Tint: .24f, Refraction: 1.2f)));
        using var overlap = Glass.Button("Second", () => { }, new(Width: 112,
            Appearance: new(Blur: 4, Tint: .2f, Refraction: 1.1f)));
        using var distant = Glass.Button("Distant", () => { }, new(Width: 104));
        int shift = 0, frame = 0;
        bool shown = true, highlights = false;
        var tone = new UiColor(180, 40, 30);
        var spot = new UiColor(255, 244, 44);
        var foreground = new UiColor(20, 85, 155, 180);
        var background = new UiColor(19, 29, 38);
        var marker = new UiColor(246, 180, 55);

        void Draw(UiImmediateContext ui)
        {
            ui.SupportsBackdropFilters = true;
            ui.SetRepaintHighlights(highlights);
            ui.EnableRootViewportContentLayout();
            var list = ui.GetWindowDrawList();
            list.AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
            list.AddRectFilled(new(10, 18, 67, 26), tone, ui.WhiteTextureId);
            list.AddRectFilled(new(251, 178, 47, 41), spot, ui.WhiteTextureId);
            if (shown)
            {
                ui.SetCursorScreenPos(new(222 + shift, 180));
                lens.Render(ui);
            }
            ui.SetCursorScreenPos(new(311, 207));
            overlap.Render(ui);
            list.AddRectFilled(new(269, 187, 24, 56), foreground, ui.WhiteTextureId);
            ui.SetCursorScreenPos(new(566, 309));
            distant.Render(ui);
            list.PushTexture(ui.WhiteTextureId);
            list.AddTriangleFilled(new(298, 118), new(312, 118), new(305, 127), marker);
            list.PushClipRectFullScreen();
            list.PopClipRect();
            list.PopTexture();
        }
        UiRendererFrameMetrics Render(string phase, bool compare = true)
        {
            using var data = device.Build(Draw);
            var expected = full.Render(data with { RepaintHighlights = false });
            var actual = device.Render(data);
            var metrics = device.Renderer.LastFrameMetrics;
            var bounds = metrics.RepaintBounds;
            Console.WriteLine($"{samples}x {++frame} {phase}: {bounds} regions={metrics.RepaintRegionCount} pixels={metrics.RepaintPixelCount} draws={metrics.DrawCalls}");
            if (phase == "split-outline")
            {
                static bool Green(byte[] bytes, int x, int y)
                {
                    int p = (y * width + x) * 4;
                    return bytes[p] < 32 && bytes[p + 1] > 248 && bytes[p + 2] is >= 68 and <= 86;
                }
                int gap = (16 * width + 151) * 4;
                check(metrics.RepaintRegionCount == 2 && metrics.RepaintPixelCount == 2364 &&
                    Green(actual, 8, 16) && Green(actual, 296, 116) &&
                    actual.AsSpan(gap, 4).SequenceEqual(expected.AsSpan(gap, 4)),
                    $"{samples}x separate outlines follow both repairs and leave the gap alone");
            }
            if (compare && !expected.AsSpan().SequenceEqual(actual))
            {
                int first = expected.AsSpan().CommonPrefixLength(actual) / 4;
                BrowserPng.Write(Path.Combine(output, "full.png"), width, height, expected);
                BrowserPng.Write(Path.Combine(output, "actual.png"), width, height, actual);
                throw new InvalidOperationException($"{phase} pixel mismatch at {first % width},{first / width}");
            }
            return metrics;
        }
        void Settle()
        {
            for (int i = 0; i < 10; i++)
                Render("stable");
        }

        Settle();
        check(Render("idle").RepaintBounds == default, $"{samples}x identical glass needs no colour pass");
        tone = new(10, 235, 110);
        var small = Render("far").RepaintBounds;
        check(small.Width > 0 && small.X + small.Width < 112 && small.Y + small.Height < 74,
            $"{samples}x a distant update does not touch glass");
        Settle();
        spot = new(10, 80, 160);
        var local = Render("backdrop").RepaintBounds;
        check(local.X > 90 && local.Y > 88 && local.X + local.Width < 540 && local.Y + local.Height < 345,
            $"{samples}x changed backdrop repairs only the dependent lenses");
        Settle();
        foreground = new(166, 110, 80, 113);
        Render("above");
        foreach (int offset in new[] { 2, 7, 19, 34, 22, -7, -19, 0 })
        {
            shift = offset;
            Render("motion");
        }
        Settle();
        marker = new(252, 110, 30);
        var triangle = Render("arrow").RepaintBounds;
        check(triangle is { Width: > 0 and < 24, Height: > 0 and < 18 },
            $"{samples}x changing a triangle under the full clip only redraws the triangle");
        Settle();
        tone = new(45, 11, 222);
        marker = new(99, 45, 255);
        var split = Render("split");
        check(split.RepaintRegionCount == 2 && split.RepaintPixelCount == 71 * 30 + 18 * 13,
            $"{samples}x separate edits do not redraw the intervening pixels");
        Settle();
        highlights = true;
        tone = new(44, 170, 245);
        marker = new(25, 110, 205);
        Render("split-outline", compare: false);
        highlights = false;
        Settle();
        tone = new(166, 110, 80);
        spot = new(132, 55, 189);
        var primitive = Render("split-batch");
        // The same edits were measured independently above. Changing both at
        // once must not enlarge either area or fill the gap between them.
        check(primitive.RepaintRegionCount == 2 &&
            primitive.RepaintPixelCount == small.Width * small.Height + local.Width * local.Height,
            $"{samples}x split changes in one batch expand only the region underneath glass");
        Settle();
        // Change the last triangle at the same time: prefix/suffix matching alone
        // would include the stationary third button between these two changes.
        shown = false;
        marker = new(45, 180, 120);
        var removed = Render("removed").RepaintBounds;
        Settle();
        shown = true;
        marker = new(246, 180, 55);
        var restored = Render("restored").RepaintBounds;
        check(removed.X + removed.Width < 540 && restored.X + restored.Width < 540,
            $"{samples}x popup insertion and removal skip an unchanged run before another edit");
        highlights = true;
        for (int i = 0; i < 4; i++)
        {
            shift = 12 * i;
            Render("outline", compare: false);
        }
        highlights = false;
        Settle();
        check(Render("settled").RepaintBounds == default, $"{samples}x overlap, motion, removal and outline cleanup match full redraw");
    }
}
