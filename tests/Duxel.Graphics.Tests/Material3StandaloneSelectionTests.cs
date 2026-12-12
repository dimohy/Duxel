using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3StandaloneSelectionTests
{
    internal static void Run(Action<bool, string> check)
    {
        CheckStrokeStyles(check);
        CheckTransitions(check);
        const int width = 704;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, 180));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var checkbox = new UiState<bool>(false);
        var mixed = new UiState<bool?>(null);
        var radio = new UiState<bool>(false);
        var toggle = new UiState<bool>(false);
        var on = new UiState<bool>(true);
        var source = new UiInteractionSource();
        var mixedFill = new UiColor(174, 47, 92);
        var mixedMark = new UiColor(246, 194, 58);
        var radioInk = new UiColor(45, 105, 220);
        var thumb = new UiColor(93, 160, 74);
        var icon = new UiColor(254, 225, 101);
        var offTrack = new UiColor(88, 49, 123);
        var layout = new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min);
        var disabled = new Material3SelectionInteraction(Enabled: false);
        var quiet = new Material3RippleOptions(Enabled: false);
        using var content = Material.RippleTheme(Dux.Column(layout,
            Dux.Row(layout, Material.Checkbox("Checkbox", checkbox.Binding),
                Material.TriStateCheckbox("Mixed", mixed.Binding, new(ModernStyle: true,
                    Colors: new(Checked: new(Fill: mixedFill, Border: mixedFill, Mark: mixedMark)))),
                Material.RadioButton("Radio", radio.Binding, new(Colors: new(Selected: radioInk))),
                Material.Switch("Switch", toggle.Binding, new Material3SwitchOptions(
                    Colors: new(Off: new(Track: offTrack, Thumb: thumb, Icon: icon)), Interaction: new(Source: source))
                    { ThumbContent = Material.Icon(Material3Symbol.Add, 16) })),
            Dux.Row(layout,
                Material.Switch("Disabled off", toggle.Binding, new Material3SwitchOptions(Interaction: disabled)),
                Material.Switch("Disabled on", on.Binding, new Material3SwitchOptions(Interaction: disabled)),
                Material.TriStateCheckbox("Disabled mixed", new UiState<bool?>(null).Binding,
                    new(ModernStyle: true, Interaction: disabled)),
                Material.RadioButton("Passive radio", on.Binding, new(Interaction: new(ReadOnly: true))))), quiet);
        var direction = UiFlowDirection.LeftToRight;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            using var flow = ui.BeginFluentProvider(null, direction: direction);
            content.Render(ui);
        }

        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var dark in new[] { false, true })
        {
            var design = dark ? Material3Theme.Dark : Material3Theme.Light;
            var scheme = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            fixture.Context.SetDesign(design);
            var pixels = DrawPixels();
            var inactiveOutline = Material3Theme.Blend(scheme.Surface, scheme.OnSurface, .12f);
            var inactiveThumb = Material3Theme.Blend(scheme.Surface, scheme.OnSurface, .38f);
            check(At(pixels, "Disabled off", 24, 24) == inactiveThumb.Rgba &&
                At(pixels, "Disabled off", 34, 8) == inactiveOutline.Rgba &&
                At(pixels, "Disabled on", 44, 24) == scheme.Surface.Rgba &&
                At(pixels, "Disabled on", 21, 24) == inactiveOutline.Rgba,
                $"The switch composites all four disabled track and thumb colors over the active palette (dark={dark})");
            check(At(pixels, "Mixed", 17, 24) == mixedMark.Rgba &&
                At(pixels, "Mixed", 17, 18) == mixedFill.Rgba &&
                At(pixels, "Disabled mixed", 17, 24) == scheme.Surface.Rgba,
                $"Mixed checkboxes render the configured mark and use the modern disabled mark token (dark={dark})");
            check(At(pixels, "Switch", 24, 24) == icon.Rgba && At(pixels, "Switch", 34, 24) == thumb.Rgba &&
                At(pixels, "Switch", 46, 24) == offTrack.Rgba,
                $"Custom switch thumb content uses its icon color and a 24 DIP resting thumb (dark={dark}, icon={At(pixels, "Switch", 24, 24):X8}, thumb={At(pixels, "Switch", 34, 24):X8}, track={At(pixels, "Switch", 46, 24):X8})");
            check(Node("Checkbox").Node.Bounds.Height == 48 && Node("Mixed").Node.ToggleState == UiAccessibilityToggleState.Indeterminate &&
                !tree.CaptureSnapshot().Elements.Any(x => x.Node.Name == "Passive radio"),
                $"The mixed state is exposed and a passive radio creates no redundant focus stop (dark={dark})");
        }

        fixture.Context.SetDesign(Material3Theme.Light);
        using (source.Begin(UiInteraction.Press))
        {
            var held = DrawPixels();
            check(At(held, "Switch", 36, 24) == thumb.Rgba && !toggle.Value,
                "The shared press enlarges the thumb to 28 DIP without changing the switch binding");
        }
        var released = DrawPixels();
        check(At(released, "Switch", 34, 24) == thumb.Rgba && At(released, "Switch", 37, 24) == offTrack.Rgba,
            $"The thumb returns to its resting size outside the antialiased edge ({At(released, "Switch", 34, 24):X8}, {At(released, "Switch", 37, 24):X8})");

        direction = UiFlowDirection.RightToLeft;
        var rtl = DrawPixels();
        var switchWidth = (int)Node("Switch").Node.Bounds.Width;
        check(At(rtl, "Switch", switchWidth - 25, 24) == icon.Rgba,
            "The resting thumb and its content mirror in a right-to-left layout");
        direction = UiFlowDirection.LeftToRight;
        DrawPixels();

        foreach (var (name, role) in new[]
        {
            ("Checkbox", UiAccessibilityRole.Checkbox), ("Mixed", UiAccessibilityRole.Checkbox),
            ("Radio", UiAccessibilityRole.RadioButton), ("Switch", UiAccessibilityRole.Switch)
        })
        {
            var item = Node(name);
            check(item.Node.Role == role &&
                tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Focus, wait: false) == UiAccessibilityResult.Success,
                $"{name} publishes the correct role and allows keyboard focus");
            DrawPixels();
            DrawPixels(idle with { KeyEvents = [new(UiKey.Space, true, default)] });
            DrawPixels(idle with { KeyEvents = [new(UiKey.Space, false, default)] });
            check(Node(name).Node.Checked == true, $"{name} commits its state on keyboard release");
        }
        check(checkbox.Value && mixed.Value == true && radio.Value && toggle.Value,
            "The four selection variants update their bindings through the common input route");
        check(At(DrawPixels(), "Radio", 18, 24) == radioInk.Rgba, "A selected radio uses its configured dot color");
        radio.Value = false;
        toggle.Value = false;
        var focusSource = new UiInteractionSource();
        using var focused = Material.RippleTheme(Material.RadioButton("Ring", radio.Binding,
            new(Interaction: new(Source: focusSource))),
            new(Focus: Material3RippleFocus.InsetRing) { OuterStrokeColor = radioInk });
        using var focusLease = focusSource.Begin(UiInteraction.Focus);
        using var focusFrame = fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            focused.Render(ui);
        }, idle, prefersReducedMotion: true);
        check(focusFrame.DrawLists.Any(list => list.RectFilledPrimitives?.Any(p => p.BorderColor == radioInk && p.BorderThickness == 2) == true),
            "Selection controls use the scoped inset focus ring");

        byte[] DrawPixels(UiInputState? input = null)
        {
            using var frame = fixture.Build(Draw, input ?? idle, prefersReducedMotion: true);
            return fixture.Render(frame);
        }

        UiAccessibilityElement Node(string name) => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name);

        uint At(byte[] pixels, string name, int x, int y)
        {
            var bounds = Node(name).Node.Bounds;
            return BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(4 * (((int)bounds.Y + y) * width + (int)bounds.X + x), 4));
        }
    }

    private static void CheckStrokeStyles(Action<bool, string> check)
    {
        UiVector2[] line = [new(0, 0), new(12, 0)];
        var butt = new CheckboxStrokePath(new(Cap: Material3StrokeCap.Butt)).Build(line, 4, closed: false);
        var square = new CheckboxStrokePath(new(Cap: Material3StrokeCap.Square)).Build(line, 4, closed: false);
        var round = new CheckboxStrokePath(new(Cap: Material3StrokeCap.Round)).Build(line, 4, closed: false);
        check(!Contains(butt, -1, 0) && Contains(square, -1.5f, 1.5f) &&
            Contains(round, -1, 0) && !Contains(round, -1.5f, 1.5f),
            "Butt, square, and round checkbox caps have distinct coverage");

        UiVector2[] corner = [new(0, 0), new(10, 0), new(10, 10)];
        var miter = new CheckboxStrokePath(new(Join: Material3StrokeJoin.Miter)).Build(corner, 4, closed: false);
        var bevel = new CheckboxStrokePath(new(Join: Material3StrokeJoin.Bevel)).Build(corner, 4, closed: false);
        var roundJoin = new CheckboxStrokePath(new(Join: Material3StrokeJoin.Round)).Build(corner, 4, closed: false);
        check(Contains(miter, 11.7f, -1.7f) && !Contains(roundJoin, 11.7f, -1.7f) &&
            Contains(roundJoin, 11.25f, -1.1f) && !Contains(bevel, 11.25f, -1.1f),
            "Miter, round, and bevel checkbox joins use the specified outer corner");

        var dashed = new CheckboxStrokePath(new(Cap: Material3StrokeCap.Butt, Dashes: [3, 3], DashOffset: 2))
            .Build(line, 2, closed: false);
        check(Contains(dashed, .5f, 0) && !Contains(dashed, 2, 0) && Contains(dashed, 5, 0) &&
            !Contains(dashed, 8, 0) && Contains(dashed, 11, 0), "The dash phase follows path length from the first endpoint");

        UiVector2[] loop = [new(0, 0), new(8, 0), new(8, 8), new(0, 8)];
        var seam = new CheckboxStrokePath(new(Cap: Material3StrokeCap.Butt, Dashes: [10, 6], DashOffset: 2))
            .Build(loop, 2, closed: true);
        var joined = Contains(seam, -.5f, -.5f);
        var gap = !Contains(seam, 8, 4);
        var hollow = !Contains(seam, 4, 4);
        check(joined && gap && hollow, $"A dash crossing a closed outline seam preserves its join and gap ({joined}, {gap}, {hollow})");

        var rounded = new Material3CheckboxPathEffect(CornerRadius: 4);
        var patterned = new Material3CheckboxPathEffect(Dashes: [6, 3]);
        var eased = Effect(corner, rounded);
        check(Contains(eased, 9, 1) && !Contains(eased, 10, 0) &&
            Contains(eased, 1, 0) && Contains(eased, 10, 9),
            "The checkbox corner effect bends the path without moving its open endpoints");
        var cornersFirst = Effect(corner, rounded, patterned);
        var dashesFirst = Effect(corner, patterned, rounded);
        check(!Contains(cornersFirst, 9.05f, .05f) && Contains(dashesFirst, 9.05f, .05f),
            "Chained checkbox effects apply in the supplied inner-to-outer order");

        var rectangle = Material3SurfacePolygon.FromVertices([new(0, 0), new(1, 0), new(1, 1), new(0, 1)]);
        var stamp = new Material3CheckboxStamp(rectangle, Width: 3, Height: 1, Advance: 6, Phase: 4);
        var stamped = Effect(line, new Material3CheckboxPathEffect(Stamp: stamp));
        check(Contains(stamped, 2, 0) && Contains(stamped, 8, 0) &&
            !Contains(stamped, 5, 0) && !Contains(stamped, 2, .75f),
            "Translated stamps honor advance and phase and use their own fill instead of the stroke width");
        var translated = Effect(corner, new Material3CheckboxPathEffect(Stamp: stamp));
        var rotated = Effect(corner, new Material3CheckboxPathEffect(Stamp: stamp with { Style = Material3CheckboxStampStyle.Rotate }));
        check(Contains(translated, 11, 4) && !Contains(rotated, 11, 4) &&
            Contains(rotated, 10, 5.1f) && !Contains(translated, 10, 5.1f),
            "A rotated stamp follows the path tangent on a vertical edge");
        var atCorner = stamp with { Width = 4, Advance = 25, Phase = 16 };
        var rigid = Effect(corner, new Material3CheckboxPathEffect(Stamp: atCorner with { Style = Material3CheckboxStampStyle.Rotate }));
        var morphed = Effect(corner, new Material3CheckboxPathEffect(Stamp: atCorner with { Style = Material3CheckboxStampStyle.Morph }));
        check(Contains(morphed, 9.9f, .64f) && !Contains(rigid, 9.9f, .64f),
            "A morphed stamp follows the bend inside its own width");

        var holed = new Material3SurfacePolygon
        {
            Contours = [Box(0, 1), Box(.3f, .7f)]
        };
        var ring = stamp with { Shape = holed, Width = 4, Height = 4 };
        var rings = Effect(line, new Material3CheckboxPathEffect(Stamp: ring));
        check(!Contains(rings, 2, 0) && Contains(rings, .5f, 0) && !Contains(rings, 8, 0),
            "Filled stamps preserve the holes of supplied path contours");
        var overlapping = Effect(line, new Material3CheckboxPathEffect(Stamp: stamp with { Advance = 2, Phase = 0 }));
        check(Contains(overlapping, 1, 0) && Contains(overlapping, 3, 0),
            "Overlapping filled stamps cover their intersection");

        var intervals = new float[] { 3, 3 };
        var effects = new Material3CheckboxPathEffect[] { new(Dashes: intervals) };
        var retained = new CheckboxStrokePath(new(Cap: Material3StrokeCap.Butt) { PathEffects = effects });
        intervals[0] = 6;
        effects[0] = rounded;
        check(!Contains(retained.Build(line, 1, closed: false), 4, 0),
            "The checkbox snapshots caller-owned arrays in a path effect");

        static CheckboxStrokePath.Geometry Effect(UiVector2[] points, params Material3CheckboxPathEffect[] effects)
            => new CheckboxStrokePath(new(Cap: Material3StrokeCap.Butt) { PathEffects = effects }).Build(points, 1.2f, closed: false);

        static Material3SurfacePathContour Box(float min, float max)
            => new(new(min, min), [new(new(max, min)), new(new(max, max)), new(new(min, max))]);

        static bool Contains(CheckboxStrokePath.Geometry geometry, float x, float y)
            => geometry.Outline is { } outline && outline.Contains(geometry.Bounds, new(x, y));
    }

    private static void CheckTransitions(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(520, 140));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var checkValue = new UiState<bool?>(false);
        var radioValue = new UiState<bool>(false);
        var switchValue = new UiState<bool>(false);
        var pressSource = new UiInteractionSource();
        var mark = new UiColor(215, 50, 90);
        var fill = new UiColor(115, 64, 205);
        var thumb = new UiColor(70, 178, 108);
        var radio = new UiColor(40, 95, 220);
        var checkboxOptions = new Material3CheckboxOptions(Colors: new(
            Checked: new(Fill: fill, Border: fill, Mark: mark), Unchecked: new(Mark: mark)))
        {
            MarkStroke = new(Cap: Material3StrokeCap.Butt, Dashes: [3, 2]),
            OutlineStroke = new(Cap: Material3StrokeCap.Butt, Dashes: [4, 2])
        };
        using var content = Material.RippleTheme(Dux.Row(new UiFlexOptions(Spacing: 10),
            Material.TriStateCheckbox("Motion check", checkValue.Binding, checkboxOptions),
            Material.RadioButton("Motion radio", radioValue.Binding, new(Colors: new(Selected: radio, Unselected: radio))),
            Material.Switch("Motion switch", switchValue.Binding, new Material3SwitchOptions(
                Colors: new(On: new(Thumb: thumb), Off: new(Thumb: thumb)), Interaction: new(Source: pressSource)))),
            new(Enabled: false));

        UiDrawData Draw(float seconds, bool reduced = false) => fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            content.Render(ui);
        }, input: null, deltaTime: seconds, prefersReducedMotion: reduced);

        using (Draw(.016f)) { }
        var nodes = tree.CaptureSnapshot().Elements.ToDictionary(x => x.Node.Name, x => x.Node.Bounds);
        var switchBounds = nodes["Motion switch"];
        var checkBounds = nodes["Motion check"];
        var radioBounds = nodes["Motion radio"];
        checkValue.Value = true;
        radioValue.Value = true;
        switchValue.Value = true;
        using (Draw(.016f)) { }
        using (var midway = Draw(.033f))
        {
            var checkMark = Face(midway, checkBounds, mark);
            var radioDot = Face(midway, radioBounds, radio);
            var switchThumb = Face(midway, switchBounds, thumb);
            check(checkMark is { Width: > 0 and < 12 }, "A dashed check mark grows along the existing path during selection");
            check(radioDot is { Width: > 0 and < 10 }, "The selected radio dot grows through a visible intermediate size");
            check(switchThumb is { Width: > 16 and < 24 } && switchThumb.Value.X > switchBounds.X + 16 &&
                switchThumb.Value.X < switchBounds.X + 32, "The switch moves and resizes its thumb during selection");
        }
        // AndroidX FastSpatial (.9, 1400) keeps the 6 DIP radio-radius spring live for 214 ms.
        using (var late = Draw(.147f))
            check(Face(late, radioBounds, radio) is { Width: > 10.01f and < 10.02f },
                "The radio paints the slight AndroidX overshoot at 180 ms");
        using (var settled = Draw(.048f))
        {
            check(Face(settled, checkBounds, mark) is { Width: > 9 } && Face(settled, radioBounds, radio) is { Width: 10 } &&
                Face(settled, switchBounds, thumb) is { Width: 24 }, "All three controls settle at the selected geometry");
        }
        checkValue.Value = null;
        using (Draw(.016f)) { }
        using (var morphing = Draw(.035f))
        using (var mixed = Draw(.45f))
        {
            check(Face(morphing, checkBounds, mark) is { Height: > 2 } &&
                Face(mixed, checkBounds, mark) is { Height: 2 }, "Tri-state checkbox morphs from the check mark to the mixed dash");
        }
        checkValue.Value = false;
        using (Draw(.016f)) { }
        using (var waiting = Draw(.07f))
        using (var cleared = Draw(.07f))
        {
            check(Face(waiting, checkBounds, mark).HasValue && Face(cleared, checkBounds, mark) is null,
                "The deselected mark stays through the 100 ms hold and then disappears");
        }
        checkValue.Value = true;
        using (Draw(.016f)) { }
        using (Draw(.04f)) { }
        checkValue.Value = false;
        using (var retarget = Draw(.001f))
        using (var reversing = Draw(.04f))
        using (var cleared = Draw(.3f))
        {
            var startingMark = Face(retarget, checkBounds, mark);
            var reversingMark = Face(reversing, checkBounds, mark);
            check(startingMark is { Width: > 0 } && reversingMark is { Width: > 0 } &&
                startingMark.Value.Width != reversingMark.Value.Width && Face(cleared, checkBounds, mark) is null,
                "Reversing a checkbox while the mark is growing springs to zero instead of holding the mark for 100 ms");
        }
        using (pressSource.Begin(UiInteraction.Press))
        using (var pressed = Draw(.016f))
            check(Face(pressed, switchBounds, thumb) is { Width: 28 }, "Pressing a switch snaps its thumb to the pressed size");
        using (Draw(.016f)) { }
        using (var releasing = Draw(.035f))
        using (var released = Draw(.45f))
            check(Face(releasing, switchBounds, thumb) is { Width: > 24 and < 28 } &&
                Face(released, switchBounds, thumb) is { Width: 24 }, "Releasing a switch resumes its thumb spring");
        switchValue.Value = false;
        radioValue.Value = false;
        using var snapped = Draw(.016f, reduced: true);
        check(Face(snapped, switchBounds, thumb) is { Width: 16 } && Face(snapped, radioBounds, radio) is null,
            "Reduced motion immediately places the switch and radio in the requested state");

        var density = 1.275f;
        fixture.Context.SetContentScale(density);
        using (var scaled = Draw(.016f))
        {
            var scaledBounds = tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == "Motion switch").Node.Bounds;
            var scaledThumb = Face(scaled, scaledBounds, thumb);
            check(scaledThumb is { } face && MathF.Abs(face.Width * density - 20) < .001f,
                "The unselected switch truncates its 20.4-pixel thumb to 20 pixels at fractional density");
            using (pressSource.Begin(UiInteraction.Press))
            using (var scaledPress = Draw(.016f))
            {
                var pressedThumb = Face(scaledPress, scaledBounds, thumb);
                check(pressedThumb is { } pressedFace && MathF.Abs(pressedFace.Width * density - 35) < .001f,
                    "The switch press snaps to 35 physical pixels at fractional density");
            }
        }

        static UiRect? Face(UiDrawData draw, UiRect bounds, UiColor color)
        {
            foreach (var list in draw.DrawLists)
                if (list.RectFilledPrimitives is { } primitives)
                    foreach (var p in primitives)
                        if (p.Color == color && p.Rect.Width > 0 && p.Rect.Height > 0 &&
                            p.Rect.X >= bounds.X && p.Rect.Y >= bounds.Y &&
                            p.Rect.X + p.Rect.Width <= bounds.X + bounds.Width && p.Rect.Y + p.Rect.Height <= bounds.Y + bounds.Height)
                            return p.Rect;
            return null;
        }
    }
}
