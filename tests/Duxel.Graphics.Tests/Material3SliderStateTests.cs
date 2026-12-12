using Duxel.Core;
using Duxel.Material3;

internal static class Material3SliderStateTests
{
    internal static void Run(Action<bool, string> check)
    {
        var scalar = new Material3SliderState(.37f, steps: 3);
        check(scalar.Value == .37f && scalar.CoercedValueAsFraction == .37f,
            "A Material slider state preserves its initial value before a write");
        scalar.Value = .375f;
        check(scalar.Value == .25f, "The exact midpoint of two counted ticks snaps toward the lower tick");
        scalar.Value = 1.4f;
        check(scalar.Value == 1, "An automatically snapped state clamps writes at the upper endpoint");
        scalar.ShouldAutoSnap = false;
        scalar.Value = 1.4f;
        check(scalar.Value == 1.4f && scalar.CoercedValueAsFraction == 1, "A raw state write retains the value and clamps its displayed fraction");
        scalar.ShouldAutoSnap = true;
        check(scalar.Value == 1.4f, "Enabling auto-snap affects subsequent writes");
        var dense = new Material3SliderState(.1f, steps: int.MaxValue);
        dense.Value = .5f;
        check(dense.Value == .5f && dense.Steps == int.MaxValue,
            "Counted tick snapping handles a dense grid without allocating ticks");

        var range = new Material3RangeSliderState(.73f, .27f, steps: 3);
        check(range.Value == new UiSliderRange(.27f, .73f), "Range state orders unquantized initial endpoints");
        range.Lower = .9f;
        check(range.Value == new UiSliderRange(.73f, .73f), "A lower write cannot cross a non-grid upper endpoint after snapping");
        range = new Material3RangeSliderState(.27f, .73f, steps: 3);
        range.Upper = .1f;
        check(range.Value == new UiSliderRange(.27f, .27f), "An upper write cannot cross a non-grid lower endpoint after snapping");
        var notifications = 0;
        range.Changed += () => notifications++;
        range.Value = new(1.3f, -.3f);
        check(range.Value == new UiSliderRange(0, 1) && notifications == 1,
            "An atomic range write clamps and commits both endpoints with one notification");

        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var source = new UiInteractionSource();
        var completed = new List<(float Value, bool Dragging)>();
        using var slider = Material.Slider(scalar, "Counted ticks",
            appearance: new Material3SliderAppearance { InteractionSource = source },
            onValueChangeFinished: () => completed.Add((scalar.Value, scalar.IsDragging)));
        using var vertical = Material.VerticalSlider(scalar, "Vertical state");
        using var rangeSlider = Material.RangeSlider(range, "Owned bounds", lowerLabel: "Start", upperLabel: "End");
        UiWidget active = slider;
        scalar.Value = 0;
        Frame();
        var area = Find("Counted ticks").Node.Bounds;
        using (scalar.BeginDrag())
        {
            check(scalar.IsDragging, "A programmatic drag exposes its active state");
            scalar.DispatchRawDelta(area.Width * .0625f);
            check(scalar.Value == 0, "A sub-tick drag delta does not commit prematurely");
            scalar.DispatchRawDelta(area.Width * .10f);
            check(scalar.Value == .25f, "Several small drag deltas accumulate on the measured horizontal rail");
        }
        check(!scalar.IsDragging, "Ending a programmatic drag clears its state");
        var framesRequested = 0;
        context.SetRequestFrameCallback(() => framesRequested++);
        Frame();
        scalar.Value = .74f;
        check(scalar.Value == .75f && framesRequested > 0, "A programmatic value write requests a frame for the bound slider");
        Frame();
        check(Find("Counted ticks").Node.Range is { Value: .75, SmallChange: .25 },
            "The next frame publishes the counted tick and spacing through accessibility");

        scalar.ShouldAutoSnap = false;
        scalar.Value = .12f;
        Focus("Counted ticks");
        Frame(idle with { KeyEvents = [new(UiKey.RightArrow, true, default)] });
        check(MathF.Abs(scalar.Value - .37f) < .00001f, "Keyboard changes respect a state with programmatic auto-snap disabled");
        using (source.Begin(UiInteraction.Drag))
        {
            Frame();
            check(!scalar.IsDragging, "An unrelated interaction producer does not mark the slider state as dragging");
        }
        var midpoint = new UiVector2(area.X + area.Width / 2, area.Y + area.Height / 2);
        Frame(idle with { MousePosition = midpoint, LeftMouseDown = true, LeftMousePressed = true });
        check(!scalar.IsDragging, "Holding a pending tap does not mark the slider state as dragging");
        var right = new UiVector2(midpoint.X + 30, midpoint.Y);
        Frame(idle with { MousePosition = right, LeftMouseDown = true });
        check(scalar.IsDragging && scalar.Value == .5f, "Pointer dragging uses counted ticks even when direct writes are continuous");
        Frame(idle with { MousePosition = right, LeftMouseReleased = true });
        check(completed.SequenceEqual([(.5f, false)]), "The completion callback sees the committed value and ended drag");

        active = vertical;
        scalar.Value = 0;
        Frame();
        var verticalBounds = Find("Vertical state").Node.Bounds;
        scalar.DispatchRawDelta(verticalBounds.Height / 3);
        check(scalar.Value == .25f, "A programmatic delta uses the latest vertical track extent");

        active = rangeSlider;
        range.Value = new(.24f, .72f);
        Frame();
        check(Find("Start").Node.Range is { Value: .25, Maximum: .75, SmallChange: .25 } &&
            Find("End").Node.Range is { Value: .75, Minimum: .25 },
            "The range widget uses its state grid and exposes both dynamic limits");

        var proposals = new List<float>();
        scalar.ShouldAutoSnap = true;
        scalar.Value = .25f;
        using var controlled = Material.Slider(scalar, "Controlled", proposals.Add);
        active = controlled;
        Frame();
        Focus("Controlled");
        Frame(idle with { KeyEvents = [new(UiKey.End, true, default)] });
        check(proposals.SequenceEqual([1f]) && scalar.Value == .25f,
            "A controlled stateful slider proposes a value even when the application declines to commit it");
        Frame();
        check(Find("Controlled").Node.Range is { Value: .25 }, "A declined proposal does not persist in the control");

        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(1f / 60, new(400, 400), new(1, 1)), input ?? idle, new(0, 0, 400, 400), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 16);
                active.Render(ui);
            }));
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node is { Role: UiAccessibilityRole.Slider } && element.Node.Name == name);
        void Focus(string name)
        {
            var element = Find(name);
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not focus {name}.");
            Frame();
        }
    }

    private sealed class Screen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
