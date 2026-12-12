using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ButtonSizesTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 1440, height = 392;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        var sizes = Enum.GetValues<Material3ButtonSize>();
        var faceHeights = new[] { 32, 40, 56, 96, 136 };
        var sidePadding = new[] { 12, 16, 24, 48, 64 };
        var iconSizes = new[] { 20, 20, 24, 32, 40 };
        var iconGaps = new[] { 8, 8, 8, 12, 16 };
        var clicks = 0;
        var rightToLeft = false;
        UiWidget Row(bool icons) => Dux.Row(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            sizes.Select(size => Material.Button("Apply filters", () => clicks++, new Material3ButtonOptions(size,
                LeadingIcon: icons ? Material3Symbol.Add : null, TrailingIcon: icons ? Material3Symbol.More : null))).ToArray());
        using var panel = Dux.Column(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min), Row(false), Row(true));
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var scope = ui.BeginFluentProvider(null, direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            panel.Render(ui);
        }
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        byte[] Frame(UiInputState? input = null) => fixture.Capture(Draw, input ?? idle, prefersReducedMotion: true);
        var colors = Material3Theme.LightColors;
        var pixels = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "material-button-sizes.png"), pixels);
        var rows = tree.CaptureSnapshot().Elements.Where(item => item.Node.Role == UiAccessibilityRole.Button && !item.Node.Offscreen)
            .Select(item => item.Node.Bounds).GroupBy(box => box.Y).OrderBy(group => group.Key)
            .Select(group => group.OrderBy(box => box.X).ToArray()).ToArray();
        check(rows.Length == 2 && rows.All(row => row.Length == sizes.Length),
            "All five button sizes with and without icons are exposed to accessibility");
        if (rows.Length != 2 || rows.Any(row => row.Length != sizes.Length))
            return;
        var labels = rows[0];
        var icons = rows[1];
        var textWidths = new float[sizes.Length];
        for (var i = 0; i < sizes.Length; i++)
        {
            var body = InkBounds(pixels, labels[i], colors.Primary);
            var text = InkBounds(pixels, labels[i], colors.OnPrimary);
            textWidths[i] = labels[i].Width - 2 * sidePadding[i];
            check(text.Height > 0 && labels[i].Height == MathF.Max(48, faceHeights[i]) && MathF.Abs(body.Height - faceHeights[i]) <= 1 &&
                MathF.Abs(icons[i].Width - labels[i].Width - 2 * (iconSizes[i] + iconGaps[i])) < .01f,
                $"{sizes[i]} follows its Material face, minimum touch height and the two icon slots");
        }
        check(MathF.Abs(textWidths[0] - textWidths[1]) < .01f &&
            textWidths[1] < textWidths[2] && textWidths[2] < textWidths[3] && textWidths[3] < textWidths[4],
            $"The same label measures at the LabelLarge, TitleMedium and headline scales ({string.Join(", ", textWidths)})");

        var extraSmall = labels[0];
        var hit = new UiVector2(extraSmall.X + extraSmall.Width / 2, extraSmall.Y + 2);
        Frame(idle with { MousePosition = hit, LeftMousePressed = true, LeftMouseDown = true });
        Frame(idle with { MousePosition = hit, LeftMouseReleased = true });
        check(clicks == 1, "The extra-small button reacts on its enlarged hit target above the 32 DIP painted face");

        var medium = icons[2];
        var leftIcon = new UiRect(medium.X + 24, medium.Y, 24, medium.Height);
        var rightIcon = leftIcon with { X = medium.X + medium.Width - 48 };
        var leftToRightWidth = InkBounds(pixels, leftIcon, colors.OnPrimary).Width;
        var rightToLeftWidth = InkBounds(pixels, rightIcon, colors.OnPrimary).Width;
        rightToLeft = true;
        var mirrored = Frame();
        check(leftToRightWidth > rightToLeftWidth &&
            MathF.Abs(InkBounds(mirrored, leftIcon, colors.OnPrimary).Width - rightToLeftWidth) <= 2 &&
            MathF.Abs(InkBounds(mirrored, rightIcon, colors.OnPrimary).Width - leftToRightWidth) <= 2,
            "Leading and trailing icons trade physical sides in right-to-left layouts");

        CheckShapes(fixture, tree, output, check);
        CheckAppearance(fixture, tree, output, check);
        CheckCutCorners(fixture, tree, output, check);

        static UiRect InkBounds(byte[] frame, UiRect box, UiColor color)
        {
            var left = width;
            var right = -1;
            var top = height;
            var bottom = -1;
            for (var y = (int)box.Y; y < Math.Min(height, box.Y + box.Height); y++)
                for (var x = (int)box.X; x < Math.Min(width, box.X + box.Width); x++)
                {
                    if (BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * width + x) * 4, 4)) != color.Rgba)
                        continue;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            return right >= left ? new(left, top, right - left + 1, bottom - top + 1) : default;
        }
    }

    private static void CheckShapes(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        var sizes = Enum.GetValues<Material3ButtonSize>();
        var restRadii = new float[] { 16, 20, 28, 48, 68 };
        var pressRadii = new float[] { 8, 8, 12, 16, 16 };
        var clicks = 0;
        var options = new Material3ButtonOptions(Material3ButtonSize.Medium)
        {
            Shapes = new(Material3ButtonShapePreset.Square), ReducedMotion = true
        };
        var asymmetric = options with { Shapes = new(Rest: new(TopStart: new(Radius: 26))) };
        using var buttons = Dux.Column(new UiFlexOptions(Spacing: 12),
            Dux.Row(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min), sizes
                .Select(size => Material.Button(size.ToString(), () => clicks++, new Material3ButtonOptions(size))).ToArray()),
            Dux.Row(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Material.Button("Square", () => clicks++, options),
                Material.Button("Asymmetric", () => clicks++, asymmetric),
                Material.ElevatedButton("Raised", () => clicks++, new Material3ButtonOptions(Material3ButtonSize.Medium))));
        var rtl = false;
        var colors = Material3Theme.LightColors;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 1440, 392), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            buttons.Render(ui);
        }
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == name && item.Node.Role == UiAccessibilityRole.Button).Node.Bounds;
        UiDrawData Frame(UiInputState? input = null, float seconds = .016f, bool reduce = false, string? capture = null)
        {
            var data = fixture.Build(Draw, input ?? idle, deltaTime: seconds, prefersReducedMotion: reduce);
            if (capture is null)
                fixture.RenderSubmit(data);
            else
                fixture.WriteCapturePng(Path.Combine(output, capture), fixture.Render(data));
            return data;
        }
        UiRectFilledPrimitive Face(UiDrawData data, UiRect bounds) => data.DrawLists
            .SelectMany(list => list.RectFilledPrimitives!)
            .Single(item => item.Color == colors.Primary &&
                Center(bounds).X > item.Rect.X && Center(bounds).X < item.Rect.X + item.Rect.Width &&
                Center(bounds).Y > item.Rect.Y && Center(bounds).Y < item.Rect.Y + item.Rect.Height);
        static UiRectFilledPrimitive Shadow(UiDrawData data, UiRect target) => data.DrawLists.SelectMany(list => list.Commands
            .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
            .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset]))
            .Single(shadow => MathF.Abs(Center(shadow.Rect).X - Center(target).X) < .01f &&
                MathF.Abs(Center(shadow.Rect).Y - Center(target).Y) < .01f);
        static UiVector2 Center(UiRect rect) => new(rect.X + rect.Width * .5f, rect.Y + rect.Height * .5f);
        UiInputState Hold(UiRect rect) => idle with { MousePosition = Center(rect), LeftMouseDown = true };
        static uint Pixel(byte[] pixels, float x, float y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(((int)y * 1440 + (int)x) * 4, 4));

        using (Frame()) { }
        for (var i = 0; i < sizes.Length; i++)
        {
            var name = sizes[i].ToString();
            var rect = Bounds(name);
            var holdInput = Hold(rect);
            using var resting = Frame();
            var rest = Face(resting, rect).CornerRadius;
            using (Frame(holdInput with { LeftMousePressed = true })) { }
            using var entering = Frame(holdInput, .03f, capture: i == 2 ? "material-button-shape-running.png" : null);
            var intermediate = Face(entering, rect).CornerRadius;
            using var down = Frame(holdInput, .48f, capture: i == 2 ? "material-button-shape-pressed.png" : null);
            var pressed = Face(down, rect).CornerRadius;
            var keptBounds = Bounds(name) == rect;
            using (Frame(idle with { MousePosition = Center(rect), LeftMouseReleased = true })) { }
            using var leaving = Frame(seconds: .03f);
            var returning = Face(leaving, rect).CornerRadius;
            using var settled = Frame(seconds: .55f);
            check(MathF.Abs(rest - restRadii[i]) < .01f && MathF.Abs(pressed - pressRadii[i]) < .01f &&
                intermediate > pressed && intermediate < rest && returning > pressed && returning < rest &&
                Face(settled, rect).CornerRadius == rest && keptBounds && Bounds(name) == rect && clicks == i + 1,
                $"{name} changes from {rest:F1} to {pressed:F1} DIP and back without moving its target");
        }

        var focused = Bounds(sizes[^1].ToString());
        using (Frame(idle with { KeyEvents = [new(UiKey.Space, true, default)] })) { }
        using (var keyDown = Frame(seconds: .5f))
            check(Face(keyDown, focused).CornerRadius == 16, "A held Space key uses the button's pressed shape");
        using (Frame(idle with { KeyEvents = [new(UiKey.Space, false, default)] })) { }
        using (Frame(seconds: .5f)) { }
        using (var reducedMotion = Frame(Hold(focused) with { LeftMousePressed = true }, reduce: true))
            check(Face(reducedMotion, focused).CornerRadius == 16, "The host's reduced-motion setting snaps to the pressed corners");
        using (Frame(idle with { MousePosition = Center(focused), LeftMouseReleased = true }, reduce: true)) { }

        var square = Bounds("Square");
        using (var squareRest = Frame())
            check(Face(squareRest, square).CornerRadius == 16, "The medium square preset rests at 16 DIP");
        using (var squareHeld = Frame(Hold(square) with { LeftMousePressed = true }))
            check(Face(squareHeld, square).CornerRadius == 12, "An explicitly reduced-motion square button presses to 12 DIP immediately");
        using (Frame(idle with { MousePosition = Center(square), LeftMouseReleased = true })) { }

        var raised = Bounds("Raised");
        using var raisedIdle = Frame();
        var idleShadow = Shadow(raisedIdle, raised);
        var hoverInput = idle with { MousePosition = Center(raised) };
        using (Frame(hoverInput)) { }
        using var hovered = Frame(hoverInput, .2f);
        check(Shadow(hovered, raised).BorderThickness > idleShadow.BorderThickness && idleShadow.CornerRadius == 28,
            "The elevated button lifts on hover and its shadow uses the resting face corners");
        using (Frame(Hold(raised) with { LeftMousePressed = true })) { }
        using var raisedHeld = Frame(Hold(raised), .5f);
        check(Shadow(raisedHeld, raised).BorderThickness == idleShadow.BorderThickness && Shadow(raisedHeld, raised).CornerRadius == 12,
            "The elevated button returns to its pressed elevation and follows the current corner shape");
        using (Frame(idle with { MousePosition = Center(raised), LeftMouseReleased = true })) { }

        var asymBounds = Bounds("Asymmetric");
        var ltr = fixture.Capture(Draw, idle, prefersReducedMotion: true);
        rtl = true;
        var mirrored = fixture.Capture(Draw, idle, prefersReducedMotion: true);
        var mirrorBounds = Bounds("Asymmetric");
        check(Pixel(ltr, asymBounds.X + 3, asymBounds.Y + 3) != colors.Primary.Rgba &&
            Pixel(ltr, asymBounds.X + asymBounds.Width - 4, asymBounds.Y + 3) == colors.Primary.Rgba &&
            Pixel(mirrored, mirrorBounds.X + 3, mirrorBounds.Y + 3) == colors.Primary.Rgba &&
            Pixel(mirrored, mirrorBounds.X + mirrorBounds.Width - 4, mirrorBounds.Y + 3) != colors.Primary.Rgba,
            "The custom top-start corner mirrors to the opposite side in right-to-left layouts");
    }

    private static void CheckCutCorners(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        var source = new UiInteractionSource();
        var clickCount = 0;
        var rtl = false;
        var rest = new Material3SurfaceCorners(TopStart: new(Radius: 22), BottomEnd: new(Radius: 22));
        var pressed = new Material3SurfaceCorners(TopStart: new(Radius: 6), BottomEnd: new(Radius: 6));
        var cut = new Material3ButtonShapes(Rest: rest, Pressed: pressed)
        {
            RestKind = Material3ButtonCornerKind.Cut, PressedKind = Material3ButtonCornerKind.Cut
        };
        var options = new Material3ButtonOptions(Material3ButtonSize.Medium) { Shapes = cut, InteractionSource = source };
        using var panel = Dux.Row(new UiFlexOptions(Spacing: 20, MainAxisSize: UiMainAxisSize.Min) { MirrorInRightToLeft = true },
            Material.Button("Cut", () => clickCount++, options),
            Material.Button("Mixed", () => clickCount++, options with
            {
                Shapes = cut with { RestKind = Material3ButtonCornerKind.Rounded, Pressed = rest }
            }),
            Material.ElevatedButton("Cut shadow", () => clickCount++, options));
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var fill = Material3Theme.LightColors.Primary.Rgba;
        var paper = Material3Theme.Light.Theme.WindowBg.Rgba;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 1440, 392), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            panel.Render(ui);
        }
        byte[] Frame(UiInputState? input = null, float time = .016f)
            => fixture.Capture(Draw, input ?? idle, deltaTime: time);
        UiRect Bounds(string label) => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Role == UiAccessibilityRole.Button && element.Node.Name == label).Node.Bounds;
        static uint Pixel(byte[] pixels, UiRect face, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((((int)face.Y + y) * 1440 + (int)face.X + x) * 4, 4));
        static UiRectFilledPrimitive ShadowCornerPayload(UiDrawData data) => data.DrawLists.SelectMany(list => list.Commands
            .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
            .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset + 1])).Single();

        var resting = Frame();
        var face = Bounds("Cut");
        var mixed = Bounds("Mixed");
        check(Pixel(resting, face, 8, 8) == paper && Pixel(resting, mixed, 8, 8) == fill,
            "Cut and round corners with equal size have distinct analytic coverage");
        using (source.Begin(UiInteraction.Press))
        {
            Frame();
            var partial = Frame(time: .03f);
            var settled = Frame(time: .48f);
            check(Pixel(resting, face, 9, 9) == paper && Pixel(partial, face, 9, 9) != paper &&
                Pixel(partial, face, 5, 5) == paper && Pixel(settled, face, 5, 5) != paper,
                "An external press animates between cut shapes and clips the visible state layer");
            check(Pixel(partial, mixed, 8, 8) == paper && Pixel(settled, mixed, 8, 8) == paper,
                "A rounded-to-cut transition switches contour families as soon as the state changes");
            check(clickCount == 0 && Bounds("Cut") == face && Bounds("Mixed") == mixed,
                "A shared visual press preserves both accessible targets and invokes neither button");
            fixture.WriteCapturePng(Path.Combine(output, "material-button-cut-external-press.png"), settled);
        }
        Frame();
        var released = Frame(time: .5f);
        check(Pixel(released, face, 8, 8) == paper && (source.Active & UiInteraction.Press) == 0,
            "Releasing the external interaction restores the resting cut shape");

        using (var data = fixture.Build(Draw, idle))
            check((ShadowCornerPayload(data).Color.Rgba & 0x80000000u) != 0 && data.TextureUpdates.Count == 0,
                "The cut shadow uses the analytic Vulkan contour without uploading a shadow texture");
        var point = new UiVector2(face.X + face.Width * .5f, face.Y + face.Height * .5f);
        Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        check((source.Active & UiInteraction.Press) != 0, "A local pointer press publishes to the supplied interaction source");
        Frame(idle with { LeftMouseReleased = true });
        check(clickCount == 0 && (source.Active & UiInteraction.Press) == 0,
            "A pointer cancellation clears the shared press without invoking an action");

        rtl = true;
        var mirrored = Frame(time: .5f);
        var mirrorBounds = Bounds("Cut");
        check(Pixel(mirrored, mirrorBounds, 8, 8) == fill &&
            Pixel(mirrored, mirrorBounds, (int)mirrorBounds.Width - 9, 8) == paper,
            "Asymmetric cuts follow the logical start and end edges in a right-to-left layout");
        fixture.WriteCapturePng(Path.Combine(output, "material-button-cut-resting.png"), resting);
    }

    private static void CheckAppearance(PresentationReuseTests.Fixture fixture, UiAccessibilityTree tree,
        string output, Action<bool, string> check)
    {
        var fill = new UiColor(34, 83, 73);
        var ink = new UiColor(235, 255, 244);
        var disabledFill = new UiColor(69, 76, 74);
        var disabledInk = new UiColor(216, 222, 218);
        var edge = new UiColor(126, 218, 185);
        var marker = Material3Theme.LightColors.Error ?? Material3Theme.LightColors.Primary;
        var count = 0;
        var innerCount = 0;
        var disabled = false;
        var rtl = false;
        using var action = Material.FilledTonalButton("Apply selected filters", () => count++, new(Material3ButtonSize.Medium)
        {
            Content = Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min) { MirrorInRightToLeft = true },
                Material.Badge(), Material.Text("Ready"), Material.TextButton("Inner decoration", () => innerCount++)),
            Colors = new(fill, ink, disabledFill, disabledInk),
            Border = new(3, edge),
            ContentPadding = new(24, 8, 8, 8),
            Elevation = new(Resting: 2, Pressed: 4, Hovered: 6, Disabled: 1),
            ReducedMotion = true
        });
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 1440, 392), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            ui.BeginDisabled(disabled);
            try
            {
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                action.Render(ui);
            }
            finally { ui.EndDisabled(); }
        }
        UiAccessibilityNode Button() => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Role == UiAccessibilityRole.Button && element.Node.Name == "Apply selected filters").Node;
        byte[] Frame(UiInputState? input = null) => fixture.Capture(Draw, input ?? idle, prefersReducedMotion: true);
        float Shadow(UiDrawData data) => data.DrawLists.SelectMany(list => list.Commands
            .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
            .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset].BorderThickness)).Single();
        (int Count, int First, int Last) Ink(byte[] pixels, UiRect area, UiColor color)
        {
            var hits = 0;
            var first = int.MaxValue;
            var last = 0;
            for (var y = (int)MathF.Ceiling(area.Y); y < MathF.Floor(area.Y + area.Height); y++)
                for (var x = (int)MathF.Ceiling(area.X); x < MathF.Floor(area.X + area.Width); x++)
                {
                    if (BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * 1440 + x) * 4, 4)) != color.Rgba)
                        continue;
                    hits++;
                    first = Math.Min(first, x);
                    last = Math.Max(last, x);
                }
            return (hits, first, last);
        }

        var enabledPixels = Frame();
        var box = Button().Bounds;
        var text = Ink(enabledPixels, box, ink);
        check(text.Count > 0 && Ink(enabledPixels, box, fill).Count > 0 && Ink(enabledPixels, box, edge).Count > 0,
            "A custom button paints its supplied container, border, and inherited decoration text colors");
        check(tree.CaptureSnapshot().Elements.Count(element => element.Node.Role == UiAccessibilityRole.Button) == 1,
            "The visible custom content retains one named accessible button and no inner action");
        var point = new UiVector2(box.X + box.Width * .75f, box.Y + box.Height * .5f);
        using var resting = fixture.Build(Draw, idle);
        var restingBlur = Shadow(resting);
        using var hovering = fixture.Build(Draw, idle with { MousePosition = point });
        check(restingBlur == 3 && Shadow(hovering) == 9, "Custom elevation uses the configured resting and hovered shadows");
        var down = idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true };
        Frame(down);
        Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        check(count == 1 && innerCount == 0 && Button().Bounds == box,
            "Pressing a child decoration invokes only the outer action and preserves its target");
        rtl = true;
        var mirror = Frame();
        var mirrorBox = Button().Bounds;
        var startMarker = Ink(enabledPixels, box, marker);
        var mirrorMarker = Ink(mirror, mirrorBox, marker);
        var leftGap = startMarker.First - box.X;
        var rightGap = mirrorBox.X + mirrorBox.Width - mirrorMarker.Last - 1;
        check(startMarker.Count > 0 && mirrorMarker.Count > 0 && MathF.Abs(leftGap - rightGap) <= 1 &&
            mirrorMarker.First - mirrorBox.X > leftGap &&
            MathF.Abs(mirrorBox.Width - box.Width) < .1f,
            $"Asymmetric start and end padding mirror with the reading direction ({leftGap:F1}/{rightGap:F1}, width {box.Width:F1}/{mirrorBox.Width:F1})");
        fixture.WriteCapturePng(Path.Combine(output, "material-button-custom-appearance.png"), enabledPixels);
        fixture.WriteCapturePng(Path.Combine(output, "material-button-custom-appearance-rtl.png"), mirror);
        rtl = false;
        disabled = true;
        var disabledPixels = Frame(down);
        Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        check(!Button().Enabled && count == 1 && Ink(disabledPixels, box, disabledFill).Count > 0 &&
            Ink(disabledPixels, box, disabledInk).Count > 0, "A disabled button applies both custom colors and suppresses activation");
        using var unavailable = fixture.Build(Draw, idle);
        check(Shadow(unavailable) == 1.5f, "A disabled button uses its configured disabled elevation immediately");
    }
}
