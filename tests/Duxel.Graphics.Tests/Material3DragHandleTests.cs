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
        }
    }

    private static UiInputState Pointer(UiVector2 point, bool down = false, bool pressed = false, bool released = false) =>
        Idle with { MousePosition = point, LeftMouseDown = down, LeftMousePressed = pressed, LeftMouseReleased = released };

    private static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static uint Pixel(byte[] frame, UiVector2 center, int x, int y) =>
        BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(((int)(center.Y + y) * Width + (int)center.X + x) * 4, 4));
}
