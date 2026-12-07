using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ScrimRenderingTests
{
    private const int Width = 320, Height = 200;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var background = new UiColor(220, 180, 150);
        var themeScrim = new UiColor(40, 80, 120, 38);
        fixture.Context.SetDesign(Material3Theme.Create(Material3Theme.LightColors with { Scrim = themeScrim }));

        using var standard = Dux.SizedBox(Material.Scrim(), width: 140, height: 70);
        var normal = Frame(standard);
        check(MatchesBlend(Pixel(normal, 25, 25), themeScrim, background, 82 / 255f) &&
            Pixel(normal, 153, 25) == background.Rgba && Pixel(normal, 25, 83) == background.Rgba,
            "The default Material scrim uses the theme RGB at 32 percent opacity and stays inside its assigned rectangle");

        var opacity = new UiState<float>(1);
        var dismissals = 0;
        var backgroundClicks = 0;
        var overlay = new UiColor(20, 70, 100);
        const string dismiss = "Dismiss layer";
        using var interactive = Dux.SizedBox(Material.Scrim(overlay, () => opacity.Value, dismiss, () => dismissals++),
            width: 150, height: 90);
        var solid = Frame(interactive);
        var target = Find(dismiss);
        check(target.Node.Bounds is { Width: 150, Height: 90 } && Pixel(solid, 25, 25) == overlay.Rgba &&
            Pixel(solid, 163, 25) == background.Rgba, "A custom Material scrim paints and exposes the same bounded input area");

        opacity.Value = .5f;
        var translucent = Frame(interactive);
        opacity.Value = -1;
        var transparent = Frame(interactive);
        opacity.Value = 2;
        var clamped = Frame(interactive);
        check(MatchesBlend(Pixel(translucent, 25, 25), overlay, background, 128 / 255f) &&
            Pixel(transparent, 25, 25) == background.Rgba && Pixel(clamped, 25, 25) == overlay.Rgba,
            "Material scrim opacity follows its live value and clamps both ends of the range");

        Click(interactive, new(180, 40));
        Click(interactive, new(45, 40));
        check(dismissals == 1, "Only a press and release inside an interactive Material scrim invokes dismissal");
        target = Find(dismiss);
        var invoke = tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame(interactive);
        check(invoke == UiAccessibilityResult.Success && dismissals == 2,
            "A Material scrim exposes an assistive-technology dismiss action");

        using var decorative = Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
            Material.Button("Page action", () => backgroundClicks++), Material.Scrim(overlay)), width: 150, height: 90);
        Frame(decorative);
        Click(decorative, new(45, 40));
        check(backgroundClicks == 1 && !tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == dismiss),
            "A decorative Material scrim creates no dismiss target and leaves pointer input to the underlying content");

        byte[] Frame(UiWidget view, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), background, ui.WhiteTextureId);
            view.Render(ui);
        }, input ?? Idle);

        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Name == name && item.Node.Role == UiAccessibilityRole.Button);

        void Click(UiWidget view, UiVector2 point)
        {
            Frame(view, Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Frame(view, Idle with { MousePosition = point, LeftMouseReleased = true });
        }
    }

    private static uint Pixel(byte[] pixels, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));

    private static bool MatchesBlend(uint pixel, UiColor foreground, UiColor background, float alpha)
    {
        return Channel(0) && Channel(8) && Channel(16);

        bool Channel(int shift)
        {
            var expected = (byte)(foreground.Rgba >> shift) * alpha + (byte)(background.Rgba >> shift) * (1 - alpha);
            return MathF.Abs((byte)(pixel >> shift) - expected) <= 1;
        }
    }
}
