using Duxel.Core;
#if WINDOWS
using Duxel.Gallery;
#endif

internal static class ThemeTransitionRenderingTests
{
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check, int frameSlots = 2)
    {
        Directory.CreateDirectory(output);
        CheckSystemPreference(check);
        foreach (var samples in new[] { 1, 4 })
            CheckTheme(output, check, samples, frameSlots);
#if WINDOWS
        CheckGallery(output, check);
#endif
    }

    private static void CheckSystemPreference(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetDesign(UiCompiledDesign.Windows11Dark);
        UiSystemColorScheme? observed = null;
        var screen = Dux.Screen(Dux.View(ui => observed = ui.SystemColorScheme));
        foreach (UiSystemColorScheme? preference in new UiSystemColorScheme?[] { UiSystemColorScheme.Light, UiSystemColorScheme.Dark, null })
        {
            context.NewFrame(new(1f / 60, new(320, 240), new(1, 1)) { SystemColorScheme = preference },
                Idle, new(0, 0, 320, 240), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
            check(observed == preference && context.GetStyle().FluentColorScheme == UiFluentColorScheme.Dark,
                $"Host preference {preference?.ToString() ?? "absent"} stays independent of an explicit app theme");
        }
    }

    private static void CheckTheme(string output, Action<bool, string> check, int samples, int frameSlots)
    {
        const int width = 256, height = 160;
#if WINDOWS
        var platform = PresentationTestPlatform.CreatePixelSized(width, height);
#else
        var platform = PresentationTestPlatform.Create(width, height);
#endif
        using var fixture = new PresentationReuseTests.Fixture(frameSlots, true, platform, msaaSamples: samples);
        var before = UiCompiledDesign.Windows11Dark.Theme;
        before.WindowBg = new(23, 47, 105);
        var after = UiCompiledDesign.Windows11.Theme;
        after.WindowBg = new(223, 181, 80);
        fixture.Context.SetTheme(before);
        UiTheme? request = null;
        var motion = default(UiThemeTransition);
        byte[] Frame(float seconds = .016f, bool reduced = false)
            => fixture.Capture(ui =>
            {
                var rect = new UiRect(0, 0, width, height);
                ui.GetWindowDrawList().AddRectFilled(rect, ui.GetStyle().WindowBg, ui.WhiteTextureId);
                if (request is not { } theme)
                    return;
                request = null;
                if (motion == default)
                    ui.RequestTheme(theme);
                else
                    ui.RequestTheme(theme, motion);
            }, Idle, prefersReducedMotion: reduced, deltaTime: seconds);

        request = after;
        Frame();
        var immediate = Frame();
        check(Pixel(immediate, width, 5, 5) == after.WindowBg && Pixel(immediate, width, 245, 150) == after.WindowBg,
            $"RequestTheme applies the new theme immediately by default ({samples} samples)");
        request = before;
        Frame();
        var old = Frame();
        motion = new(new(190, 36), .36);
        request = after;
        var outgoing = Frame();
        Frame();
        var middle = Frame(seconds: .056f);
        check(old.AsSpan().SequenceEqual(outgoing) && Pixel(middle, width, 190, 36) == after.WindowBg &&
            Pixel(middle, width, 240, 36) == after.WindowBg && Pixel(middle, width, 5, 150) == before.WindowBg,
            $"The real Vulkan frame reveals the new theme from the supplied origin ({samples} samples)");
        var expanded = Frame(seconds: .1f);
        check(Pixel(middle, width, 36, 36) == before.WindowBg && Pixel(expanded, width, 36, 36) == after.WindowBg,
            $"The circular edge expands over successive frames ({samples} samples)");
        var settled = Frame(seconds: .4f);
        check(settled.AsSpan().SequenceEqual(immediate), $"The finished transition matches the ordinary new theme ({samples} samples)");
        fixture.WriteCapturePng(Path.Combine(output, $"theme-{samples}-before.png"), old);
        fixture.WriteCapturePng(Path.Combine(output, $"theme-{samples}-middle.png"), middle);
        fixture.WriteCapturePng(Path.Combine(output, $"theme-{samples}-after.png"), settled);

        request = before;
        Frame(reduced: true);
        check(Frame(reduced: true).AsSpan().SequenceEqual(old), $"Reduced motion switches immediately ({samples} samples)");

        request = after;
        Frame();
        Frame();
        Frame(.07f);
        request = before;
        var composed = Frame();
        var reversed = Frame();
        check(Pixel(composed, width, 211, 36) == Pixel(reversed, width, 211, 36) &&
            Pixel(composed, width, 10, 140) == Pixel(reversed, width, 10, 140),
            $"Reversing a transition starts from the last composed frame ({samples} samples)");
        check(Frame(.4f).AsSpan().SequenceEqual(old), $"A rapid reversal settles on the latest requested theme ({samples} samples)");
    }

#if WINDOWS
    private static void CheckGallery(string output, Action<bool, string> check)
    {
        const int width = 1280, height = 900;
        using var fixture = new PresentationReuseTests.Fixture(2, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows()) { FreezeDiagnosticText = true, SelectedPage = "MenuBar" };
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(UiCompiledDesign.Windows11Dark);
        fixture.Context.SetAccessibilityTree(tree);
        void Draw(UiImmediateContext ui)
        {
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            gallery.Render(ui);
        }

        var before = fixture.Capture(Draw);
        var toggle = tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Role == UiAccessibilityRole.Switch && element.Node.Name == GalleryText.Get("Toggle theme"));
        var bounds = toggle.Node.Bounds;
        var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var mouse = Idle with { MousePosition = center };
        VerifyThemeTooltip(output, check, fixture, tree, Draw, mouse);
        fixture.Capture(Draw, mouse with { LeftMousePressed = true, LeftMouseDown = true });
        using (var outgoing = fixture.Build(Draw, mouse with { LeftMouseReleased = true }))
        {
            check(outgoing.ThemeSnapshotCapture.HasValue, "Clicking the Gallery theme toggle enables the circular transition by default");
            fixture.Render(outgoing);
        }
        fixture.Capture(Draw, mouse);
        byte[] middle;
        using (var reveal = fixture.Build(Draw, mouse, deltaTime: .055f))
        {
            var front = reveal.DrawLists[^1];
            var command = front.Commands.FirstOrDefault(item => item.TextureId == reveal.ThemeSnapshotReveal);
            var circle = command.CircleCutoutIndexPlusOne > 0
                ? front.RectFilledPrimitives![(int)command.CircleCutoutIndexPlusOne - 1].Rect : default;
            check(reveal.ThemeSnapshotReveal.HasValue && MathF.Abs(circle.X - center.X) < 1 &&
                MathF.Abs(circle.Y - center.Y) < 1 && circle.Width > 0, "The Gallery reveals the new theme from the center of its actual switch");
            middle = fixture.Render(reveal);
        }
        var after = fixture.Capture(Draw, mouse, deltaTime: .4f);
        var changedToLight = 0;
        var stillDark = 0;
        for (var y = 0; y < height; y += 10)
        for (var x = 0; x < width; x += 10)
        {
            var old = Pixel(before, width, x, y);
            var current = Pixel(middle, width, x, y);
            var next = Pixel(after, width, x, y);
            if (old == next)
                continue;
            if (current == next)
                changedToLight++;
            if (current == old)
                stillDark++;
        }
        check(changedToLight > 100 && stillDark > 100, "The Gallery frame contains both themes while the circular transition is running");
        fixture.WriteCapturePng(Path.Combine(output, "gallery-before.png"), before);
        fixture.WriteCapturePng(Path.Combine(output, "gallery-middle.png"), middle);
        fixture.WriteCapturePng(Path.Combine(output, "gallery-after.png"), after);
    }

    private static void VerifyThemeTooltip(string output, Action<bool, string> check,
        PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree, Action<UiImmediateContext> draw,
        UiInputState mouse)
    {
        UiAccessibilityElement? Tooltip() => tree.CaptureSnapshot().Elements
            .Where(element => element.Node.Role == UiAccessibilityRole.Tooltip
                && element.Node.Name == GalleryText.Get("Toggle theme"))
            .Select(static element => (UiAccessibilityElement?)element).SingleOrDefault();
        byte[] Frame(UiInputState input, float seconds = .016f) => fixture.Capture(draw, input, deltaTime: seconds);

        Frame(mouse);
        Frame(mouse, .8f);
        if (Tooltip() is not { } tooltip)
            throw new InvalidOperationException("The real Gallery theme tooltip must appear on hover.");
        var bounds = tooltip.Node.Bounds;
        var below = mouse with { MousePosition = new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2) };
        var body = mouse with { MousePosition = new(mouse.MousePosition.X - 120, bounds.Y + bounds.Height + 56) };
        Frame(below);
        Frame(mouse, .08f);
        var returned = Frame(mouse, .4f);
        check(Tooltip() is not null, "Quick in-window reentry cancels the Gallery theme tooltip hide");
        Frame(below);
        var hidden = Frame(below, .27f);
        check(Tooltip() is null, "Leaving the Gallery theme switch for its former tooltip bounds hides the hint");
        var width = (int)fixture.FrameInfo.DisplaySize.X;
        var pixelIndex = ((int)below.MousePosition.Y * width + (int)below.MousePosition.X) * 4;
        check(!returned.AsSpan(pixelIndex, 4).SequenceEqual(hidden.AsSpan(pixelIndex, 4)),
            "Vulkan paints the underlying Gallery pixels again after the theme hint closes");
        fixture.WriteCapturePng(Path.Combine(output, "gallery-theme-hint-returned.png"), returned);
        fixture.WriteCapturePng(Path.Combine(output, "gallery-theme-hint-hidden.png"), hidden);

        Frame(mouse);
        Frame(mouse, .8f);
        check(Tooltip() is not null, "Hovering again reopens the Gallery theme hint");
        Frame(body);
        Frame(body with { LeftMousePressed = true, LeftMouseDown = true });
        check(Tooltip() is null, "A press in the Gallery body dismisses the theme hint on the press frame");
        Frame(body with { LeftMouseReleased = true });
    }
#endif

    private static UiColor Pixel(byte[] pixels, int width, int x, int y)
        => new(pixels[(y * width + x) * 4], pixels[(y * width + x) * 4 + 1], pixels[(y * width + x) * 4 + 2]);
}
