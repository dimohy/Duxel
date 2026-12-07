using Duxel.Core;

internal static class WidgetMotionTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetAccessibilityTree(tree);
        var requests = 0;
        context.SetRequestFrameCallback(() => requests++);
        var active = new UiState<bool>(false);
        var activations = 0;
        var child = Fluent.Button("moving button", () => activations++);
        child.Size = new(80, 30);
        using var moving = Dux.Animate(child, active, new(X: 100, Y: 20, Scale: 2, RotationDegrees: 90, Opacity: .4f),
            transition: new(.5, UiAnimationEasing.Linear));
        var natural = default(UiVector2);
        var screen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.SetCursorScreenPos(new(50, 70));
            natural = moving.MeasureConstrained(ui, new());
            moving.Render(ui);
        });
        (UiAccessibilityNode Node, float Alpha, bool HasScene) Frame(float delta = .01f,
            UiInputState? input = null, bool reducedMotion = false)
        {
            context.NewFrame(new(delta, new(400, 280), new(1, 1)) { PrefersReducedMotion = reducedMotion },
                input ?? Pointer(new(-100, -100)), new(0, 0, 400, 280), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
            var commands = data.DrawLists.Where(list => list.Scene3D?.WidgetTransform is not null)
                .SelectMany(list => list.Commands).Where(command => command.ElementCount > 0).ToArray();
            return (tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == "moving button").Node,
                commands.Length == 0 ? 1 : commands[0].Opacity, commands.Length != 0);
        }

        var original = Frame();
        check(original.Node.Bounds == new UiRect(50, 70, 80, 30) && !original.HasScene
            && context.State.NextScheduledFrameTimeSeconds is null, "settled identity motion uses the regular rendering path");
        var priorRequests = requests;
        active.Value = true;
        check(requests > priorRequests, "changing observed state wakes an idle host");
        var start = Frame();
        check(start.Node.Bounds == original.Node.Bounds && context.State.NextScheduledFrameTimeSeconds.HasValue,
            "motion starts at the displayed pose and schedules a finite deadline");
        var mid = Frame(.25f);
        check(mid.HasScene && MathF.Abs(mid.Alpha - .7f) < .001f && natural == new UiVector2(80, 30)
            && mid.Node.Bounds.X > original.Node.Bounds.X && mid.Node.Id == original.Node.Id,
            "move, scale, rotation and opacity compose halfway without changing layout or accessibility identity");
        active.Value = false;
        var reversed = Frame(0);
        check(reversed.Node.Bounds == mid.Node.Bounds && reversed.Alpha == mid.Alpha,
            "reversing at the same sample time preserves the displayed pose");
        var settled = Frame(.5f);
        check(settled.Node.Bounds == original.Node.Bounds && !settled.HasScene
            && context.State.NextScheduledFrameTimeSeconds is null, "reverse motion settles without additional frames");
        active.Value = true;
        var reduced = Frame(reducedMotion: true);
        check(reduced.Node.Bounds == new UiRect(160, 25, 60, 160) && MathF.Abs(reduced.Alpha - .4f) < .001f
            && context.State.NextScheduledFrameTimeSeconds is null, "host reduced motion applies the complete target immediately");
        Frame(input: Pointer(new(90, 85), down: true, pressed: true), reducedMotion: true);
        Frame(input: Pointer(new(90, 85), released: true), reducedMotion: true);
        Frame(input: Pointer(new(190, 110), down: true, pressed: true), reducedMotion: true);
        Frame(input: Pointer(new(190, 110), released: true), reducedMotion: true);
        check(activations == 1, "translated and rotated child activates at the painted position only");

        using var clipped = Dux.Animate(Fluent.Button("clipped button", () => activations++), active,
            new(RotationDegrees: 90), from: null, transition: new(0), clipToBounds: true);
        // Fix the outer slot so the clipped control has known coordinates independent of translated labels.
        var clippedScreen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.SetCursorScreenPos(new(50, 140));
            clipped.Render(ui);
        });
        UiAccessibilityNode ClippedFrame(UiInputState input)
        {
            context.NewFrame(new(.016f, new(400, 280), new(1, 1)), input, new(0, 0, 400, 280), UiTextSettings.Default);
            context.Render(clippedScreen);
            using var data = context.GetDrawData();
            return tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == "clipped button").Node;
        }
        active.Value = false;
        var slot = ClippedFrame(Pointer(new(-100, -100))).Bounds;
        active.Value = true;
        var clippedNode = ClippedFrame(Pointer(new(-100, -100)));
        var center = new UiVector2(slot.X + slot.Width / 2, slot.Y + slot.Height / 2);
        var wing = new UiVector2(center.X, slot.Y - (slot.Width - slot.Height) / 4);
        ClippedFrame(Pointer(wing, down: true, pressed: true));
        ClippedFrame(Pointer(wing, released: true));
        check(wing.Y < slot.Y && activations == 1 && clippedNode.Bounds.Y == slot.Y,
            "clipped animation rejects the part of a rotated button outside its original slot");
        ClippedFrame(Pointer(center, down: true, pressed: true));
        ClippedFrame(Pointer(center, released: true));
        check(activations == 2, "clipped animation preserves hits in the visible rotated button");
    }

    private static UiInputState Pointer(UiVector2 point, bool down = false, bool pressed = false, bool released = false) =>
        new(point, down, false, pressed, released, false, false, 0, 0, [], [], default, default);

    private sealed class Screen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
