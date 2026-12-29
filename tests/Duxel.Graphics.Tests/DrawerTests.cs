using Duxel.Core;

internal static class DrawerTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var typedInline = Fluent.InlineDrawer(new UiDrawerHeader("Inline"), new UiDrawerBody(Fluent.Body1("Body"), Scroll : false),
            options : new(Extent : 260));
        using var typedOverlay = Fluent.OverlayDrawer(new UiDrawerHeader("Overlay"), new UiDrawerBody(Fluent.Body1("Body")),
            options : new(Type : UiDrawerType.Inline, ScrollBody : false));
        check(!typedInline.Options.ScrollBody && typedOverlay.Options.ScrollBody
            && typedInline.Actions.IsEmpty && typedOverlay.Actions.IsEmpty,
            "Drawer body selects its initial scrolling explicitly and the footer is optional");
        check(typedInline.Options.Type == UiDrawerType.Inline && typedInline.Options.Extent == 260
            && typedOverlay.Options.Type == UiDrawerType.Overlay && typedOverlay.Options.Modal,
            "Drawer factories fix the host and preserve the remaining options");
        check(RejectsHostChange(typedInline, UiDrawerType.Overlay) && RejectsHostChange(typedOverlay, UiDrawerType.Inline),
            "fixed drawers reject host changes through the shared base API");
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        VerifyFractionalSurfaceHeight(context, check);
        VerifyHighDpiOverlay(check);
        VerifySwipeWhileOpening(context, check);
        var memo = new UiState<string>("Retained text");
        var saved = 0;
        var outside = 0;
        var refreshed = 0;
        var refresh = Fluent.Button("Refresh", () => refreshed++);
        using var drawer = Fluent.Drawer(new UiDrawerHeader("Details", refresh), new UiDrawerBody(Dux.Column(new(Spacing : 8, MainAxisSize : UiMainAxisSize.Min),
            [Fluent.Input("Memo", memo, 4096, 220), .. Enumerable.Range(0, 60).Select(i => Fluent.Body1("Content " + i)).ToArray()])),
            new UiDrawerFooter([Fluent.Button("Save", () => saved++), Fluent.Button("Cancel")]), new(MotionEnabled : false));
        using var trigger = Fluent.Button("Open drawer", drawer.Show);
        using var background = Fluent.Button("Outside", () => outside++);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var renderDrawer = true;
        var titleBarInset = 0f;
        var direction = UiFlowDirection.Inherit;
        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(1f / 60, new(640, 640), new(1, 1)), input ?? idle, new(0, 0, 640, 640), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.SetViewportTopInset(titleBarInset);
                ui.EnableRootViewportContentLayout(contentPadding : 0);
                trigger.Render(ui);
                ui.SetCursorScreenPos(new(400, 40));
                background.Render(ui);
                ui.SetCursorScreenPos(new(0, 100));
                using var provider = ui.BeginFluentProvider(null, direction : direction);
                if (renderDrawer) drawer.Render(ui);
            }));
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name && element.Node.Role == role);
        bool SurfaceExists() => tree.CaptureSnapshot().Elements.Any(element => element.Node.Name == "Details" && element.Node.Role is UiAccessibilityRole.Dialog or UiAccessibilityRole.Group);
        void Click(string name, UiAccessibilityRole role)
        {
            var rect = Find(name, role).Node.Bounds;
            var point = new UiVector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        }
        void Key(UiKey key) => Frame(idle with { KeyEvents = [new(key, true, default)] });
        Frame();
        check(!drawer.IsOpen && !SurfaceExists(), "Drawer starts closed without publishing an accessibility surface");
        Click("Open drawer", UiAccessibilityRole.Button);
        Frame();
        var surface = Find("Details", UiAccessibilityRole.Dialog).Node;
        check(drawer.IsOpen && surface.Bounds == new UiRect(0, 0, 320, 640), "Drawer small start overlay occupies the viewport edge at its standard extent");
        check(tree.CaptureSnapshot().Elements.Count(element => element.Node.Name == "Details" && element.Node.Role == UiAccessibilityRole.Label) == 1,
            "Shared surface header exposes its title exactly once");
        check(Find("Close", UiAccessibilityRole.Button).Node.Focused, "Drawer overlay focuses its visible close control on opening");
        Click("Outside", UiAccessibilityRole.Button);
        check(outside == 0 && !drawer.IsOpen, "Drawer modal light-dismiss blocks background activation and closes after a matching backdrop click");
        Click("Open drawer", UiAccessibilityRole.Button);
        Frame();
        var title = Find("Details", UiAccessibilityRole.Label).Node.Bounds;
        var refreshBounds = Find("Refresh", UiAccessibilityRole.Button).Node.Bounds;
        var save = Find("Save", UiAccessibilityRole.Button).Node.Bounds;
        Click("Memo", UiAccessibilityRole.Edit);
        var scrollNode = tree.CaptureSnapshot().Elements.First(element =>
            element.Node.Scroll is { VerticallyScrollable: true } && element.Node.Bounds.Y > title.Y).Node;
        var scrollInfo = scrollNode.Scroll!.Value;
        var viewport = scrollNode.Bounds;
        var gripHeight = MathF.Max(16, scrollInfo.Viewport.Y * scrollInfo.Viewport.Y / scrollInfo.Content.Y);
        var thumb = new UiVector2(viewport.X + (viewport.Width + scrollInfo.Viewport.X) / 2, viewport.Y + gripHeight / 2);
        Frame(idle with { MousePosition = thumb, LeftMouseDown = true, LeftMousePressed = true });
        var acquiredThumb = context.State.PreciseScrollbarDrag.HasValue;
        var dragTo = thumb with { Y = thumb.Y + 48 };
        Frame(idle with { MousePosition = dragTo, LeftMouseDown = true });
        Frame(idle with { MousePosition = dragTo, LeftMouseReleased = true });
        check(drawer.Body.Content.Offset.Y > 0 && drawer.Viewport.Offset.Y == 0,
            $"Drawer body can drag its vertical thumb while a text field was focused : acquired={acquiredThumb}, point={thumb}, bounds={viewport}, offset={drawer.Body.Content.Offset.Y}, focus={context.State.ActiveId}");
        drawer.Body.Content.Offset = default;
        Frame();
        Frame(idle with { MousePosition = new(viewport.X + 10, viewport.Y + 10), MouseWheel = -8 });
        Frame();
        check(drawer.Body.Content.Offset.Y > 0 && drawer.Viewport.Offset.Y == 0
            && Find("Details", UiAccessibilityRole.Label).Node.Bounds == title && Find("Save", UiAccessibilityRole.Button).Node.Bounds == save,
            "Drawer scrolls its body while retaining fixed title and footer slots");
        check(ReferenceEquals(drawer.HeaderActions, refresh) && refreshBounds.Y >= title.Y + title.Height
            && refreshBounds.Y + refreshBounds.Height < viewport.Y && Find("Refresh", UiAccessibilityRole.Button).Node.Bounds == refreshBounds,
            "Drawer owns the header action and keeps it above the scrolling body");
        Click("Refresh", UiAccessibilityRole.Button);
        check(refreshed == 1 && saved == 0 && drawer.IsOpen, "Drawer header action is reachable without invoking the footer or closing the panel");
        Click("Save", UiAccessibilityRole.Button);
        check(saved == 1 && drawer.IsOpen, "Drawer footer action remains operable without implicit dismissal");
        Click("Close", UiAccessibilityRole.Button);
        Frame();
        check(!drawer.IsOpen && context.State.FocusedId == Find("Open drawer", UiAccessibilityRole.Button).Node.Id,
            "Drawer close restores its invoking control focus");
        check(memo.Value == "Retained text", "Drawer close preserves its owned input model");
        titleBarInset = 48;
        drawer.Options = drawer.Options with { Position = UiDrawerPosition.End };
        drawer.Show();
        Frame();
        check(Find("Details", UiAccessibilityRole.Dialog).Node.Bounds is { X: 320, Y: 48, Height: 592 }
            && Find("Close", UiAccessibilityRole.Button).Node.Bounds.Y >= 48,
            "Drawer and its Close button start below a reserved title bar");
        Click("Close", UiAccessibilityRole.Button);
        check(!drawer.IsOpen, "Drawer closes through its own button below the title bar");
        titleBarInset = 0;
        foreach (var position in Enum.GetValues<UiDrawerPosition>())
        {
            drawer.Options = drawer.Options with { Position = position };
            drawer.Show();
            Frame();
            Frame();
            var bounds = Find("Details", UiAccessibilityRole.Dialog).Node.Bounds;
            check(position switch
            {
                UiDrawerPosition.Start => bounds == new UiRect(0, 0, 320, 640),
                UiDrawerPosition.End => bounds == new UiRect(320, 0, 320, 640),
                _ => bounds == new UiRect(0, 320, 640, 320)
            }, "Drawer resolves actual start/end/bottom surface geometry : " + position);
            drawer.Close();
            Frame();
        }
        drawer.Options = drawer.Options with { Position = UiDrawerPosition.Start, RightToLeft = true };
        drawer.Show();
        Frame();
        check(Find("Details", UiAccessibilityRole.Dialog).Node.Bounds.X == 320, "Drawer RTL reverses logical start placement");
        drawer.Close();
        Frame();
        direction = UiFlowDirection.RightToLeft;
        drawer.Options = drawer.Options with { RightToLeft = false };
        drawer.Show();
        Frame();
        var inheritedStart = Find("Details", UiAccessibilityRole.Dialog).Node.Bounds;
        check(inheritedStart.X == 320
            && Find("Close", UiAccessibilityRole.Button).Node.Bounds.X < inheritedStart.X + inheritedStart.Width / 2
            && Find("Save", UiAccessibilityRole.Button).Node.Bounds.X > inheritedStart.X + inheritedStart.Width / 2,
            "Drawer inherits RTL for its start edge, close control, and footer actions");
        drawer.Options = drawer.Options with { Position = UiDrawerPosition.End };
        Frame();
        check(Find("Details", UiAccessibilityRole.Dialog).Node.Bounds.X == 0, "Drawer inherits RTL for its end edge");
        drawer.Close();
        Frame();
        direction = UiFlowDirection.Inherit;
        drawer.Options = drawer.Options with { Type = UiDrawerType.Inline, Position = UiDrawerPosition.Start, InlineCrossExtent = 400, Separator = true };
        drawer.Show();
        Frame();
        check(Find("Details", UiAccessibilityRole.Group).Node.Bounds == new UiRect(0, 100, 320, 400),
            "Drawer inline surface consumes its assigned layout space without becoming a dialog");
        Click("Outside", UiAccessibilityRole.Button);
        check(outside == 1 && drawer.IsOpen, "Drawer inline surface permits independent background interaction");
        drawer.Close();
        Frame();
        drawer.Options = drawer.Options with { Type = UiDrawerType.Overlay, Modal = false };
        drawer.Show();
        Frame();
        Click("Outside", UiAccessibilityRole.Button);
        check(outside == 2 && !drawer.IsOpen && context.State.FocusedId == Find("Outside", UiAccessibilityRole.Button).Node.Id,
            "Drawer nonmodal light-dismiss preserves the background action and its new focus");
        drawer.Options = drawer.Options with { Modal = true, LightDismiss = false };
        drawer.Show();
        Frame();
        Click("Outside", UiAccessibilityRole.Button);
        check(drawer.IsOpen && outside == 2, "Drawer modal light-dismiss option preserves background isolation");
        Key(UiKey.Escape);
        check(!drawer.IsOpen, "Drawer focused Escape dismisses its overlay");
        drawer.Show();
        Frame();
        renderDrawer = false;
        Frame();
        check(!drawer.IsOpen && !SurfaceExists(), "Drawer owner removal retires its overlay and accessibility subtree");
        RunInlineLayout(check);
        RunCompactLayout(check);
        RunHeaderNavigation(check);
    }

    private static void RunHeaderNavigation(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var visits = 0;
        var back = Fluent.Button("Back", () => visits++);
        using var drawer = Fluent.OverlayDrawer(new UiDrawerHeader("Title", Fluent.Button("Refresh")) { Navigation = back },
            new UiDrawerBody(Fluent.Body1("Body")), options : new(MotionEnabled : false));
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)), input ?? idle,
                new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(new Screen(ui => drawer.Render(ui)));
            using var draw = context.GetDrawData();
        }
        UiAccessibilityNode Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(element => element.Node.Name == name && element.Node.Role == role).Node;

        drawer.Show();
        Frame();
        var panel = Find("Title", UiAccessibilityRole.Dialog).Bounds;
        var nav = Find("Drawer navigation", UiAccessibilityRole.Navigation);
        var title = Find("Title", UiAccessibilityRole.Label).Bounds;
        var backNode = Find("Back", UiAccessibilityRole.Button);
        var close = Find("Close", UiAccessibilityRole.Button).Bounds;
        var refresh = Find("Refresh", UiAccessibilityRole.Button).Bounds;
        check(ReferenceEquals(drawer.HeaderNavigation, back) && backNode.ParentId == nav.Id,
            "Drawer owns the navigation widget and parents its input under a navigation landmark");
        check(nav.Bounds.X == panel.X + 9 && nav.Bounds.Y == panel.Y + 17 && nav.Bounds.Width == panel.Width - 18,
            "Fluent Drawer navigation extends 16 horizontally and 8 upwards into the regular padding");
        check(title.X == panel.X + 25 && title.Y == nav.Bounds.Y + nav.Bounds.Height && close.Y == title.Y && refresh.Y > title.Y,
            "Drawer preserves the title alignment and separates navigation, close and regular actions");
        var point = new UiVector2(backNode.Bounds.X + 8, backNode.Bounds.Y + 8);
        Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        check(visits == 1 && drawer.IsOpen, "Drawer navigation buttons activate in their retained layout slot");
        drawer.Options = drawer.Options with { RightToLeft = true };
        Frame();
        var rtlPanel = Find("Title", UiAccessibilityRole.Dialog).Bounds;
        var rtlNav = Find("Drawer navigation", UiAccessibilityRole.Navigation).Bounds;
        check(rtlNav.X == rtlPanel.X + 9 && rtlNav.Width == nav.Bounds.Width
            && Find("Close", UiAccessibilityRole.Button).Bounds.X == rtlPanel.X + 25,
            "Drawer navigation keeps symmetric horizontal outsets in right-to-left layout");
    }

    private static void RunCompactLayout(Action<bool, string> check)
    {
        foreach (var (height, sticky, scrollTogether) in new[] { (359, true, true), (360, true, false), (360, false, true) })
        {
            const int width = 240;
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            ControlFontFixture.Configure(context);
            var applied = 0;
            var apply = Fluent.Button("Apply", () => applied++);
            apply.Size = new(140, 32);
            var cancel = Fluent.Button("Cancel");
            cancel.Size = new(140, 32);
            using var drawer = Fluent.OverlayDrawer("Compact panel",
                Dux.Column(new(MainAxisSize : UiMainAxisSize.Min),
                    Enumerable.Range(0, 60).Select(i => Fluent.Body1("Row " + i)).ToArray()),
                [apply, cancel], new(StickyHeaderFooter : sticky, MotionEnabled : false));
            var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
            void Frame(UiInputState? input = null)
            {
                context.NewFrame(new(1f / 60, new(width, height), new(1, 1)), input ?? idle,
                    new(0, 0, width, height), UiTextSettings.Default);
                context.Render(new Screen(ui => drawer.Render(ui)));
                using var draw = context.GetDrawData();
            }
            UiAccessibilityNode Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
                .Single(element => element.Node.Name == name && element.Node.Role == role).Node;

            drawer.Show();
            Frame();
            var title = Find("Compact panel", UiAccessibilityRole.Label).Bounds;
            var tag = $"240x{height}, sticky={sticky}";
            check(Find("Compact panel", UiAccessibilityRole.Dialog).Bounds == new UiRect(0, 0, width, height),
                "compact Drawer clamps the small preset to its fixed host : " + tag);
            check(drawer.Body.Actions.IsStacked, "compact Drawer stacks footer actions that cannot fit in one row : " + tag);
            check(scrollTogether
                    ? drawer.Viewport.VerticalScrollRange > 0 && drawer.Body.Content.Scroll.VerticalScrollRange == 0
                    : drawer.Viewport.VerticalScrollRange == 0 && drawer.Body.Content.Scroll.VerticalScrollRange > 0,
                "compact Drawer selects the correct scrolling surface : " + tag);
            Frame(idle with { MousePosition = new(60, 130), MouseWheel = -4 });
            Frame();
            var moved = Find("Compact panel", UiAccessibilityRole.Label);
            check(scrollTogether
                    ? drawer.Viewport.Offset.Y > 0 && drawer.Body.Content.Offset.Y == 0 && moved.Offscreen
                    : drawer.Viewport.Offset.Y == 0 && drawer.Body.Content.Offset.Y > 0 && !moved.Offscreen && moved.Bounds == title,
                "wheel input moves the header only when the whole compact Drawer scrolls : " + tag);

            if (scrollTogether)
                drawer.Viewport.Offset = new(0, drawer.Viewport.VerticalScrollRange);
            Frame();
            var first = Find("Apply", UiAccessibilityRole.Button).Bounds;
            var second = Find("Cancel", UiAccessibilityRole.Button).Bounds;
            check(first.Width > 0 && first.X == second.X && first.Y >= 0 && first.Y + first.Height <= second.Y
                    && second.Y + second.Height <= height,
                "both stacked footer actions are visible and ordered at the end of scrolling : " + tag);
            var point = new UiVector2(first.X + first.Width / 2, first.Y + first.Height / 2);
            Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
            check(applied == 1 && drawer.IsOpen, "the visible compact footer accepts pointer activation : " + tag);
        }
    }

    private static void RunInlineLayout(Action<bool, string> check)
    {
        foreach (var position in Enum.GetValues<UiDrawerPosition>())
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            ControlFontFixture.Configure(context);
            var open = new UiState<bool>(false);
            var inline = Fluent.InlineDrawer("Inline motion", Fluent.Body1("Unscaled content"),
                options : new(Position : position, Extent : 200, InlineCrossExtent : 200));
            inline.Open = open.Binding;
            var marker = Fluent.Button("After inline");
            using var root = position == UiDrawerPosition.Bottom
                ? (UiWidget)Dux.Column(new(Spacing : 0, MainAxisSize : UiMainAxisSize.Min), inline, marker)
                : Dux.Row(new(Spacing : 0, MainAxisSize : UiMainAxisSize.Min), inline, marker);
            UiImmediateContext? uiContext = null;
            var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
            void Frame()
            {
                context.NewFrame(new(1f / 60, new(800, 600), new(1, 1)), idle, new(0, 0, 800, 600), UiTextSettings.Default);
                context.Render(new Screen(ui => { uiContext = ui; ui.EnableRootViewportContentLayout(contentPadding : 0); root.Render(ui); }));
                using var draw = context.GetDrawData();
            }
            float Marker()
            {
                var bounds = tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == "After inline" && element.Node.Role == UiAccessibilityRole.Button).Node.Bounds;
                return position == UiDrawerPosition.Bottom ? bounds.Y : bounds.X;
            }
            Frame();
            check(Marker() == 0, "inline closed allocation leaves no sibling gap : " + position);
            open.Value = true;
            Frame();
            context.State.AdvanceTime(.12f);
            Frame();
            check(Marker() is > 0 and < 200, "inline motion reflows the actual sibling through an intermediate extent : " + position);
            var before = inline.Input.InlineMotion.Sample(true, true, context.State.TimeSeconds);
            var deadline = context.State.NextScheduledFrameTimeSeconds;
            inline.Measure(uiContext!, new(800, 600));
            check(inline.IsOpen && open.Value && before == inline.Input.InlineMotion.Sample(true, true, context.State.TimeSeconds)
                && deadline == context.State.NextScheduledFrameTimeSeconds,
                "inline pure measurement does not retarget or schedule its timeline : " + position);
            context.State.AdvanceTime(.3f);
            Frame();
            check(Marker() == 200, "inline settled allocation reserves its exact declared extent : " + position);
            open.Value = false;
            Frame();
            context.State.AdvanceTime(.12f);
            Frame();
            check(!inline.IsOpen && Marker() is > 0 and < 200
                && !tree.CaptureSnapshot().Elements.Any(element => element.Node.Name == "Inline motion" && element.Node.Role == UiAccessibilityRole.Group),
                "inline close releases layout gradually without retaining interactive content : " + position);
            open.Value = true;
            Frame();
            check(inline.IsOpen && Marker() is > 0 and < 200, "inline reversal preserves its intermediate sibling placement : " + position);
            context.State.AdvanceTime(.3f);
            Frame();
            inline.Options = inline.Options with { MotionEnabled = false };
            open.Value = false;
            Frame();
            check(!inline.IsOpen && Marker() == 0, "inline motion-disabled close immediately releases its allocation : " + position);
        }
    }
    private static bool RejectsHostChange(UiDrawer<UiFluentDrawerPresentation> drawer, UiDrawerType type)
    {
        try
        {
            drawer.Options = drawer.Options with { Type = type };
            return false;
        }
        catch (ArgumentException exception) when (exception.ParamName == "value")
        {
            return true;
        }
    }

    private static void VerifyHighDpiOverlay(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        context.SetContentScale(2);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        using var drawer = Fluent.OverlayDrawer(new UiDrawerHeader("Bottom"), new UiDrawerBody(Fluent.Body1("Body")),
            options: new(Position: UiDrawerPosition.Bottom, Size: UiDrawerSize.Medium, MotionEnabled: false));
        drawer.Show();
        context.NewFrame(new(1f / 60, new(1440, 900), new(2, 2)),
            new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default),
            new(0, 0, 1440, 900), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            drawer.Render(ui);
        }));
        using var frame = context.GetDrawData();
        check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == "Bottom" && e.Node.Role == UiAccessibilityRole.Dialog
                && e.Node.Bounds.Width == 1440 && e.Node.Bounds.Height == 592),
            "A 2x bottom drawer retains its full logical width and medium height");
        check(frame.TextureUpdates.Any(t => t.IsColorImage && t.Width > 1440 && (long)t.Width * t.Height <= 4_194_304),
            "A high-DPI drawer fits its shadow within the preparation budget");
    }

    private static void VerifyFractionalSurfaceHeight(UiContext context, Action<bool, string> check)
    {
        using var body = new UiSurfaceBody<FractionalSurfacePresentation>("Fractional drawer",
            new ScrollViewTests.Probe(new(270, 2000)), [new ScrollViewTests.Probe(new(70, 26.415094f))], static () => { });
        var input = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        context.NewFrame(new(1f / 60, new(1024, 900), new(1, 1)), input, new(0, 0, 1024, 900), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            var constraints = new UiBoxConstraints(270, 270, 0, float.PositiveInfinity);
            body.Configure(false, false, false, "Close", 850, fillHeight : true);
            check(body.MeasureConstrained(ui, constraints).Y == 850,
                "a drawer that fills its viewport reports the exact height even when chrome sizes are fractional");
            body.Configure(false, false, false, "Close", 40, fillHeight : true);
            check(body.MeasureConstrained(ui, constraints).Y > 40,
                "a drawer still reports overflow when its header, footer and gaps exceed the height limit");
        }));
        using var draw = context.GetDrawData();
    }

    /// <summary>A finger that rests on a drawer while the drawer slides in has not moved. The swipe that follows scrolls the body.</summary>
    private static void VerifySwipeWhileOpening(UiContext context, Action<bool, string> check)
    {
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var direction in new[] { UiFlowDirection.LeftToRight, UiFlowDirection.RightToLeft })
        {
            foreach (int resting in new[] { 0, 1, 4, 30 })
            {
                using var drawer = Fluent.Drawer(new UiDrawerHeader("Swiped"), new UiDrawerBody(Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                    [.. Enumerable.Range(0, 80).Select(i => Fluent.Body1("Content " + i))])), options: new(Extent: 400));
                void Frame(UiInputState? input = null)
                {
                    context.NewFrame(new(1f / 60, new(400, 640), new(1, 1)), input ?? idle, new(0, 0, 400, 640), UiTextSettings.Default);
                    context.Render(new Screen(ui =>
                    {
                        using var provider = ui.BeginFluentProvider(null, direction: direction);
                        drawer.Render(ui);
                    }));
                    using var draw = context.GetDrawData();
                }
                void Touch(float y, bool pressed = false, bool released = false) => Frame(idle with
                {
                    MousePosition = new(200, y),
                    IsTouchContact = true,
                    LeftMousePressed = pressed,
                    LeftMouseDown = !released,
                    LeftMouseReleased = released
                });

                Frame();
                drawer.Show();
                Frame();
                for (int i = 0; i < 4; i++) Frame();
                Touch(500, pressed: true);
                for (int i = 0; i < resting; i++) Touch(500);
                for (int y = 480; y >= 400; y -= 20) Touch(y);
                float offset = drawer.Body.Content.Scroll.Offset.Y;
                check(offset == 100, $"a finger held for {resting} frames while the drawer slides in ({direction}) scrolls by its own movement, {offset}");
                Touch(400, released: true);
                drawer.Close();
                for (int i = 0; i < 40; i++) Frame();
            }
        }
    }

    private readonly struct FractionalSurfacePresentation : IUiSurfacePresentation
    {
        public static UiDialogMetrics Metrics => UiFluentDrawerPresentation.Metrics;
        public static UiVector2 MeasureTitle(UiControlContext context, string title) => new(20, 24.619719f);
        public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;
        public static void PaintTitle(UiControlContext context, string title, UiColor? color) { }
        public static UiBoxShadowOptions Shadow(UiControlContext context) => default;
        public static UiColor Background(UiControlContext context) => default;
        public static UiColor Foreground(UiControlContext context) => default;
        public static UiColor Backdrop(UiControlContext context) => default;
        public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction) { }
    }
    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
