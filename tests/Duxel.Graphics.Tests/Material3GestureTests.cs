using Duxel.Core;
using Duxel.Material3;

internal static class Material3GestureTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var state = new UiState<Material3SwipeToDismissValue>(Material3SwipeToDismissValue.Settled);
        var progress = new UiState<float>(0);
        var dismissals = new List<Material3SwipeToDismissValue>();
        var presses = 0;
        using var swipe = Dux.SizedBox(Material.SwipeToDismissBox(Material.Button("Card action", () => presses++),
            Material.Text("Dismissed"), state.Binding, "Dismiss card", dismissals.Add, reducedMotion: true,
            displacementFraction: progress.Binding), width: 300, height: 80);
        UiWidget active = swipe;
        var rtl = false;
        var time = 0d;
        void Frame(UiVector2? point = null, bool down = false, bool press = false, bool release = false,
            float elapsed = 1f / 60, UiKeyEvent[]? keys = null, float wheel = 0, bool touch = false)
        {
            time += elapsed;
            var input = new UiInputState(point ?? new(-100, -100), down, false, press, release, false, false,
                wheel, 0, keys ?? [], [], default, default) { EventTimeSeconds = time, IsTouchContact = touch };
            context.NewFrame(new(elapsed, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                active.Render(ui);
            }));
            using var data = context.GetDrawData();
        }

        UiAccessibilityElement Find(string name, UiAccessibilityRole? role = null)
        {
            UiAccessibilityElement? Visit(string? id)
            {
                while (id is not null && tree.TryGet(id, out var item))
                {
                    if (item.Node.Name == name && (role is null || item.Node.Role == role))
                        return item;
                    if (Visit(item.FirstChild) is { } child)
                        return child;
                    id = item.Next;
                }
                return null;
            }
            return Visit(tree.Root.First) ?? throw new InvalidOperationException($"Missing accessible element '{name}'.");
        }

        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        void Drag(UiVector2 start, UiVector2 stop, float pause = .2f)
        {
            Frame(start, down: true, press: true);
            Frame(stop, down: true, elapsed: .17f);
            Frame(stop, down: true, elapsed: pause);
            Frame(stop, release: true);
        }

        Frame();
        var card = Center(Find("Card action").Node.Bounds);
        Frame(card, down: true, press: true);
        Frame(card, release: true);
        check(presses == 1, "A click on the swipe card still invokes its child button");
        Frame(card, down: true, press: true);
        var shortEnd = card with { X = card.X + 21 };
        Frame(shortEnd, down: true, elapsed: .2f);
        Frame(shortEnd, down: true, elapsed: .2f);
        check(progress.Value > 0 && state.Value == Material3SwipeToDismissValue.Settled,
            "A swipe over a click-only child exposes the background and a signed live displacement");
        Frame(shortEnd, release: true);
        check(progress.Value == 0 && presses == 1 && dismissals.Count == 0,
            "A short swipe returns to the origin and cancels the child's pending click");

        Drag(card, card with { X = card.X + 85 });
        check(state.Value == Material3SwipeToDismissValue.Settled && progress.Value == 0 && dismissals.Count == 0,
            "A stationary release selects the closest anchor even past the directed threshold");
        Drag(card, card with { X = card.X + 165 });
        Frame();
        check(dismissals.SequenceEqual([Material3SwipeToDismissValue.StartToEnd]) && progress.Value == 1 && presses == 1,
            "Releasing at rest on the nearer side selects StartToEnd and reports the settled anchor once");
        state.Value = Material3SwipeToDismissValue.Settled;
        Frame();
        check(progress.Value == 0, "Resetting the bound state restores the foreground");
        Drag(card, card with { X = card.X - 165 });
        check(dismissals.Count == 2 && dismissals[^1] == Material3SwipeToDismissValue.EndToStart && progress.Value == -1,
            "Swiping in the opposite direction uses the EndToStart anchor");

        state.Value = Material3SwipeToDismissValue.Settled;
        rtl = true;
        Frame();
        Drag(card, card with { X = card.X - 165 });
        check(dismissals[^1] == Material3SwipeToDismissValue.StartToEnd,
            "The swipe directions follow right-to-left reading order");
        rtl = false;

        state.Value = Material3SwipeToDismissValue.Settled;
        using var restricted = Dux.SizedBox(Material.SwipeToDismissBox(Material.Text("Swipe content"), Material.Text("Background"),
            state.Binding, "One-way swipe", enableStartToEnd: false, reducedMotion: true), width: 300, height: 80);
        active = restricted;
        Frame();
        var area = Center(Find("One-way swipe").Node.Bounds);
        Drag(area, area with { X = area.X + 115 });
        check(state.Value == Material3SwipeToDismissValue.Settled, "A disabled direction cannot claim a swipe");
        Frame(area, down: true, press: true);
        Frame(area, release: true);
        Frame(keys: [new(UiKey.LeftArrow, true, KeyModifiers.None)]);
        check(state.Value == Material3SwipeToDismissValue.EndToStart, "A focused swipe surface accepts the allowed arrow key");
        Frame(keys: [new(UiKey.Escape, true, KeyModifiers.None)]);
        check(state.Value == Material3SwipeToDismissValue.Settled, "Escape restores a keyboard-dismissed surface");

        var slider = new UiState<float>(.4f);
        using var protectedSwipe = Dux.SizedBox(Material.SwipeToDismissBox(Material.Slider("Adjust", slider.Binding, 0, 1),
            Material.Text("Background"), state.Binding, "Swipe with slider", reducedMotion: true), width: 320, height: 80);
        active = protectedSwipe;
        Frame();
        var sliderBounds = Find("Adjust", UiAccessibilityRole.Slider).Node.Bounds;
        var start = Center(sliderBounds);
        Drag(start, start with { X = start.X + 95 });
        check(state.Value == Material3SwipeToDismissValue.Settled && slider.Value > .5f,
            $"A slider retains its own drag capture inside a dismissible surface (dismissal={state.Value}, slider={slider.Value:F3})");

        var animatedCalls = 0;
        var animatedProgress = new UiState<float>(0);
        var settled = new UiState<Material3SwipeToDismissValue>(Material3SwipeToDismissValue.Settled);
        using var animated = Dux.SizedBox(Material.SwipeToDismissBox(Material.Text("Swipe item"), Material.Text("Background"),
            state.Binding, "Animated swipe", _ => animatedCalls++, displacementFraction: animatedProgress.Binding,
            settledValue: settled.Binding), width: 300, height: 80);
        active = animated;
        Frame();
        area = Center(Find("Animated swipe").Node.Bounds);
        Frame(area, down: true, press: true);
        Frame(area with { X = area.X + 28 }, down: true, elapsed: .03f);
        Frame(area with { X = area.X + 31 }, release: true, elapsed: .01f);
        check(state.Value == Material3SwipeToDismissValue.StartToEnd && settled.Value == Material3SwipeToDismissValue.Settled && animatedCalls == 0,
            "A fast short swipe commits the anchor but waits for the animation before notifying");
        Frame(elapsed: .15f);
        var expectedHalf = (31 + (300 - 31) * .77556f) / 300;
        check(MathF.Abs(animatedProgress.Value - expectedHalf) < .002f && animatedCalls == 0,
            $"A dismissal samples the AndroidX 300 ms tween at 150 ms (fraction={animatedProgress.Value:F4})");
        Frame(elapsed: .15f);
        Frame();
        check(animatedCalls == 1 && settled.Value == Material3SwipeToDismissValue.StartToEnd,
            "Completing the swipe transition publishes the settled anchor and invokes its callback exactly once");
        state.Value = Material3SwipeToDismissValue.Settled;
        Frame();
        Frame(elapsed: .3f);
        Frame(area, down: true, press: true);
        Frame(area with { X = area.X + 100 }, down: true);
        Frame(area with { X = area.X + 100 });
        check(state.Value == Material3SwipeToDismissValue.Settled && animatedCalls == 1,
            "Losing capture cancels a swipe instead of dismissing the card");
        Frame(elapsed: .35f);

        Frame(area, down: true, press: true);
        Frame(area with { X = area.X + 95 }, down: true, elapsed: .2f);
        Frame(area with { X = area.X + 110 }, down: true, elapsed: .2f);
        Frame(area with { X = area.X + 104 }, release: true, elapsed: .016f);
        Frame(elapsed: .35f);
        check(state.Value == Material3SwipeToDismissValue.Settled && animatedCalls == 1 && animatedProgress.Value == 0,
            "A fast reversal toward the central anchor restores the card despite crossing the outward threshold");

        Frame(area, down: true, press: true);
        Frame(area with { X = area.X + 85 }, down: true, elapsed: .95f);
        Frame(area with { X = area.X + 86 }, release: true, elapsed: .02f);
        check(state.Value == Material3SwipeToDismissValue.StartToEnd && settled.Value == Material3SwipeToDismissValue.Settled,
            "A slow outward release beyond the positional threshold targets dismissal");
        Frame(elapsed: .06f);
        Frame(area, down: true, press: true);
        var caught = animatedProgress.Value;
        Frame(area, down: true, elapsed: .32f);
        check(caught > 0 && caught < 1 && animatedProgress.Value == caught && state.Value == Material3SwipeToDismissValue.Settled &&
            settled.Value == Material3SwipeToDismissValue.Settled && animatedCalls == 1,
            "Pressing an in-flight card catches it without firing a dismissal");
        var retreat = area with { X = area.X - 80 };
        Frame(retreat, down: true, elapsed: .035f);
        Frame(retreat, release: true, elapsed: .016f);
        Frame(elapsed: .35f);
        check(animatedProgress.Value == 0 && animatedCalls == 1,
            "A caught card can be dragged back to its original anchor");

        var requestedThresholdWidth = 0f;
        var commands = new Material3SwipeToDismissBoxState(Material3SwipeToDismissValue.Settled,
            positionalThreshold: width => { requestedThresholdWidth = width; return width * .4f; });
        var commandDismissals = new List<Material3SwipeToDismissValue>();
        using var controlled = Dux.SizedBox(Material.SwipeToDismissBox(Material.Text("Command content"), Material.Text("Command background"),
            commands, "Swipe commands", () => commandDismissals.Add(commands.DismissDirection), enableEndToStart: false,
            dismissActionLabel: "Dismiss suggestion", restoreActionLabel: "Restore suggestion"), width: 300, height: 80);
        active = controlled;
        Frame();
        check(commands.RequireOffset() == 0 && commands.Progress == 1
            && Find("Swipe commands").Node.DismissLabel == "Dismiss suggestion",
            "The state exposes the laid-out center and the swipe group exposes a named dismiss action");
        var request = commands.DismissAsync(Material3SwipeToDismissValue.StartToEnd);
        Frame();
        Frame(elapsed: .15f);
        check(!request.IsCompleted && commands.CurrentValue == Material3SwipeToDismissValue.StartToEnd &&
            commands.TargetValue == Material3SwipeToDismissValue.StartToEnd && commands.SettledValue == Material3SwipeToDismissValue.Settled &&
            commands.Progress is > .7f and < .85f && commands.IsAnimationRunning && commandDismissals.Count == 0,
            "The animated command separates current, target and settled anchors until the card reaches the edge");
        Frame(elapsed: .16f);
        check(request.IsCompletedSuccessfully && commands.RequireOffset() == 300 &&
            commandDismissals.SequenceEqual([Material3SwipeToDismissValue.StartToEnd]) &&
            Find("Swipe commands").Node.DismissLabel == "Restore suggestion",
            "The dismiss task completes at the edge, reports the direction once and offers an accessible restore");
        var restore = commands.ResetAsync();
        Frame();
        Frame(elapsed: .31f);
        check(restore.IsCompletedSuccessfully && commands.RequireOffset() == 0 && commandDismissals.Count == 1,
            "The awaited reset restores the foreground without reporting another dismissal");

        using var cancel = new CancellationTokenSource();
        var interrupted = commands.DismissAsync(Material3SwipeToDismissValue.StartToEnd, cancel.Token);
        Frame();
        Frame(elapsed: .08f);
        var partial = commands.RequireOffset();
        cancel.Cancel();
        Frame(elapsed: .31f);
        check(interrupted.IsCanceled && partial > 0 && partial < 300 && commands.RequireOffset() == partial &&
            commands.SettledValue == Material3SwipeToDismissValue.Settled && commandDismissals.Count == 1,
            "Cancelling a command stops at the displayed offset without reporting dismissal");
        var superseded = commands.DismissAsync(Material3SwipeToDismissValue.StartToEnd);
        var snap = commands.SnapToAsync(Material3SwipeToDismissValue.Settled);
        Frame();
        check(superseded.IsCanceled && snap.IsCompletedSuccessfully && commands.RequireOffset() == 0,
            "A snap supersedes an older command and applies the new anchor on one frame");
        check(commands.DismissAsync(Material3SwipeToDismissValue.EndToStart).Exception?.InnerException is InvalidOperationException,
            "The state rejects a command targeting a disabled anchor");

        var accessibleSwipe = Find("Swipe commands");
        tree.RequestAction(accessibleSwipe.Node.Id, accessibleSwipe.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame();
        Frame(elapsed: .31f);
        accessibleSwipe = Find("Swipe commands");
        check(commands.SettledValue == Material3SwipeToDismissValue.StartToEnd && accessibleSwipe.Node.DismissLabel == "Restore suggestion",
            "The accessibility action dismisses to the enabled anchor");
        tree.RequestAction(accessibleSwipe.Node.Id, accessibleSwipe.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame();
        Frame(elapsed: .31f);
        check(commands.SettledValue == Material3SwipeToDismissValue.Settled && commands.RequireOffset() == 0,
            "The accessibility restore action returns to the center");

        area = Center(Find("Swipe commands").Node.Bounds);
        Frame(area, down: true, press: true);
        Frame(area with { X = area.X + 84 }, down: true, elapsed: .95f);
        Frame(area with { X = area.X + 85 }, release: true, elapsed: .02f);
        Frame(elapsed: .31f);
        check(requestedThresholdWidth == 300 && commands.SettledValue == Material3SwipeToDismissValue.Settled,
            "A width-dependent threshold receives the measured card width and controls a slow release");
        var gestureInterrupts = commands.DismissAsync(Material3SwipeToDismissValue.StartToEnd);
        Frame();
        Frame(elapsed: .06f);
        Frame(area, down: true, press: true);
        check(gestureInterrupts.IsCanceled && commands.SettledValue == Material3SwipeToDismissValue.Settled,
            "Grabbing a moving card cancels the pending programmatic dismissal");
        Frame(area, release: true);
        Frame(elapsed: .31f);
        var disposedCommand = commands.ResetAsync();
        controlled.Dispose();
        check(disposedCommand.IsCanceled, "Disposing the owning swipe widget cancels its pending command");

        var refreshing = new UiState<bool>(false);
        var distance = new UiState<float>(0);
        var requests = 0;
        var rows = Enumerable.Range(0, 10).Select(i => Dux.SizedBox(Material.Text($"Row {i}"), height: 44)).ToArray();
        var list = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 6, CrossAxisAlignment: UiCrossAxisAlignment.Stretch), rows));
        using var refresh = Material.PullToRefreshBox(list, refreshing.Binding, () => { requests++; refreshing.Value = true; },
            "Refresh history", height: 260, width: 300, reducedMotion: true, distanceFraction: distance.Binding);
        active = refresh;
        Frame();
        var top = new UiVector2(100, 35);
        list.Offset = new(0, 76);
        Frame();
        Frame(top, down: true, press: true);
        Frame(top with { Y = 75 }, down: true);
        Frame(top with { Y = 75 }, down: true);
        check(list.Offset.Y < 76 && list.Offset.Y > 0 && distance.Value == 0,
            "A downward drag first pans the scrolled child without starting refresh");
        Frame(top with { Y = 131 }, down: true);
        check(list.Offset.Y == 0 && distance.Value is > 0 and < 1,
            "Only the portion left after reaching the top begins the pull indicator");
        Frame(top with { Y = 60 }, down: true);
        check(distance.Value == 0 && list.Offset.Y > 0,
            "Reversing the pull retracts the indicator before scrolling into the content");
        Frame(top with { Y = 60 }, release: true);
        check(requests == 0, "A reversed pull leaves refresh untouched");

        list.Offset = default;
        Frame();
        Drag(top, top with { Y = 139 });
        check(requests == 0 && distance.Value == 0, "Releasing below 80 adjusted units hides the indicator");
        Drag(top, top with { Y = 216 });
        Frame();
        check(requests == 1 && refreshing.Value && distance.Value == 1 && Find("Refresh history").Node.Busy,
            "Releasing above the threshold requests one refresh, pins the indicator, and reports busy state");
        Drag(top, top with { Y = 236 });
        check(requests == 1 && distance.Value == 1, "A pull during refresh cannot queue another request");
        refreshing.Value = false;
        Frame();
        check(distance.Value == 0 && !Find("Refresh history").Node.Busy, "Completing refresh hides the indicator and clears busy state");
        Frame(top, down: true, press: true);
        Frame(top, release: true);
        Frame(keys: [new(UiKey.Enter, true, KeyModifiers.None)]);
        check(requests == 2, "Enter can refresh a keyboard-focused pull surface");

        refreshing.Value = false;
        list.Offset = default;
        Frame();
        Frame(top, wheel: -2);
        check(requests == 2 && list.Offset.Y > 0 && distance.Value == 0,
            "The wheel still scrolls the child and does not start a pull gesture");

        var nestedInner = Dux.ScrollView(Dux.SizedBox(Material.Text("Nested activity"), height: 240), new(Height: 110));
        var nestedOuter = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 0), nestedInner,
            Dux.SizedBox(Material.Text("Older activity"), height: 530)));
        using var nestedRefresh = Material.PullToRefreshBox(nestedOuter, refreshing.Binding,
            () => { requests++; refreshing.Value = true; }, "Nested refresh", height: 260, width: 300,
            distanceFraction: distance.Binding);
        active = nestedRefresh;
        nestedInner.Offset = new(0, 40);
        nestedOuter.Offset = new(0, 18);
        Frame();
        var pointer = new UiVector2(120, 44);
        Frame(pointer, down: true, press: true);
        Frame(pointer with { Y = 68 }, down: true);
        Frame(pointer with { Y = 68 }, down: true);
        check(nestedInner.Offset.Y == 16 && nestedOuter.Offset.Y == 18 && distance.Value == 0,
            "Pull-to-refresh gives a downward drag to the nested list before its enclosing list");
        Frame(pointer with { Y = 104 }, down: true);
        check(nestedInner.Offset.Y == 0 && nestedOuter.Offset.Y == 0 &&
            MathF.Abs(distance.Value - .0125f) < .0001f,
            "The indicator gets only the movement remaining after both lists return to their start");
        Frame(pointer with { Y = 94 }, down: true);
        check(distance.Value == 0 && nestedInner.Offset.Y == 8 && nestedOuter.Offset.Y == 0,
            "An upward reversal retracts the pull before handing movement back to the captured list");
        Frame(pointer with { Y = 94 }, down: true, elapsed: .2f);
        Frame(pointer with { Y = 94 }, release: true);
        check(requests == 2, "Reversing the nested pull never refreshes");

        nestedInner.Offset = new(0, nestedInner.VerticalScrollRange - 24);
        Frame();
        var flingEnd = pointer with { Y = pointer.Y - 18 };
        Frame(pointer, down: true, press: true);
        Frame(flingEnd, down: true, elapsed: .035f);
        Frame(flingEnd, release: true, elapsed: .01f);
        Frame(elapsed: .45f);
        Frame();
        check(nestedInner.Offset.Y == nestedInner.VerticalScrollRange && nestedOuter.Offset.Y > 20 && requests == 2,
            "The nested content fling reaches the outer list without triggering a refresh");

        nestedInner.Offset = new(0, 28);
        nestedOuter.Offset = default;
        Frame();
        var downwardEnd = pointer with { Y = pointer.Y + 14 };
        Frame(pointer, down: true, press: true);
        Frame(downwardEnd, down: true, elapsed: .03f);
        Frame(downwardEnd, release: true, elapsed: .01f);
        Frame(elapsed: .45f);
        Frame();
        check(nestedInner.Offset.Y == 0 && nestedOuter.Offset.Y == 0 && distance.Value == 0 && requests == 2,
            "Inertia reaching the start of nested content never starts a pull indicator");

        var customRefreshing = new UiState<bool>(false);
        var customDistance = new UiState<float>(0);
        var customRequests = 0;
        using var customViewport = new UiVerticalScrollViewport();
        using var customRefresh = Material.PullToRefreshBox(new CustomScroll(customViewport), customRefreshing.Binding,
            () => { customRequests++; customRefreshing.Value = true; }, "Custom refresh", contentHandlesScroll: true,
            height: 260, width: 300, reducedMotion: true, distanceFraction: customDistance.Binding);
        active = customRefresh;
        customViewport.Offset = 36;
        Frame();
        Frame(top, down: true, press: true, touch: true);
        Frame(top with { Y = top.Y + 24 }, down: true, touch: true);
        check(customViewport.Offset == 12 && customDistance.Value == 0 &&
            context.State.ActiveId?.EndsWith("##content-drag-v", StringComparison.Ordinal) == true,
            "The custom viewport owns the pointer and pans its own content before refresh");
        Frame(top with { Y = top.Y + 92 }, down: true, touch: true);
        check(customViewport.Offset == 0 && MathF.Abs(customDistance.Value - .35f) < .0001f,
            "The independently captured drag offers its unconsumed distance to refresh in the same frame");
        Frame(top with { Y = top.Y + 17 }, down: true, touch: true);
        check(customViewport.Offset == 19 && customDistance.Value == 0,
            "Reversing an independent drag retracts refresh before moving its content");
        Frame(top with { Y = top.Y + 17 }, release: true, touch: true);
        check(customRequests == 0, "A reversed independent pull cannot request refresh");

        customViewport.Offset = 0;
        Frame();
        Frame(top, down: true, press: true, touch: true);
        Frame(top with { Y = top.Y + 177 }, down: true, touch: true);
        Frame(top with { Y = top.Y + 177 }, down: true, elapsed: .25f, touch: true);
        Frame(top with { Y = top.Y + 177 }, release: true, touch: true);
        check(customRequests == 1 && customRefreshing.Value && customDistance.Value == 1,
            "Releasing an independent touch drag at rest triggers refresh exactly once");
        customRefreshing.Value = false;
        Frame();
        Frame(top, down: true, press: true);
        Frame(top with { Y = top.Y + 177 }, down: true);
        var beforeCancel = customDistance.Value;
        Frame(top with { Y = top.Y + 177 });
        check(beforeCancel > 1 && customDistance.Value == 0 && customRequests == 1,
            "Cancelling an independent mouse drag hides the indicator even after an overshoot");
        Frame(top, wheel: -1);
        check(customViewport.Offset > 0 && customDistance.Value == 0 && customRequests == 1,
            "Wheel input still scrolls independent content without starting refresh");

        var source = new RefreshItems();
        var largeList = Dux.VirtualList(source, 1_000_000_000, new(32) { AllowMouseContentDrag = true });
        CheckVirtualRefresh(largeList, () => largeList.Offset, value => largeList.Offset = value,
            () => largeList.RealizedCount, "virtual list", touch: true);
        var largeGrid = Dux.VirtualGrid(source, 1_000_000_000, 10, new(32, 108) { AllowMouseContentDrag = true });
        CheckVirtualRefresh(largeGrid, () => largeGrid.Offset.Y, value => largeGrid.Offset = new(18.25, value),
            () => largeGrid.RealizedCount, "virtual grid", touch: false, crossAxis: () => largeGrid.Offset.X);

        var nestedVirtual = Dux.VirtualList(source, 1_000, new(32, Height: 120));
        var virtualParent = Dux.ScrollView(Dux.Column(new UiFlexOptions(), nestedVirtual,
            Dux.SizedBox(Material.Text("Activity archive"), height: 460)));
        using var virtualFlingRefresh = Material.PullToRefreshBox(virtualParent, new UiState<bool>(false).Binding,
            () => { throw new InvalidOperationException("Content inertia started a refresh."); }, "Fling refresh",
            height: 260, width: 300);
        active = virtualFlingRefresh;
        const double listEnd = 32_000 - 120;
        nestedVirtual.Offset = listEnd - 20;
        Frame();
        Frame(top, down: true, press: true, touch: true);
        Frame(top with { Y = top.Y - 12 }, down: true, elapsed: .025f, touch: true);
        Frame(top with { Y = top.Y - 12 }, release: true, elapsed: .01f, touch: true);
        Frame();
        Frame(elapsed: .5f);
        check(nestedVirtual.Offset == listEnd && virtualParent.Offset.Y > 20 && nestedVirtual.RealizedCount <= 8,
            "The virtual list reaches its end and passes the same fling to the outer scroll after recycling rows");

        void CheckVirtualRefresh(UiWidget content, Func<double> offset, Action<double> seek, Func<int> realized,
            string name, bool touch, Func<double>? crossAxis = null)
        {
            var busy = new UiState<bool>(false);
            var fraction = new UiState<float>(0);
            var calls = 0;
            using var container = Material.PullToRefreshBox(content, busy.Binding, () => { calls++; busy.Value = true; },
                $"Refresh {name}", height: 260, width: 300, distanceFraction: fraction.Binding);
            active = container;
            const double start = 16_777_216.25;
            seek(start);
            Frame();
            var moved = top with { Y = top.Y + 12.5f };
            Frame(top, down: true, press: true, touch: touch);
            Frame(moved, down: true, touch: touch);
            check(offset() == start - 12.5 && realized() is > 0 and <= 40 && fraction.Value == 0 &&
                context.State.ActiveId?.EndsWith("##content-drag-v", StringComparison.Ordinal) == true &&
                (crossAxis is null || crossAxis() == 18.25),
                $"The {name} owns vertical panning at a fractional large offset and realizes only a bounded range");
            Frame(moved, down: true, elapsed: .2f, touch: touch);
            Frame(moved, release: true, touch: touch);

            seek(32);
            Frame();
            Frame(top, down: true, press: true, touch: touch);
            Frame(top with { Y = top.Y + 52 }, down: true, touch: touch);
            check(offset() == 0 && MathF.Abs(fraction.Value - .125f) < .0001f,
                $"The {name} passes its remaining downwards movement to refresh at the top");
            Frame(top with { Y = top.Y + 28 }, down: true, touch: touch);
            check(offset() == 4 && fraction.Value == 0, $"The {name} retracts refresh before using reversed movement");
            Frame(top with { Y = top.Y + 28 }, down: true, elapsed: .2f, touch: touch);
            Frame(top with { Y = top.Y + 28 }, release: true, touch: touch);

            seek(32);
            Frame();
            Frame(top, down: true, press: true, touch: touch);
            Frame(top with { Y = top.Y + 16 }, down: true, elapsed: .02f, touch: touch);
            Frame(top with { Y = top.Y + 16 }, release: true, elapsed: .01f, touch: touch);
            Frame();
            Frame(elapsed: .7f);
            check(offset() == 0 && fraction.Value == 0 && calls == 0,
                $"A fling to the start of the {name} stops without triggering refresh");

            Frame(top, down: true, press: true, touch: touch);
            Frame(top with { Y = top.Y + 188 }, down: true, touch: touch);
            Frame(top with { Y = top.Y + 188 }, down: true, elapsed: .25f, touch: touch);
            Frame(top with { Y = top.Y + 188 }, release: true, touch: touch);
            Frame(elapsed: .4f);
            check(calls == 1 && fraction.Value == 1 && busy.Value && offset() == 0,
                $"A stationary release past the threshold refreshes the {name} once");
        }

        var animatedRefresh = new UiState<bool>(false);
        var animatedDistance = new UiState<float>(0);
        var animatedRequests = 0;
        using var springRefresh = Material.PullToRefreshBox(Material.Text("Refresh content"), animatedRefresh.Binding,
            () => { animatedRequests++; animatedRefresh.Value = true; }, "Refresh motion",
            distanceFraction: animatedDistance.Binding);
        active = springRefresh;
        Frame();
        Frame(top, down: true, press: true);
        Frame(top with { Y = top.Y + 96 }, down: true);
        Frame(top with { Y = top.Y + 96 }, down: true);
        var progressBar = Find("Refresh motion", UiAccessibilityRole.ProgressBar).Node;
        check(MathF.Abs(animatedDistance.Value - .6f) < .0001f && progressBar.Range is { Minimum: 0, Maximum: 1 } range &&
            range.Value == animatedDistance.Value && !progressBar.Busy,
            "Pull-to-refresh exposes the actual determinate distance below the trigger");
        Frame(top with { Y = top.Y + 112 }, release: true);
        check(MathF.Abs(animatedDistance.Value - .7f) < .0001f && animatedRequests == 0,
            "The release frame starts the spring from the latest pointer position");
        Frame(elapsed: .05f);
        var omega = Math.Sqrt(1500);
        var expected = .7 * (1 + omega * .05) * Math.Exp(-omega * .05);
        check(Math.Abs(animatedDistance.Value - expected) < .003,
            $"The default refresh spring returns toward hidden at 50 ms (distance={animatedDistance.Value:F4})");
        Frame(top, down: true, press: true, elapsed: .008f);
        Frame(top with { Y = top.Y + 36 }, down: true, elapsed: .008f);
        Frame(top with { Y = top.Y + 36 }, down: true, elapsed: .008f);
        check(animatedDistance.Value < expected && animatedRequests == 0,
            "A new drag cannot pull the refresh indicator away from its active return spring");
        Frame(top with { Y = top.Y + 36 }, release: true);
        Frame(elapsed: .35f);
        check(animatedDistance.Value == 0 && tree.CaptureSnapshot().Elements.All(element =>
            element.Node.Role != UiAccessibilityRole.ProgressBar || element.Node.Name != "Refresh motion"),
            "A hidden refresh indicator is absent from the accessibility tree");
        Frame(top, down: true, press: true);
        Frame(top with { Y = top.Y + 160 }, down: true);
        Frame(top with { Y = top.Y + 160 }, release: true);
        Frame(elapsed: .35f);
        check(animatedDistance.Value == 0 && animatedRequests == 0, "Releasing at exactly the refresh threshold returns to hidden");
        Frame(top, down: true, press: true);
        Frame(top with { Y = top.Y + 240 }, down: true);
        Frame(top with { Y = top.Y + 240 }, release: true);
        progressBar = Find("Refresh motion", UiAccessibilityRole.ProgressBar).Node;
        check(Math.Abs(animatedDistance.Value - 1.4375f) < .0001f && animatedRequests == 1 &&
            progressBar.Busy && progressBar.Range is null,
            "A successful overshoot keeps its release position and exposes indeterminate busy progress");
        Frame(elapsed: .35f);
        check(animatedDistance.Value == 1, "The successful refresh spring settles at its threshold anchor");

        var shortThresholdBusy = new UiState<bool>(true);
        var shortThresholdDistance = new UiState<float>(0);
        var shortThresholdRequests = 0;
        using var shortThresholdRefresh = Material.PullToRefreshBox(Material.Text("Threshold content"), shortThresholdBusy.Binding,
            () => { shortThresholdRequests++; shortThresholdBusy.Value = true; }, "Custom trigger",
            width: 300, threshold: 40, distanceFraction: shortThresholdDistance.Binding);
        active = shortThresholdRefresh;
        Frame();
        var customTriggerSurface = Find("Custom trigger").Node.Bounds;
        var customTriggerIndicator = Find("Custom trigger", UiAccessibilityRole.ProgressBar).Node;
        check(shortThresholdDistance.Value == 1 && customTriggerIndicator.Busy &&
            customTriggerIndicator.Bounds.Y + customTriggerIndicator.Bounds.Height == customTriggerSurface.Y + 80,
            "An initially refreshing box starts at the 80-unit indicator anchor with a custom trigger");
        shortThresholdBusy.Value = false;
        Frame();
        Frame(elapsed: .35f);
        Drag(top, top with { Y = top.Y + 80 });
        Frame(elapsed: .35f);
        check(shortThresholdDistance.Value == 0 && shortThresholdRequests == 0,
            "A custom trigger still requires movement strictly beyond its threshold");
        Drag(top, top with { Y = top.Y + 110 });
        Frame(elapsed: .35f);
        check(shortThresholdDistance.Value == 1 && shortThresholdRequests == 1,
            "A pull beyond a 40-unit trigger refreshes even when it did not reach the default 80-unit trigger");

        state.Value = Material3SwipeToDismissValue.Settled;
        var tightDisplacement = new UiState<float>(0);
        using var tight = Dux.SizedBox(Material.SwipeToDismissBox(
            Material.Card("Tight card", Material.Text("This content needs more than forty pixels.")),
            Material.Card("Tight background", Material.Text("The background has its own natural height.")),
            state.Binding, "Short viewport", reducedMotion: true, displacementFraction: tightDisplacement.Binding), width: 280, height: 40);
        active = tight;
        Frame();
        check(Find("Short viewport").Node.Bounds.Height == 40 && tightDisplacement.Value == 0,
            "The foreground keeps its natural layout inside a short swipe viewport");
        state.Value = Material3SwipeToDismissValue.StartToEnd;
        Frame();
        check(Find("Short viewport").Node.Bounds.Height == 40 && tightDisplacement.Value == 1,
            "A natural-height background remains clipped after the foreground leaves a short viewport");

        var undoCalls = 0;
        var backdropState = new Material3SwipeToDismissBoxState();
        using var layered = Dux.SizedBox(Material.SwipeToDismissBox(
            Material.Text("Visible suggestion"), Material.Button("Undo suggestion", () => undoCalls++),
            backdropState, "Layered suggestion", reducedMotion: true), width: 240, height: 60);
        active = layered;
        Frame();
        area = Center(Find("Layered suggestion").Node.Bounds);
        Frame(area, down: true, press: true);
        Frame(area, release: true);
        check(undoCalls == 0 && tree.CaptureSnapshot().Elements.All(element => element.Node.Name != "Undo suggestion"),
            "The painted background does not take pointers or accessibility activation under the foreground");
        var reveal = backdropState.SnapToAsync(Material3SwipeToDismissValue.StartToEnd);
        Frame();
        var button = Find("Undo suggestion", UiAccessibilityRole.Button);
        var undo = Center(button.Node.Bounds);
        Frame(undo, down: true, press: true);
        Frame(undo, release: true);
        check(reveal.IsCompletedSuccessfully && undoCalls == 1 &&
            tree.CaptureSnapshot().Elements.All(element => element.Node.Name != "Visible suggestion"),
            "The revealed background can receive input once the foreground has cleared the viewport");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }

    private sealed class RefreshItems : IUiVirtualListSource, IUiVirtualGridSource
    {
        public string GetKey(int index) => GetKey(index, 0);
        public string GetKey(int row, int column) => FormattableString.Invariant($"{row}:{column}");
        public UiWidget Create(int index) => Create(index, 0);
        public UiWidget Create(int row, int column) => Material.Text(GetKey(row, column));
        public void Bind(UiWidget widget, int index) { }
        public void Bind(UiWidget widget, int row, int column) { }
    }

    private sealed class CustomScroll(UiVerticalScrollViewport viewport) : UiDragViewport("Custom scroll", [], horizontal: false)
    {
        protected override bool DragEnabled => false;
        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(new(300, 260));
        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft) { }
        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            using var scope = viewport.Begin(ui, bounds, 240, allowMouseContentDrag: true);
        }
    }
}
