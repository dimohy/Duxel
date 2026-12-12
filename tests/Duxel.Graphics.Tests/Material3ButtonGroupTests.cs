using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ButtonGroupTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(600, 300));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var downloads = new UiState<bool>(false);
        var activations = 0;
        using var group = Dux.SizedBox(Material.ButtonGroup("Group options",
        [
            new("Apply", () => activations++, Symbol: Material3Symbol.Check),
            new("Reset", () => activations++),
            new("Downloads", Checked: downloads.Binding),
            new("Disabled", () => activations++, Enabled: false),
        ]), width: 536);
        var active = (UiWidget)group;
        var rtl = false;

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 600, 300), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            active.Render(ui);
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role = UiAccessibilityRole.Button)
            => tree.CaptureSnapshot().Elements.SingleOrDefault(item => item.Node is { Offscreen: false } &&
                item.Node.Name == name && item.Node.Role == role);
        UiRect Bounds(string name) => Find(name).Node.Bounds;
        void Invoke(string name, UiAccessibilityRole role = UiAccessibilityRole.Button)
        {
            var element = Find(name, role);
            if (element.Node.Name is null)
                throw new InvalidOperationException($"The group did not expose {role} named {name}.");
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, UiAccessibilityAction.Invoke, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not invoke {role} named {name}.");
            fixture.Capture(Draw);
            fixture.Capture(Draw, null, deltaTime: .5f);
        }
        static UiInputState Pointer(UiVector2 position, bool down, bool pressed = false, bool released = false)
            => new(position, down, false, pressed, released, false, false, 0, 0, [], [], default, default);

        foreach (var rightToLeft in new[] { false, true })
        {
            rtl = rightToLeft;
            fixture.Capture(Draw);
            var apply = Bounds("Apply");
            var reset = Bounds("Reset");
            var download = Bounds("Downloads");
            check(apply.Width > 0 && reset.Width > 0 && download.Width > 0 && apply.Y == reset.Y && reset.Y == download.Y &&
                (rtl ? apply.X > reset.X && reset.X > download.X : apply.X < reset.X && reset.X < download.X) &&
                Find("Group options").Node.Name is null, $"All group buttons fit one row in source order (RTL={rtl})");

            var point = new UiVector2(reset.X + reset.Width * .5f, reset.Y + 24);
            fixture.Capture(Draw, Pointer(point, down: true, pressed: true));
            fixture.Capture(Draw, Pointer(point, down: true), deltaTime: .06f);
            var held = fixture.Capture(Draw, Pointer(point, down: true), deltaTime: .08f);
            var left = apply.Width - Bounds("Apply").Width;
            var right = download.Width - Bounds("Downloads").Width;
            var growth = Bounds("Reset").Width - reset.Width;
            check(left > 1 && MathF.Abs(left - right) < .05f && MathF.Abs(growth - left - right) < .05f,
                $"A pressed group button borrows equally from its neighbors (RTL={rtl}, growth={growth:F1})");
            fixture.WriteCapturePng(Path.Combine(output, $"button-group-pressed-{rtl}.png"), held);
            var before = activations;
            fixture.Capture(Draw, Pointer(point, down: false, released: true));
            fixture.Capture(Draw, null, deltaTime: .6f);
            fixture.Capture(Draw, null, deltaTime: .6f);
            check(MathF.Abs(Bounds("Reset").Width - reset.Width) < .01f && activations == before + 1 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is null, $"Group width returns to rest after one action (RTL={rtl})");
        }

        rtl = false;
        var compactWidth = Bounds("Apply").Width + 60.1f;
        group.Options = new(compactWidth);
        fixture.Capture(Draw);
        var trigger = Bounds("Group options");
        check(trigger.Width == 48 && Bounds("Apply").Width > 0 && Find("Downloads").Node.Name is null,
            "The narrow group exposes a 48 DIP popup trigger and removes the hidden button from the row");
        Invoke("Group options");
        var beforeToggle = downloads.Value;
        var menu = fixture.Capture(Draw);
        fixture.WriteCapturePng(Path.Combine(output, "button-group-overflow.png"), menu);
        var disabled = Find("Disabled", UiAccessibilityRole.MenuItem);
        var resetMenu = Find("Reset", UiAccessibilityRole.MenuItem).Node;
        var downloadsMenu = Find("Downloads", UiAccessibilityRole.MenuItem).Node;
        check(resetMenu.Name is not null && downloadsMenu.Name is not null &&
            resetMenu.Bounds.Y < downloadsMenu.Bounds.Y && downloadsMenu.Bounds.Y < disabled.Node.Bounds.Y &&
            disabled.Node is { Enabled: false, Offscreen: false },
            "Trailing actions retain their menu order and disabled state");
        Invoke("Downloads", UiAccessibilityRole.MenuItem);
        check(downloads.Value != beforeToggle && Find("Downloads", UiAccessibilityRole.MenuItem).Node.Name is null,
            "The overflow toggle shares the inline state and dismisses its menu");
        Invoke("Group options");
        group.Options = new(536);
        fixture.Capture(Draw);
        check(Find("Downloads").Node.Checked == downloads.Value && Find("Group options").Node.Name is null,
            "Growing the row restores the checked button and removes the popup trigger");
        group.Options = new(compactWidth);
        fixture.Capture(Draw);
        check(Find("Downloads", UiAccessibilityRole.MenuItem).Node.Name is null,
            "Shrinking the row again keeps its previously dismissed popup closed");

        using var weighted = Dux.SizedBox(Material.ButtonGroup("Weighted options",
        [
            new("Small share", () => { }, Weight: 1),
            new("Large share", () => { }, Weight: 2),
        ], new(ExpandedRatio: 0)), width: 373);
        active = weighted;
        fixture.Capture(Draw);
        check(Find("Weighted options").Node.Name is null &&
            MathF.Abs(Bounds("Large share").Width - 2 * Bounds("Small share").Width) < .05f &&
            MathF.Abs(Bounds("Large share").Width + Bounds("Small share").Width + 12 - 373) < .05f,
            "Weighted group items divide the available row after reserving the gap");

        CheckEdgeMotion();
        CheckHorizontalAlignment();
        CheckConnected();

        void CheckHorizontalAlignment()
        {
            using var spread = Dux.SizedBox(Material.ButtonGroup("Spread options",
            [
                new("First action", () => { }),
                new("Last action", () => { }),
            ], new(ExpandedRatio: 0) { HorizontalAlignment = UiMainAxisAlignment.SpaceBetween }), width: 440);
            active = spread;
            foreach (var reverse in new[] { false, true })
            {
                rtl = reverse;
                fixture.Capture(Draw);
                var first = Bounds("First action");
                var last = Bounds("Last action");
                var extent = reverse ? first.X + first.Width - last.X : last.X + last.Width - first.X;
                check(MathF.Abs(extent - 440) < .05f && Find("Spread options").Node.Name is null,
                    $"ButtonGroup distributes unused row space between actions (RTL={rtl})");
            }
            rtl = false;
        }

        void CheckEdgeMotion()
        {
            var source = new UiInteractionSource();
            var selected = new UiState<bool>(false);
            using var limited = Material.ButtonGroup("Limited group options",
            [
                new("Much wider first action", () => { }, InteractionSource: source)
                {
                    VerticalAlignment = UiCrossAxisAlignment.End
                },
                new("Short neighbor", Checked: selected.Binding, CompressionLimit: 8),
                new("Tall inline action", () => { }, Content: Dux.SizedBox(Material.Button("Tall inline action", () => { }), width: 115, height: 84))
            ], new(ExpandedRatio: 1));
            active = limited;
            var initial = fixture.Capture(Draw);
            var first = Bounds("Much wider first action");
            var neighbor = Bounds("Short neighbor");
            var tall = Bounds("Tall inline action");
            check(first.Y > neighbor.Y && MathF.Abs(first.Y + first.Height - tall.Y - tall.Height) < .05f,
                "ButtonGroup applies an individual item's vertical alignment against the tallest child");

            using (source.Begin(UiInteraction.Press))
            {
                fixture.Capture(Draw);
                fixture.Capture(Draw, null, deltaTime: .025f);
                var growth = Bounds("Much wider first action").Width - first.Width;
                var loss = neighbor.Width - Bounds("Short neighbor").Width;
                check(growth is > 0 and < 8 && MathF.Abs(growth - loss) < .05f,
                    $"An edge button animates toward the neighbor's compression limit (growth={growth:F2})");
                fixture.Capture(Draw, null, deltaTime: .45f);
                check(MathF.Abs(Bounds("Much wider first action").Width - first.Width - 8) < .05f,
                    "An edge button settles at the adjacent item's compression cap");
            }
            selected.Value = true;
            var toggled = fixture.Capture(Draw, null, deltaTime: .45f);
            var pointX = (int)(neighbor.X + neighbor.Width * .5f);
            var pointY = (int)(neighbor.Y + 11);
            int offset = (pointY * 600 + pointX) * 4;
            check(BinaryPrimitives.ReadUInt32LittleEndian(initial.AsSpan(offset, 4)) == Material3Theme.LightColors.SurfaceContainer.Rgba &&
                  BinaryPrimitives.ReadUInt32LittleEndian(toggled.AsSpan(offset, 4)) == Material3Theme.LightColors.Primary.Rgba,
                "An independent group toggle uses the filled-toggle palette before and after selection");
        }

        void CheckConnected()
        {
            var selected = new UiState<string>("middle");
            using var connected = Dux.SizedBox(Material.ConnectedButtonGroup("Connected choices",
            [
                new("start", "Start view"),
                new("middle", "Middle view"),
                new("end", "End view"),
            ], selected.Binding), width: 500);
            active = connected;
            foreach (var rightToLeft in new[] { false, true })
            {
                rtl = rightToLeft;
                fixture.Capture(Draw);
                var initial = fixture.Capture(Draw, null, deltaTime: .6f);
                var start = Bounds("Start view");
                var middle = Bounds("Middle view");
                var end = Bounds("End view");
                var gap = rtl ? start.X - (middle.X + middle.Width) : middle.X - (start.X + start.Width);
                var startCorners = Corners(initial, start, 3);
                var middleCorners = Corners(initial, middle, 3);
                var endCorners = Corners(initial, end, 3);
                check(MathF.Abs(gap - 2) < .05f && startCorners == (rtl, !rtl) && endCorners == (!rtl, rtl) &&
                    middleCorners == (false, false) && Find("Middle view").Node.Checked == true,
                    $"Connected buttons have a 2 DIP gap, logical end radii and a pill for the selected choice (RTL={rtl})");
                fixture.WriteCapturePng(Path.Combine(output, $"connected-group-selected-{rtl}.png"), initial);

                var point = new UiVector2(middle.X + middle.Width / 2, middle.Y + middle.Height / 2);
                fixture.Capture(Draw, Pointer(point, down: true, pressed: true));
                fixture.Capture(Draw, Pointer(point, down: true), deltaTime: .02f);
                var pressed = fixture.Capture(Draw, Pointer(point, down: true), deltaTime: .38f);
                var pressedBounds = Bounds("Middle view");
                check(Corners(pressed, pressedBounds, 2) == (true, true) && pressedBounds.Width > middle.Width &&
                    Find("Middle view").Node.Checked == true, $"The pressed inner corners take precedence over the checked pill (RTL={rtl})");
                fixture.WriteCapturePng(Path.Combine(output, $"connected-group-pressed-{rtl}.png"), pressed);
                fixture.Capture(Draw, Pointer(point, down: false, released: true));
                fixture.Capture(Draw, null, deltaTime: .6f);
                var restored = fixture.Capture(Draw, null, deltaTime: .6f);
                check(selected.Value == "middle" && Corners(restored, Bounds("Middle view"), 3) == (false, false) &&
                    fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                    $"Releasing the selected connected button restores its pill and stops animation (RTL={rtl})");
            }

            rtl = false;
            connected.Options = new(Bounds("Start view").Width + 50.1f);
            fixture.Capture(Draw);
            var compact = fixture.Capture(Draw, null, deltaTime: .6f);
            check(Corners(compact, Bounds("Start view"), 3) == (false, false) &&
                Find("End view").Node.Name is null && Find("Connected choices").Node.Name is not null,
                "A lone inline button rounds its newly exposed edge before the overflow trigger");
            Invoke("Connected choices");
            Invoke("End view", UiAccessibilityRole.MenuItem);
            connected.Options = new(500);
            fixture.Capture(Draw, null, deltaTime: .6f);
            check(selected.Value == "end" && Find("End view").Node.Checked == true &&
                Find("Middle view").Node.Checked == false && Find("Connected choices").Node.Name is null,
                "A choice selected in overflow stays exclusive when the row widens");

            var first = new UiState<bool>(false);
            var second = new UiState<bool>(false);
            using var multiple = Material.ConnectedButtonGroup("Independent choices",
            [
                new Material3ButtonGroupItem("Custom start", Checked: first.Binding)
                {
                    Shapes = new(Rest: new(), Pressed: new(), Checked: new())
                },
                new("Second filter", Checked: second.Binding)
            ], reducedMotion: true);
            active = multiple;
            var preview = fixture.Capture(Draw);
            check(Corners(preview, Bounds("Custom start"), 2) == (true, true),
                "Custom logical corner definitions override the built-in connected footprint");
            var firstBounds = Bounds("Custom start");
            ClickCenter(firstBounds);
            ClickCenter(Bounds("Second filter"));
            var both = fixture.Capture(Draw);
            check(first.Value && second.Value && Find("Custom start").Node.Checked == true && Find("Second filter").Node.Checked == true &&
                Corners(both, Bounds("Second filter"), 3) == (false, false),
                "Independent connected toggles both remain checked and honor reduced shape motion");
        }

        void ClickCenter(UiRect bounds)
        {
            var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            fixture.Capture(Draw, Pointer(point, down: true, pressed: true));
            fixture.Capture(Draw, Pointer(point, down: false, released: true));
        }

        static (bool Left, bool Right) Corners(byte[] pixels, UiRect bounds, int offset)
        {
            static uint Pixel(byte[] data, int x, int y)
                => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((y * 600 + x) * 4, 4));
            var background = Pixel(pixels, 0, 0);
            var y = (int)bounds.Y + 4 + offset;
            return (Pixel(pixels, (int)bounds.X + offset, y) != background,
                Pixel(pixels, (int)(bounds.X + bounds.Width) - offset - 1, y) != background);
        }
    }
}
