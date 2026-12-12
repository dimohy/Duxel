using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3DragHandleTests
{
    private const int Width = 240;
    private const int Height = 104;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        CheckVisualHandle(check);
        CheckTouchTargetAndRipple(check);
        CheckThemeShape(check);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        foreach (var dark in new[] { false, true })
        {
            var design = dark ? Material3Theme.Dark : Material3Theme.Light;
            fixture.Context.SetDesign(design);
            var primaryValue = new UiState<float>(120);
            var peerValue = new UiState<float>(150);
            var source = new UiInteractionSource();
            var restColor = new UiColor(114, 101, 180);
            var style = new Material3DragHandleOptions(
                Rest: new(8, 32, restColor, CornerRadius: 2),
                Pressed: new(18, 50, new UiColor(31, 115, 133), CornerRadius: 0),
                Dragged: new(28, 60, new UiColor(175, 85, 50),
                    Polygon: new Material3SurfacePolygon(sides: 4)), ReducedMotion: true);
            using var handles = Dux.Row(new UiFlexOptions(Spacing: 16, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Material.VerticalDragHandle("영역 너비 조절", primaryValue.Binding, new(ReducedMotion: true), 80, 240,
                    interactionSource: source),
                Material.VerticalDragHandle("사용자 지정 손잡이", peerValue.Binding, style, 80, 240, interactionSource: source));
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), design.Theme.WindowBg, ui.WhiteTextureId);
                handles.Render(ui);
            }
            UiRect Bounds(string name) => tree.CaptureSnapshot().Elements
                .Single(element => element.Node.Name == name && element.Node.Role == UiAccessibilityRole.Slider).Node.Bounds;
            var idle = fixture.Capture(Draw, Idle);
            var primaryBounds = Bounds("영역 너비 조절");
            var peerBounds = Bounds("사용자 지정 손잡이");
            var point = Center(primaryBounds);
            var peer = Center(peerBounds);
            var background = Pixel(idle, peer, 10, 0);
            var outline = (dark ? Material3Theme.DarkColors : Material3Theme.LightColors).Outline;
            check(primaryBounds.Width == 48 && primaryBounds.Height == 52 && peerBounds.Width == 48 && peerBounds.Height == 60 &&
                Pixel(idle, point, 0, -23) == outline.Rgba && Pixel(idle, point, 0, -25) == background &&
                Pixel(idle, point, 2, 0) == background && Pixel(idle, peer, 0, 0) == restColor.Rgba,
                $"The Material handle keeps a 48-unit target and paints the default and custom rest faces (dark={dark})");

            var pressed = fixture.Capture(Draw, Pointer(point, down: true, pressed: true));
            check((source.Active & (UiInteraction.Press | UiInteraction.Drag)) == UiInteraction.Press &&
                primaryValue.Value == 120 && peerValue.Value == 150 &&
                Pixel(pressed, peer, 7, 22) != background && Pixel(pressed, peer, 10, 0) == background,
                $"A stationary press draws the peer's custom rectangular face without editing a value (dark={dark})");

            fixture.Capture(Draw, Pointer(point with { Y = point.Y + 12 }, down: true));
            check((source.Active & UiInteraction.Drag) == 0 && primaryValue.Value == 120,
                $"Vertical pointer movement doesn't start a horizontal drag (dark={dark})");
            var outside = point with { X = point.X + 54 };
            var dragged = fixture.Capture(Draw, Pointer(outside, down: true));
            check((source.Active & UiInteraction.Drag) != 0 && primaryValue.Value == 174 && peerValue.Value == 150 &&
                Pixel(dragged, peer, 11, 0) != background && Pixel(dragged, peer, 11, -23) == background &&
                Bounds("사용자 지정 손잡이") == peerBounds,
                $"A captured horizontal drag paints the peer's diamond and preserves its value and hit bounds (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, dark ? "drag-handle-dark.png" : "drag-handle-light.png"), dragged);
            fixture.Capture(Draw, Pointer(point, down: true));
            check((source.Active & UiInteraction.Drag) != 0 && primaryValue.Value == 120,
                $"The drag state remains active when the pointer returns to its start (dark={dark})");

            fixture.Capture(Draw, Pointer(outside, released: true));
            var released = fixture.Capture(Draw, Idle);
            check((source.Active & (UiInteraction.Press | UiInteraction.Drag)) == 0 &&
                Pixel(released, peer, 0, 0) == restColor.Rgba,
                $"Release restores the resting face (dark={dark}, state={source.Active}, pixel={Pixel(released, peer, 0, 0):X8}, expected={restColor.Rgba:X8})");

            using var externalPress = source.Begin(UiInteraction.Press);
            using (source.Begin(UiInteraction.Drag))
            {
                var externalDrag = fixture.Capture(Draw, Idle);
                check(Pixel(externalDrag, peer, 11, 0) != background && Pixel(externalDrag, peer, 11, -23) == background &&
                    peerValue.Value == 150 && primaryValue.Value == 120,
                    $"An external drag takes precedence over an external press and never edits either value (dark={dark})");
            }
            var externalHeld = fixture.Capture(Draw, Idle);
            check(Pixel(externalHeld, peer, 7, 22) != background && Pixel(externalHeld, peer, 10, 0) == background,
                $"Ending the external drag restores the still-active press (dark={dark})");
            externalPress.Dispose();

            fixture.Capture(Draw, Pointer(point, down: true, pressed: true) with { IsTouchContact = true });
            fixture.Capture(Draw, Pointer(outside, down: true) with { IsTouchContact = true });
            check((source.Active & UiInteraction.Drag) != 0 && primaryValue.Value == 174,
                $"A direct-contact drag shares the same face state as a mouse drag (dark={dark})");
            var cancelled = fixture.Capture(Draw, Idle);
            check((source.Active & (UiInteraction.Press | UiInteraction.Drag)) == 0 && primaryValue.Value == 174 &&
                Pixel(cancelled, peer, 0, 0) == restColor.Rgba,
                $"Cancelling a direct-contact drag clears the linked face without a new value update (dark={dark})");
        }
    }

    private static void CheckThemeShape(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var source = new UiInteractionSource();
        var value = new UiState<float>(50);
        var ink = new UiColor(23, 110, 145);
        var face = new Material3DragHandleAppearance(28, Color: ink);
        var options = new Material3DragHandleOptions(Rest: face, Pressed: face, Dragged: face, ReducedMotion: true);
        var shapes = new Material3ThemeShapes(Medium: new(Corners: new(TopStart: new(20)), CutCorners: true));
        using var content = Material.MaterialTheme(Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.VerticalDragHandle("Themed handle", value.Binding, options, interactionSource: source),
            Material.VerticalDragHandle("Explicit handle", value.Binding, options with
            {
                Pressed = face with { CornerRadius = 0 },
                Dragged = face with { CornerRadius = 0 }
            }, interactionSource: source)), new(Shapes: shapes));
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            content.Render(ui);
        }, Idle, prefersReducedMotion: true);
        UiVector2 Position(string name) => Center(tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name).Node.Bounds);
        var rest = Frame();
        var themed = Position("Themed handle");
        var explicitFace = Position("Explicit handle");
        var background = Pixel(rest, new(2, 2), 0, 0);
        check(Pixel(rest, themed, -11, -20) == Pixel(rest, themed, 10, -20) &&
            Pixel(rest, themed, 0, 0) == ink.Rgba, "The resting drag handle retains its symmetrical capsule");
        foreach (var interaction in new[] { UiInteraction.Press, UiInteraction.Drag })
        {
            using var active = source.Begin(interaction);
            var frame = Frame();
            var cut = Pixel(frame, themed, -11, -22);
            var square = Pixel(frame, themed, 10, -22);
            var overridden = Pixel(frame, explicitFace, -11, -22);
            check(cut == background && square != background && overridden != background &&
                overridden == Pixel(frame, explicitFace, 10, -22),
                $"The drag handle uses the themed cut and preserves an explicit radius during {interaction} " +
                $"(cut={cut:X8}, square={square:X8}, override={overridden:X8}, background={background:X8})");
        }
    }

    private static void CheckVisualHandle(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var source = new UiInteractionSource();
        var outline = Material3SurfacePolygon.FromPath(
        [
            new(new(.2f, 0), [
                new(new(.8f, 0)),
                new(new(.8f, 1), new(1, .2f), new(1, .8f)),
                new(new(.2f, 1)),
                new(new(.2f, 0), new(0, .8f), new(0, .2f))
            ])
        ]);
        var options = new Material3DragHandleOptions(
            Pressed: new(Width: 68, Height: 52, Color: new(41, 107, 126)),
            Dragged: new(Width: 88, Height: 62, Color: new(128, 79, 41), Polygon: outline),
            ReducedMotion: true);
        using var row = Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.VerticalDragHandle(options, source), Material.Text("Following content"));
        byte[] Frame(UiInputState input) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            var background = ui.GetStyle().WindowBg;
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), background, ui.WhiteTextureId);
            row.Render(ui);
        }, input, prefersReducedMotion: true);
        float FollowingX() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Following content").Node.Bounds.X;
        var idle = Frame(Idle);
        var x = FollowingX();
        var sample = new UiVector2(32, 32);
        var outlineInk = Material3Theme.LightColors.Outline.Rgba;
        check(Pixel(idle, sample, 0, 0) == outlineInk && Pixel(idle, sample, 3, 0) != outlineInk &&
            tree.CaptureSnapshot().Elements.All(e => e.Node.Role != UiAccessibilityRole.Slider),
            "A visual Material handle shows the default face and does not publish a fabricated slider");
        Frame(Pointer(new(14, 30)));
        check((source.Active & UiInteraction.Hover) != 0, "The visual handle publishes hover across its minimum target");
        var layoutPending = Frame(Pointer(new(14, 30), down: true, pressed: true));
        var pressed = Frame(Pointer(new(14, 30), down: true));
        var backgroundPixel = Pixel(idle, sample, 8, 0);
        check(Pixel(layoutPending, sample, 8, 0) == backgroundPixel && Pixel(pressed, sample, 8, 0) != backgroundPixel,
            "A face that grows on press is painted only when its larger allocation is ready");
        check(FollowingX() == x + 20 && (source.Active & UiInteraction.Press) == 0,
            "A visual handle remeasures for a local press and leaves shared press ownership to the caller");
        Frame(Pointer(new(116, 30), down: true));
        Frame(Pointer(new(116, 30), released: true));
        Frame(Idle);
        check(FollowingX() == x, "Moving outside the visual handle cancels its local pressed face");
        using (source.Begin(UiInteraction.Press))
        {
            Frame(Idle);
            check(FollowingX() == x, "A shared press supplies indication without substituting the visual handle's local pressed face");
            using (source.Begin(UiInteraction.Drag))
            {
                var frame = Frame(Idle);
                var center = new UiVector2(52, 39);
                var background = Pixel(frame, new(5, 5), 0, 0);
                check(FollowingX() == x + 40 && Pixel(frame, center, 0, 0) != background &&
                    Pixel(frame, center, -40, -28) == background,
                    "The caller's drag state measures and clips the visual handle to its curved outline");
            }
            Frame(Idle);
            check(FollowingX() == x, "Ending a shared drag restores the rest size even while the shared press persists");
        }
    }

    private static void CheckTouchTargetAndRipple(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        fixture.Context.SetDesign(Material3Theme.Light);
        var outline = new Material3SurfacePolygon(sides: 4);
        var face = new Material3DragHandleAppearance(24, 48, new UiColor(37, 54, 99), Polygon: outline);
        var source = new UiInteractionSource();
        using var themed = Material.RippleTheme(Material.VerticalDragHandle(new(Rest: face, Dragged: face), source),
            new(Color: new UiColor(245, 224, 86), DragOpacity: .6f));
        byte[] Frame(UiWidget widget, UiInputState input, float dt = 1f / 60, bool reduced = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            widget.Render(ui);
        }, input, deltaTime: dt, prefersReducedMotion: reduced);

        var rest = Frame(themed, Idle);
        var center = new UiVector2(32, 32);
        var background = Pixel(rest, center, -11, -21);
        using (source.Begin(UiInteraction.Drag))
        {
            var beginning = Frame(themed, Idle);
            var visible = Frame(themed, Idle, .06f);
            var reduced = Frame(themed, Idle, reduced: true);
            check(Pixel(beginning, center, 0, 0) != Pixel(visible, center, 0, 0) &&
                Pixel(visible, center, 0, 0) != Pixel(rest, center, 0, 0) && Pixel(visible, center, -11, -21) == background &&
                Pixel(reduced, center, 0, 0) == Pixel(visible, center, 0, 0) && Pixel(reduced, center, -11, -21) == background,
                "The shared drag indication animates or snaps with reduced motion and stays inside the actual outline");
        }
        check(Pixel(Frame(themed, Idle, .2f), center, 0, 0) == Pixel(rest, center, 0, 0),
            "Ending the shared drag removes its indication");

        var compactSource = new UiInteractionSource();
        var pressedInk = new UiColor(125, 53, 94);
        using var compact = Material.VerticalDragHandle(new(Pressed: new(Width: 18, Color: pressedInk)) { MinimumTargetSize = 0 }, compactSource);
        var compactRest = Frame(compact, Idle, reduced: true);
        var outside = new UiVector2(14, 30);
        Frame(compact, Pointer(outside, down: true, pressed: true) with { IsTouchContact = true }, reduced: true);
        var outsideHeld = Frame(compact, Pointer(outside, down: true) with { IsTouchContact = true }, reduced: true);
        check(Pixel(outsideHeld, outside, 0, 0) == Pixel(compactRest, outside, 0, 0),
            "A minimum target of zero does not claim clicks beyond the resting face");
        Frame(compact, Idle, reduced: true);
        var inside = new UiVector2(10, 30);
        Frame(compact, Pointer(inside, down: true, pressed: true) with { IsTouchContact = true }, reduced: true);
        var insideHeld = Frame(compact, Pointer(inside, down: true) with { IsTouchContact = true }, reduced: true);
        check(Pixel(insideHeld, outside, 0, 0) == pressedInk.Rgba && compactSource.Active == UiInteraction.None,
            "A touch press inside the compact face changes its size without claiming shared input");
        Frame(compact, Idle, reduced: true);
        var cancelled = Frame(compact, Idle, reduced: true);
        check(Pixel(cancelled, outside, 0, 0) == Pixel(compactRest, outside, 0, 0),
            "Cancelling touch restores the compact face and hit area");
    }

    private static UiInputState Pointer(UiVector2 point, bool down = false, bool pressed = false, bool released = false) =>
        Idle with { MousePosition = point, LeftMouseDown = down, LeftMousePressed = pressed, LeftMouseReleased = released };

    private static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static uint Pixel(byte[] frame, UiVector2 center, int x, int y) =>
        BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(((int)(center.Y + y) * Width + (int)center.X + x) * 4, 4));
}
