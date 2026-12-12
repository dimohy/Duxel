using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ButtonOutlineTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 660, height = 230;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        var paper = Material3Theme.Light.Theme.WindowBg;
        var palette = Material3Theme.LightColors;
        var fill = new UiColor(45, 82, 70);
        var ink = new UiColor(250, 227, 159);
        var border = new UiColor(170, 106, 27);
        var off = new UiColor(80, 68, 142);
        var on = new UiColor(44, 104, 128);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var source = new UiInteractionSource();
        var value = new UiState<bool>(false);
        var clicks = 0;
        var rtl = false;
        UiRasterTextureStatistics shadowStats = default;
        var fillWithHole = WithHole(new(0, .38f), new(.22f, 0));
        var pressedWithHole = WithHole(new(0, 0), new(.22f, 0));
        var outline = new Material3ButtonShapes
        { RestOutline = fillWithHole, PressedOutline = pressedWithHole };
        using var panel = Dux.Row(new UiFlexOptions(Spacing: 24, MainAxisSize: UiMainAxisSize.Min),
            Material.Button("Compound button", () => clicks++, new(Material3ButtonSize.Medium)
            {
                Colors = new(Container: fill, Content: ink),
                Border = new(1, border),
                Shapes = outline,
                InteractionSource = source
            }),
            Material.FilledTonalIconToggleButton("Changing outline", Material3Symbol.Check, value.Binding, new(Material3ButtonSize.Medium)
            {
                Colors = new(Container: off, CheckedContainer: on),
                Shapes = new() { RestOutline = pressedWithHole, PressedOutline = new(4, 0), CheckedOutline = new(3, -90) }
            }),
            Material.ElevatedButton("Raised outline", () => {}, new(Material3ButtonSize.Medium)
            {
                Shapes = new() { RestOutline = fillWithHole },
                Colors = new(Container: fill, Content: ink)
            }));

        var rest = Frame();
        var shadows = shadowStats;
        var action = Element("Compound button");
        var box = action.Node.Bounds;
        var holeX = (int)(.79f * box.Width);
        check(Pixel(rest, box, 5, 5) == paper.Rgba && Pixel(rest, box, holeX, 15) == paper.Rgba &&
            Pixel(rest, box, (int)box.Width - 8, 42) == fill.Rgba && Count(rest, box, border, 0, 4) > 0,
            "The compound button paints its asymmetrical curve, inner hole and border");

        using (source.Begin(UiInteraction.Press))
        {
            var held = Frame();
            check(Pixel(held, box, 5, 5) != paper.Rgba && Pixel(held, box, 5, 5) != fill.Rgba &&
                Pixel(held, box, holeX, 15) == paper.Rgba && Element("Compound button").Node.Bounds == box && clicks == 0,
                "A polygon switches on the first press and the state layer leaves its hole and action alone");
        }
        var released = Frame();
        check(Pixel(released, box, 5, 5) == paper.Rgba,
            "A polygon switches back on the first released frame");
        check(shadows.Uploads > 0 && shadowStats.Uploads == shadows.Uploads,
            "The elevated polygon reuses its resting shadow texture on unchanged frames");

        var secondary = palette.Secondary ?? palette.Primary;
        var onSecondary = palette.OnSecondary ?? palette.OnPrimary;
        int partialFocus;
        int settledFocus;
        using (source.Begin(UiInteraction.Focus))
        {
            Frame(reduce: false);
            partialFocus = Count(Frame(reduce: false, time: .02f), box, secondary, 0, 5);
            settledFocus = Count(Frame(reduce: false, time: .42f), box, secondary, 0, 5);
        }
        Frame(reduce: false);
        var afterLoss = Count(Frame(reduce: false, time: .2f), box, secondary, 0, 5);
        check(partialFocus > 0 && partialFocus < settledFocus && afterLoss == 0,
            $"The two-color focus stroke grows and then recedes ({partialFocus}, {settledFocus}, {afterLoss} pixels)");

        Frame(idle with { KeyEvents = [new(UiKey.Tab, true, default)] });
        var focused = Frame();
        check(Count(focused, box, secondary, 0, 4) > 0 && Count(focused, box, onSecondary, 0, 4) > 0 &&
            Pixel(focused, box, 5, 5) == paper.Rgba && Pixel(focused, box, holeX, 15) == paper.Rgba,
            "Tab paints both focus colors along the contour without filling its outside or hole");
        fixture.WriteCapturePng(Path.Combine(output, "material-button-outline-focus.png"), focused);
        Frame(idle with { KeyEvents = [new(UiKey.Space, true, default)] });
        Frame(idle with { KeyEvents = [new(UiKey.Space, false, default)] });
        check(clicks == 1, "The keyboard action uses the same accessible button through the shape change");

        var toggle = Element("Changing outline");
        var toggleBox = toggle.Node.Bounds;
        var point = new UiVector2(toggleBox.X + 28, toggleBox.Y + 28);
        var pressing = Frame(idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        var checkedFrame = Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        check(Pixel(rest, toggleBox, 8, 8) == off.Rgba && Pixel(pressing, toggleBox, 8, 8) == paper.Rgba &&
            Pixel(checkedFrame, toggleBox, 28, 13) != paper.Rgba && value.Value &&
            Element("Changing outline").Node is { Checked: true, Bounds: var checkedBounds } && checkedBounds == toggleBox,
            "The icon toggle chooses resting, pressed and checked contours with a stable target");

        rtl = true;
        var mirrored = Frame();
        box = Element("Compound button").Node.Bounds;
        check(Pixel(mirrored, box, (int)box.Width - 6, 5) == paper.Rgba &&
            Pixel(mirrored, box, (int)(.21f * box.Width), 15) == paper.Rgba &&
            Pixel(mirrored, box, 5, 5) == fill.Rgba,
            "The path and its hole mirror together in right-to-left layout");

        byte[] Frame(UiInputState? input = null, bool reduce = true, float time = .016f) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), paper, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            using var focus = ui.BeginControlFeedbackScope(new Material3RippleOptions(Focus: Material3RippleFocus.InsetRing));
            panel.Render(ui);
            shadowStats = ui.ShadowTextureStatistics;
        }, input ?? idle, prefersReducedMotion: reduce, deltaTime: time);

        UiAccessibilityElement Element(string name) => tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == name);

        static uint Pixel(byte[] pixels, UiRect bounds, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((((int)bounds.Y + y) * width + (int)bounds.X + x) * 4, 4));

        static int Count(byte[] pixels, UiRect bounds, UiColor color, int top, int bottom)
        {
            var count = 0;
            for (var y = top; y < bottom; y++)
                for (var x = 0; x < bounds.Width; x++)
                    if (Pixel(pixels, bounds, x, y) == color.Rgba)
                        count++;
            return count;
        }

        static Material3SurfacePolygon WithHole(Material3SurfaceVertex start, Material3SurfaceVertex upperEnd) => new()
        {
            Contours =
            [
                new(start, [new(upperEnd, new(.05f, start.Y)), new(new(1, 0)), new(new(1, 1)), new(new(0, 1))]),
                new(new(.72f, .20f), [new(new(.86f, .20f)), new(new(.86f, .35f)), new(new(.72f, .35f))])
            ]
        };
    }
}
