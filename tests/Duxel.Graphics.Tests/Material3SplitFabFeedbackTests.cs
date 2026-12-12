using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3SplitFabFeedbackTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 730, height = 240;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        var paper = Material3Theme.Light.Theme.WindowBg;
        var palette = Material3Theme.LightColors;
        var leadingFill = new UiColor(46, 92, 79);
        var trailingFill = new UiColor(89, 68, 132);
        var fabFill = new UiColor(130, 63, 86);
        var ink = new UiColor(252, 244, 226);
        var source = new UiInteractionSource();
        var checkedState = new UiState<bool>(false);
        var expanded = new UiState<bool>(true);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var leadingCalls = 0;
        var fabCalls = 0;
        var notch = Material3SurfacePolygon.FromVertices([new(0, .5f), new(.25f, 0), new(1, 0), new(1, 1), new(0, 1)]);
        var rectangle = Material3SurfacePolygon.FromVertices([new(0, 0), new(1, 0), new(1, 1), new(0, 1)]);

        using var split = Material.SplitButtonLayout("Leading action", () => leadingCalls++, "Trailing toggle", checkedState.Binding,
            new Material3SplitButtonOptions(Material3SplitButtonSize.Small, Material3SplitButtonStyle.Outlined,
                Leading: new(Shapes: new() { RestOutline = notch, PressedOutline = rectangle },
                    Colors: new(Container: leadingFill, Content: ink), Border: new(1, ink),
                    ContentPadding: new(17, 23, 11, 19), InteractionSource: source),
                Trailing: new(Shapes: new() { RestOutline = rectangle, CheckedOutline = new(4, 0) },
                    Colors: new(Container: trailingFill, Content: ink), Border: new(0))));
        using var fab = Material.RippleTheme(Material.ExtendedFloatingActionButton("Extended action", () => fabCalls++,
            new Material3FabOptions(Symbol: Material3Symbol.Add, Polygon: notch, ContainerColor: fabFill,
                ContentColor: ink, Elevation: Material3FabElevation.BottomAppBar, InteractionSource: source, Expanded: expanded.Binding)),
            new(Focus: Material3RippleFocus.InsetRing));
        var current = split;
        var rest = Frame();
        var leading = Element("Leading action");
        var trailing = Element("Trailing toggle");
        var leadingBox = leading.Node.Bounds;
        var trailingBox = trailing.Node.Bounds;
        var middle = (int)(leadingBox.Height / 2);
        check(leadingBox.Height == trailingBox.Height && leadingBox.Height > 48 &&
            Pixel(rest, leadingBox, 4, 4) == paper.Rgba &&
            Pixel(rest, trailingBox, 4, 4) == trailingFill.Rgba &&
            Pixel(rest, leadingBox, (int)leadingBox.Width - 5, 4) == leadingFill.Rgba,
            "Both split faces share the taller custom content height with independent contours and fills");

        using (source.Begin(UiInteraction.Press))
        {
            var held = Frame();
            check(Pixel(held, leadingBox, 4, 4) != paper.Rgba && Pixel(held, leadingBox, 4, 4) != leadingFill.Rgba &&
                Pixel(held, trailingBox, 4, 4) == trailingFill.Rgba && !checkedState.Value && leadingCalls == 0,
                "A shared press changes only its subscribed split half and preserves both actions");
        }
        Frame();
        var outer = palette.Secondary ?? palette.Primary;
        var inner = palette.OnSecondary ?? palette.OnPrimary;
        Frame(idle with { KeyEvents = [new(UiKey.Tab, true, default)] });
        var focused = Frame();
        var gapX = (int)MathF.Floor((leadingBox.Width + trailingBox.X - leadingBox.X) * .5f);
        check(Colors(focused, leadingBox, outer, inner) && !Colors(focused, trailingBox, outer, inner) &&
            Pixel(focused, leadingBox, gapX, middle) == paper.Rgba,
            "Tab outlines only the focused half and respects the gap");
        fixture.WriteCapturePng(Path.Combine(output, "material-split-custom-focus.png"), focused);
        tree.RequestAction(trailing.Node.Id, trailing.RuntimeId, UiAccessibilityAction.Toggle, wait: false);
        var selected = Frame();
        check(checkedState.Value && Pixel(selected, trailingBox, 4, 4) == paper.Rgba &&
            Element("Trailing toggle").Node.Bounds == trailingBox && leadingCalls == 0,
            "The split toggle publishes its checked contour without moving its action target");

        using var decorated = Material.SplitButtonLayout("Decorated part", () => leadingCalls++, "Secondary action", () => { },
            new Material3SplitButtonOptions(Leading: new(Colors: new(Container: leadingFill))
            {
                Content = Dux.SizedBox(Material.Text("Content only"), width: 100, height: 64)
            }, Trailing: new(Shapes: new(Rest: new(TopStart: new(Radius: 16))) { RestKind = Material3ButtonCornerKind.Cut },
                Colors: new(Container: trailingFill))));
        current = decorated;
        var decoratedFrame = Frame();
        var decoratedBounds = Element("Decorated part").Node.Bounds;
        var secondaryBounds = Element("Secondary action").Node.Bounds;
        check(decoratedBounds.Height == 64 && secondaryBounds.Height == 64 &&
              Pixel(decoratedFrame, decoratedBounds, (int)decoratedBounds.Width / 2, 2) == leadingFill.Rgba &&
              Pixel(decoratedFrame, secondaryBounds, (int)secondaryBounds.Width / 2, 2) == trailingFill.Rgba,
            "Custom split content increases both visual faces and their accessible targets to the same height");
        check(Pixel(decoratedFrame, secondaryBounds, 5, 5) == paper.Rgba &&
              Pixel(decoratedFrame, secondaryBounds, 11, 11) == trailingFill.Rgba,
            "The trailing part cuts the configured logical corner into a straight edge");
        var decoratedAction = Element("Decorated part");
        tree.RequestAction(decoratedAction.Node.Id, decoratedAction.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame();
        check(leadingCalls == 1 && tree.CaptureSnapshot().Elements.All(element => element.Node.Name != "Content only"),
            "Custom split content paints as decoration and preserves the accessible action label");

        current = fab;
        Frame(); // Retire the previous control's contribution before checking the resting FAB.
        var fabRest = Frame();
        var fabBox = Element("Extended action").Node.Bounds;
        using (source.Begin(UiInteraction.Focus))
        {
            var fabFocused = Frame();
            check(!Colors(fabRest, fabBox, outer, inner) && Colors(fabFocused, fabBox, outer, inner) &&
                Pixel(fabFocused, fabBox, 4, 4) == paper.Rgba && fabCalls == 0,
                "External focus draws both FAB ring colors inside its custom outline without invoking the action");
            expanded.Value = false;
            var collapsed = Frame();
            var compact = Element("Extended action").Node.Bounds;
            check(compact.Width < fabBox.Width && Colors(collapsed, compact, outer, inner) &&
                Pixel(collapsed, compact, 4, 4) == paper.Rgba,
                "The shared focus ring follows the collapsed FAB with the same accessible name");
            fixture.WriteCapturePng(Path.Combine(output, "material-extended-fab-compact-focus.png"), collapsed);
        }
        check(!Colors(Frame(), Element("Extended action").Node.Bounds, outer, inner),
            "Ending shared focus clears the FAB ring immediately under reduced motion");

        byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), paper, ui.WhiteTextureId);
            current.Render(ui);
        }, input ?? idle, prefersReducedMotion: true);

        UiAccessibilityElement Element(string label) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == label);

        static uint Pixel(byte[] frame, UiRect box, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((((int)box.Y + y) * width + (int)box.X + x) * 4, 4));

        static bool Colors(byte[] frame, UiRect box, UiColor outer, UiColor inner)
        {
            var hasOuter = false;
            var hasInner = false;
            for (var y = 0; y < box.Height; y++)
                for (var x = 0; x < box.Width; x++)
                {
                    var pixel = Pixel(frame, box, x, y);
                    hasOuter |= pixel == outer.Rgba;
                    hasInner |= pixel == inner.Rgba;
                }
            return hasOuter && hasInner;
        }
    }

    internal static void CheckSplitShadowsAndPadding(string output, Action<bool, string> check)
    {
        const int width = 600, height = 220;
        const string lead = "MMMMMMMMMMMMMMMM";
        var ink = new UiColor(220, 47, 123);
        var source = new UiInteractionSource();
        var selected = new UiState<bool>(false);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        using var panel = Dux.SizedBox(Material.SplitButtonLayout(lead, () => { }, "Options", selected.Binding,
            new Material3SplitButtonOptions(Style: Material3SplitButtonStyle.Outlined,
                Leading: new(ContentPadding: new(32, 4, 24, 4), InteractionSource: source, Symbol: Material3Symbol.Check,
                    Colors: new(Content: ink), Border: new(0)) { Elevation = new(1, 4, 5, 6) },
                Trailing: new(Enabled: false) { Elevation = new(Disabled: 2) })), width: 156);
        var rtl = false;
        UiWidget current = panel;

        fixture.Capture(Draw, idle, prefersReducedMotion: true);
        using (var data = Frame())
        {
            var shadows = Shadows(data);
            check(shadows.Length == 2 && shadows[0].Primary.BorderThickness == 1.5f &&
                shadows[1].Primary.BorderThickness == 3 && InnerCorner(shadows[0].Secondary) == 4,
                "The split halves paint independent resting and disabled shadows using their actual corners");
        }
        using (source.Begin(UiInteraction.Hover))
        {
            using var data = Frame();
            var shadows = Shadows(data);
            check(shadows.Length == 2 && shadows[0].Primary.BorderThickness == 9 && shadows[1].Primary.BorderThickness == 3,
                "Hover raises only the split half that receives it");
            using (source.Begin(UiInteraction.Focus))
            {
                using var focused = Frame();
                check(Shadows(focused).FirstOrDefault().Primary.BorderThickness == 7.5f,
                    "The latest focus interaction sets the split button elevation while hover remains active");
                using (source.Begin(UiInteraction.Press))
                {
                    using var pressed = Frame();
                    var shadow = Shadows(pressed).FirstOrDefault();
                    check(shadow.Primary.BorderThickness == 6 && InnerCorner(shadow.Secondary) == 12 && pressed.TextureUpdates.Count == 0,
                        "The pressed shadow follows the live split contour without uploading a texture");
                }
            }
        }

        using (var normal = Frame(snap: false)) { }
        using (source.Begin(UiInteraction.Hover))
        {
            using (Frame(snap: false)) { }
            using var animating = Frame(snap: false, delta: .045f);
            using var settled = Frame(snap: false, delta: .25f);
            var blur = Shadows(animating).FirstOrDefault().Primary.BorderThickness;
            check(blur is > 1.5f and < 9 && Shadows(settled).FirstOrDefault().Primary.BorderThickness == 9,
                "The split shadow interpolates before settling at the hovered elevation");
        }

        foreach (var mirrored in new[] { false, true })
        {
            rtl = mirrored;
            var pixels = fixture.Capture(Draw, idle, prefersReducedMotion: true);
            var bounds = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == lead).Node.Bounds;
            var inkX = new List<int>();
            for (var y = (int)bounds.Y; y < bounds.Y + bounds.Height; y++)
                for (var x = (int)bounds.X; x < bounds.X + bounds.Width; x++)
                    if (BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4)) == ink.Rgba)
                        inkX.Add(x);
            var left = rtl ? 24 : 32;
            var right = rtl ? 32 : 24;
            var first = inkX.Count > 0 ? inkX.Min() : -1;
            var last = inkX.Count > 0 ? inkX.Max() : -1;
            var iconEnd = rtl ? bounds.X + bounds.Width - right - 20 : bounds.X + left + 20;
            var showsIconAndLabel = rtl ? first < iconEnd - 8 && last >= iconEnd : first < iconEnd && last >= iconEnd + 8;
            check(inkX.Count > 0 && showsIconAndLabel && first >= MathF.Floor(bounds.X + left) &&
                last < MathF.Ceiling(bounds.X + bounds.Width - right),
                $"A constrained split button keeps its icon and label within the logical padding (right-to-left={rtl}, ink pixels={inkX.Count}, X={first}..{last})");
            if (!rtl)
                fixture.WriteCapturePng(Path.Combine(output, "material-split-narrow.png"), pixels);
        }

        rtl = false;
        using (Frame(snap: true)) { }
        using (source.Begin(UiInteraction.Press))
        {
            using (Frame(snap: false)) { }
            using var beforeDirectionChange = Frame(snap: false, delta: .025f);
            var interpolated = InnerCorner(Shadows(beforeDirectionChange).First().Secondary);
            rtl = true;
            using var mirroredFrame = Frame(snap: false, delta: 0);
            var after = Shadows(mirroredFrame).First().Primary;
            check(interpolated is > 4 and < 12 && MathF.Abs(interpolated - after.CornerRadius) < .01f,
                "The split button mirrors the in-progress inner-corner radius when the reading direction changes");
            rtl = false;
        }
        foreach (var style in Enum.GetValues<Material3SplitButtonStyle>())
        {
            var presetSource = new UiInteractionSource();
            using var split = Material.SplitButtonLayout("Preset", () => { }, "More", selected.Binding,
                new Material3SplitButtonOptions(Style: style, Leading: new(InteractionSource: presetSource)));
            current = split;
            using var resting = Frame();
            var restingBlurs = Shadows(resting).Select(shadow => shadow.Primary.BorderThickness);
            using var contact = presetSource.Begin(UiInteraction.Hover);
            using var hovered = Frame();
            var hoveredBlurs = Shadows(hovered).Select(shadow => shadow.Primary.BorderThickness);
            float[] expectedRest = style == Material3SplitButtonStyle.Elevated ? [1.5f, 1.5f] : [];
            float[] expectedHover = style switch
            {
                Material3SplitButtonStyle.Elevated => [4.5f, 1.5f],
                Material3SplitButtonStyle.Outlined => [],
                _ => [1.5f]
            };
            check(restingBlurs.SequenceEqual(expectedRest) && hoveredBlurs.SequenceEqual(expectedHover),
                $"Split {style} applies the AndroidX resting and hovered elevation tokens to each half");
        }

        UiDrawData Frame(bool snap = true, float delta = .016f) => fixture.Build(Draw, idle, prefersReducedMotion: snap, deltaTime: delta);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), Material3Theme.Light.Theme.WindowBg, ui.WhiteTextureId);
            current.Render(ui);
        }
        static float InnerCorner(UiRectFilledPrimitive shadow) =>
            BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(shadow.BorderThickness) & 0x7fffffffu);
        static (UiRectFilledPrimitive Primary, UiRectFilledPrimitive Secondary)[] Shadows(UiDrawData data) => data.DrawLists
            .SelectMany(list => list.Commands.Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                .Select(command => (list.RectFilledPrimitives![(int)command.IndexOffset], list.RectFilledPrimitives![(int)command.IndexOffset + 1])))
            .ToArray();
    }
}
