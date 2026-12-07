using Duxel.Core;
using Duxel.Material3;

internal static class Material3SegmentPolygonTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 848;
        const int height = 76;
        const string label = "최근에 수정한 파일만 표시";
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var polygon = Material3SurfacePolygon.FromVertices(
            [new(0, 0), new(.17f, 0), new(.27f, .59f), new(.39f, 0), new(1, 0), new(1, 1), new(0, 1)]);
        UiOutlineContour[] contours =
        [
            new(new(.1f, 0),
                [new(new(1, 0)), new(new(1, 1)), new(new(.1f, 1)), new(new(.1f, 0), new(0, 1), new(0, 0))]),
            new(new(.13f, .5f),
                [new(new(.19f, .21f), new(.13f, .21f)), new(new(.25f, .5f), new(.25f, .21f)),
                 new(new(.19f, .79f), new(.25f, .79f)), new(new(.13f, .5f), new(.13f, .79f))])
        ];
        var path = Material3SurfacePolygon.FromPath(contours);
        var outlineGeometry = UiOutlinePath.Flatten(contours);
        var disconnected = UiPolygon.FromContours(
        [
            [new(0, 0), new(.3f, 0), new(.3f, 1), new(0, 1)],
            [new(.7f, 0), new(1, 0), new(1, 1), new(.7f, 1)]
        ]);
        var unit = new UiRect(0, 0, 1, 1);
        check(outlineGeometry.Contains(unit, new(.29f, .5f)) && !outlineGeometry.Contains(unit, new(.19f, .5f)) &&
            !outlineGeometry.Contains(unit, new(.03f, .12f)) && outlineGeometry.Contains(unit, new(.06f, .5f)),
            "Compound curved outlines use even-odd holes and the cubic outer edge for hit tests");
        check(disconnected.Contains(unit, new(.15f, .5f)) && disconnected.Contains(unit, new(.85f, .5f)) &&
            !disconnected.Contains(unit, new(.5f, .5f)),
            "Closing separate islands does not add connecting edges between contours");
        var invalidControls = false;
        try { UiOutlinePath.Flatten([new(default, [new(new(1, 1), Control2: new(.5f, .5f))])]); }
        catch (ArgumentException) { invalidControls = true; }
        check(invalidControls, "A cubic outline segment requires both control points before rasterization");
        var lineAndCurve = new UiOutlineContour(new(0, 0), [new(new(1, 0)), new(new(1, 1), new(0, 1))]);
        var cubics = UiOutlinePath.ReadContour(lineAndCurve).ToArray();
        check(cubics is [{ IsLine: true }, { IsLine: false }, { IsLine: true }] &&
            cubics[1].Control1 == new UiVector2(1f / 3, 2f / 3) && cubics[1].Control2 == new UiVector2(1f / 3, 1) &&
            cubics[^1].End == lineAndCurve.Start &&
            UiOutlinePath.Flatten([lineAndCurve]).SameOutline(UiOutlinePath.FlattenCubics([cubics])),
            "The common path reader degree-elevates a quadratic exactly, closes line segments, and preserves the static outline");
        var options = new Material3SegmentedButtonOptions(Colors: new(
            Active: new(Container: new(39, 111, 93), Content: new(255, 255, 255)),
            Inactive: new(Container: new(48, 80, 108), Content: new(255, 255, 255))),
            Border: new(2, new(231, 139, 71))) { Polygon = polygon, Icons = new(Active: null) };

        foreach (var dark in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var single in new[] { false, true })
        foreach (var compound in new[] { false, true })
        {
            var description = $"single={single}, rtl={rtl}, dark={dark}, compound={compound}";
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var selected = new UiState<bool>(false);
            using var shaped = Create(compound ? options with { Polygon = path } : options);
            using var rectangular = Create(options with { Polygon = null });
            var current = shaped;
            var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

            UiWidget Create(Material3SegmentedButtonOptions style)
            {
                if (!single)
                    return Material.MultiChoiceSegmentedButtonRow(
                        [Material.MultiChoiceSegmentedButton(label, selected.Binding, style),
                         Material.MultiChoiceSegmentedButton("모든 파일", new UiState<bool>(false).Binding)], width: 810, space: 2);
                var binding = new UiBinding<string?>(() => selected.Value ? "recent" : "all", value => selected.Value = value == "recent");
                return Material.SingleChoiceSegmentedButtonRow("파일 보기", binding,
                    [Material.SegmentedButton("recent", label, style),
                     Material.SegmentedButton("all", "모든 파일", new Material3SegmentedButtonOptions())], width: 810, space: 2);
            }

            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(15, 20, 29), ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                current.Render(ui);
            }

            UiAccessibilityElement GetItem() => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == label &&
                element.Node.Role == (single ? UiAccessibilityRole.RadioButton : UiAccessibilityRole.Checkbox));

            var off = fixture.Capture(Draw);
            var entry = GetItem();
            var hit = entry.Node.Bounds;
            var face = new UiRect(hit.X - (rtl ? 1 : 0), hit.Y + 4, hit.Width + 1, hit.Height - 8);
            UiVector2 Point(float logicalX, float localY) =>
                new(face.X + face.Width * (rtl ? 1 - logicalX : logicalX), face.Y + face.Height * localY);
            var notch = compound ? Point(.19f, .50f) : Point(.27f, .30f);
            var interior = compound ? Point(.31f, .78f) : Point(.27f, .78f);
            var outline = Point(.72f, .025f);
            check(Pixel(off, notch) == 0x0F141D && Pixel(off, interior) == 0x30506C && Pixel(off, outline) == 0xE78B47,
                $"A mirrored segment uses the same compound or concave outline for fill and stroke ({description})");
            if (compound)
            {
                var holeBorder = Point(.25f, .5f);
                var insideOutline = Point(.062f, .5f);
                var outsideCurve = Point(.027f, .1f);
                check(Enumerable.Range(-3, 7).Any(x => Pixel(off, new(holeBorder.X + x, holeBorder.Y)) == 0xE78B47) &&
                    Pixel(off, insideOutline) == 0x30506C && Pixel(off, outsideCurve) == 0x0F141D,
                    $"The curved compound face strokes the internal hole and follows the outer curve ({description})");
            }

            current = rectangular;
            var referenceInk = LabelSpan(fixture.Capture(Draw), hit);
            var actualInk = LabelSpan(off, hit);
            current = shaped;
            check(referenceInk > 90 && Math.Abs(actualInk - referenceInk) <= 2,
                $"A long Korean label fits in the safe band beside the notch ({description})");

            fixture.Capture(Draw, idle with { MousePosition = notch, LeftMousePressed = true, LeftMouseDown = true });
            fixture.Capture(Draw, idle with { MousePosition = notch, LeftMouseReleased = true });
            check(!selected.Value, $"A click through the notch does not select a segment ({description})");
            fixture.Capture(Draw, idle with { MousePosition = interior, LeftMousePressed = true, LeftMouseDown = true });
            fixture.Context.State.AdvanceTime(.16f);
            var pressed = fixture.Capture(Draw, idle with { MousePosition = interior, LeftMouseDown = true });
            fixture.Capture(Draw, idle with { MousePosition = notch, LeftMouseReleased = true });
            check(Pixel(pressed, notch) == Pixel(off, notch) && Pixel(pressed, interior) != Pixel(off, interior) && !selected.Value,
                $"The ripple stays inside the outline and releasing in the notch cancels the press ({description})");

            fixture.Capture(Draw, idle with { MousePosition = interior, LeftMousePressed = true, LeftMouseDown = true });
            fixture.Capture(Draw, idle with { MousePosition = interior, LeftMouseReleased = true });
            fixture.Capture(Draw, idle);
            fixture.Context.State.AdvanceTime(.5f);
            var on = fixture.Capture(Draw, idle);
            check(selected.Value && Pixel(on, interior) == 0x276F5D && Pixel(on, notch) == Pixel(off, notch),
                $"Clicking inside selects the segment without filling the notch ({description})");
            fixture.WriteCapturePng(Path.Combine(output, $"segment-polygon-{dark}-{rtl}-{single}{(compound ? "-compound" : "")}.png"), on);

            selected.Value = false;
            fixture.Capture(Draw, idle);
            entry = GetItem();
            var action = tree.RequestAction(entry.Node.Id, entry.RuntimeId,
                single ? UiAccessibilityAction.Select : UiAccessibilityAction.Toggle, wait: false);
            fixture.Capture(Draw, idle);
            check(action == UiAccessibilityResult.Success && selected.Value,
                $"Accessible activation does not depend on the pointer being inside the polygon ({description})");
        }

        static uint Pixel(byte[] pixels, UiVector2 point)
        {
            var offset = ((int)point.Y * width + (int)point.X) * 4;
            return (uint)(pixels[offset] << 16 | pixels[offset + 1] << 8 | pixels[offset + 2]);
        }

        static int LabelSpan(byte[] pixels, UiRect bounds)
        {
            var left = width;
            var right = -1;
            for (var y = (int)bounds.Y + 7; y < (int)(bounds.Y + bounds.Height) - 7; y++)
            for (var x = (int)bounds.X + 5; x < (int)(bounds.X + bounds.Width) - 5; x++)
            {
                if (Pixel(pixels, new(x, y)) != 0xFFFFFF) continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
            }
            return right >= left ? right - left + 1 : 0;
        }
    }
}
