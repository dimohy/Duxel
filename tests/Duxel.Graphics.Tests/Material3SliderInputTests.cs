using Duxel.Core;
using Duxel.Material3;

internal static class Material3SliderInputTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var level = new UiState<float>(24);
        var finished = new List<float>();
        var verticalSource = new UiInteractionSource();
        using var horizontal = Material.Slider(() => finished.Add(level.Value), "Axis", level.Binding, 0, 100, 6);
        using var top = Material.VerticalSlider(new Material3SliderAppearance { InteractionSource = verticalSource }, "Top minimum",
            level.Binding, 0, 100, 5, onValueChangeFinished: () => finished.Add(level.Value));
        using var bottom = Material.VerticalSlider(() => finished.Add(level.Value), "Bottom minimum", level.Binding, 0, 100, 5,
            topToBottom: false);
        var endpoints = new UiState<UiSliderRange>(new(20, 80));
        var finishedRanges = new List<UiSliderRange>();
        var lowerSource = new UiInteractionSource();
        var upperSource = new UiInteractionSource();
        using var range = Material.RangeSlider(new Material3SliderAppearance
        {
            InteractionSource = lowerSource,
            UpperInteractionSource = upperSource
        }, "Bounds", endpoints.Binding, 0, 100, 5, lowerLabel: "Start", upperLabel: "End",
            onValueChangeFinished: () => finishedRanges.Add(endpoints.Value));
        var fluentSource = new UiInteractionSource();
        using var fluent = Fluent.Slider(fluentSource, "Fluent", level.Binding, 0, 100, 5, identity: default,
            onValueChangeFinished: () => finished.Add(level.Value));
        UiWidget active = horizontal;
        var rtl = false;
        var disabled = false;

        Focus("Axis");
        Key(UiKey.UpArrow);
        Key(UiKey.UpArrow, down: false);
        check(level.Value == 24 && finished.Count == 0, "Material horizontal slider ignores perpendicular keys and their release");
        Key(UiKey.RightArrow);
        check(level.Value == 30 && finished.Count == 0, "Material keyboard interaction updates the bound value on key down");
        Key(UiKey.RightArrow, down: false);
        check(finished.SequenceEqual([30f]), "Material recognized key up reports completion after the binding update");
        rtl = true;
        Key(UiKey.LeftArrow);
        Key(UiKey.PageUp);
        check(level.Value == 42, "Material RTL reverses horizontal arrows but keeps Page Up increasing by at least one step");
        Key(UiKey.End);
        Key(UiKey.LeftArrow);
        Key(UiKey.RightArrow);
        check(level.Value == 96, "Material discrete keyboard moves from a short endpoint interval to the preceding tick");
        rtl = false;
        Frame();
        var blockedLevel = level.Value;
        var before = finished.Count;
        Key(UiKey.PageDown, modifiers: KeyModifiers.Ctrl);
        Key(UiKey.PageDown, down: false, modifiers: KeyModifiers.Ctrl);
        check(level.Value == blockedLevel && finished.Count == before, "Modified keyboard shortcuts do not edit or complete a slider");
        var fractional = new UiSliderOptions(0, 1, .01f) { Stepping = UiSliderStepping.IncludeEndpoints, AxisKeyboardNavigation = true };
        check(fractional.ValueForKey(UiKey.LeftArrow, 1, reversed: false, 0, 1) is { } previous &&
            MathF.Abs(previous - .99f) < .00001f, "Float rounding does not create a duplicate last keyboard tick");

        active = top;
        level.Value = 50;
        Focus("Top minimum");
        Key(UiKey.PageUp);
        Key(UiKey.UpArrow);
        Key(UiKey.LeftArrow);
        check(level.Value == 35, "Material top-to-bottom vertical Page Up and Up move toward the minimum");
        active = bottom;
        level.Value = 50;
        Focus("Bottom minimum");
        Key(UiKey.PageUp);
        Key(UiKey.UpArrow);
        check(level.Value == 65, "Material bottom-to-top vertical Page Up and Up move toward the maximum");

        active = range;
        Focus("Start");
        Frame(idle with { KeyEvents = [new(UiKey.End, true, default), new(UiKey.LeftArrow, true, default),
            new(UiKey.LeftArrow, false, default)] });
        check(endpoints.Value == new UiSliderRange(75, 80) && finishedRanges.SequenceEqual([endpoints.Value]),
            "Range applies each batched key against the opposing thumb before completing the final bound pair");
        Focus("End");
        Key(UiKey.Home);
        Key(UiKey.Home, down: false);
        check(endpoints.Value == new UiSliderRange(75, 75) && finishedRanges[^1] == endpoints.Value,
            "Range Home on the upper thumb uses its current accessible minimum");
        RequestRangeValue("End", 85);
        before = finishedRanges.Count;
        RequestRangeValue("End", 85);
        check(endpoints.Value == new UiSliderRange(75, 85) && finishedRanges.Count == before && finishedRanges[^1] == endpoints.Value,
            "A changed range accessibility request completes once and an unchanged request does not repeat it");

        active = horizontal;
        level.Value = 24;
        Frame();
        var region = Find("Axis").Node.Bounds;
        var inside = new UiVector2(region.X + region.Width / 3, region.Y + region.Height / 2);
        var outside = new UiVector2(region.X + region.Width + 15, inside.Y);
        // Start just below the decision boundary between the 30 and 36 ticks.
        var tapPoint = new UiVector2(region.X + 9 + (region.Width - 20) * .33f, inside.Y);
        before = finished.Count;
        Frame(idle with { MousePosition = tapPoint, LeftMousePressed = true, LeftMouseDown = true });
        check(level.Value == 24 && finished.Count == before, "A Material track press leaves value and completion pending");
        Frame(idle with { MousePosition = new(tapPoint.X + 3, tapPoint.Y), LeftMouseDown = true });
        check(level.Value == 24, "Small movement keeps a Material tap pending");
        Frame(idle with { MousePosition = new(tapPoint.X + 3, tapPoint.Y), LeftMouseReleased = true });
        var tapped = level.Value;
        check(tapped == 30 && finished.Count == before + 1 && finished[^1] == tapped,
            "A Material tap commits its press position on release, then completes once");
        level.Value = 24;
        before = finished.Count;
        Frame(idle with { MousePosition = tapPoint, LeftMousePressed = true, LeftMouseReleased = true });
        check(level.Value == tapped && finished.Count == before + 1, "Material handles a tap whose input arrives in one frame");
        level.Value = 24;
        before = finished.Count;
        Frame(idle with { MousePosition = inside, LeftMousePressed = true, LeftMouseDown = true });
        Frame(idle with { MousePosition = outside, LeftMouseDown = true });
        check(level.Value == 100 && finished.Count == before, "Slider drag updates its bound value while holding capture");
        Frame(idle with { MousePosition = outside, LeftMouseReleased = true });
        Frame(idle);
        check(finished.Count == before + 1 && finished[^1] == 100, "An outside pointer release completes the captured slider once");
        before = finished.Count;
        level.Value = 24;
        Frame(idle with { MousePosition = inside, LeftMousePressed = true, LeftMouseDown = true });
        Frame(idle with { MousePosition = new(inside.X, inside.Y + 20), LeftMouseDown = true });
        Frame(idle);
        check(level.Value == 24 && finished.Count == before, "A canceled tap moved only across the track preserves the value");
        Frame(idle with { MousePosition = inside, LeftMousePressed = true, LeftMouseDown = true });
        Frame(idle with { MousePosition = outside, LeftMouseDown = true });
        Frame(idle);
        check(finished.Count == before + 1 && finished[^1] == 100, "A canceled pointer drag completes the value already applied");
        before = finished.Count;
        disabled = true;
        Frame(idle with { MousePosition = inside, LeftMousePressed = true, LeftMouseDown = true });
        Frame(idle with { MousePosition = inside, LeftMouseReleased = true });
        Key(UiKey.Home, down: false);
        check(finished.Count == before, "A disabled slider rejects pointer and keyboard completion");
        disabled = false;

        active = fluent;
        level.Value = 50;
        Focus("Fluent");
        Key(UiKey.UpArrow);
        Key(UiKey.UpArrow, down: false);
        check(level.Value == 55 && finished.Count == before + 1 && finished[^1] == 55,
            "Fluent Slider uses the shared completion after preserving its horizontal Up-arrow shortcut");

        const UiInteraction pointerAction = UiInteraction.Press | UiInteraction.Drag;
        var fluentPoint = Center("Fluent");
        Press(fluentPoint);
        check((fluentSource.Active & pointerAction) == UiInteraction.Press, "Fluent Slider publishes its pointer press");
        Move(new(fluentPoint.X + 12, fluentPoint.Y));
        check((fluentSource.Active & pointerAction) == UiInteraction.Drag, "Fluent Slider replaces press with drag on its value axis");
        Release(fluentPoint);
        check((fluentSource.Active & pointerAction) == UiInteraction.None, "Fluent Slider releases its pointer contribution");

        active = top;
        Frame();
        var verticalPoint = Center("Top minimum");
        Press(verticalPoint);
        Move(new(verticalPoint.X + 3, verticalPoint.Y));
        check((verticalSource.Active & pointerAction) == UiInteraction.Press, "Vertical Slider keeps press below the direction threshold");
        Move(new(verticalPoint.X, verticalPoint.Y + 20));
        check((verticalSource.Active & pointerAction) == UiInteraction.Drag, "Vertical Slider starts drag on vertical movement");
        active = horizontal;
        Frame();
        check(verticalSource.Active == UiInteraction.None, "Leaving a page removes its slider interaction contribution");

        active = range;
        endpoints.Value = new(20, 80);
        rtl = true;
        Frame();
        var lowerPoint = Center("Start");
        var upperPoint = Center("End");
        check(lowerPoint.X > upperPoint.X, "Range lower endpoint stays on the right in RTL");
        Press(lowerPoint);
        check((lowerSource.Active & pointerAction) == UiInteraction.Press && (upperSource.Active & pointerAction) == UiInteraction.None,
            "Range routes an RTL lower press to the lower handle only");
        Move(new(lowerPoint.X - 12, lowerPoint.Y));
        check((lowerSource.Active & pointerAction) == UiInteraction.Drag && (upperSource.Active & pointerAction) == UiInteraction.None,
            "Range routes the captured drag to one source and cancels the press");
        Release(lowerPoint);
        Press(upperPoint);
        check((upperSource.Active & pointerAction) == UiInteraction.Press && (lowerSource.Active & pointerAction) == UiInteraction.None,
            "The range upper handle has its own press source");
        using (upperSource.Begin(UiInteraction.Drag))
        {
            disabled = true;
            Frame();
            check(lowerSource.Active == UiInteraction.None && upperSource.Active == UiInteraction.Drag,
                "Disabling a range clears its own interactions and preserves an external producer");
        }
        check(upperSource.Active == UiInteraction.None, "An external drag can complete after the range is disabled");

        disabled = false;
        foreach (var rightToLeft in new[] { false, true })
        {
            rtl = rightToLeft;
            var towardLower = rtl ? 1 : -1;
            endpoints.Value = new(50, 50);
            before = finishedRanges.Count;
            Frame();
            var lowerBounds = Find("Start").Node.Bounds;
            var joined = new UiVector2(rtl ? lowerBounds.X : lowerBounds.X + lowerBounds.Width, Center("Start").Y);
            Press(joined);
            check(endpoints.Value == new UiSliderRange(50, 50) &&
                (lowerSource.Active & pointerAction) == UiInteraction.None &&
                (upperSource.Active & pointerAction) == UiInteraction.Press,
                $"At coincident thumbs the upper source receives the provisional press (RTL={rtl})");
            Move(new(joined.X + towardLower * 3, joined.Y));
            check(endpoints.Value == new UiSliderRange(50, 50) && finishedRanges.Count == before &&
                (upperSource.Active & pointerAction) == UiInteraction.Press,
                $"Movement under the threshold leaves a tap pending (RTL={rtl})");
            var fartherLower = new UiVector2(joined.X + towardLower * 45, joined.Y);
            Move(fartherLower);
            check(endpoints.Value is { Lower: < 50, Upper: 50 } && finishedRanges.Count == before &&
                (lowerSource.Active & pointerAction) == UiInteraction.Drag && (upperSource.Active & pointerAction) == UiInteraction.None,
                $"Dragging toward the lower end transfers an overlapping press to the lower thumb (RTL={rtl})");
            var crossed = new UiVector2(joined.X - towardLower * 45, joined.Y);
            Move(crossed);
            check(endpoints.Value == new UiSliderRange(50, 50) && (lowerSource.Active & pointerAction) == UiInteraction.Drag &&
                (upperSource.Active & pointerAction) == UiInteraction.None,
                $"Crossing the other thumb clamps the value without transferring capture (RTL={rtl})");
            Release(crossed);
            check(finishedRanges.Count == before + 1 && finishedRanges[^1] == endpoints.Value,
                $"A transferred drag completes once with the committed range (RTL={rtl})");
            Press(joined);
            Move(crossed);
            check(endpoints.Value is { Lower: 50, Upper: > 50 } && (upperSource.Active & pointerAction) == UiInteraction.Drag,
                $"Dragging toward the upper end selects the overlapping upper thumb (RTL={rtl})");
            Release(crossed);
        }

        rtl = false;
        endpoints.Value = new(30, 80);
        Frame();
        lowerPoint = Center("Start");
        before = finishedRanges.Count;
        Press(lowerPoint);
        check(endpoints.Value == new UiSliderRange(30, 80) && finishedRanges.Count == before,
            "A range track press defers the binding write until a tap or horizontal drag is recognized");
        Release(new(lowerPoint.X + 3, lowerPoint.Y));
        check(endpoints.Value == new UiSliderRange(25, 80) && finishedRanges.Count == before + 1 &&
            finishedRanges[^1] == endpoints.Value, "A track tap uses the pressed position and completes after the binding write");
        endpoints.Value = new(30, 80);
        Frame();
        before = finishedRanges.Count;
        Frame(idle with { MousePosition = Center("Start"), LeftMousePressed = true, LeftMouseReleased = true });
        check(endpoints.Value == new UiSliderRange(25, 80) && finishedRanges.Count == before + 1,
            "The range preserves a tap when both pointer edges arrive in one frame");

        using var scroll = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 12),
            Material.RangeSlider(new Material3SliderAppearance { InteractionSource = lowerSource, UpperInteractionSource = upperSource },
                "Scrollable range", endpoints.Binding, 0, 100, 5, lowerLabel: "Scroll start", upperLabel: "Scroll end",
                onValueChangeFinished: () => finishedRanges.Add(endpoints.Value)),
            Dux.SizedBox(height: 460)), new(Width: 320, Height: 200));
        active = scroll;
        endpoints.Value = new(30, 80);
        Frame();
        var scrollPoint = Center("Scroll start");
        var swipe = idle with { IsTouchContact = true, MousePosition = scrollPoint, LeftMouseDown = true };
        before = finishedRanges.Count;
        Frame(swipe with { LeftMousePressed = true });
        var higher = new UiVector2(scrollPoint.X + 2, scrollPoint.Y - 36);
        Frame(swipe with { MousePosition = higher });
        check(scroll.Offset.Y > 0 && endpoints.Value == new UiSliderRange(30, 80) &&
            (lowerSource.Active & pointerAction) == UiInteraction.None, "An off-axis range swipe yields to actual vertical content scrolling");
        Frame(swipe with { MousePosition = higher, LeftMouseDown = false, LeftMouseReleased = true });
        check(finishedRanges.Count == before, "A range press canceled by scrolling does not complete a value change");
        scroll.Offset = default;
        Frame();
        scrollPoint = Center("Scroll start");
        swipe = swipe with { MousePosition = scrollPoint };
        Frame(swipe with { LeftMousePressed = true });
        var along = new UiVector2(scrollPoint.X - 28, scrollPoint.Y - 2);
        Frame(swipe with { MousePosition = along });
        check(scroll.Offset.Y == 0 && endpoints.Value is { Lower: < 30, Upper: 80 } &&
            (lowerSource.Active & pointerAction) == UiInteraction.Drag, "A horizontal range swipe claims the thumb inside a vertical scroll view");
        Frame(swipe with { MousePosition = along, LeftMouseDown = false, LeftMouseReleased = true });
        check(finishedRanges.Count == before + 1, "A horizontal swipe inside the viewport completes once");

        var horizontalInViewport = new UiState<float>(40);
        var verticalInViewport = new UiState<float>(40);
        var confirmedInViewport = new List<float>();
        using var scalarScroll = Dux.ScrollView(Dux.Column(new UiFlexOptions(Spacing: 12),
            Material.Slider(() => confirmedInViewport.Add(horizontalInViewport.Value), "Swipe horizontal",
                horizontalInViewport.Binding, 0, 100, 5),
            Material.VerticalSlider(() => confirmedInViewport.Add(verticalInViewport.Value), "Swipe vertical",
                verticalInViewport.Binding, 0, 100, 5),
            Dux.SizedBox(height: 480)), new(Width: 320, Height: 250));
        active = scalarScroll;
        Frame();
        var contact = Center("Swipe horizontal");
        swipe = swipe with { MousePosition = contact, LeftMouseDown = true };
        Frame(swipe with { LeftMousePressed = true });
        var across = new UiVector2(contact.X + 2, contact.Y - 28);
        Frame(swipe with { MousePosition = across });
        Frame(swipe with { MousePosition = across, LeftMouseDown = false, LeftMouseReleased = true });
        check(scalarScroll.Offset.Y > 0 && horizontalInViewport.Value == 40 && confirmedInViewport.Count == 0,
            "A vertical swipe over a horizontal slider scrolls the ancestor and never updates its value");
        scalarScroll.Offset = default;
        Frame();
        contact = Center("Swipe vertical");
        swipe = swipe with { MousePosition = contact };
        Frame(swipe with { LeftMousePressed = true });
        across = new(contact.X + 1, contact.Y + 34);
        Frame(swipe with { MousePosition = across });
        check(scalarScroll.Offset.Y == 0 && verticalInViewport.Value > 40 && confirmedInViewport.Count == 0,
            "A vertical slider claims the gesture from a viewport on the same axis");
        Frame(swipe with { MousePosition = across, LeftMouseDown = false, LeftMouseReleased = true });
        check(confirmedInViewport.SequenceEqual([verticalInViewport.Value]),
            "The vertical drag in a scrolling ancestor reports its last value exactly once");

        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(1f / 60, new(400, 310), new(1, 1)), input ?? idle, new(0, 0, 400, 310), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 16);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                ui.BeginDisabled(disabled);
                try { active.Render(ui); }
                finally { ui.EndDisabled(); }
            }));
            using var draw = context.GetDrawData();
        }
        void Key(UiKey key, bool down = true, KeyModifiers modifiers = default)
            => Frame(idle with { KeyEvents = [new(key, down, modifiers)] });
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(e =>
            e.Node is { Role: UiAccessibilityRole.Slider } && e.Node.Name == name);
        UiVector2 Center(string name)
        {
            var bounds = Find(name).Node.Bounds;
            return new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        }
        void Press(UiVector2 point) => Frame(idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        void Move(UiVector2 point) => Frame(idle with { MousePosition = point, LeftMouseDown = true });
        void Release(UiVector2 point) => Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        void Focus(string name)
        {
            Frame();
            var slider = Find(name);
            if (tree.RequestAction(slider.Node.Id, slider.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Focus was rejected for {name}.");
            Frame();
        }
        void RequestRangeValue(string name, double value)
        {
            var slider = Find(name);
            if (tree.RequestRangeValue(slider.Node.Id, slider.RuntimeId, value, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"The range value was rejected for {name}.");
            Frame();
        }
    }

    private sealed class Screen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
