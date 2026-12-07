using Duxel.Core;
using Duxel.Material3;

internal static class Material3SegmentContentTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 560;
        const int height = 105;
        const string name = "다운로드한 항목만";
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var polygon = Material3SurfacePolygon.FromVertices(
            [new(.13f, 0), new(1, 0), new(1, 1), new(.13f, 1), new(0, .5f)]);
        foreach (var dark in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var single in new[] { false, true })
        {
            var description = $"single={single}, rtl={rtl}, dark={dark}";
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var selected = new UiState<bool>(false);
            var label = new MarkerWidget("Embedded label action", new(91, 21), new(224, 67, 38));
            var icon = new MarkerWidget("Embedded icon action", new(32, 17), new(41, 184, 238));
            var style = new Material3SegmentedButtonOptions(Border: new(2)) { Content = new(label, icon), Polygon = polygon };
            using var row = Create(style);
            var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

            UiWidget Create(Material3SegmentedButtonOptions options, float rowWidth = 530)
            {
                if (!single)
                    return Material.MultiChoiceSegmentedButtonRow(
                        [Material.MultiChoiceSegmentedButton(name, selected.Binding, options),
                         Material.MultiChoiceSegmentedButton("전체", new UiState<bool>(false).Binding)], rowWidth, 2);
                var binding = new UiBinding<string?>(() => selected.Value ? "filtered" : "all", value => selected.Value = value == "filtered");
                return Material.SingleChoiceSegmentedButtonRow("파일 보기", binding,
                    [Material.SegmentedButton("filtered", name, options),
                     Material.SegmentedButton("all", "전체", new Material3SegmentedButtonOptions())], rowWidth, 2);
            }

            void Draw(UiImmediateContext ui) => DrawRow(ui, row);

            void DrawRow(UiImmediateContext ui, UiWidget widget)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                widget.Render(ui);
            }

            UiAccessibilityElement Entry() => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name &&
                element.Node.Role == (single ? UiAccessibilityRole.RadioButton : UiAccessibilityRole.Checkbox));

            var pixels = fixture.Capture(Draw);
            var segment = Entry().Node;
            var labelCenter = Center(label.LastBounds);
            check(label.LastBounds.Width == 91 && icon.LastBounds.Width == 32 &&
                Pixel(pixels, labelCenter) == 0xE04326 && Pixel(pixels, Center(icon.LastBounds)) == 0x29B8EE &&
                (rtl ? icon.LastBounds.X > label.LastBounds.X : icon.LastBounds.X < label.LastBounds.X),
                $"Both widget slots keep their natural width, paint in the polygon and follow reading order ({description})");
            check(!tree.CaptureSnapshot().Elements.Any(element => element.Node.Name.StartsWith("Embedded ", StringComparison.Ordinal)),
                $"Decorative slot widgets expose just the parent segment's accessible name and role ({description})");

            fixture.Capture(Draw, idle with { MousePosition = labelCenter, LeftMousePressed = true, LeftMouseDown = true });
            fixture.Capture(Draw, idle with { MousePosition = labelCenter, LeftMouseReleased = true });
            var activated = Entry().Node;
            check(selected.Value && label.Activations == 0 && icon.Activations == 0 &&
                (single ? activated.Selected == true : activated.Checked == true),
                $"Clicking a slot activates the segment without invoking a child control ({description})");

            label.Resize(new(96, 38));
            fixture.Context.State.AdvanceTime(.4f);
            var resized = fixture.Capture(Draw, idle);
            check(Entry().Node.Bounds.Height > segment.Bounds.Height && label.LastBounds.Height == 38 &&
                Pixel(resized, Center(label.LastBounds)) == 0xE04326,
                $"Changing a retained slot's size invalidates the group layout ({description})");
            fixture.WriteCapturePng(Path.Combine(output, $"segment-content-{dark}-{rtl}-{single}.png"), resized);

            selected.Value = false;
            fixture.Capture(Draw, idle);
            var focused = Entry();
            var action = tree.RequestAction(focused.Node.Id, focused.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            fixture.Capture(Draw, idle);
            fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Space, true, default)] });
            fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Space, false, default)] });
            check(action == UiAccessibilityResult.Success && selected.Value && label.Activations == 0 && icon.Activations == 0,
                $"Keyboard activation stays on the segment with custom content ({description})");

            row.Dispose();
            check(label.Disposed && icon.Disposed, $"Disposing the segment retires both owned widgets ({description})");

            var largeLabel = new MarkerWidget("Embedded oversized label", new(160, 14), new(224, 67, 38));
            var largeBadge = new MarkerWidget("Embedded oversized badge", new(66, 14), new(41, 184, 238));
            var composed = Dux.Row(new UiFlexOptions(5, UiMainAxisSize.Min) { MirrorInRightToLeft = true }, largeLabel, largeBadge);
            using var narrow = Create(style with { Content = new(Label: composed) }, 180);
            var clipped = fixture.Capture(ui => DrawRow(ui, narrow), idle);
            var tightBounds = Entry().Node.Bounds;
            var y = (int)Center(largeLabel.LastBounds).Y;
            var labelPixels = Enumerable.Range(0, width).Where(x => Pixel(clipped, new(x, y)) == 0xE04326).ToArray();
            check(labelPixels.Length > 0 && labelPixels.Length < largeLabel.LastBounds.Width && largeLabel.LastBounds.Height == 14 &&
                labelPixels.All(x => x >= tightBounds.X && x < tightBounds.X + tightBounds.Width) &&
                !Enumerable.Range(0, width).Any(x => Pixel(clipped, new(x, y)) == 0x29B8EE),
                $"A narrow segment clips a composition of oversized rigid children ({description})");
        }

        using var shared = new MarkerWidget("One slot", new(20, 20), new(255, 255, 255));
        var duplicate = new Material3SegmentedButtonOptions { Content = new(shared, shared) };
        var rejected = false;
        try { using var invalid = Material.MultiChoiceSegmentedButton("Invalid", new UiState<bool>(false).Binding, duplicate); }
        catch (ArgumentException) { rejected = true; }
        using var valid = Material.MultiChoiceSegmentedButton("Valid", new UiState<bool>(false).Binding,
            duplicate with { Content = new(Label: shared) });
        check(rejected && !shared.Disposed, "A duplicate content widget is rejected before adopting either slot");
        RunIconTransitions(output, check);
        RunInteractiveLabel(check);
        RunInteractiveIcons(check);
        RunFabEntries(output, check);
        RunToggleFabOptions(output, check);

        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        static uint Pixel(byte[] pixels, UiVector2 point)
        {
            var offset = ((int)point.Y * width + (int)point.X) * 4;
            return (uint)(pixels[offset] << 16 | pixels[offset + 1] << 8 | pixels[offset + 2]);
        }
    }

    private static void RunFabEntries(string output, Action<bool, string> check)
    {
        const int width = 440, height = 270;
        const string label = "보관한 문서와 공유한 파일";
        const uint markColor = 0xE04326, iconColor = 0x29B8EE, faceColor = 0x1C4E6B;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var expanded = new UiState<bool>(false);
            var selection = new UiState<string>("");
            var text = new MarkerWidget("Inner text probe", new(124, 20), new(224, 67, 38));
            var icon = new MarkerWidget("Inner icon probe", new(37, 24), new(41, 184, 238));
            using var menu = Dux.SizedBox(Material.FloatingActionButtonMenu("Custom FAB actions", expanded.Binding,
                entries: [new("archive", label, text, icon, new(28, 78, 107), new(255, 240, 219))],
                selected: selection.Binding, layout: new()), width: 316, height: 236);
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null,
                    direction: dark ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                menu.Render(ui);
            }
            UiAccessibilityElement Entry() => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == label);
            var closed = fixture.Capture(Draw, idle);
            expanded.Value = true;
            var opening = new List<byte[]>();
            for (var i = 0; i < 24; i++)
            {
                fixture.Context.State.AdvanceTime(1f / 60);
                opening.Add(fixture.Capture(Draw, idle));
            }
            var settled = opening[^1];
            var face = Entry().Node.Bounds;
            var textCenter = Center(text.LastBounds);
            var iconCenter = Center(icon.LastBounds);
            check(Pixel(settled, textCenter) == markColor && Pixel(settled, iconCenter) == iconColor &&
                (dark ? iconCenter.X > textCenter.X : iconCenter.X < textCenter.X),
                $"FAB text and icon slots preserve size, paint, and reading order (dark/RTL={dark})");
            var sampled = new UiVector2(face.X + face.Width / 2, face.Y + 4);
            var corner = new UiVector2(face.X + 1, face.Y + 1);
            check(Pixel(settled, sampled) == faceColor && Pixel(settled, corner) == Pixel(closed, corner),
                $"FAB entry uses its custom container color and preserves the rounded outline (dark/RTL={dark})");
            check(opening.Any(frame => Pixel(frame, iconCenter) is not iconColor &&
                Pixel(frame, iconCenter) != Pixel(closed, iconCenter) && Pixel(frame, iconCenter) != faceColor),
                $"FAB paints a partially translucent compound item during its reveal (dark/RTL={dark})");
            check(Entry().Node.Role == UiAccessibilityRole.Button && !tree.CaptureSnapshot().Elements.Any(element =>
                element.Node.Name.StartsWith("Inner ", StringComparison.Ordinal)),
                $"FAB exposes one accessible action with the configured name (dark/RTL={dark})");
            icon.Resize(new(40, 62));
            fixture.Capture(Draw, idle);
            check(Entry().Node.Bounds.Height >= 62 && icon.LastBounds.Height == 62,
                $"FAB remeasures a resized icon slot (dark/RTL={dark})");
            var item = Entry();
            var action = tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            fixture.Capture(Draw, idle);
            fixture.Capture(Draw, idle);
            check(action == UiAccessibilityResult.Success && selection.Value == "archive" && !expanded.Value &&
                text.Activations == 0 && icon.Activations == 0 &&
                !tree.CaptureSnapshot().Elements.Any(element => element.Node.Name == label),
                $"FAB activation uses the outer action and retires both passive slots (dark/RTL={dark})");
            fixture.WriteCapturePng(Path.Combine(output, $"inline-fab-content-{dark}.png"), settled);
            menu.Dispose();
            check(text.Disposed && icon.Disposed, $"FAB disposal retires both owned widgets (dark/RTL={dark})");
        }

        var reused = new MarkerWidget("Duplicate", new(16, 16), new(0, 0, 0));
        var open = new UiState<bool>(true);
        var choice = new UiState<string>("");
        var rejected = false;
        try
        {
            using var duplicate = Material.FloatingActionButtonMenu("Duplicate slots", open.Binding,
                entries: [new("first", "First", Text: reused), new("second", "Second", Icon: reused)],
                selected: choice.Binding, layout: new());
        }
        catch (ArgumentException) { rejected = true; }
        using var valid = Material.FloatingActionButtonMenu("Single slot", open.Binding,
            entries: [new("first", "First", Text: reused)], selected: choice.Binding, layout: new());
        check(rejected && !reused.Disposed, "FAB detects duplicate widget ownership before adopting content");

        var trigger = new MarkerWidget("Shared trigger", new(56, 56), new(0, 0, 0));
        rejected = false;
        try
        {
            using var duplicate = Material.FloatingActionButtonMenu("Duplicate trigger", open.Binding,
                entries: [new("first", "First", Text: trigger)], onSelect: _ => { }, layout: new(), button: trigger);
        }
        catch (ArgumentException) { rejected = true; }
        using var separateTrigger = Material.FloatingActionButtonMenu("Separate trigger", open.Binding,
            entries: [new("first", "First")], onSelect: _ => { }, layout: new(), button: trigger);
        check(rejected && !trigger.Disposed, "A rejected shared FAB trigger remains available for use");

        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        static uint Pixel(byte[] image, UiVector2 point)
        {
            var offset = ((int)point.Y * width + (int)point.X) * 4;
            return (uint)(image[offset] << 16 | image[offset + 1] << 8 | image[offset + 2]);
        }
    }

    private static void RunToggleFabOptions(string output, Action<bool, string> check)
    {
        const int width = 190, height = 130;
        const string label = "Toggle custom FAB";
        const uint offFill = 0x1C4E6B, onFill = 0x7D2757, transitionFill = 0x246543;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var rtl in new[] { false, true })
        {
            fixture.Context.SetDesign(rtl ? Material3Theme.Dark : Material3Theme.Light);
            var state = new UiState<bool>(false);
            var offIcon = new MarkerWidget("Unchecked artwork", new(36, 36), new(233, 111, 25));
            var onIcon = new MarkerWidget("Checked artwork", new(36, 36), new(21, 214, 183));
            var options = new Material3ToggleFabOptions(
                Unchecked: new(Size: 76, CornerRadius: 0, ContainerColor: new(28, 78, 107), IconSize: 30, Content: offIcon),
                Checked: new(Size: 52, CornerRadius: 26, ContainerColor: new(125, 39, 87), IconSize: 16, Content: onIcon),
                Alignment: new(-1, 1), LayoutSize: 90, IconSwitchProgress: .75f);
            var sampledProgress = 0f;
            using var toggle = Material.ToggleFloatingActionButton(label, state.Binding, options, (progress, frame) =>
            {
                sampledProgress = progress;
                return progress is > 0 and < 1 ? frame with { ContainerColor = new(36, 101, 67) } : frame;
            });
            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                toggle.Render(ui);
            }

            UiAccessibilityElement Button() => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == label);
            var closed = fixture.Capture(Draw, idle);
            var button = Button();
            var bounds = button.Node.Bounds;
            var offset = rtl ? bounds.Width - 76 : 0;
            check(bounds.Width == 90 && bounds.Height == 90 && offIcon.LastBounds.Width == 30 &&
                Pixel(closed, new(bounds.X + offset + 2, bounds.Y + 16)) == offFill &&
                Pixel(closed, Center(offIcon.LastBounds)) == 0xE96F19,
                $"FAB customization paints the unchecked footprint and artwork (RTL={rtl})");
            var action = tree.RequestAction(button.Node.Id, button.RuntimeId, UiAccessibilityAction.Toggle, wait: false);
            fixture.Capture(Draw, idle);
            var customFramePainted = false;
            var iconSwitchObserved = false;
            for (var i = 0; i < 20; i++)
            {
                fixture.Context.State.AdvanceTime(.01f);
                var animated = fixture.Capture(Draw, idle);
                customFramePainted |= sampledProgress is > 0 and < 1 &&
                    Pixel(animated, new(bounds.X + (rtl ? 62 : 27), bounds.Y + 80)) == transitionFill;
                iconSwitchObserved |= sampledProgress is > 0 and < .75f && onIcon.LastBounds == default;
            }
            fixture.Context.State.AdvanceTime(.5f);
            var open = fixture.Capture(Draw, idle);
            var checkedLeft = bounds.X + (rtl ? 38 : 0);
            check(action == UiAccessibilityResult.Success && state.Value && customFramePainted && iconSwitchObserved,
                $"FAB progress function paints intermediate frames and delays the icon swap (RTL={rtl}, painted={customFramePainted}, delayed={iconSwitchObserved})");
            check(Button().Node.Bounds == bounds && onIcon.LastBounds.Width == 16 && Button().Node.Role == UiAccessibilityRole.Button &&
                Pixel(open, new(checkedLeft + 26, bounds.Y + 44)) == onFill &&
                Pixel(open, Center(onIcon.LastBounds)) == 0x15D6B7 &&
                Pixel(open, new(checkedLeft + 1, bounds.Y + 39)) != onFill,
                $"FAB checked surface is rounded, bottom-aligned, direction-aware and keeps the input bounds (RTL={rtl})");
            check(!tree.CaptureSnapshot().Elements.Any(element => element.Node.Name.EndsWith(" artwork", StringComparison.Ordinal)) &&
                offIcon.Activations == 0 && onIcon.Activations == 0,
                $"FAB artwork stays decorative under the accessible toggle (RTL={rtl})");
            fixture.WriteCapturePng(Path.Combine(output, $"toggle-fab-custom-{rtl}.png"), open);
            toggle.Dispose();
            check(offIcon.Disposed && onIcon.Disposed, $"FAB releases both owned artworks (RTL={rtl})");
        }

        var reduced = new UiState<bool>(false);
        var reducedSample = -1f;
        using var instant = Material.ToggleFloatingActionButton("Instant FAB", reduced.Binding, new(),
            (progress, frame) => { reducedSample = progress; return frame; }, reducedMotion: true);
        fixture.Capture(ui => instant.Render(ui), idle);
        var wasUnchecked = reducedSample == 0;
        reduced.Value = true;
        fixture.Capture(ui => instant.Render(ui), idle);
        check(wasUnchecked && reducedSample == 1, "Reduced motion delivers the checked FAB appearance in one frame");

        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        static uint Pixel(byte[] image, UiVector2 point)
        {
            var offset = ((int)point.Y * width + (int)point.X) * 4;
            return (uint)(image[offset] << 16 | image[offset + 1] << 8 | image[offset + 2]);
        }
    }

    private static void RunInteractiveLabel(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(360, 100));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var rtl in new[] { false, true })
        foreach (var single in new[] { false, true })
        foreach (var scrolling in single ? new[] { false, true } : new[] { false })
        {
            var description = $"single={single}, rtl={rtl}, scrolling={scrolling}";
            var selected = new UiState<bool>(false);
            var marker = new MarkerWidget("내부 옵션", new(80, 22), new(41, 184, 238));
            var disabledMarker = new MarkerWidget("비활성 옵션", new(80, 22), new(224, 67, 38));
            var options = new Material3SegmentedButtonOptions
            {
                Content = new(Label: Dux.Row(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min), marker)) { InteractiveLabel = true },
                Polygon = Material3SurfacePolygon.FromVertices([new(0, 0), new(1, 0), new(1, 1), new(0, 1)])
            };
            var disabledStyle = options with { Content = new(Label: disabledMarker) { InteractiveLabel = true } };
            var radio = new UiBinding<string?>(() => selected.Value ? "filter" : null, value => selected.Value = value == "filter");
            using var row = single
                ? Material.SingleChoiceSegmentedButtonRow("필터", radio,
                    [Material.SegmentedButton("filter", "상위 선택", options),
                     Material.SegmentedButton("disabled", "비활성 선택", disabledStyle, enabled: false)], 330, 2)
                : Material.MultiChoiceSegmentedButtonRow(
                    [Material.MultiChoiceSegmentedButton("상위 선택", selected.Binding, options),
                     Material.MultiChoiceSegmentedButton("비활성 선택", new UiState<bool>(false).Binding, disabledStyle, enabled: false)], 330, 2);
            if (scrolling && row is UiSegmentedControlWidget choice)
                choice.Options = choice.Options with { IsFixedWidth = false };

            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                row.Render(ui);
            }
            UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name);
            void Click(UiVector2 point)
            {
                fixture.Capture(Draw, idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
                fixture.Capture(Draw, idle with { MousePosition = point, LeftMouseReleased = true });
            }
            static UiVector2 Center(UiRect box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);

            using (var startup = fixture.Build(Draw, idle, orderedInputs: [idle, idle]))
                fixture.Render(startup);
            var child = Find("내부 옵션");
            var parent = Find("상위 선택");
            check(child.Node.Role == UiAccessibilityRole.Button && child.Node.ParentId == parent.Node.Id &&
                parent.Node.Role == (single ? UiAccessibilityRole.RadioButton : UiAccessibilityRole.Checkbox),
                $"The interactive label publishes its accessible control under the segment ({description})");
            var hit = Center(marker.LastBounds);
            Click(hit);
            check(marker.Activations == 1 && !selected.Value && Find("내부 옵션").Node.Focused,
                $"Clicking the label control invokes it and focuses it independently ({description})");
            fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Space, true, default)] });
            fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Space, false, default)] });
            check(marker.Activations == 2 && !selected.Value, $"The label control owns Space when focused ({description})");
            child = Find("내부 옵션");
            tree.RequestAction(child.Node.Id, child.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            fixture.Capture(Draw, idle);
            check(marker.Activations == 3 && !selected.Value, $"The label control responds to accessible Invoke ({description})");
            var outside = new UiVector2(parent.Node.Bounds.X + 9, parent.Node.Bounds.Y + parent.Node.Bounds.Height / 2);
            Click(outside);
            check(selected.Value && marker.Activations == 3 && Center(marker.LastBounds) == hit,
                $"Clicking the outer face still selects and leaves the label's pointer target stable ({description})");
            fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Tab, true, default)] });
            fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Tab, false, default)] });
            check(Find("내부 옵션").Node.Focused && selected.Value, $"Tab moves from the segment to the label control ({description})");
            Click(Center(disabledMarker.LastBounds));
            check(disabledMarker.Activations == 0 && selected.Value && !Find("비활성 옵션").Node.Enabled,
                $"A disabled segment disables its label controls ({description})");
        }
    }

    private static void RunInteractiveIcons(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(360, 100));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var rtl in new[] { false, true })
        foreach (var single in new[] { false, true })
        foreach (var scrolling in single ? new[] { false, true } : new[] { false })
        {
            var description = $"single={single}, rtl={rtl}, scrolling={scrolling}";
            var selected = new UiState<bool>(false);
            var active = new MarkerWidget("선택 아이콘 동작", new(37, 22), new(41, 184, 238));
            var inactive = new MarkerWidget("미선택 아이콘 동작", new(30, 19), new(224, 67, 38));
            var reveal = new MarkerWidget("선택할 때만 표시", new(37, 22), new(255, 255, 255));
            var fixedIcon = new MarkerWidget("고정 아이콘 동작", new(32, 22), new(82, 180, 240));
            using var paired = Create(new() { Icons = new(active, inactive), InteractiveIcon = true });
            using var selectedOnly = Create(new() { Icons = new(reveal), InteractiveIcon = true });
            using var fixedRow = Create(new(Icon: fixedIcon) { InteractiveIcon = true });
            var row = paired;

            UiWidget Create(Material3SegmentedButtonContent content)
            {
                var options = new Material3SegmentedButtonOptions { Content = content };
                if (!single)
                    return Material.MultiChoiceSegmentedButtonRow([Material.MultiChoiceSegmentedButton("상위 선택", selected.Binding, options)], 330);
                var binding = new UiBinding<string?>(() => selected.Value ? "filter" : null, value => selected.Value = value == "filter");
                var group = (UiSegmentedControlWidget)Material.SingleChoiceSegmentedButtonRow("필터", binding,
                    [Material.SegmentedButton("filter", "상위 선택", options)], 330, 1);
                if (scrolling)
                    group.Options = group.Options with { IsFixedWidth = false };
                return group;
            }

            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                row.Render(ui);
            }

            UiAccessibilityElement? Find(string name) => tree.CaptureSnapshot().Elements.Where(element => element.Node.Name == name)
                .Select(static element => (UiAccessibilityElement?)element).SingleOrDefault();
            static UiVector2 Center(UiRect box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);
            void Press(UiVector2 point) => fixture.Capture(Draw, idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            void Release(UiVector2 point) => fixture.Capture(Draw, idle with { MousePosition = point, LeftMouseReleased = true });
            void Space(bool down) => fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.Space, down, default)] });

            using (var first = fixture.Build(Draw, idle, orderedInputs: [idle, idle]))
                fixture.Render(first);
            var parent = Find("상위 선택") ?? throw new InvalidOperationException("The segment was not exposed.");
            var point = Center(inactive.LastBounds);
            Press(point);
            Release(point);
            var inactiveEntry = Find("미선택 아이콘 동작");
            check(inactive.Activations == 1 && !selected.Value &&
                inactiveEntry?.Node.ParentId == parent.Node.Id && inactiveEntry?.Node.Focused == true &&
                Find("선택 아이콘 동작") is null, $"The current icon owns its click and native control identity ({description})");
            Press(point);
            selected.Value = true;
            Release(point);
            check(inactive.Activations == 1 && active.Activations == 0 && selected.Value &&
                Find("미선택 아이콘 동작") is null && Find("선택 아이콘 동작")?.Node.Focused == true,
                $"Selection changes cancel the old pointer press and move focus to the current icon ({description})");
            fixture.Context.State.AdvanceTime(.030f);
            var uploads = 0;
            fixture.Capture(Draw, idle, updates => uploads = updates.Count(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup));
            check(uploads > 0 && Center(active.LastBounds) == point && Find("미선택 아이콘 동작") is null,
                $"A crossfade keeps both paint layers but exposes one stable icon target ({description})");
            Space(true);
            selected.Value = false;
            Space(false);
            check(active.Activations == 0 && inactive.Activations == 1 && Find("미선택 아이콘 동작")?.Node.Focused == true,
                $"A held Space is canceled when the focused icon changes ({description})");
            Space(true);
            Space(false);
            check(inactive.Activations == 2 && !selected.Value,
                $"Keyboard activation reaches the current icon after the transition ({description})");

            row = selectedOnly;
            selected.Value = true;
            fixture.Capture(Draw, idle);
            var revealPoint = Center(reveal.LastBounds);
            Press(revealPoint);
            Release(revealPoint);
            selected.Value = false;
            fixture.Capture(Draw, idle);
            check(reveal.Activations == 1 && Find("선택할 때만 표시") is null && Find("상위 선택")?.Node.Focused == true && !selected.Value,
                $"Focus returns to the segment when the selected-only icon disappears ({description})");

            row = fixedRow;
            fixture.Capture(Draw, idle);
            var fixedPoint = Center(fixedIcon.LastBounds);
            Press(fixedPoint);
            Release(fixedPoint);
            selected.Value = true;
            fixture.Capture(Draw, idle);
            check(fixedIcon.Activations == 1 && selected.Value && Center(fixedIcon.LastBounds) == fixedPoint &&
                Find("고정 아이콘 동작")?.Node.Focused == true,
                $"A fixed control keeps the same focus and hit area through a selection change ({description})");
        }
    }

    private static void RunIconTransitions(string output, Action<bool, string> check)
    {
        const int width = 340;
        const int height = 88;
        const uint orange = 0xE04326, blue = 0x29B8EE, baseColor = 0x233040;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        foreach (var expressive in new[] { false, true })
        foreach (var rtl in new[] { false, true })
        foreach (var single in new[] { false, true })
        {
            fixture.Context.SetDesign(expressive ? Material3Theme.ExpressiveDark : Material3Theme.Light);
            var description = $"single={single}, rtl={rtl}, expressive={expressive}";
            var state = new UiState<bool>(false);
            var stateColors = new Material3SegmentedButtonStateColors(new UiColor(35, 48, 64), new UiColor(255, 255, 255));
            var style = new Material3SegmentedButtonOptions(Colors: new(Active: stateColors, Inactive: stateColors))
            {
                Polygon = Material3SurfacePolygon.FromVertices(
                    [new(.05f, 0), new(.95f, 0), new(1, .5f), new(.95f, 1), new(.05f, 1), new(0, .5f)])
            };
            var active = new MarkerWidget("Selected symbol", new(28, 22), new(224, 67, 38));
            var inactive = new MarkerWidget("Unselected symbol", new(20, 16), new(41, 184, 238));
            var appear = new MarkerWidget("Appearing symbol", new(28, 22), new(224, 67, 38));
            using var pair = Create(new(active, inactive));
            using var reveal = Create(new(appear));
            var row = pair;

            UiWidget Create(Material3SegmentedButtonIconContent icons)
            {
                const string label = "선택한 파일";
                var options = style with { Content = new() { Icons = icons } };
                if (!single)
                    return Material.MultiChoiceSegmentedButtonRow([Material.MultiChoiceSegmentedButton(label, state.Binding, options)], 300);
                var binding = new UiBinding<string?>(() => state.Value ? "files" : null, value => state.Value = value == "files");
                return Material.SingleChoiceSegmentedButtonRow("Filter", binding, [Material.SegmentedButton("files", label, options)], 300, 1);
            }

            void Draw(UiImmediateContext ui)
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), new(14, 20, 29), ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                row.Render(ui);
            }

            int uploads = 0;
            void CountUploads(UiPooledList<UiTextureUpdate> updates) =>
                uploads = updates.Count(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup);
            var idle = fixture.Capture(Draw, null, CountUploads);
            var bounds = inactive.LastBounds;
            check(uploads == 0 && Pixel(idle, Center(bounds)) == blue, $"A settled widget icon draws at full opacity without a paint texture ({description})");
            state.Value = true;
            fixture.Capture(Draw);
            fixture.Context.State.AdvanceTime(.025f);
            var mix = fixture.Capture(Draw, null, CountUploads);
            var middle = Pixel(mix, Center(bounds));
            check(uploads == 2 && Center(active.LastBounds) == Center(bounds) && Center(inactive.LastBounds) == Center(bounds) &&
                middle != orange && middle != blue && middle != baseColor &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is not null,
                $"Different-sized widget icons share one slot and crossfade their rendered colors ({description})");
            fixture.Context.State.AdvanceTime(.008f);
            fixture.Capture(Draw, null, CountUploads);
            check(uploads == 0, $"An opacity change reuses both paint textures without another capture upload ({description})");
            state.Value = false;
            var reversed = fixture.Capture(Draw);
            var reversal = Pixel(reversed, Center(bounds));
            fixture.Context.State.AdvanceTime(.5f);
            var idleAgain = fixture.Capture(Draw);
            check(reversal != orange && reversal != blue && Pixel(idleAgain, Center(bounds)) == blue &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"Widget icon reversal settles without changing slot alignment or keeping a frame deadline ({description})");

            state.Value = true;
            using (var snap = fixture.Build(Draw, null, prefersReducedMotion: true))
            {
                var pixels = fixture.Render(snap);
                check(Pixel(pixels, Center(bounds)) == orange && fixture.Context.State.NextScheduledFrameTimeSeconds is null &&
                    !snap.TextureUpdates.Any(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup),
                    $"Reduced motion switches directly to the final widget icon ({description})");
            }

            row = reveal;
            state.Value = false;
            fixture.Capture(Draw);
            state.Value = true;
            fixture.Capture(Draw);
            fixture.Context.State.AdvanceTime(.025f);
            var growing = fixture.Capture(Draw, null, CountUploads);
            var fullBox = appear.LastBounds;
            var origin = new UiVector2(rtl ? fullBox.X + fullBox.Width - 2 : fullBox.X + 2, fullBox.Y + fullBox.Height - 2);
            var opposite = new UiVector2(rtl ? fullBox.X + 2 : fullBox.X + fullBox.Width - 2, fullBox.Y + 2);
            var originColor = Pixel(growing, origin);
            fixture.Context.State.AdvanceTime(.5f);
            var settled = fixture.Capture(Draw);
            check(uploads == 1 && originColor != orange && originColor != baseColor && Pixel(growing, opposite) == baseColor &&
                Pixel(settled, opposite) == orange,
                $"The selected-only widget fades and grows from the bottom leading corner ({description})");
            fixture.WriteCapturePng(Path.Combine(output, $"segment-widget-crossfade-{expressive}-{rtl}-{single}.png"), mix);

            pair.Dispose();
            reveal.Dispose();
            check(active.Disposed && inactive.Disposed && appear.Disposed,
                $"Both states' widget instances are released with the segment ({description})");
        }

        static UiVector2 Center(UiRect box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);
        static uint Pixel(byte[] pixels, UiVector2 point)
        {
            var index = ((int)point.Y * width + (int)point.X) * 4;
            return (uint)(pixels[index] << 16 | pixels[index + 1] << 8 | pixels[index + 2]);
        }
    }

    private sealed class MarkerWidget(string label, UiVector2 size, UiColor color) : UiControlWidget
    {
        private UiVector2 _size = size;
        internal UiRect LastBounds { get; private set; }
        internal int Activations { get; private set; }
        internal bool Disposed { get; private set; }
        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context) => _size;

        internal void Resize(UiVector2 next)
        {
            _size = next;
            RequestRebuild();
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = context.ConstrainToLayout(_size);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            LastBounds = bounds;
            var input = ui.ProcessPlacedButton<UiReleaseButtonBehavior>(context, PrimaryInputId(label), bounds, out var key);
            if (input.Activated)
                Activations++;
            ui.PublishPlacedButton<UiReleaseButtonBehavior>(key, label, bounds);
            context.Frame(bounds, color, default, 0, 0);
        }

        protected override void OnDispose() => Disposed = true;
    }
}
