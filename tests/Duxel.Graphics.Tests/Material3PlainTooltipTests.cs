using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3PlainTooltipTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 430;
        const int height = 265;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var dark in new[] { false, true })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var scheme = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            var state = new Material3TooltipState();
            var clicks = 0;
            using var example = Dux.Column(new UiFlexOptions(Spacing: 76),
                Material.PlainTooltip(Material.IconButton("Info", Material3Symbol.More, () => clicks++),
                    Material.Text("i"), "Information help", state,
                    new Material3PlainTooltipOptions(Position: UiPopupPosition.Below, WithCaret: true)),
                Material.Button("Continue", () => { }));

            UiWidget displayed = example;
            byte[] Frame(UiInputState? input = null, float dt = 1f / 60) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 24);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                displayed.Render(ui);
            }, input ?? idle, prefersReducedMotion: true, deltaTime: dt);
            UiAccessibilityNode? Find(string name) => tree.CaptureSnapshot().Elements
                .Where(item => item.Node.Name == name).Select(item => (UiAccessibilityNode?)item.Node).FirstOrDefault();
            static UiColor Pixel(byte[] frame, int x, int y) => new(BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * width + x) * 4, 4)));

            _ = Frame();
            var anchor = Find("Info")?.Bounds ?? default;
            var pointer = new UiVector2(anchor.X + anchor.Width / 2, anchor.Y + anchor.Height / 2);
            var hovered = Frame(idle with { MousePosition = pointer });
            var tip = Find("Information help");
            var bounds = tip?.Bounds ?? default;
            var ink = scheme.InverseSurface ?? scheme.OnSurface;
            check(tip?.Role == UiAccessibilityRole.Tooltip && state.IsVisible && bounds.Width == 40 && bounds.Height == 24
                && Pixel(hovered, (int)pointer.X, (int)bounds.Y - 3) == ink
                && Pixel(hovered, (int)bounds.X + 7, (int)bounds.Y + 8) == ink,
                $"Plain tooltip paints the inverse surface and caret at its minimum size (dark={dark}, {bounds})");
            var text = Find("i");
            var bodyTop = text?.Bounds.Y ?? 0;
            var bodyHeight = text?.Bounds.Height ?? 0;
            check(bodyTop == bounds.Y + 4 && Math.Abs(bodyHeight - 16) < .01,
                $"Plain tooltip supplies BodySmall typography and four-unit vertical padding (dark={dark}, {bodyTop}, {bodyHeight})");

            _ = Frame(idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true });
            _ = Frame(idle with { MousePosition = pointer, LeftMouseReleased = true });
            check(clicks == 1 && !state.IsVisible, $"The icon click dismisses its plain tooltip and fires once (dark={dark})");
            _ = Frame(idle with { MousePosition = pointer }, .6f);
            check(!state.IsVisible, $"The pointer must leave the clicked icon before hover can reopen the tooltip (dark={dark})");
            _ = Frame();
            _ = Frame(idle with { MousePosition = pointer });
            check(state.IsVisible, $"Mouse reentry opens the tooltip after the click dismissal (dark={dark})");
            _ = Frame();
            _ = Frame(dt: .16f);
            check(!state.IsVisible && Find("Information help") is null, $"Plain tooltip retires after the pointer leaves (dark={dark})");

            void Tab(KeyModifiers modifiers = default)
            {
                _ = Frame(idle with { KeyEvents = [new(UiKey.Tab, true, modifiers)] });
                _ = Frame(idle with { KeyEvents = [new(UiKey.Tab, false, modifiers)] });
            }
            Tab();
            Tab(KeyModifiers.Shift);
            check(state.IsVisible && Find("Info")?.Focused == true,
                $"Keyboard focus opens the plain tooltip (dark={dark})");
            Tab();
            check(!state.IsVisible && Find("Continue")?.Focused == true,
                $"Plain tooltip text does not add a Tab stop (dark={dark})");

            UiInputState Touch(UiVector2 position, bool down = true, bool press = false, bool release = false)
                => idle with { MousePosition = position, IsTouchContact = true, LeftMouseDown = down,
                    LeftMousePressed = press, LeftMouseReleased = release };
            _ = Frame(Touch(pointer, press: true));
            _ = Frame(Touch(pointer), .35f);
            check(!state.IsVisible, $"A touch down does not trigger mouse hover (dark={dark})");
            _ = Frame(Touch(pointer, down: false, release: true));
            _ = Frame(idle with { MousePosition = pointer });
            check(clicks == 2 && !state.IsVisible, $"A short tap clicks once and leaves no synthetic hover (dark={dark})");
            _ = Frame(Touch(pointer, press: true));
            _ = Frame(Touch(pointer), .4f);
            _ = Frame(Touch(pointer), .12f);
            check(state.IsVisible, $"A stationary long press opens the tooltip (dark={dark})");
            _ = Frame(Touch(pointer, down: false, release: true));
            check(clicks == 2 && state.IsVisible, $"Releasing a handled long press does not click the anchor (dark={dark})");
            _ = Frame(idle with { MousePosition = pointer }, 1.6f);
            check(!state.IsVisible, $"A nonpersistent touch tooltip closes after its display interval (dark={dark})");

            _ = Frame(Touch(pointer, press: true));
            _ = Frame(Touch(new(pointer.X, pointer.Y + 18)), .25f);
            _ = Frame(Touch(pointer), .35f);
            check(!state.IsVisible, $"Moving beyond touch slop cancels the tooltip even if the contact returns (dark={dark})");
            _ = Frame();
            _ = Frame(Touch(pointer, press: true));
            _ = Frame(idle with { MousePosition = pointer }, .6f);
            check(!state.IsVisible && clicks == 2, $"Losing the touch contact cancels a pending tooltip and does not click (dark={dark}, clicks={clicks})");

            var scrollState = new Material3TooltipState();
            var scrollClicks = 0;
            using var scroll = Dux.ScrollView(Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
                Dux.SizedBox(Material.Text("Before"), height: 80),
                Material.PlainTooltip(Material.Button("Scrollable anchor", () => scrollClicks++),
                    Material.Text("Scrolled help"), "Scroll help", scrollState),
                Dux.SizedBox(Material.Text("After"), height: 280)), new(Width: 215, Height: 170));
            displayed = scroll;
            _ = Frame();
            var scrollAnchor = Find("Scrollable anchor")!.Value.Bounds;
            var start = new UiVector2(scrollAnchor.X + scrollAnchor.Width / 2, scrollAnchor.Y + scrollAnchor.Height / 2);
            var end = start with { Y = start.Y - 56 };
            _ = Frame(Touch(start, press: true));
            _ = Frame(Touch(start with { Y = start.Y - 18 }), .07f);
            _ = Frame(Touch(end), .1f);
            _ = Frame(Touch(end, down: false, release: true), .5f);
            check(scroll.Offset.Y > 20 && !scrollState.IsVisible && scrollClicks == 0,
                $"A drag on the tooltip anchor scrolls its parent without opening help or clicking (dark={dark}, offset={scroll.Offset.Y}, visible={scrollState.IsVisible}, clicks={scrollClicks})");
        }
    }
}
