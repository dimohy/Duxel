using Duxel.Core;
using Duxel.Material3;

internal static class Material3FloatingToolbarScrollTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(640, 440));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var expanded = new UiState<bool>(true);
        var touchExploration = new UiState<bool>(false);
        var invoked = 0;
        var rtl = false;
        var reader = false;
        UiWidget Button(string label) => Material.IconButton(label, Material3Symbol.Check, () => invoked++);
        static UiWidget Content(float height = 760) => Dux.SizedBox(Material.Text("Scrollable document"), height: height);
        UiWidget CreateThreshold(bool reverseLayout = false, float height = 760, bool reduce = true) => Material.ScrollableFloatingToolbar(
            Material.HorizontalFloatingToolbar("Threshold toolbar", [Button("Primary action")], expanded.Binding,
                new(Leading: [Button("Optional action")])), Content(height), new(Height: 180, ReverseLayout: reverseLayout,
                CollapseScrollDistance: 40, ExpandScrollDistance: 24, ReducedMotion: reduce, AllowMouseContentDrag: true));
        UiWidget CreateExit(Material3FloatingToolbarExitDirection direction, bool reduced = true) => Material.ScrollableFloatingToolbar(
            Material.HorizontalFloatingToolbar("Exit toolbar", [Button("Persistent action"), Button("Next action")], expanded.Binding,
                new(TouchExploration: touchExploration.Binding)), Content(), new(Height: 180, ExpandCollapse: false,
                ExitDirection: direction, ReducedMotion: reduced, AllowMouseContentDrag: true));
        using var threshold = CreateThreshold();
        using var reversed = CreateThreshold(reverseLayout: true);
        using var stationary = CreateThreshold(height: 100);
        using var animated = CreateThreshold(reduce: false);
        using var bottom = CreateExit(Material3FloatingToolbarExitDirection.Bottom);
        using var top = CreateExit(Material3FloatingToolbarExitDirection.Top, reduced: false);
        using var start = CreateExit(Material3FloatingToolbarExitDirection.Start);
        using var end = CreateExit(Material3FloatingToolbarExitDirection.End);
        UiWidget current = threshold;
        Action? beforeToolbar = null;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var flow = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            beforeToolbar?.Invoke();
            current.Render(ui);
        }
        void Frame(UiInputState? input = null, float delta = .016f, bool reduce = true)
            => fixture.Capture(Draw, input ?? idle, deltaTime: delta, prefersReducedMotion: reduce, screenReaderEnabled: reader);
        void Wheel(float delta, bool reduce = true)
        {
            Frame(idle with { MousePosition = new(36, 50), MouseWheel = delta }, reduce: reduce);
            Frame(reduce: reduce);
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.SingleOrDefault(x => x.Node.Name == name && !x.Node.Offscreen);
        UiRect Bounds(string name) => Find(name).Node.Bounds;
        bool Visible(string name) => Find(name).Node.Name is not null;
        float Offset() => tree.CaptureSnapshot().Elements.SingleOrDefault(e => e.Node.Scroll is not null).Node.Scroll?.Offset.Y ?? 0;

        Frame();
        var initial = Bounds("Threshold toolbar");
        check(initial.Height > 0 && 12 + 180 - (initial.Y + initial.Height) == 16,
            "The default floating toolbar inset is 16 DIP from the host edge");
        Wheel(-.20f);
        check(expanded.Value && Offset() is > 0 and < 40 && Visible("Optional action"),
            "Floating toolbar waits for the collapse threshold while the scroll view consumes the wheel input");
        Wheel(-.70f);
        check(!expanded.Value && Offset() >= 40 && !Visible("Optional action") && Visible("Primary action") &&
            initial.Width > Bounds("Threshold toolbar").Width,
            "Crossing the consumed collapse threshold retracts only side actions");
        Wheel(.12f);
        check(!expanded.Value, "A brief reverse scroll does not reopen the floating toolbar");
        Wheel(.65f);
        check(expanded.Value && Visible("Optional action"), "Crossing the separate expand threshold restores the same side actions");

        current = animated;
        Frame(reduce: false);
        var full = Bounds("Threshold toolbar").Width;
        Wheel(-1, reduce: false);
        Frame(delta: .045f, reduce: false);
        var moving = Bounds("Threshold toolbar").Width;
        Frame(delta: .6f, reduce: false);
        Frame(reduce: false);
        check(moving > Bounds("Threshold toolbar").Width && moving < full && Visible("Primary action") && !Visible("Optional action"),
            "A partially clipped side group remains naturally measured during animated collapse inside a scroll viewport");
        expanded.Value = true;
        current = stationary;
        Frame();
        Wheel(-2);
        check(expanded.Value && Offset() == 0 && Visible("Optional action"), "Unconsumed movement cannot collapse a floating toolbar");
        current = reversed;
        expanded.Value = false;
        Frame();
        Wheel(-1);
        check(expanded.Value && Visible("Optional action"), "Reversed layout flips the expansion threshold direction");
        Wheel(1);
        check(!expanded.Value && !Visible("Optional action"), "Reversed layout also flips the collapse threshold direction");

        expanded.Value = true;
        current = bottom;
        Frame();
        var target = Bounds("Exit toolbar");
        Wheel(-.24f);
        check(Bounds("Exit toolbar").Y > target.Y && Visible("Persistent action") && Offset() > 0,
            "The exit-always toolbar immediately moves down by consumed scroll while its body still scrolls");
        check(!Find("Persistent action").Node.Focusable,
            "A displaced standalone toolbar retains its visible actions but removes them from keyboard focus");
        Wheel(-2);
        check(!Visible("Exit toolbar") && !Visible("Persistent action"), "The fully exited toolbar is removed from hit testing and accessibility");
        Wheel(2);
        check(Bounds("Exit toolbar").Y == target.Y && Visible("Persistent action"),
            "Scrolling back returns the complete overlay to the same position");

        var action = Bounds("Persistent action");
        var startDrag = new UiVector2(action.X + action.Width * .5f, action.Y + action.Height * .5f);
        Frame(idle with { MousePosition = startDrag, LeftMousePressed = true, LeftMouseDown = true });
        Frame(idle with { MousePosition = startDrag with { Y = startDrag.Y + 60 }, LeftMouseDown = true });
        Frame(idle with { MousePosition = startDrag with { Y = startDrag.Y + 60 }, LeftMouseReleased = true });
        Frame();
        check(!Visible("Exit toolbar") && invoked == 0,
            "Dragging the toolbar toward its exit edge dismisses it without activating the pressed action");
        touchExploration.Value = true;
        Frame();
        var accessible = Bounds("Exit toolbar");
        Wheel(-2);
        check(accessible == target && Bounds("Exit toolbar") == target && Visible("Persistent action"),
            "Touch exploration disables whole-toolbar exit and restores access to its controls");
        touchExploration.Value = false;

        current = top;
        Frame(reduce: false);
        var topAnchor = Bounds("Exit toolbar");
        Wheel(-.25f, reduce: false);
        check(Bounds("Exit toolbar").Y < topAnchor.Y && Offset() > 0, "Top exit slides in the opposite physical direction");
        Frame(delta: .12f, reduce: false);
        Frame(delta: .5f, reduce: false);
        Frame(delta: .5f, reduce: false);
        check(Bounds("Exit toolbar").Y == topAnchor.Y && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "A small wheel burst snaps the toolbar back when scrolling stops and releases its frame request");

        foreach (var (widget, rightToLeft, sign) in new[]
        {
            (start, false, -1), (end, false, 1), (start, true, 1), (end, true, -1)
        })
        {
            current = widget;
            rtl = rightToLeft;
            Frame();
            var edge = Bounds("Exit toolbar").X;
            Wheel(-.25f);
            check(MathF.Sign(Bounds("Exit toolbar").X - edge) == sign,
                $"Logical toolbar exit follows reading direction (start={ReferenceEquals(widget, start)}, RTL={rightToLeft})");
            Wheel(.25f);
        }

        foreach (var vertical in new[] { false, true })
        {
            rtl = false;
            expanded.Value = false;
            var saved = new Material3FloatingToolbarState(-260, -8, -32);
            var toolbarOptions = new Material3FloatingToolbarOptions(Leading: [Button("Host extra action")]);
            using var hosted = Material.ScrollableFloatingToolbar(
                vertical
                    ? Material.VerticalFloatingToolbar("Host toolbar", [Button("Host primary action")], expanded.Binding, toolbarOptions)
                    : Material.HorizontalFloatingToolbar("Host toolbar", [Button("Host primary action")], expanded.Binding, toolbarOptions),
                Content(), new(Height: 180, ExitDirection: Material3FloatingToolbarExitDirection.Bottom, ReducedMotion: true) { State = saved });
            current = hosted;
            Frame();
            var targetY = Bounds("Host toolbar").Y - 8;
            check(saved.Offset == -8 && saved.OffsetLimit < -8 && saved.ContentOffset == -32 &&
                !Find("Host primary action").Node.Focusable && !Visible("Host extra action"),
                $"The restored position remains distinct from the latest exit limit and disables focus (vertical={vertical})");
            saved.Offset = 50;
            Frame();
            check(saved.Offset == 0 && Bounds("Host toolbar").Y == targetY && Find("Host primary action").Node.Focusable,
                $"Setting a positive offset clamps to the resting toolbar and restores keyboard focusability (vertical={vertical})");
            Wheel(-2);
            var consumed = saved.ContentOffset;
            check(saved.Offset == saved.OffsetLimit && consumed < -32 && !Visible("Host toolbar"),
                $"The whole toolbar exits and publishes measured consumption (vertical={vertical})");
            reader = true;
            Frame();
            check(Visible("Host primary action") && Visible("Host extra action") && Find("Host primary action").Node.Focusable &&
                !expanded.Value && saved.Offset < 0 && saved.ContentOffset == consumed,
                $"Host screen reader restores and expands the toolbar without changing its saved request (vertical={vertical})");
            Wheel(-2);
            check(Visible("Host extra action") && saved.ContentOffset == consumed,
                $"Host screen reader suspends both automatic behaviors while content scrolls (vertical={vertical})");
            reader = false;
            Frame();
            check(!Visible("Host toolbar") && saved.Offset == saved.OffsetLimit,
                $"Clearing the host screen reader restores the saved hidden position (vertical={vertical})");
            saved.Offset = 0;
            Frame();
            check(Visible("Host primary action") && !Visible("Host extra action"),
                $"Bringing back the toolbar uses the caller's original collapsed binding (vertical={vertical})");
        }

        var behavior = new Material3FloatingToolbarScrollBehavior();
        var state = new Material3FloatingToolbarState();
        var options = new Material3FloatingToolbarScrollOptions(Height: 156, ReducedMotion: true,
            ExitDirection: Material3FloatingToolbarExitDirection.Bottom) { State = state };
        UiWidget Connect() => Material.ConnectFloatingToolbar(
            Material.VerticalFloatingToolbar("Independent toolbar", [Button("Independent action")], expanded.Binding,
                new(Leading: [Button("Independent optional action")])),
            Dux.SizedBox(), behavior, options);
        expanded.Value = true;
        using var driver = new UiScrollView(Content(), new(Height: 120)) { NestedScrollConnection = behavior };
        using var unrelated = Dux.ScrollView(Content(), new(Height: 120));
        var overlay = Connect();
        using (var layout = Dux.Column(new UiFlexOptions(Spacing: 0), driver, overlay, unrelated))
        {
            current = layout;
            Frame();
            check(Visible("Independent optional action") && state.Offset == 0,
                "A connected toolbar can be laid out next to the scroll view that drives it");

            Frame(idle with { MousePosition = new(36, 335), MouseWheel = -2 });
            Frame();
            check(unrelated.Offset.Y > 0 && driver.Offset.Y == 0 && state.ContentOffset == 0 && Visible("Independent optional action"),
                "Wheeling the neighboring unconnected scroll view leaves the toolbar alone");

            Frame(idle with { MousePosition = new(36, 60), MouseWheel = -2 });
            Frame();
            check(driver.Offset.Y > 0 && !expanded.Value && state.Offset == state.OffsetLimit &&
                state.ContentOffset == -driver.Offset.Y && !Visible("Independent toolbar"),
                "The caller's own scroll view drives both the expansion binding and the toolbar exit");
            Frame(idle with { MousePosition = new(36, 60), MouseWheel = 2 });
            Frame();
            check(driver.Offset.Y == 0 && state.Offset == 0 && Visible("Independent optional action"),
                "Returning the caller's scroll view to its beginning restores the toolbar and its optional action");

            reader = true;
            Frame(idle with { MousePosition = new(36, 60), MouseWheel = -2 });
            check(driver.Offset.Y > 0 && state.ContentOffset == 0 && state.Offset == 0 && expanded.Value,
                "A viewport that renders before the toolbar uses the current frame's screen reader setting");
            driver.Offset = default;
            reader = false;
            Frame();

            using var otherToolbar = Button("Other toolbar");
            using var otherContent = Dux.SizedBox();
            var duplicateRejected = false;
            try
            {
                using var duplicate = Material.ConnectFloatingToolbar(otherToolbar, otherContent, behavior);
            }
            catch (InvalidOperationException) { duplicateRejected = true; }
            check(duplicateRejected, "A scroll behavior rejects simultaneous attachments to different toolbars");
        }

        var route = (IUiNestedScrollConnection)behavior;
        route.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Wheel, 72, 0);
        using var replacement = Connect();
        current = replacement;
        Frame();
        check(state.Offset == 0 && state.ContentOffset == 0 && Visible("Independent toolbar"),
            "Reattaching a disposed toolbar's behavior ignores input delivered while detached");

        foreach (var (direction, rightToLeft, horizontal, outward) in new[]
        {
            (Material3FloatingToolbarExitDirection.Top, false, false, -1),
            (Material3FloatingToolbarExitDirection.Bottom, false, false, 1),
            (Material3FloatingToolbarExitDirection.Start, false, true, -1),
            (Material3FloatingToolbarExitDirection.End, false, true, 1),
            (Material3FloatingToolbarExitDirection.Start, true, true, 1),
            (Material3FloatingToolbarExitDirection.End, true, true, -1)
        })
        {
            rtl = rightToLeft;
            var position = new Material3FloatingToolbarState();
            var releaseVelocity = 0f;
            var animation = new Material3AppBarAnimation(Material3AppBarMotion.FlingOnly,
                Fling: new() { CreateTimeline = speed => { releaseVelocity = speed; return new(.08, time => Math.Sign(speed) * 160 * time); } });
            using var kinetic = Material.ScrollableFloatingToolbar(
                Material.HorizontalFloatingToolbar("Kinetic toolbar", [Button("Kinetic action")]), Content(),
                new(Height: 180, ExitDirection: direction, Animation: animation) { State = position });
            current = kinetic;
            Frame(reduce: false);
            var hit = Bounds("Kinetic action");
            var origin = new UiVector2(hit.X + hit.Width / 2, hit.Y + hit.Height / 2);
            var endPoint = horizontal ? origin with { X = origin.X + 24 * outward } : origin with { Y = origin.Y + 24 * outward };
            Frame(idle with { MousePosition = origin, LeftMousePressed = true, LeftMouseDown = true }, reduce: false);
            Frame(idle with { MousePosition = endPoint, LeftMouseDown = true }, reduce: false);
            check(position.Offset == -24, $"Drag follows the outward edge ({direction}, RTL={rightToLeft})");
            Frame(idle with { MousePosition = endPoint, LeftMouseReleased = true }, reduce: false);
            check(MathF.Sign(releaseVelocity) == -outward,
                $"Release follows AndroidX's raw axis velocity ({direction}, RTL={rightToLeft}, hidden velocity {releaseVelocity})");
            Frame(delta: .025f, reduce: false);
            Frame(delta: .025f, reduce: false);
            check(MathF.Sign(-position.Offset - 24) == -outward,
                $"The release decay moves along the signed axis ({direction}, RTL={rightToLeft}, offset {position.Offset})");
        }

        rtl = false;
        var settlingPosition = new Material3FloatingToolbarState();
        var settlingBehavior = new Material3FloatingToolbarScrollBehavior();
        var settlingRoute = (IUiNestedScrollConnection)settlingBehavior;
        var recordedVelocity = 0f;
        var settlingAnimation = new Material3AppBarAnimation(
            Fling: new() { CreateTimeline = speed => { recordedVelocity = speed; return new(.08, time => Math.Sign(speed) * 280 * time); } },
            Snap: new(Material3AppBarSnap.Tween, DurationSeconds: .05f));
        using var settling = Material.ConnectFloatingToolbar(
            Material.VerticalFloatingToolbar("Settling toolbar", [Button("Settling action")]),
            Content(), settlingBehavior, new(Height: 180, ExitDirection: Material3FloatingToolbarExitDirection.Bottom,
                Animation: settlingAnimation) { State = settlingPosition });
        current = settling;
        Frame(reduce: false);
        var limit = settlingPosition.OffsetLimit;
        void FinishSettle(bool reduce)
        {
            for (var step = 0; step < 10; step++)
                Frame(delta: .025f, reduce: reduce);
        }

        foreach (var speed in new[] { -750f, 750f })
        {
            settlingPosition.Offset = limit / 2 + 2 * Math.Sign(speed);
            Frame(reduce: false);
            var offered = settlingRoute.OnPostFling(UiScrollAxis.Vertical, 0, speed);
            FinishSettle(reduce: false);
            check(offered == speed && recordedVelocity == speed && settlingPosition.Offset == (speed > 0 ? limit : 0),
                $"Nested release snaps from the position reached after its decay ({speed:+0;-0}, offset {settlingPosition.Offset})");
        }

        settlingPosition.Offset = limit / 2;
        Frame(reduce: false);
        var reducedOffer = double.NaN;
        beforeToolbar = () => reducedOffer = settlingRoute.OnPostFling(UiScrollAxis.Vertical, 0, 500);
        try { Frame(); }
        finally { beforeToolbar = null; }
        check(recordedVelocity == 750 && reducedOffer == 0 && settlingPosition.Offset == limit,
            "A viewport that releases first honors the current reduced-motion setting and snaps a halfway tie to hidden");
        settlingPosition.ContentOffset = -100;
        var endpointVelocity = settlingRoute.OnPostFling(UiScrollAxis.Vertical, 0, -500);
        check(endpointVelocity == 0 && settlingPosition.ContentOffset == 0 && settlingPosition.Offset == limit,
            "A reverse nested release at an endpoint clears accumulated scroll without moving the toolbar");
    }
}
