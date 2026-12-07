using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TooltipPathTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 450;
        const int height = 255;
        var background = new UiColor(237, 223, 214);
        var fill = new UiColor(26, 87, 122);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var body = Material3SurfacePolygon.FromPath([
            new(new(.12f, 0), [new(new(.88f, 0)), new(new(1, .2f)), new(new(1, .8f)), new(new(.88f, 1)),
                new(new(.12f, 1)), new(new(0, .8f)), new(new(0, .2f))]),
            new(new(.4f, .28f), [new(new(.6f, .28f)), new(new(.6f, .72f)), new(new(.4f, .72f))]),
        ]);
        var caret = Material3SurfacePolygon.FromPath([
            new(new(.1f, 0), [new(new(.9f, 0)), new(new(1, 1)), new(new(0, 1))]),
        ]);
        foreach (var rich in new[] { false, true })
        foreach (var (arrow, customCaret) in new[] { (false, false), (true, false), (true, true) })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            var state = new Material3TooltipState();
            var target = Material.Button("Outline anchor", () => { });
            var content = Dux.SizedBox(Material.Text("Path"), width: 106, height: 40);
            using var tooltip = rich
                ? Material.RichTooltip(target, content, "Path tooltip", state,
                    options: new(Position: UiPopupPosition.Below, Gap: 16, ContainerColor: fill, ShadowElevation: 0, Persistent: true)
                    { Polygon = body, CaretPolygon = customCaret ? caret : null, CaretSize = arrow ? new(28, 12) : null })
                : Material.PlainTooltip(target, content, "Path tooltip", state,
                    options: new(Position: UiPopupPosition.Below, Gap: 16, ContainerColor: fill, Persistent: true)
                    { Polygon = body, CaretPolygon = customCaret ? caret : null, CaretSize = arrow ? new(28, 12) : null });
            var tier = int.MinValue;
            byte[] Frame(UiVector2? pointer = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 46);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                tier = ui.GetHoveredPopupTier();
                tooltip.Render(ui);
            }, pointer is { } at ? idle with { MousePosition = at } : idle, prefersReducedMotion: true);
            UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name).Node.Bounds;
            state.Show();
            var pixels = Frame();
            var tip = Bounds("Path tooltip");
            var anchor = Bounds("Outline anchor");
            UiColor Pixel(UiVector2 point) => new(BinaryPrimitives.ReadUInt32LittleEndian(
                pixels.AsSpan(((int)point.Y * width + (int)point.X) * 4, 4)));
            var centerX = tip.X + tip.Width / 2;
            var y = tip.Y + tip.Height / 2;
            var hole = new UiVector2(centerX, y);
            var cut = new UiVector2(tip.X + 2, tip.Y + 2);
            var inside = new UiVector2(tip.X + 3, y);
            var caretCenter = new UiVector2(anchor.X + anchor.Width / 2, tip.Y - (arrow ? 10 : 2));
            var caretWing = caretCenter with { X = caretCenter.X + 8 };
            check(Pixel(hole) == background && Pixel(cut) == background && Pixel(inside) == fill &&
                Pixel(caretCenter) == (arrow ? fill : background) && Pixel(caretWing) == (customCaret ? fill : background),
                $"The popup keeps its hole and bevel and paints the selected caret (rich={rich}, arrow={arrow}, custom={customCaret})");
            _ = Frame(hole);
            var holeTier = tier;
            _ = Frame(cut);
            var cutTier = tier;
            _ = Frame(inside);
            var bodyTier = tier;
            _ = Frame(caretCenter);
            var caretTier = tier;
            _ = Frame(caretWing);
            check(holeTier == int.MinValue && cutTier == int.MinValue && bodyTier > 0 &&
                (caretTier > 0) == arrow && (tier > 0) == customCaret,
                $"The popup priority follows the path (rich={rich}, arrow={arrow}, custom={customCaret})");
        }

        // Crossing contours introduce more vertices than either of the two bounded input paths.
        static UiVector2[] Rect(float x, float y, float width, float height)
            => [new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height)];
        var vertical = UiPolygon.FromContours(Enumerable.Range(1, 18).Select(i => Rect(i * .05f, 0, .02f, 1)));
        var horizontal = UiPolygon.FromContours(Enumerable.Range(1, 18).Select(i => Rect(0, i * .05f, 1, .02f)));
        var combined = new TooltipPath(vertical, horizontal).Combine(new(100, 100), default,
            new(new(50, 0), new(0, 100), new(100, 100)), new(0, 0, 100, 100));
        check(combined is { } grid && grid.Vertices.Length > 256 && grid.Contains(new(0, 0, 100, 100), new(6, 9)) &&
            !grid.Contains(new(0, 0, 100, 100), new(9, 9)), "The computed union preserves holes beyond the input vertex budget");
    }
}
