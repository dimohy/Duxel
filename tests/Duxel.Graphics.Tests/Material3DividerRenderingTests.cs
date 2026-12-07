using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3DividerRenderingTests
{
    private const int Width = 420, Height = 300;
    private const float Padding = 16;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var upload = true;
        var primary = new UiColor(80, 122, 174);
        var hairline = new UiColor(184, 81, 135);

        foreach (var dark in new[] { false, true })
        {
            var design = dark ? Material3Theme.Dark : Material3Theme.Light;
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            var outline = colors.OutlineVariant ?? colors.Outline;
            fixture.Context.SetDesign(design);
            using var column = Dux.SizedBox(Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
                Material.HorizontalDivider()), width: 160);
            using var row = Dux.SizedBox(Dux.Row(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
                Material.VerticalDivider()), height: 72);

            var horizontal = Frame(column, new(1, 1));
            var vertical = Frame(row, new(1, 1));
            check(Count(horizontal, outline) == 160 && Pixel(horizontal, 175, 16) == outline.Rgba &&
                Count(vertical, outline) == 72 && Pixel(vertical, 16, 87) == outline.Rgba,
                $"Material dividers fill their bounded axis at one DIP and use OutlineVariant (dark={dark})");
            check(!tree.CaptureSnapshot().Elements.Any(item => item.Node.Focusable),
                $"A decorative divider does not create a focus target (dark={dark})");
        }

        using (var fixedLine = Material.HorizontalDivider(new Material3DividerOptions(Length: 54, Thickness: 3, Color: primary)))
        {
            var frame = Frame(fixedLine, new(1, 1));
            check(Count(frame, primary) == 54 * 3 && Pixel(frame, 69, 18) == primary.Rgba,
                "Material divider paints the requested length, thickness, and color");
        }

        using (var right = Material.VerticalDivider(length: 37))
        {
            var frame = Frame(right, new(1, 1));
            var outline = Material3Theme.DarkColors.OutlineVariant ?? Material3Theme.DarkColors.Outline;
            check(Count(frame, outline) == 37 && Pixel(frame, 16, 52) == outline.Rgba,
                "The positional divider length retains its original layout");
        }

        using (var horizontal = Material.HorizontalDivider(new Material3DividerOptions(Thickness: 3)))
        using (var vertical = Material.VerticalDivider(new Material3DividerOptions(Thickness: 4)))
        {
            var unbounded = new UiBoxConstraints();
            Frame(horizontal, new(1, 1), ui =>
            {
                check(horizontal.MeasureConstrained(ui, unbounded) == new UiVector2(0, 3) &&
                    vertical.MeasureConstrained(ui, unbounded) == new UiVector2(4, 0),
                    "Unbounded automatic dividers request finite geometry and keep their thickness");
            });
        }

        using (var tight = Dux.SizedBox(Material.VerticalDivider(new Material3DividerOptions(Thickness: 4, Color: primary)),
            width: 7, height: 41))
        {
            var frame = Frame(tight, new(1, 1));
            check(Count(frame, primary) == 4 * 41 && Pixel(frame, 19, 56) == primary.Rgba && Pixel(frame, 20, 56) != primary.Rgba,
                "A tight parent controls divider layout without changing its defined stroke thickness");
        }

        using var horizontalHairline = Dux.SizedBox(Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
            Material.HorizontalDivider(new Material3DividerOptions(Thickness: 0, Color: hairline))), width: 96);
        using var verticalHairline = Dux.SizedBox(Dux.Row(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
            Material.VerticalDivider(new Material3DividerOptions(Thickness: 0, Color: hairline))), height: 96);
        foreach (var scale in new[] { new UiVector2(1, 1), new(1.25f, 1.5f), new(2, 2), new(1, 1) })
        {
            var horizontal = Frame(horizontalHairline, scale);
            var vertical = Frame(verticalHairline, scale);
            var x = (int)(Padding * scale.X);
            var y = (int)(Padding * scale.Y);
            var horizontalCount = Count(horizontal, hairline);
            var verticalCount = Count(vertical, hairline);
            check(horizontalCount == (int)(96 * scale.X) && verticalCount == (int)(96 * scale.Y) &&
                Pixel(horizontal, x + 1, y) == hairline.Rgba && Pixel(horizontal, x + 1, y + 1) != hairline.Rgba &&
                Pixel(vertical, x, y + 1) == hairline.Rgba && Pixel(vertical, x + 1, y + 1) != hairline.Rgba,
                $"Both hairlines occupy one framebuffer pixel after a scale change ({scale.X} × {scale.Y}: {horizontalCount}/{verticalCount})");
        }

        var forced = new UiForcedColorPalette(new(4, 8, 16), new(240, 230, 220), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        fixture.Context.SetDesign(Material3Theme.Dark with { Theme = forced.Apply(Material3Theme.Dark.Theme) });
        var contrast = Frame(horizontalHairline, new(1, 1));
        check(Count(contrast, forced.CanvasText) == 96 && Count(contrast, hairline) == 0,
            "The divider honors system contrast colors even when it has a custom color");

        byte[] Frame(UiWidget widget, UiVector2 scale, Action<UiImmediateContext>? inspect = null)
        {
            var size = new UiVector2(Width / scale.X, Height / scale.Y);
            fixture.Context.NewFrame(new(1f / 60, size, scale), Idle, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            if (upload)
            {
                fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, new(2), UiTextureFormat.Rgba8Unorm,
                    1, 1, new byte[] { 255, 255, 255, 255 }));
                upload = false;
            }
            fixture.Context.Render(new DividerScreen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: Padding);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, size.X, size.Y), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                inspect?.Invoke(ui);
                widget.Render(ui);
            }));
            using var data = fixture.Context.GetDrawData();
            return fixture.Render(data);
        }

        static int Count(byte[] pixels, UiColor color)
        {
            var count = 0;
            for (var i = 0; i < pixels.Length; i += 4)
                if (BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(i, 4)) == color.Rgba)
                    count++;
            return count;
        }

        static uint Pixel(byte[] pixels, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
    }

    private sealed class DividerScreen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
