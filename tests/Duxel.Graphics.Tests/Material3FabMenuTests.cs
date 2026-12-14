using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3FabMenuTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 620, height = 310;
        const string trigger = "Quick actions";
        const string label = "다운로드한 항목 보기 · Open reports";
        var paper = new UiColor(238, 239, 242);
        var palette = Material3Theme.LightColors;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);

        foreach (var rtl in new[] { false, true })
        {
            var open = new UiState<bool>(true);
            using var plain = Material.FloatingActionButtonMenu(trigger, open.Binding,
                [Material.FloatingActionButtonMenuItem("open", label, Material3Symbol.Add)], static _ => { }, button: null, layout: new());
            using var bare = Material.FloatingActionButtonMenu(trigger, open.Binding,
                [Material.FloatingActionButtonMenuItem("open", label)], static _ => { }, button: null, layout: new());
            using var custom = Material.FloatingActionButtonMenu(trigger, open.Binding,
                [new Material3FabMenuEntry("open", label, Icon: Material.Icon(Material3Symbol.Add, 24))],
                static _ => { }, new());
            var noIcon = Capture(bare, label, rtl);
            var withIcon = Capture(plain, label, rtl);
            var iconSlot = Capture(custom, label, rtl);
            var bounds = withIcon.Bounds;
            var x = rtl ? bounds.X + bounds.Width - 36 : bounds.X + 36;
            var midY = (int)(bounds.Y + bounds.Height * .5f);
            var iconInk = Enumerable.Range((int)x - 10, 21)
                .Count(col => Pixel(withIcon.Pixels, col, midY) == palette.OnPrimaryContainer.Rgba);
            check(bounds.Height == 56 && noIcon.Bounds.Height == 56 && iconSlot.Bounds.Height == 56 &&
                MathF.Abs(bounds.Width - noIcon.Bounds.Width - 32) < .05f && MathF.Abs(bounds.Width - iconSlot.Bounds.Width) < .05f &&
                iconInk is >= 13 and <= 15,
                $"The FAB menu measures a single multilingual line with the same 24 DIP icon and 8 DIP gap for both slots (rtl={rtl}, {bounds}, {noIcon.Bounds}, {iconSlot.Bounds}, ink={iconInk})");
        }

        using (var narrow = Dux.SizedBox(Material.FloatingActionButtonMenu(trigger, new UiState<bool>(true).Binding,
            [new Material3FabMenuEntry("one", "Save"), new("two", "Copy"), new("three", "Share"),
                new("four", label, Icon: Material.Icon(Material3Symbol.Add, 24))], static _ => { },
            new Material3FabMenuLayoutOptions()), width: 205, height: 245))
        {
            var gutter = 0f;
            using (fixture.Build(ui =>
            {
                gutter = new UiControlContext(ui).ScrollViewScrollbarThickness;
                DrawMenu(ui, narrow, false);
            })) { }
            var item = Find(label).Node;
            check(gutter > 0 && item.Bounds.Width <= 205 - 32 - gutter + .01f && item.Bounds.Height > 56 && !item.Offscreen,
                $"A narrow FAB menu wraps its label inside the visible scrollbar gutter ({item.Bounds}, gutter={gutter})");
        }

        var openAnimated = new UiState<bool>(false);
        using (var menu = Material.FloatingActionButtonMenu(trigger, openAnimated.Binding,
            [Material.FloatingActionButtonMenuItem("open", label, Material3Symbol.More)], static _ => { }, button: null, layout: new()))
        using (var row = Dux.Row(new UiFlexOptions(Spacing: 6, MainAxisSize: UiMainAxisSize.Min), menu,
            Material.Button("Menu neighbor", static () => { })))
        {
            void Draw(UiImmediateContext ui) => DrawMenu(ui, row, false);
            using (fixture.Build(Draw)) { }
            var closed = Find("Menu neighbor").Node.Bounds;
            openAnimated.Value = true;
            var capturedOpacity = false;
            var intermediateLayout = false;
            for (var i = 0; i < 24; i++)
            {
                using var moving = fixture.Build(Draw);
                if (moving.TextureUpdates.Any(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup))
                {
                    capturedOpacity = true;
                    var peer = Find("Menu neighbor").Node.Bounds;
                    intermediateLayout |= peer.X > closed.X + 2 && Find(label).Node.Bounds.Width < 190;
                }
            }
            using var steady = fixture.Build(Draw, null, deltaTime: .65f);
            var rect = Find(label).Node.Bounds;
            check(capturedOpacity && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                "A plain FAB menu item fades as a single group and stops scheduling frames after entry");
            check(intermediateLayout && Find("Menu neighbor").Node.Bounds.X > closed.X + 100 && rect.Height == 56,
                "The inline FAB menu expands its layout with the visible row width and does not wrap the natural label mid-transition");
            var position = new UiVector2(rect.X + rect.Width * .6f, rect.Y + rect.Height * .5f);
            using var pressed = fixture.Build(Draw, Input(position, down: true, pressed: true), deltaTime: .08f);
            using var ripple = fixture.Build(Draw, Input(position, down: true), deltaTime: .08f);
            var wave = ripple.DrawLists.SelectMany(list => (IEnumerable<UiRectFilledPrimitive>?)list.RectFilledPrimitives ??
                    Enumerable.Empty<UiRectFilledPrimitive>())
                .Any(primitive => primitive.CornerRadius < 0 && (byte)(primitive.Color.Rgba >> 24) == 26);
            check(wave, "Pressing a FAB menu item draws a bounded Material ripple");
            using (fixture.Build(Draw, Input(position, released: true))) { }
        }

        foreach (var rtl in new[] { false, true })
        {
            var checkedState = new UiState<bool>(false);
            using var row = Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Material.ToggleFloatingActionButton(trigger, checkedState.Binding,
                    new Material3ToggleFabOptions { UseAnimatedTarget = true }, Material3FloatingActionButtonSize.Large),
                Material.Button("Peer", static () => { }));
            void Draw(UiImmediateContext ui) => DrawMenu(ui, row, rtl);
            using (fixture.Build(Draw)) { }
            var initial = Find(trigger).Node.Bounds;
            var peer = Find("Peer").Node.Bounds;
            checkedState.Value = true;
            using (fixture.Build(Draw)) { }
            UiRect middle;
            using (var frame = fixture.Build(Draw, null, deltaTime: .06f))
            {
                middle = Find(trigger).Node.Bounds;
                var shadow = frame.DrawLists.SelectMany(list => list.Commands
                    .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                    .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset])).Single();
                check(middle.Width is > 56 and < 96 && shadow.Rect == middle,
                    $"The moving toggle exposes the painted bounds to accessibility (rtl={rtl})");
            }
            using (fixture.Build(Draw, null, deltaTime: .75f)) { }
            var compact = Find(trigger).Node.Bounds;
            var outside = new UiVector2(rtl ? initial.X + initial.Width - 6 : initial.X + 6, compact.Y + 14);
            using (fixture.Build(Draw, Input(outside, down: true, pressed: true))) { }
            using (fixture.Build(Draw, Input(outside, released: true))) { }
            var ignored = checkedState.Value;
            var center = new UiVector2(compact.X + 28, compact.Y + 28);
            using (fixture.Build(Draw, Input(center, down: true, pressed: true))) { }
            using (fixture.Build(Draw, Input(center, released: true))) { }
            check(initial.Width == 96 && compact.Width == 56 && peer == Find("Peer").Node.Bounds && ignored && !checkedState.Value,
                $"The checked toggle keeps the sibling fixed and accepts only input inside the current target (rtl={rtl})");
        }

        // A browser text measurement can put the FAB at a fractional offset on either axis.
        using (var toggle = Material.ToggleFloatingActionButton(trigger, new UiState<bool>(false).Binding,
            new Material3ToggleFabOptions { UseAnimatedTarget = true }))
        {
            var origin = new UiVector2(477.2665f, 20.1f);
            using (fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                ui.SetCursorScreenPos(origin);
                toggle.Render(ui);
            })) { }
            var bounds = Find(trigger).Node.Bounds;
            // Accessibility clips in absolute coordinates. Check both edges in that space.
            check(bounds.X == origin.X && bounds.Y == origin.Y &&
                bounds.X + bounds.Width == origin.X + 56 && bounds.Y + bounds.Height == origin.Y + 56,
                $"A full-size animated target preserves its fractional origin ({bounds})");
        }

        (UiRect Bounds, byte[] Pixels) Capture(UiWidget menu, string name, bool rtl)
        {
            var pixels = fixture.Capture(ui => DrawMenu(ui, menu, rtl));
            return (Find(name).Node.Bounds, pixels);
        }

        void DrawMenu(UiImmediateContext ui, UiWidget menu, bool rtl)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), paper, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            menu.Render(ui);
        }

        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name);

        static uint Pixel(byte[] pixels, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4));

        static UiInputState Input(UiVector2 position, bool down = false, bool pressed = false, bool released = false) =>
            new UiInputState(position, down, false, pressed, released, false, false, 0, 0, [], [], default, default)
            { IsTouchContact = true };
    }
}
