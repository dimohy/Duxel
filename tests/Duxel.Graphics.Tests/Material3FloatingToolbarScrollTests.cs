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
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var flow = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            current.Render(ui);
        }
        void Frame(UiInputState? input = null, float delta = .016f, bool reduce = true)
            => fixture.Capture(Draw, input ?? idle, deltaTime: delta, prefersReducedMotion: reduce);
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
    }
}
