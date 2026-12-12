using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TooltipPlacementTests
{
    internal static void Run(Action<bool, string> check)
    {
        VerifyMaterialAnchorPositions(check);
        VerifyDesktopTooltip(check);
        VerifyDesktopLabel(check);
        VerifyInferredLabelName(check);
        VerifyCustomTooltipBox(check);

        const int width = 520;
        const int height = 280;
        var origin = new UiVector2(215, 108);
        var fill = new UiColor(29, 68, 114);
        var background = new UiColor(239, 229, 222);
        var outside = new UiVector2(460, 235);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var rtl in new[] { false, true })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            var state = new Material3TooltipState();
            var requests = 0;
            var accept = false;
            UiPopupPositionRequest measured = default;
            var provider = new UiPopupPositionProvider
            {
                Calculate = request =>
                {
                    measured = request;
                    return new(origin, UiPopupPosition.Below);
                }
            };
            void Dismiss()
            {
                requests++;
                if (accept)
                    state.Dismiss();
            }
            var body = Dux.SizedBox(Material.Text("Measured body"), width: 112, height: 37);
            var target = Material.OutlinedButton("Placement anchor", () => { });
            var tooltip = rtl
                ? Material.RichTooltip(target, body, "Placed tooltip", state, options: new(Position: UiPopupPosition.After,
                    Persistent: true, FocusOnOpen: true, EnableUserInput: false, ContainerColor: fill, ShadowElevation: 0, WithCaret: true)
                    { AnchorPosition = Material3TooltipAnchorPosition.Below, PositionProvider = provider, OnDismissRequest = Dismiss })
                : Material.PlainTooltip(target, body, "Placed tooltip", state, options: new(Position: UiPopupPosition.After,
                    Persistent: true, FocusOnOpen: true, EnableUserInput: false, ContainerColor: fill, WithCaret: true)
                    { AnchorPosition = Material3TooltipAnchorPosition.Below, PositionProvider = provider, OnDismissRequest = Dismiss });
            using var root = Material3Theme.Scope(tooltip, Material3Theme.Light);
            root.Direction = rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight;
            byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 48);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
                root.Render(ui);
            }, input ?? idle, prefersReducedMotion: true);
            UiAccessibilityNode? Find(string name) => tree.CaptureSnapshot().Elements.Where(e => e.Node.Name == name)
                .Select(e => (UiAccessibilityNode?)e.Node).FirstOrDefault();
            static UiColor Pixel(byte[] pixels, float x, float y) => new(BinaryPrimitives.ReadUInt32LittleEndian(
                pixels.AsSpan(((int)y * width + (int)x) * 4, 4)));

            state.Show();
            var pixels = Frame();
            var bounds = Find("Placed tooltip")?.Bounds ?? default;
            var anchor = Find("Placement anchor")?.Bounds ?? default;
            var caretX = bounds.X + (rtl ? 12 : 4) + 8;
            var overTooltip = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            check(bounds.X == origin.X && bounds.Y == origin.Y && measured.Anchor == anchor &&
                measured.PopupSize == new UiVector2(bounds.Width, bounds.Height) && measured.Viewport == new UiRect(0, 0, width, height) &&
                measured.Options.RightToLeft == rtl && measured.Options.Position == UiPopupPosition.After &&
                Pixel(pixels, caretX, bounds.Y - 3) == fill,
                $"Custom placement reads measured screen geometry and sets the caret side (RTL={rtl})");

            _ = Frame(idle with { MousePosition = outside, LeftMouseDown = true, LeftMousePressed = true });
            _ = Frame(idle with { MousePosition = outside, LeftMouseDown = true });
            _ = Frame(idle with { MousePosition = outside, LeftMouseReleased = true });
            check(requests == 1 && state.IsVisible && Find("Placed tooltip") is not null,
                $"An outside press is reported once and the handler can keep the tooltip open (RTL={rtl})");

            _ = Frame(idle with { MousePosition = overTooltip, KeyEvents = [new(UiKey.Escape, true, default) { IsRepeat = true }] });
            check(requests == 1 && state.IsVisible, $"A repeated Escape does not resend a custom dismissal request (RTL={rtl})");
            accept = true;
            _ = Frame(idle with { MousePosition = overTooltip, KeyEvents = [new(UiKey.Escape, true, default)] });
            var closedOnEscape = !state.IsVisible && Find("Placed tooltip") is null;
            _ = Frame();
            check(requests == 2 && closedOnEscape && Find("Placement anchor")?.Focused == true,
                $"Accepting Escape dismisses immediately and returns focus to the anchor (RTL={rtl}, requests={requests}, closed={closedOnEscape})");

            state.Show();
            _ = Frame();
            _ = Frame(idle with { MousePosition = outside, RightMouseDown = true, RightMousePressed = true });
            check(requests == 3 && !state.IsVisible && Find("Placed tooltip") is null,
                $"Accepting an outside press dismisses in the same input frame (RTL={rtl}, requests={requests})");

            provider.Calculate = null;
            state.Show();
            _ = Frame();
            var standard = Find("Placed tooltip")?.Bounds ?? default;
            state.Dismiss();
            _ = Frame();
            check(standard.Width > 0 && standard.Y == anchor.Y + anchor.Height + 4 && !state.IsVisible && requests == 3,
                $"The unset custom calculation uses Material anchor placement and a programmatic close bypasses the callback (RTL={rtl}, requests={requests})");
        }
    }

    private static void VerifyInferredLabelName(Action<bool, string> check)
    {
        const int width = 500, height = 280;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        var announcements = new List<UiAccessibilityAnnouncement>();
        tree.Announcement += announcements.Add;
        fixture.Context.SetAccessibilityTree(tree);
        var content = new UiState<string>("Saved\nfilters");
        var named = Material.Text("visual spelling");
        named.AccessibleName = "Options";
        using var root = Material3Theme.Scope(Dux.Column(new UiFlexOptions(Spacing: 30),
            Material.Label(Material.Button("Custom label anchor", () => { }),
                Dux.Row(new UiFlexOptions(Spacing: 8), named, Material.Text(() => content.Value)), isPersistent: true),
            Material.Label(Material.Button("Explicit label anchor", () => { }), Material.Text("Decorative words"),
                new Material3LabelOptions { DisableAnnouncement = true }, isPersistent: true, accessibleText: "Explicit help")),
            Material3Theme.Light);
        void Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 52);
            root.Render(ui);
        });
        Frame();
        var labels = tree.CaptureSnapshot().Elements.Where(e => e.Node.Role == UiAccessibilityRole.Label).ToArray();
        check(labels.Any(e => e.Node is { Name: "Options Saved filters", Focusable: false }) &&
            labels.Any(e => e.Node.Name == "Explicit help") &&
            labels.All(e => e.Node.Name is not ("visual spelling" or "Decorative words")),
            "A custom Material Label combines visible semantic text, honors named descendants and keeps an explicit name");
        check(announcements.Any(a => a.Message == "Options Saved filters" && a.Priority == UiAnnouncementPriority.Assertive) &&
            announcements.All(a => a.Message != "Explicit help"), "An inferred label name is announced once on opening unless announcements are disabled");
        content.Value = "Updated filters";
        Frame();
        check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == "Options Updated filters"),
            "The accessible label follows live caller content");
    }

    private static void VerifyCustomTooltipBox(Action<bool, string> check)
    {
        const int width = 500, height = 280;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var state = new Material3TooltipState();
        var origin = new UiVector2(40, 92);
        var innerClicks = 0;
        var anchorClicks = 0;
        using var root = Material3Theme.Scope(Material.TooltipBox(Material.Button("Custom help anchor", () => anchorClicks++),
            Dux.Column(new UiFlexOptions(), new TransparentCaption(), Material.Button("Inside action", () => innerClicks++)),
            "Custom help", state, new(Persistent: true, HasAction: true)
            {
                PositionProvider = new() { Calculate = _ => new(origin, UiPopupPosition.Below) },
                OnDismissRequest = state.Dismiss
            }), Material3Theme.Light);
        var idle = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiDrawData Frame(UiInputState? input = null, bool reducedMotion = true) => fixture.Build(ui =>
        {
            ui.HostSupportsOwnedMenuPopups = true;
            ui.HostSupportsOwnedMenuPopupMotion = true;
            ui.HostSupportsBitmapPopups = true;
            ui.HostPopupWorkArea = new UiRect(-400, -200, 1200, 800);
            ui.EnableRootViewportContentLayout(contentPadding: 18);
            root.Render(ui);
        }, input ?? idle, prefersReducedMotion: reducedMotion);
        UiAccessibilityNode? Node(string name) => tree.CaptureSnapshot().Elements.Where(e => e.Node.Name == name)
            .Select(e => (UiAccessibilityNode?)e.Node).FirstOrDefault();

        state.Show();
        using (var inside = Frame())
        {
            var pixels = fixture.Render(inside);
            var body = Node("Custom help")!.Value.Bounds;
            check(inside.OwnedMenuPopups.Length == 0 && body.X == origin.X && body.Y == origin.Y && body.Width >= 102 &&
                BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(((92 + 8) * width + 40 + 45) * 4, 4)) == new UiColor(24, 92, 160).Rgba,
                "TooltipBox draws caller content at its own origin with no wrapper padding or theme fill");
        }
        origin = new(512, 92);
        using (var outside = Frame())
            check(outside.OwnedMenuPopups is [{ BitmapPresentation: true, InputEnabled: true, Bounds.X: > width }] &&
                Node("Custom help") is { Role: UiAccessibilityRole.Tooltip, Offscreen: false },
                "TooltipBox preserves custom transparent paint in an interactive desktop popup");

        var action = Node("Inside action")!.Value.Bounds;
        var pointer = new UiVector2(action.X + action.Width * .5f, action.Y + action.Height * .5f);
        using (Frame(idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true })) { }
        using (Frame(idle with { MousePosition = pointer, LeftMouseReleased = true })) { }
        check(pointer.X > width && innerClicks == 1 && anchorClicks == 0 && state.IsVisible,
            "TooltipBox commands work outside the parent window while preserving the anchor action");

        var anchor = Node("Custom help anchor")!.Value.Bounds;
        pointer = new(anchor.X + anchor.Width * .5f, anchor.Y + anchor.Height * .5f);
        using (Frame(idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true })) { }
        using (Frame(idle with { MousePosition = pointer, LeftMouseReleased = true })) { }
        using (var stationary = Frame(idle with { MousePosition = pointer }))
            check(stationary.OwnedMenuPopups.Length == 0 && !state.IsVisible && anchorClicks == 1,
                "An anchor click closes TooltipBox immediately and hovering in place does not reopen it");
    }

    private static void VerifyDesktopLabel(Action<bool, string> check)
    {
        const int width = 500, height = 280;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var clicked = 0;
        var origin = new UiVector2(-18, 26);
        var paint = new TransparentCaption();
        using var label = Material3Theme.Scope(Material.Label(Material.Button("Caption anchor", () => clicked++), paint,
            new Material3LabelOptions { PositionProvider = new() { Calculate = _ => new(origin, UiPopupPosition.Below) } },
            isPersistent: true, accessibleText: "Outside caption"), Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiDrawData Frame(UiInputState? input = null) => fixture.Build(ui =>
        {
            ui.HostSupportsBitmapPopups = true;
            ui.HostPopupWorkArea = new UiRect(-400, -200, 1200, 800);
            ui.EnableRootViewportContentLayout(contentPadding: 26);
            label.Render(ui);
        }, input ?? idle);
        UiAccessibilityNode Node(string name) => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name).Node;

        using var frame = Frame();
        var popup = frame.OwnedMenuPopups.Single();
        check(popup is { BitmapPresentation: true, InputEnabled: false, Bounds.X: -18 } &&
            Node("Outside caption") is { Role: UiAccessibilityRole.Label, Offscreen: false, Focusable: false, Bounds.X: -18 },
            "A Material Label that crosses the owner is passive and keeps its unclipped accessibility bounds");
        using var bitmap = fixture.Renderer.CreateOwnedPopupBitmap();
        var extent = new PlatformSize(popup.Bounds.Width, popup.Bounds.Height);
        check(fixture.RenderSubmit(frame), "The passive popup paint group is submitted without a popup swapchain");
        var limit = System.Diagnostics.Stopwatch.StartNew();
        ReadOnlyMemory<uint> pixels;
        while (!bitmap.TryRead(popup.Output, extent, out pixels))
        {
            if (limit.Elapsed > TimeSpan.FromSeconds(3))
                throw new TimeoutException("Reading the passive popup bitmap timed out.");
            Thread.Sleep(1);
        }
        var translucent = pixels.Span[8 * extent.Width + 10];
        var opaque = pixels.Span[8 * extent.Width + 45];
        check(pixels.Span[0] == 0 && (translucent >> 24) is >= 127 and <= 129 && (translucent >> 16 & 255) is >= 116 and <= 124
            && opaque == 0xff185ca0,
            $"Readback preserves uncovered, translucent and opaque label pixels (translucent={translucent:x8}, opaque={opaque:x8})");
        using (var unchanged = Frame())
        {
            _ = fixture.RenderSubmit(unchanged);
            check(bitmap.TryRead(popup.Output, extent, out var repeated) && repeated.IsEmpty,
                "Moving input over an unchanged passive popup does not copy the bitmap again");
        }
        var anchor = Node("Caption anchor").Bounds;
        var pointer = new UiVector2(anchor.X + 10, anchor.Y + 15);
        using (Frame(idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true })) { }
        using (Frame(idle with { MousePosition = pointer, LeftMouseReleased = true })) { }
        check(clicked == 1, "The label's pixels do not block its anchor's click");

        origin = new(200, 26);
        using (var inside = Frame())
            check(inside.OwnedMenuPopups.Length == 0 && Node("Outside caption").Bounds.X == 200,
                "A passive label returns to main-window painting when it fits inside the owner");
    }

    private sealed class TransparentCaption : UiControlWidget
    {
        protected override UiVector2 MeasureContent(UiControlContext context) => new(102, 32);
        protected override void RenderControl(UiImmediateContext ui)
        {
            var size = new UiVector2(102, 32);
            var origin = ui.AllocateLayoutBox(size);
            var context = new UiControlContext(ui);
            context.Frame(new(origin.X + 6, origin.Y + 5, 24, 19), new(240, 56, 20, 128), default, 0, 0);
            context.Frame(new(origin.X + 38, origin.Y + 5, 55, 22), new(24, 92, 160), default, 0, 0);
            ui.FinishLayoutBox(origin, size);
        }
    }

    private static void VerifyDesktopTooltip(Action<bool, string> check)
    {
        const int width = 500, height = 340;
        var workArea = new UiRect(-320, -200, 1250, 800);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var state = new Material3TooltipState();
        var successor = new Material3TooltipState();
        var selected = 0;
        var origin = new UiVector2(205, 72);
        UiRect seenWorkArea = default;
        var provider = new UiPopupPositionProvider { Calculate = request =>
        {
            seenWorkArea = request.Viewport;
            return new(origin, UiPopupPosition.Below);
        } };
        var outsideTooltip = Material.RichTooltip(Material.Button("Native help anchor", () => { }),
            Material.Text("Help shown outside the parent"), "Native help", state,
            action: Material.Button("Help action", () => selected++),
            options: new(Persistent: true, WithCaret: true) { PositionProvider = provider });
        using var tooltip = Material3Theme.Scope(Dux.Column(new UiFlexOptions(Spacing: 16), outsideTooltip,
            Material.PlainTooltip(Material.Button("Inside help anchor", () => { }), Material.Text("Help inside the owner"),
                "Inside help", successor, new(Position: UiPopupPosition.Below))), Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiDrawData Frame(UiInputState? input = null, bool reduced = true, float delta = 1f / 60) => fixture.Build(ui =>
        {
            ui.HostSupportsOwnedMenuPopups = true;
            ui.HostSupportsOwnedMenuPopupMotion = true;
            ui.HostPopupWorkArea = workArea;
            ui.EnableRootViewportContentLayout(contentPadding: 20);
            tooltip.Render(ui);
        }, input ?? idle, prefersReducedMotion: reduced, deltaTime: delta);
        UiAccessibilityNode? Find(string name) => tree.CaptureSnapshot().Elements.Where(e => e.Node.Name == name)
            .Select(e => (UiAccessibilityNode?)e.Node).FirstOrDefault();

        state.Show();
        using (var inside = Frame())
            check(inside.OwnedMenuPopups.Length == 0 && seenWorkArea == workArea && Find("Native help") is { Offscreen: false },
                "Material tooltip placement receives the desktop work area while an inside tooltip stays in the main window");
        origin = new(width + 12, 72);
        using (var outside = Frame())
            check(outside.OwnedMenuPopups is [{ Outline: { Polygon: not null }, InputEnabled: true, Bounds.X: > width }] &&
                Find("Native help") is { Role: UiAccessibilityRole.Tooltip, Offscreen: false, Bounds.X: > width },
                "A tooltip with a caret entirely outside the owner keeps its shape and accessibility bounds");

        var button = Find("Help action")!.Value.Bounds;
        var pointer = new UiVector2(button.X + button.Width * .5f, button.Y + button.Height * .5f);
        using (Frame(idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true })) { }
        using (Frame(idle with { MousePosition = pointer, LeftMouseReleased = true })) { }
        check(pointer.X > width && selected == 1 && state.IsVisible,
            "An action outside the owner receives the normal tooltip pointer input");
        state.Dismiss();
        using (var closed = Frame())
            check(closed.OwnedMenuPopups.Length == 0 && Find("Native help") is null,
                "Closing an outside tooltip with reduced motion removes both the surface and its accessibility node");

        state.Show();
        UiOwnedMenuPopup initial;
        using (var first = Frame(reduced: false)) initial = first.OwnedMenuPopups.Single();
        using (var delayed = Frame(reduced: false, delta: .4f))
            check(delayed.OwnedMenuPopups is [{ Opacity: 0 }] && delayed.OwnedMenuPopups[0].Bounds == initial.Bounds,
                "The outside tooltip waits for initial presentation without advancing its entry animation");
        initial.Presentation!.Submitted = true;
        using (var open = Frame(reduced: false, delta: .3f))
            check(open.OwnedMenuPopups is [{ Opacity: > 0 }] && open.OwnedMenuPopups[0].Bounds == initial.Bounds,
                "The outside tooltip begins its entry animation after presentation and keeps one window extent");
        state.Dismiss();
        using (var closing = Frame(reduced: false))
            check(closing.OwnedMenuPopups is [{ InputEnabled: false }] && Find("Native help") is null,
                "The outside tooltip exit keeps only the painted surface and releases all input and accessibility");
        using (var ended = Frame(reduced: false, delta: .4f))
            check(ended.OwnedMenuPopups.Length == 0, "The outside tooltip exit retires its native surface");

        state.Show();
        using (Frame()) { }
        successor.Show();
        using (var switched = Frame())
            check(switched.OwnedMenuPopups.Length == 0 && !state.IsVisible && Find("Native help") is null && Find("Inside help") is not null,
                "A later tooltip in the same group removes an already captured native tooltip in that frame");
    }

    private static void VerifyMaterialAnchorPositions(Action<bool, string> check)
    {
        var centered = new UiRect(90, 85, 30, 26);
        var topLeft = new UiRect(13, 22, 30, 26);
        var bottomRight = new UiRect(185, 153, 30, 26);
        var size = new UiVector2(50, 34);
        var viewport = new UiRect(10, 20, 200, 160);
        foreach (var rtl in new[] { false, true })
        {
            var left = rtl ? UiPopupPosition.After : UiPopupPosition.Before;
            var right = rtl ? UiPopupPosition.Before : UiPopupPosition.After;
            void Verify(Material3TooltipAnchorPosition side, UiRect anchor, UiVector2 popupSize,
                UiVector2 expected, UiPopupPosition direction)
            {
                var provider = MaterialTooltipPlacement.Resolve(null, side)!;
                var options = new UiPopupPositioning { RightToLeft = rtl, Gap = 6, ArrowHeight = 12 };
                var result = UiPopupPlacement.ArrangeProvided(anchor, popupSize, viewport, options, provider);
                var centeredCaret = direction is UiPopupPosition.Above or UiPopupPosition.Below
                    || result.Arrow?.Tip.Y == result.Bounds.Y + result.Bounds.Height * .5f;
                check(new UiVector2(result.Bounds.X, result.Bounds.Y) == expected && result.Position == direction && centeredCaret,
                    $"Material placement resolves {side} to {expected} and {direction}, with side caret centered (RTL={rtl}, anchor={anchor}, size={popupSize}, actual={result})");
            }
            Verify(Material3TooltipAnchorPosition.Above, centered, size, new(80, 45), UiPopupPosition.Above);
            Verify(Material3TooltipAnchorPosition.Below, centered, size, new(80, 117), UiPopupPosition.Below);
            Verify(Material3TooltipAnchorPosition.Left, centered, size, new(34, 81), left);
            Verify(Material3TooltipAnchorPosition.Right, centered, size, new(126, 81), right);
            Verify(Material3TooltipAnchorPosition.Start, centered, size, new(rtl ? 126 : 34, 81), UiPopupPosition.Before);
            Verify(Material3TooltipAnchorPosition.End, centered, size, new(rtl ? 34 : 126, 81), UiPopupPosition.After);
            Verify(Material3TooltipAnchorPosition.Above, topLeft, size, new(10, 54), UiPopupPosition.Below);
            Verify(Material3TooltipAnchorPosition.Below, bottomRight, size, new(160, 113), UiPopupPosition.Above);
            Verify(Material3TooltipAnchorPosition.Left, topLeft, size, new(49, 20), right);
            Verify(Material3TooltipAnchorPosition.Right, bottomRight, size, new(129, 146), left);
            Verify(Material3TooltipAnchorPosition.Start, centered, new(270, 186), new(10, 20), left);
        }
    }
}
