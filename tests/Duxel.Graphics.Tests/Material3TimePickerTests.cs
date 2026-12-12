using System.Globalization;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TimePickerTests
{
    internal static void Run(Action<bool, string> check)
    {
        var state = new Material3TimePickerState(14, 25, false, Material3TimePickerSelection.Minute);
        check(state.IsPm && state.IsInputValid && state.HourInput == 14 && state.MinuteInput == 25
            && state.Selection == Material3TimePickerSelection.Minute, "Material time picker initializes a shared valid time and selection");
        state.HourInput = 27;
        state.MinuteInput = 96;
        check(state.Time == new TimeOnly(14, 25) && state.HourInput == 27 && state.MinuteInput == 96 && !state.IsInputValid,
            "Material time picker keeps invalid input separate from the committed hour and minute");
        state.Minute = 42;
        check(state.MinuteInput == 42 && state.IsMinuteInputValid && !state.IsHourInputValid,
            "A programmatic minute update replaces only its own invalid input");
        state.HourInput = 12;
        check(state.IsInputValid && state.Time == new TimeOnly(12, 42), "Valid normalized afternoon input updates the committed hour");
        state.Time = new(0, 20, 30);
        check(state.Time == new TimeOnly(0, 20) && !state.IsPm, "Material state stores time with minute precision");
        state.HourInput = 12;
        check(!state.IsHourInputValid && state.Hour == 0, "A normalized afternoon value is invalid while the picker is in the morning period");
        state.Is24Hour = true;
        check(state.IsHourInputValid && state.HourInput == 0 && state.Selection == Material3TimePickerSelection.Minute,
            "Changing time format retains the valid time and active part and resets the hour draft");
        var rejected = false;
        try { state.Hour = 24; }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        check(rejected && state.Hour == 0, "An out-of-range programmatic committed hour is rejected");

        using var tree = new UiAccessibilityTree();
        var wakes = 0;
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        context.SetRequestFrameCallback(() => wakes++);
        ControlFontFixture.Configure(context);
        var toggleClicks = 0;
        using var layout = Dux.Column(new UiFlexOptions(Spacing: 12),
            Material.TimePicker(state, "Dial hours", "Dial minutes"),
            Material.TimeInput(state, "Hours to edit", "Minutes to edit",
                toggle: Material.Button("Switch entry mode", () => toggleClicks++)),
            Material.TimeScroll(state, "Hours wheel", "Minutes wheel"));
        var screen = new PickerScreen(layout);
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Frame()
        {
            context.NewFrame(new(1f / 60, new(680, 680), new(1, 1)), idle, new(0, 0, 680, 680), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name);
        void Dispatch(UiAccessibilityElement element, UiAccessibilityAction action, string? value = null)
        {
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, value, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not dispatch {action} to {element.Node.Name}.");
            Frame();
            Frame();
        }
        void Send(string name, UiAccessibilityAction action, string? value = null) => Dispatch(Find(name), action, value);

        Frame();
        var previousWakes = wakes;
        state.Time = new(15, 8);
        check(wakes > previousWakes, "External shared time writes wake an event-driven gallery");
        Frame();
        string Digits(int value) => UiPickerText.ShapeDigits(value.ToString("D2", CultureInfo.InvariantCulture), CultureInfo.CurrentCulture);
        check(Find("Hours to edit").Node.Value == Digits(15) && Find("Minutes to edit").Node.Value == Digits(8),
            "The state-backed input reflects external time changes");
        Send("Hours to edit", UiAccessibilityAction.SetValue, "29");
        check(state.HourInput == 29 && state.Hour == 15 && !state.IsInputValid && Find("Hours to edit").Node.Invalid,
            "The real hour editor publishes its invalid draft without overwriting the valid shared time");
        Send("Minutes to edit", UiAccessibilityAction.SetValue, "٣٧");
        check(state.Minute == 37 && state.HourInput == 29 && Find("Minutes to edit").Node.Value == "٣٧",
            "The real minute editor accepts localized digits while preserving the separate hour draft");
        state.Is24Hour = false;
        Frame();
        check(state.IsInputValid && Find("Hours to edit").Node.Value == Digits(3) && Find("Minutes to edit").Node.Value == "٣٧",
            "Switching to 12-hour controls refreshes the hour display but retains the other editor draft");
        Send("Hours to edit", UiAccessibilityAction.SetValue, "12");
        check(state.Hour == 12 && state.IsPm && state.IsInputValid, "Typing 12 in the afternoon maps to noon");
        Send("Switch entry mode", UiAccessibilityAction.Invoke);
        check(toggleClicks == 1 && state.Minute == 37, "The optional entry-mode toggle activates without altering the shared time");
        state.Selection = Material3TimePickerSelection.Hour;
        Frame();
        check(tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.RadioGroup && item.Node.Name == "Dial hours"),
            "An external selection change displays the shared state's hour dial");
        state.Minute = 59;
        Frame();
        var wheel = Find("Minutes wheel");
        var wrapped = tree.CaptureSnapshot().Elements.Single(item => item.Node.ParentId == wheel.Node.Id && item.Node.Name == Digits(0));
        Dispatch(wrapped, UiAccessibilityAction.Select);
        check(state.Time == new TimeOnly(12, 0) && Find("Minutes to edit").Node.Value == Digits(0),
            "Selecting the wrapped wheel minute updates the other editor through the shared state");
        VerifyDialInput(check);
        VerifyAnalogRendering(check);
        VerifyScopedDialAnimation(check);
        VerifyStyledTimeInput(check);
        VerifyStyledTimeWheel(check);
        VerifySelectedWheelGlyph(check);
        VerifyDialTabOrder(check, use24Hour: false);
        VerifyDialTabOrder(check, use24Hour: true);
        Material3TimeDialogTests.Run(check);
        VerifyWheelPaging(check);
        VerifyStatefulWheel(check);
        VerifyScopedWheelAnimation(check);
        VerifyCustomWheelItems(check);
        VerifyTimeEntryRendering(check);
        VerifyTimeThemeShapes(check);
    }

    private static readonly UiInputState Idle = new(new(-1, -1), false, false, false, false, false, false,
        0, 0, [], [], default, default);

    private static void VerifyStyledTimeInput(Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        var state = new Material3TimePickerState(14, 25, is24Hour: true);
        var messages = new Material3TimeInputMessages(Hour24: "Hour must be between 0 and 23");
        using var input = Material.TimeInput(state, new Material3TimeInputOptions(Messages: messages), "Input hour", "Input minute");
        var screen = new PickerScreen(input);
        var size = new UiVector2(520, 300);
        var reader = false;
        void Frame(UiInputState? events = null)
        {
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(1, 1)) { ScreenReaderEnabled = reader },
                events ?? Idle, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name);
        void Type(char character) => Frame(Idle with { CharEvents = [new(character)] });
        void Enter() => Frame(Idle with { KeyEvents = [new(UiKey.Enter, true, default)] });
        void Edit(string text)
        {
            var hour = Find("Input hour");
            if (tree.RequestAction(hour.Node.Id, hour.RuntimeId, UiAccessibilityAction.SetValue, text, wait: false)
                != UiAccessibilityResult.Success)
                throw new InvalidOperationException("The styled hour field rejected SetValue.");
            Frame();
            Frame();
        }
        Frame();
        var hour = Find("Input hour").Node;
        var minute = Find("Input minute").Node;
        check(hour.Role == UiAccessibilityRole.Edit && hour.Focused && hour.Bounds.Width == 96 && hour.Bounds.Height == 72
            && minute.Role == UiAccessibilityRole.RadioButton, "Standard time input uses one focused 96 × 72 editor and one selection face");
        Type('1');
        Type('3');
        Frame();
        check(state.Hour == 13 && state.Selection == Material3TimePickerSelection.Minute
            && Find("Input minute").Node is { Role: UiAccessibilityRole.Edit, Focused: true },
            "A valid two-digit hour advances keyboard input to minutes");
        var trigger = Find("Input hour").Node.Bounds;
        var pointer = Idle with { MousePosition = new(trigger.X + trigger.Width / 2, trigger.Y + trigger.Height / 2) };
        Frame(pointer with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(pointer with { LeftMouseReleased = true });
        Frame();
        check(state.Selection == Material3TimePickerSelection.Hour && Find("Input hour").Node is { Role: UiAccessibilityRole.Edit, Focused: true },
            "A pointer press on the inactive time face focuses its editor");

        reader = true;
        Edit("99");
        Enter();
        Frame();
        check(state.Hour == 13 && state.HourInput == 99 && state.Selection == Material3TimePickerSelection.Hour
            && Find("Input hour").Node is { Focused: true, Invalid: true, ValidationMessage: "Hour must be between 0 and 23" },
            "Invalid hours announce the configured input error and Enter preserves the focused draft");
        Edit("١٥");
        check(state.Hour == 15 && state.IsInputValid && state.Selection == Material3TimePickerSelection.Hour
            && Find("Input hour").Node.Value == "١٥", "Localized hour digits commit without departing the screen reader's current editor");
        Edit("14");
        var target = Find("Input hour");
        if (tree.RequestTextSelection(target.Node.Id, target.RuntimeId, new(target.Node.TextInfo!.Content, 1, 1), wait: false)
            != UiAccessibilityResult.Success)
            throw new InvalidOperationException("Could not position the caret between the hour digits.");
        Frame();
        check(Find("Input hour").Node.TextInfo is { CaretUtf16: 1, AnchorUtf16: 1 },
            "The hour editor publishes the collapsed caret between the first and second digits");
        Type('2');
        Frame();
        check(state.Hour == 14 && state.HourInput == 24 && Find("Input hour").Node.Value == "24"
            && state.Selection == Material3TimePickerSelection.Hour,
            "Inserting between two hour digits keeps the inserted and trailing digits and preserves the last valid time");
        Edit("15");
        Enter();
        Frame();
        check(state.Selection == Material3TimePickerSelection.Minute && Find("Input minute").Node.Focused,
            "Explicit Enter on a valid hour advances for a screen reader user");

        reader = false;
        state.Is24Hour = false;
        state.Selection = Material3TimePickerSelection.Hour;
        Frame();
        Type('7');
        Frame();
        check(state.Hour == 19 && state.Selection == Material3TimePickerSelection.Minute,
            "A single 7 advances in 12-hour mode and retains the afternoon period");
    }

    private static void VerifyStyledTimeWheel(Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        var state = new Material3TimePickerState(23, 59, is24Hour: true);
        using var wheel = Material.TimeScroll(state, new Material3TimeScrollOptions(), "Wheel hour", "Wheel minute");
        var screen = new PickerScreen(wheel);
        var size = new UiVector2(520, 300);
        void Frame(UiInputState? events = null)
        {
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(1, 1)), events ?? Idle,
                new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityNode Find(string name) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name).Node;
        Frame();
        var hour = Find("Wheel hour");
        var minute = Find("Wheel minute");
        var items = tree.CaptureSnapshot().Elements.Where(item => item.Node.ParentId == minute.Id).Select(item => item.Node).ToArray();
        check(hour.Bounds.Width == 100 && hour.Bounds.Height == 120 && minute.Bounds.X > hour.Bounds.X
            && items.Select(item => item.Name).SequenceEqual(["58", "59", "00"])
            && items[1].Bounds.Height == 52 && items[1].Selected == true,
            "The contained wheel keeps 52-unit row pitch, 120-unit clipping and the wrapped neighbors");
        check(items.All(item => item.Hint == "Wheel minute " + item.Name), "TimeScroll options expose their local hour or minute label");
        var pointer = Idle with { MousePosition = new(minute.Bounds.X + 30, minute.Bounds.Y + 60) };
        Frame(pointer with { MouseWheel = -1 });
        check(state.Minute == 0 && state.Hour == 23, "A mouse wheel step wraps minutes without changing the hour");
        Frame(pointer with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(pointer with { LeftMouseReleased = true });
        Frame(pointer with { KeyEvents = [new(UiKey.UpArrow, true, default)] });
        check(state.Minute == 0 && context.State.NextScheduledFrameTimeSeconds.HasValue,
            "Keyboard paging schedules its spring before the nearest value changes");
        for (var index = 0; index < 24; index++) Frame();
        check(state.Minute == 59, "Keyboard movement wraps the focused wheel through midnight");
    }

    private static void VerifyWheelPaging(Action<bool, string> check)
    {
        const int width = 320, height = 265;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Dark);
        fixture.Context.SetAccessibilityTree(tree);
        var value = new UiState<int>(2);
        using var wheel = Material.ScrollField("Motion wheel", value.Binding, 0, 4, wrap: false, width: 100);
        byte[] Frame(UiInputState? events = null, float seconds = 1f / 60, bool reduced = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            wheel.Render(ui);
        }, events ?? Idle, deltaTime: seconds, prefersReducedMotion: reduced);
        UiAccessibilityNode Selected() => tree.CaptureSnapshot().Elements.Single(item => item.Node.Selected == true).Node;
        var initial = Frame();
        var centered = Selected().Bounds;
        var center = new UiVector2(centered.X + centered.Width / 2, centered.Y + centered.Height / 2);
        UiInputState Point(float delta, bool hold = false, bool press = false, bool release = false) => Idle with
        {
            MousePosition = center with { Y = center.Y + delta },
            LeftMouseDown = hold,
            LeftMousePressed = press,
            LeftMouseReleased = release
        };
        Frame(Point(0, hold: true, press: true));
        var slow = Frame(Point(-15, hold: true), .16f);
        check(value.Value == 2 && MathF.Abs(Selected().Bounds.Y - centered.Y + 15) < .1f
            && !initial.AsSpan().SequenceEqual(slow), "A slow drag moves real wheel pixels before crossing the half-row selection threshold");
        Frame(Point(-15, release: true), .15f);
        var settling = Frame(Point(-15), .03f);
        Frame(seconds: .6f);
        var settled = Frame(seconds: .6f);
        check(!slow.AsSpan().SequenceEqual(settling) && initial.AsSpan().SequenceEqual(settled)
            && value.Value == 2 && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "A slow short release springs back to the original center and stops scheduling frames");

        Frame(Point(0, hold: true, press: true));
        Frame(Point(-18, hold: true), .016f);
        Frame(Point(-18, release: true), .016f);
        Frame(Point(-18), .6f);
        check(value.Value == 3 && Selected().Bounds == centered, "A fast short fling advances one wheel page and snaps to its center");
        Frame(Point(0, hold: true, press: true));
        Frame(Point(-31, hold: true), .16f);
        check(value.Value == 4 && Selected().Bounds.Y > centered.Y,
            "A slow drag that crosses a half row updates the value before release");
        Frame(Point(-31, release: true), .16f);
        Frame(Point(-31), .6f);
        Frame(Point(0, hold: true, press: true));
        Frame(Point(-85, hold: true));
        Frame(Point(-85, release: true));
        check(value.Value == 4 && Selected().Bounds == centered, "Dragging past a finite wheel boundary keeps the last value centered");

        value.Value = 2;
        Frame();
        Frame(Point(0, hold: true, press: true), reduced: true);
        Frame(Point(-18, hold: true), reduced: true);
        Frame(Point(-18, release: true), reduced: true);
        check(value.Value == 3 && Selected().Bounds == centered && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "Reduced motion settles a fast release immediately");
        Frame(Point(0, hold: true, press: true));
        Frame(Point(18, hold: true));
        Frame(Point(18, release: true));
        value.Value = 1;
        Frame(Point(18), .6f);
        check(value.Value == 1 && Selected().Bounds == centered,
            "An external value change cancels the pending wheel snap");
    }

    private static void VerifyStatefulWheel(Action<bool, string> check)
    {
        const int width = 315, height = 250;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var state = new Material3ScrollFieldState(7, 1);
        var inactive = new UiColor(24, 80, 235);
        var active = new UiColor(246, 91, 42);
        using var wheel = Material.ScrollField("Wheel with state", state,
            new Material3ScrollFieldOptions(Width: 100, Colors: new(Content: inactive, SelectedContent: active)),
            itemAccessibleName: value => $"Option {value}");
        var disabledState = new Material3ScrollFieldState(7, 2);
        using var disabled = Material.ScrollField("Disabled wheel", disabledState, new(Enabled: false));
        byte[] Frame(float elapsed = 1f / 60, bool reduced = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            wheel.Render(ui);
            disabled.Render(ui);
        }, Idle, deltaTime: elapsed, prefersReducedMotion: reduced);
        UiAccessibilityElement Find(string label) => tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == label);

        _ = Frame();
        var root = Find("Wheel with state").Node;
        check(state.SelectedOption == 1 && state.TargetOption == 1 && !state.IsScrollInProgress
            && root is { Value: "Option 1", Range: { Minimum: 0, Maximum: 6, Value: 1, SmallChange: 1, Vertical: true } },
            "Stateful ScrollField exposes its localized selected value and adjustable range");
        var index = 0;
        state.Changed += () => index++;
        state.ScrollToOption(2);
        var start = Frame();
        var middle = Frame(.025f);
        var end = Frame(.45f);
        var selected = Find("Option 2").Node;
        var change = 0;
        var activePixels = 0;
        for (var y = (int)selected.Bounds.Y; y < (int)(selected.Bounds.Y + selected.Bounds.Height); y++)
        for (var x = (int)selected.Bounds.X; x < (int)(selected.Bounds.X + selected.Bounds.Width); x++)
        {
            var pixel = (y * width + x) * 4;
            var first = start.AsSpan(pixel, 4);
            var during = middle.AsSpan(pixel, 4);
            var final = end.AsSpan(pixel, 4);
            if (!during.SequenceEqual(first) && !during.SequenceEqual(final))
                change++;
            if (final[0] == 246 && final[1] == 91 && final[2] == 42)
                activePixels++;
        }
        check(index > 0 && state.SelectedOption == 2 && selected.Selected == true && !state.IsScrollInProgress
            && change > 15 && activePixels > 0, $"Vulkan changes selected wheel ink and typography through intermediate pixels ({change}, {activePixels})");

        state.AnimateScrollToOption(4);
        Frame();
        check(state.SelectedOption == 2 && state.TargetOption == 4 && state.IsScrollInProgress
            && Find("Wheel with state").Node.Range?.Value == 4,
            "An animated request publishes its target while the nearest option is still moving");
        Frame(.07f);
        check(state.SelectedOption is > 2 and <= 4 && state.IsScrollInProgress,
            "The nearest option follows the running programmatic scroll");
        Frame(.6f);
        check(state.SelectedOption == 4 && state.TargetOption == 4 && !state.IsScrollInProgress,
            "A completed programmatic scroll leaves the target selected at rest");

        var element = Find("Wheel with state");
        check(tree.RequestRangeValue(element.Node.Id, element.RuntimeId, 5.8, wait: false) == UiAccessibilityResult.Success,
            "The wheel accepts an accessibility request within its numeric range");
        Frame();
        check(Find("Wheel with state").Node is { Value: "Option 6", Range: { Value: 6 } }
            && state.TargetOption == 6 && state.IsScrollInProgress, "Accessibility rounds the request and exposes its animated target");
        state.SelectedOption = -8;
        Frame(reduced: true);
        check(state.SelectedOption == 0 && state.TargetOption == 0 && !state.IsScrollInProgress
            && Find("Option 0").Node.Selected == true, "An explicit option cancels a pending animation and clamps to the valid range");
        element = Find("Disabled wheel");
        tree.RequestRangeValue(element.Node.Id, element.RuntimeId, 6, wait: false);
        Frame();
        check(disabledState.SelectedOption == 2 && !element.Node.Enabled,
            "Disabled ScrollField exposes its range and declines accessibility edits");
        disabledState.ScrollToOption(6);
        Frame();
        check(disabledState.SelectedOption == 6 && !disabledState.IsScrollInProgress,
            "A programmatic jump can still move a disabled field");
    }

    private static void VerifyScopedWheelAnimation(Action<bool, string> check)
    {
        const int width = 220, height = 160;
        using var fixture = new PresentationReuseTests.Fixture(1, false, PresentationTestPlatform.CreatePixelSized(width, height),
            useR8ParagraphCoverage: true, useProjectedGlyphText: true);
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var state = new Material3ScrollFieldState(12, 5);
        var active = new UiColor(190, 26, 42);
        var inactive = new UiColor(27, 59, 143);
        using var wheel = Material.MaterialTheme(Material.ScrollField("Themed wheel", state,
            new(Width: 100, Colors: new(Container: new(255, 255, 255), Content: inactive, SelectedContent: active))),
            new(Typography:
            [
                new(Material3TextStyle.DisplayMedium, new(29, 60) { LetterSpacing = 1 }),
                new(Material3TextStyle.DisplayLargeEmphasized, new(51, 94, UiTextWeight.Bold) { LetterSpacing = 3 })
            ]) { SpringScheme = new(FastSpatial: new(1, 25), FastEffects: new(1, 3600)) });

        UiDrawData Frame(float elapsed = 1f / 60, bool reduced = false) => fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            wheel.Render(ui);
        }, Idle, deltaTime: elapsed, prefersReducedMotion: reduced);
        UiRect Selected() => tree.CaptureSnapshot().Elements.Single(item => item.Node.Selected == true).Node.Bounds;
        float LineHeight(UiDrawData draw, UiRect row)
        {
            var center = row.Y + row.Height / 2;
            return draw.DrawLists.SelectMany(list => list.Commands).Select(command => command.ClipRect)
                .Where(clip => clip.X >= row.X && clip.X + clip.Width <= row.X + row.Width &&
                    MathF.Abs(clip.Y + clip.Height / 2 - center) < .5f && clip.Height < 110)
                .Select(clip => clip.Height).DefaultIfEmpty().Max();
        }

        using (var frame = Frame())
            check(LineHeight(frame, Selected()) == 94, "The selected wheel row uses the scoped emphasized line height at rest");
        state.ScrollToOption(6);
        using (var frame = Frame()) { }
        using (var frame = Frame(.18f))
        {
            var row = Selected();
            var line = LineHeight(frame, row);
            var pixels = fixture.Render(frame);
            var settledInk = false;
            for (var y = (int)row.Y; y < (int)(row.Y + row.Height) && !settledInk; y++)
            for (var x = (int)row.X; x < (int)(row.X + row.Width) && !settledInk; x++)
            {
                var offset = (y * width + x) * 4;
                settledInk = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(offset, 4)) == active.Rgba;
            }
            check(line is > 60 and < 94 && settledInk,
                $"FastEffects ink settles independently while typography interpolates between scoped values (line={line}, ink={settledInk})");
        }
        state.ScrollToOption(5);
        using (var frame = Frame(reduced: true))
            check(LineHeight(frame, Selected()) == 94, "Reduced motion immediately applies the selected scoped font after retargeting");
    }

    private static void VerifySelectedWheelGlyph(Action<bool, string> check)
    {
        const int width = 260, height = 160, referenceOffset = 120;
        var fill = new UiColor(255, 255, 255);
        var ink = new UiColor(20, 30, 60);
        using var fixture = new PresentationReuseTests.Fixture(1, false, PresentationTestPlatform.CreatePixelSized(width, height),
            useR8ParagraphCoverage: true, useProjectedGlyphText: true);
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        using var wheel = Material.ScrollField("Seconds", new Material3ScrollFieldState(60, 53),
            new(Colors: new(Container: fill, Content: fill, SelectedContent: ink)));
        using var draw = fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            wheel.Render(ui);
            var context = new UiControlContext(ui);
            using var type = context.BeginTypography<UiRegularTypeface, WheelSelectionText>();
            var line = new UiRect(8 + referenceOffset, 68 - type.LineHeight / 2, 84, type.LineHeight);
            context.Frame(new(8 + referenceOffset, 8, 84, 120), fill, default, 0, 0);
            context.TypographyButtonText("53", line, context.MeasureText("53"), ink);
        }, Idle, prefersReducedMotion: true);
        var pixels = fixture.Render(draw);
        var item = tree.CaptureSnapshot().Elements.Single(element => element.Node is { Name: "53", Selected: true }).Node.Bounds;
        var expectedLineHeight = WheelSelectionText.LineHeight;
        var expectedClip = item with { Y = item.Y + (item.Height - expectedLineHeight) / 2, Height = expectedLineHeight };
        var fullLine = draw.DrawLists.SelectMany(list => list.Commands).Any(command => command.ClipRect == expectedClip);
        var different = 0;
        var selectedInk = 0;
        for (var y = 36; y < 100; y++)
        for (var x = 20; x < 80; x++)
        {
            var actual = pixels.AsSpan((y * width + x) * 4, 3);
            var expected = pixels.AsSpan((y * width + x + referenceOffset) * 4, 3);
            if (!actual.SequenceEqual(expected))
                different++;
            if (actual[0] < 180)
                selectedInk++;
        }
        check(item.Height == 52 && fullLine && selectedInk > 0 && different == 0,
            $"Selected ScrollField 53 matches the complete 64-unit line ({selectedInk} ink pixels, {different} differences, full clip {fullLine})");
    }

    private readonly struct WheelSelectionText : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.DisplayLarge);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private static void VerifyCustomWheelItems(Action<bool, string> check)
    {
        const int width = 320, height = 300;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        var state = new Material3ScrollFieldState(1000, 51);
        var source = new UiInteractionSource();
        var created = 0;
        var disposed = 0;
        var itemStates = new Dictionary<int, Material3ScrollFieldItem>();
        var items = new Material3ScrollFieldItems(item =>
        {
            created++;
            itemStates[item.Index] = item;
            return new WheelItemPaint(item, () => disposed++);
        }, index => $"Option number {index}");
        using var control = Material.ScrollField("Custom wheel", items, state, new(Width: 110) { InteractionSource = source });
        var disabledState = new Material3ScrollFieldState(2);
        using var disabled = Material.ScrollField("Disabled custom wheel", items, disabledState, new(Enabled: false, Wrap: false));
        byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            control.Render(ui);
            disabled.Render(ui);
        }, input ?? Idle, prefersReducedMotion: true);
        UiAccessibilityNode Find(string name) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name).Node;

        var pixels = Frame();
        var wheel = Find("Custom wheel");
        var selected = Find("Option number 51");
        var itemHeight = selected.Bounds.Height;
        var beyondRow = ((int)(selected.Bounds.Y - 3) * width + (int)(selected.Bounds.X + selected.Bounds.Width / 2 - 20)) * 4;
        check(created == 5 && selected is { Selected: true, Role: UiAccessibilityRole.Option } && itemHeight == 52
            && pixels.AsSpan(beyondRow, 3).SequenceEqual(new byte[] { 197, 33, 92 }),
            "A large wheel realizes only visible items and paints a tall custom item beyond its accessible row");
        check(!itemStates[0].Enabled && !Find("Disabled custom wheel").Enabled && itemStates[51].Selected,
            "Custom content receives disabled and selected state from its owning wheel");

        var originalItem = itemStates[52];
        var point = new UiVector2(wheel.Bounds.X + wheel.Bounds.Width / 2, wheel.Bounds.Y + wheel.Bounds.Height / 2);
        var mouse = Idle with { MousePosition = point };
        var hover = Frame(mouse);
        check((source.Active & UiInteraction.Hover) != 0 && !hover.AsSpan().SequenceEqual(pixels),
            "The shared interaction source and Vulkan indication both show wheel hover");
        Frame(mouse with { LeftMousePressed = true, LeftMouseDown = true });
        check((source.Active & (UiInteraction.Press | UiInteraction.Focus)) == (UiInteraction.Press | UiInteraction.Focus),
            "The shared source publishes pointer press and focus");
        Frame(mouse with { MousePosition = point with { Y = point.Y - 34 }, LeftMouseDown = true });
        check((source.Active & UiInteraction.Drag) != 0 && state.SelectedOption == 52
            && ReferenceEquals(itemStates[52], originalItem) && originalItem.Selected && !itemStates[51].Selected,
            "Dragging changes the custom item state without replacing an item that stays visible");
        Frame(mouse with { MousePosition = point with { Y = point.Y - 34 }, LeftMouseReleased = true });
        check((source.Active & (UiInteraction.Drag | UiInteraction.Press)) == 0,
            "Releasing the pointer removes the wheel press and drag contributions");

        state.ScrollToOption(850);
        Frame();
        check(Find("Option number 850").Selected == true && disposed > 0 && created - disposed == 5,
            "A distant jump retires the prior rows and preserves only the bounded visible set");
        var neighbor = Find("Option number 849").Bounds;
        var onNeighbor = Idle with { MousePosition = new(neighbor.X + neighbor.Width / 2, neighbor.Y + neighbor.Height / 2) };
        Frame(onNeighbor with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(onNeighbor with { LeftMouseReleased = true });
        check(state.SelectedOption == 849 && Find("Option number 849").Selected == true,
            "Clicking a custom item's actual row selects it through the wheel");
        using var external = source.Begin(UiInteraction.Hover);
        control.Dispose();
        check(source.Active == UiInteraction.Hover && created - disposed == 2,
            "Disposal releases the wheel's owned items and interactions while another producer remains active");
    }

    private sealed class WheelItemPaint(Material3ScrollFieldItem state, Action disposed) : UiControlWidget
    {
        protected override UiVector2 MeasureContent(UiControlContext context) =>
            context.ConstrainToLayout(new(state.Selected ? 54 : 22, 64));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var color = !state.Enabled ? new UiColor(100, 100, 100)
                : state.Selected ? new UiColor(197, 33, 92) : new UiColor(29, 111, 171);
            context.Frame(new(origin.X, origin.Y, size.X, size.Y), color, default, 0, 0);
            ui.FinishLayoutBox(origin, size);
        }

        protected override void OnDispose() => disposed();
    }

    private static void VerifyTimeEntryRendering(Action<bool, string> check)
    {
        const int width = 476, height = 320;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var state = new Material3TimePickerState(12, 59, is24Hour: false);
        var tint = new UiColor(94, 48, 129);
        var shape = new Material3TimePickerShapes(TimeField: new(TopStart: new(24), BottomEnd: new(24)));
        using var input = Material.TimeInput(state, new Material3TimeInputOptions(Material3TimePickerStyle.Vibrant),
            "Vibrant hour", "Vibrant minute");
        using var uncontainedInput = Material.TimeInput(state, new Material3TimeInputOptions(Shapes: shape),
            "Loose hour", "Loose minute", toggle: Material.IconButton("Keyboard mode", Material3Symbol.More, static () => { }));
        using var wheel = Material.TimeScroll(state, new Material3TimeScrollOptions(Colors: new(Container: tint), Shapes: shape),
            "Loose wheel hour", "Loose wheel minute", toggle: Material.IconButton("Wheel mode", Material3Symbol.More, static () => { }));
        byte[] Render(UiWidget content, bool rtl = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            content.Render(ui);
        });
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name).Node.Bounds;
        static UiColor Pixel(byte[] frame, float x, float y) => new(System.Buffers.Binary.BinaryPrimitives
            .ReadUInt32LittleEndian(frame.AsSpan(((int)y * width + (int)x) * 4, 4)));
        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var scheme = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            var numeric = Render(input);
            var hour = Bounds("Vibrant hour");
            check(hour.Height == 120 && Pixel(numeric, hour.X + 12, hour.Y + 16) == scheme.SurfaceContainerLowest,
                $"Vibrant input paints the 120-unit container in Vulkan (dark={dark})");
            _ = Render(uncontainedInput, rtl: true);
            hour = Bounds("Loose hour");
            var minute = Bounds("Loose minute");
            var toggle = Bounds("Keyboard mode");
            check(hour.Height == 136 && hour.X < minute.X && toggle.X < hour.X && toggle.Y > Bounds("PM").Y,
                $"Uncontained input places the toggle at the logical end and keeps numeric order in RTL (dark={dark})");
            var wheelFrame = Render(wheel);
            hour = Bounds("Loose wheel hour");
            toggle = Bounds("Wheel mode");
            check(hour.Height == 136 && toggle.X > hour.X && toggle.Y > Bounds("PM").Y
                && Pixel(wheelFrame, hour.X + 12, hour.Y + 16) == tint && Pixel(wheelFrame, hour.X + 2, hour.Y + 2) != tint,
                $"Uncontained wheel uses the larger clipped surface, custom ink and side toggle (dark={dark})");
        }
        var forced = new UiForcedColorPalette(new(4, 8, 16), new(240, 230, 220), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        fixture.Context.SetTheme(forced.Apply(Material3Theme.Dark.Theme));
        var contrast = Render(wheel, rtl: true);
        var firstField = Bounds("Loose wheel hour");
        var secondField = Bounds("Loose wheel minute");
        check(firstField.X < secondField.X && Bounds("Wheel mode").X < firstField.X
            && Pixel(contrast, firstField.X + 12, firstField.Y + 16) == forced.Canvas,
            "Forced colors preserve wheel contrast and right-to-left period and toggle placement");
    }

    private static void VerifyTimeThemeShapes(Action<bool, string> check)
    {
        const int width = 610, height = 455;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var tint = new UiColor(23, 110, 145);
        var shapes = new Material3ThemeShapes(
            Small: new(Corners: new(TopStart: new(24)), CutCorners: true),
            Large: new(Corners: new(TopEnd: new(24)), CutCorners: true));
        var state = new Material3TimePickerState(12, 59, is24Hour: true);
        foreach (var style in new[] { Material3TimePickerStyle.Standard, Material3TimePickerStyle.Vibrant })
        foreach (var analog in new[] { false, true })
        foreach (var useOverride in new[] { false, true })
        {
            var explicitShapes = useOverride ? new Material3TimePickerShapes(TimeField: new()) : null;
            var control = analog
                ? Material.TimePicker(state, new Material3TimePickerOptions(style, Material3TimePickerLayout.Vertical,
                    new(TimeSelectorContainer: tint, TimeSelectorSelectedContainer: tint), explicitShapes), "Hour", "Minute")
                : Material.TimeInput(state, new Material3TimeInputOptions(style,
                    Colors: new(Container: tint, FocusedContainer: tint), Shapes: explicitShapes), "Hour", "Minute");
            using var content = Material.MaterialTheme(control, new(Shapes: shapes));
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                using var direction = ui.BeginFluentProvider(null, direction: UiFlowDirection.RightToLeft);
                content.Render(ui);
            }, input: null, prefersReducedMotion: true);
            bool HasTint(float x, float y) => new UiColor(System.Buffers.Binary.BinaryPrimitives
                .ReadUInt32LittleEndian(pixels.AsSpan(((int)y * width + (int)x) * 4, 4))) == tint;
            var fields = tree.CaptureSnapshot().Elements.Where(item =>
                item.Node.Name is "Hour" or "Minute" && item.Node.Role != UiAccessibilityRole.RadioGroup).ToArray();
            check(fields.Length == 2 && fields.All(item =>
            {
                var bounds = item.Node.Bounds;
                return HasTint(bounds.X + 4, bounds.Y + 5) == (useOverride || style == Material3TimePickerStyle.Vibrant) &&
                    HasTint(bounds.X + bounds.Width - 5, bounds.Y + 5) == (useOverride || style == Material3TimePickerStyle.Standard) &&
                    HasTint(bounds.X + bounds.Width / 2, bounds.Y + 5);
            }), $"Time fields use the correct scoped shape in RTL (style={style}, analog={analog}, override={useOverride})");
        }
    }

    private static void VerifyDialInput(Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        var state = new Material3TimePickerState(14, 25, false);
        using var picker = Material.TimePicker(state, new Material3TimePickerOptions(Layout: Material3TimePickerLayout.Vertical),
            "Dial hours", "Dial minutes");
        var screen = new PickerScreen(picker);
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var size = new UiVector2(440, 460);
        void Frame(UiInputState? input = null, double elapsed = 1d / 60, bool reader = false, bool reduced = false)
        {
            context.NewFrame(new UiFrameInfo((float)elapsed, size, new(1, 1))
            {
                ScreenReaderEnabled = reader, PrefersReducedMotion = reduced
            }, input ?? idle, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Dial(string name) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Role == UiAccessibilityRole.RadioGroup && item.Node.Name == name);
        UiVector2 Point(string group, int tick, float reach = 101f / 256)
        {
            var bounds = Dial(group).Node.Bounds;
            var angle = MathF.Tau * tick / 60;
            return new(bounds.X + bounds.Width * (.5f + MathF.Sin(angle) * reach),
                bounds.Y + bounds.Height * (.5f - MathF.Cos(angle) * reach));
        }
        void Click(UiVector2 point, bool reader = false)
        {
            Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true }, reader: reader);
            Frame(idle with { MousePosition = point, LeftMouseReleased = true }, reader: reader);
        }
        Frame();
        Click(Point("Dial hours", 15));
        check(state.Hour == 15 && state.Selection == Material3TimePickerSelection.Hour
            && context.State.NextScheduledFrameTimeSeconds.HasValue,
            "A pointer hour tap selects the hour and schedules the delayed minute advance");
        for (var i = 0; i < 8; i++) Frame();
        check(state.Selection == Material3TimePickerSelection.Minute && Dial("Dial minutes").Node.Bounds.Width > 0,
            "The idle deadline advances the analog face to minutes");
        Click(Point("Dial minutes", 17));
        check(state.Minute == 15, "A minute tap between labels rounds to the nearest five minutes");
        Frame(idle with { MousePosition = Point("Dial minutes", 15), LeftMouseDown = true, LeftMousePressed = true });
        var dragged = Point("Dial minutes", 23);
        Frame(idle with { MousePosition = dragged, LeftMouseDown = true });
        Frame(idle with { MousePosition = dragged, LeftMouseReleased = true });
        check(state.Minute == 23, "A minute drag selects individual minute positions");
        state.Selection = Material3TimePickerSelection.Hour;
        state.Is24Hour = true;
        Frame(reader: true);
        Click(Point("Dial hours", 5, 69f / 256), reader: true);
        for (var i = 0; i < 8; i++) Frame(reader: true);
        check(state.Hour == 13 && state.Selection == Material3TimePickerSelection.Hour,
            "The inner 24-hour ring selects the afternoon hour without advancing for a screen reader");
        Click(Point("Dial hours", 0), reader: true);
        check(state.Hour == 0, "The outer 24-hour ring selects midnight at the top of the dial");
        Click(Point("Dial hours", 0, 69f / 256), reader: true);
        check(state.Hour == 12, "The inner 24-hour ring selects noon at the top of the dial");
        var hourDial = Dial("Dial hours");
        var eight = tree.CaptureSnapshot().Elements.Single(item => item.Node.ParentId == hourDial.Node.Id && item.Node.Name == "8");
        check(tree.RequestAction(eight.Node.Id, eight.RuntimeId, UiAccessibilityAction.Select, wait: false) == UiAccessibilityResult.Success,
            "The visible clock hour accepts an accessibility selection");
        Frame();
        check(state.Hour == 8 && state.Selection == Material3TimePickerSelection.Hour,
            "Accessibility selection retains the hour face");
        var afterSelect = Dial("Dial hours").Node.Id;
        var focusedHour = tree.CaptureSnapshot().Elements.Single(item => item.Node.ParentId == afterSelect && item.Node.Name == "8");
        if (tree.RequestAction(focusedHour.Node.Id, focusedHour.RuntimeId, UiAccessibilityAction.Focus, wait: false)
            != UiAccessibilityResult.Success)
            throw new InvalidOperationException("Could not focus a clock hour.");
        Frame();
        Frame(idle with { KeyEvents = [new(UiKey.RightArrow, true, KeyModifiers.None)] });
        check(state.Hour == 8 && tree.CaptureSnapshot().Elements.Any(item =>
            item.Node.ParentId == afterSelect && item.Node is { Name: "9", Focused: true }),
            "The dial arrows move keyboard focus without committing the focused hour");
        Frame(idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] });
        check(state.Hour == 9 && state.Selection == Material3TimePickerSelection.Hour,
            "Enter commits the focused hour without forcing the minute face");

        state.Selection = Material3TimePickerSelection.Minute;
        state.Minute = 23;
        Frame();
        var minuteDial = Dial("Dial minutes").Node.Id;
        var marks = tree.CaptureSnapshot().Elements.Where(item => item.Node.ParentId == minuteDial).ToArray();
        check(marks.Select(item => item.Node.Name).Order().SequenceEqual(Enumerable.Range(0, 12).Select(i => (i * 5).ToString()).Order())
            && marks.Single(item => item.Node.Selected == true).Node.Name == "25",
            "Only the twelve visible minute marks enter the accessibility tree and precise time maps to the closest mark");
        var nearest = marks.Single(item => item.Node.Name == "25");
        if (tree.RequestAction(nearest.Node.Id, nearest.RuntimeId, UiAccessibilityAction.Focus, wait: false)
            != UiAccessibilityResult.Success)
            throw new InvalidOperationException("Could not focus the nearest visible minute mark.");
        Frame();
        Frame(idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] });
        check(state.Minute == 25, "Explicitly activating the rounded minute mark commits that mark's exact value");
    }

    private static void VerifyDialTabOrder(Action<bool, string> check, bool use24Hour)
    {
        using var tree = new UiAccessibilityTree();
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        var state = new Material3TimePickerState(14, 23, use24Hour);
        var options = new Material3TimePickerOptions(Layout: use24Hour
            ? Material3TimePickerLayout.Horizontal : Material3TimePickerLayout.Vertical);
        using var layout = Dux.Column(new UiFlexOptions(Spacing: 4), Material.TextButton("Before clock", () => { }),
            Material.TimePicker(state, options, "Dial hour", "Dial minute"), Material.TextButton("After clock", () => { }));
        var screen = new PickerScreen(layout);
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var size = new UiVector2(620, 550);
        void Frame(params UiKeyEvent[] keys)
        {
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(1, 1)) { PrefersReducedMotion = true },
                idle with { KeyEvents = keys }, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        string? Focused() => tree.CaptureSnapshot().Elements.FirstOrDefault(item => item.Node.Focused).Node.Name;
        void Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Frame(new UiKeyEvent(key, true, modifiers));
            Frame(new UiKeyEvent(key, false, modifiers));
            Frame();
        }
        var mode = use24Hour ? "24-hour" : "12-hour";
        void Expect(string expected, string action) => check(Focused() == expected,
            $"{mode} {action} focuses {expected} (actual {Focused() ?? "none"})");
        Frame();
        Key(UiKey.Tab);
        Expect("Before clock", "start");
        Key(UiKey.Tab);
        Expect("Dial hour", "Tab from preceding button");
        Key(UiKey.Tab);
        Expect("Dial minute", "Tab from hour selector without entering the dial");
        Key(UiKey.Tab);
        Expect(use24Hour ? "After clock" : "PM", "Tab from minute selector without entering the dial");
        Key(UiKey.Tab, KeyModifiers.Shift);
        Expect("Dial minute", "Shift+Tab from next control skips the dial");
        Key(UiKey.Tab, KeyModifiers.Shift);
        Key(UiKey.Enter);
        Expect(use24Hour ? "14" : "2", "Enter on the already selected hour selector");
        Key(UiKey.Tab, KeyModifiers.Shift);
        Expect("Dial hour", "Shift+Tab from hours dial");
        Key(UiKey.Space);
        Expect(use24Hour ? "14" : "2", "Space on the hour selector");
        Key(UiKey.Tab);
        Expect("Dial minute", "Tab from hours dial");
        check(state.Hour == 14 && state.Selection == Material3TimePickerSelection.Hour,
            $"{mode} Tab out of hours does not change the face or value");
        Key(UiKey.Enter);
        Expect("25", "Enter on minute selector");
        check(state.Minute == 23 && state.Selection == Material3TimePickerSelection.Minute,
            $"{mode} entering the minute dial keeps the precise minute");
        Key(UiKey.Tab, KeyModifiers.Shift);
        Expect("Dial minute", "Shift+Tab from minutes dial");
        Key(UiKey.Enter);
        Key(UiKey.Tab);
        Expect(use24Hour ? "After clock" : "PM", "Tab from minutes dial");
        check(state.Minute == 23, $"{mode} traversing the dial does not select the focused mark");
    }

    private static void VerifyAnalogRendering(Action<bool, string> check)
    {
        const int width = 610, height = 455;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var state = new Material3TimePickerState(14, 12, false);
        var dialInk = new UiColor(82, 47, 115);
        var selectedInk = new UiColor(209, 150, 86);
        var faceInk = new UiColor(130, 56, 87);
        var corners = new Material3SurfaceCorners(TopStart: new(Radius: 24), BottomEnd: new(Radius: 28));
        using var flat = Material.TimePicker(state, new Material3TimePickerOptions(Layout: Material3TimePickerLayout.Vertical),
            "Standard hours", "Standard minutes");
        using var vibrant = Material.TimePicker(state, new Material3TimePickerOptions(Material3TimePickerStyle.Vibrant,
            Material3TimePickerLayout.Horizontal,
            new Material3TimePickerColors(ClockDial: dialInk, Selector: selectedInk, TimeSelectorSelectedContainer: faceInk),
            new Material3TimePickerShapes(TimeField: corners)), "Vibrant hours", "Vibrant minutes");
        byte[] Render(UiWidget picker, bool reduced = true, float elapsed = 1f / 60) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            picker.Render(ui);
        }, input: null, prefersReducedMotion: reduced, deltaTime: elapsed);
        UiRect Bounds(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == name && item.Node.Role == role).Node.Bounds;
        static UiColor Pixel(byte[] frame, float x, float y) => new(System.Buffers.Binary.BinaryPrimitives
            .ReadUInt32LittleEndian(frame.AsSpan(((int)y * width + (int)x) * 4, 4)));
        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var scheme = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            var standard = Render(flat);
            var dial = Bounds("Standard hours", UiAccessibilityRole.RadioGroup);
            var hour = Bounds("Standard hours", UiAccessibilityRole.RadioButton);
            var am = Bounds("AM", UiAccessibilityRole.RadioButton);
            var pm = Bounds("PM", UiAccessibilityRole.RadioButton);
            check(dial.Y > hour.Y + hour.Height && am.Y < pm.Y && hour.Height == 80,
                $"Standard vertical picker stacks its 80-unit fields above the dial (dark={dark}, {dial}, {hour})");
            check(Pixel(standard, dial.X + dial.Width / 2, dial.Y + 10) == scheme.SurfaceContainerHighest,
                $"Standard clock face uses the official dial token (dark={dark})");
            var rendered = Render(vibrant);
            dial = Bounds("Vibrant hours", UiAccessibilityRole.RadioGroup);
            hour = Bounds("Vibrant hours", UiAccessibilityRole.RadioButton);
            am = Bounds("AM", UiAccessibilityRole.RadioButton);
            pm = Bounds("PM", UiAccessibilityRole.RadioButton);
            check(dial.X > hour.X + hour.Width && am.X < pm.X && am.Y > hour.Y + hour.Height
                && MathF.Abs(hour.Height - 120) < .01f, $"Vibrant horizontal picker places its 120-unit fields beside the dial (dark={dark})");
            check(Pixel(rendered, dial.X + dial.Width / 2, dial.Y + 10) == dialInk
                && Pixel(rendered, hour.X + 12, hour.Y + hour.Height - 12) == faceInk
                && Pixel(rendered, hour.X + 4, hour.Y + 4) != faceInk
                && Pixel(rendered, dial.X + dial.Width / 2, dial.Y + dial.Height / 2) == selectedInk,
                $"Vibrant custom dial, selector and clipped field corners reach Vulkan (dark={dark})");
        }
        state.Hour = 11;
        _ = Render(vibrant);
        state.Hour = 13;
        var start = Render(vibrant, reduced: false);
        var middle = Render(vibrant, reduced: false, elapsed: .1f);
        var end = Render(vibrant, reduced: false, elapsed: .15f);
        var settled = Render(vibrant);
        check(!start.AsSpan().SequenceEqual(middle) && !middle.AsSpan().SequenceEqual(end) && end.AsSpan().SequenceEqual(settled),
            "Vulkan shows intermediate selector motion and settles to the reduced-motion frame");
        state.Hour = 12;
        state.Minute = 0;
        var hoursFace = Render(vibrant);
        state.Selection = Material3TimePickerSelection.Minute;
        var transitionStart = Render(vibrant, reduced: false, elapsed: .016f);
        var transitionMiddle = Render(vibrant, reduced: false, elapsed: .045f);
        var transitionEnd = Render(vibrant, reduced: false, elapsed: .35f);
        var minutesFace = Render(vibrant);
        var dialFace = Bounds("Vibrant minutes", UiAccessibilityRole.RadioGroup);
        bool SameDial(byte[] a, byte[] b)
        {
            var left = (int)dialFace.X;
            var rowWidth = (int)dialFace.Width * 4;
            for (var y = (int)dialFace.Y; y < (int)(dialFace.Y + dialFace.Height); y++)
            {
                var offset = (y * width + left) * 4;
                if (!a.AsSpan(offset, rowWidth).SequenceEqual(b.AsSpan(offset, rowWidth)))
                    return false;
            }
            return true;
        }
        check(SameDial(hoursFace, transitionStart) && !SameDial(transitionStart, transitionMiddle)
            && !SameDial(transitionMiddle, minutesFace) && SameDial(transitionEnd, minutesFace),
            "The dial crossfades its old and new numbers around the same selector and snaps with reduced motion");
    }

    private static void VerifyScopedDialAnimation(Action<bool, string> check)
    {
        const int width = 440, height = 410;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        fixture.Context.SetDesign(Material3Theme.Light);
        var ink = new UiColor(217, 43, 76);
        var options = new Material3TimePickerOptions(Layout: Material3TimePickerLayout.Vertical, Colors: new(Selector: ink));
        // Android DefaultSpatial samples at 100 ms for an angle change from 60° to 180°.
        Verify("Standard", widget => Material.MaterialTheme(widget), 2.6976707f);
        Verify("Expressive", widget => Material.MaterialExpressiveTheme(widget), 2.4291445f);
        Verify("Nested override", widget => Material.MaterialExpressiveTheme(Material.MaterialTheme(widget,
            new Material3ThemeOptions { SpringScheme = new(DefaultSpatial: new(1, 36), FastSpatial: new(1, 3600)) })),
            1.3025072f);

        void Verify(string name, Func<UiWidget, UiWidget> scope, float expectedAngle)
        {
            var state = new Material3TimePickerState(14, 30, is24Hour: true);
            using var picker = scope(Material.TimePicker(state, options));
            UiDrawData Frame(float elapsed = 1f / 60, bool reduced = false) => fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                picker.Render(ui);
            }, Idle, deltaTime: elapsed, prefersReducedMotion: reduced);
            static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            UiRect Circle(UiDrawData draw, bool selector) => draw.DrawLists
                .Where(list => list.RectFilledPrimitives is not null)
                .SelectMany(list => list.RectFilledPrimitives!)
                .Single(primitive => primitive.Color == ink && (selector
                    ? primitive.CornerRadius < -4 : primitive.CornerRadius == -4)).Rect;
            UiVector2 Point(UiVector2 center, float reach, float angle)
                => new(center.X + reach * MathF.Sin(angle), center.Y - reach * MathF.Cos(angle));
            static bool Near(UiVector2 actual, UiVector2 expected)
                => MathF.Abs(actual.X - expected.X) < .1f && MathF.Abs(actual.Y - expected.Y) < .1f;

            using var initial = Frame();
            _ = fixture.Render(initial);
            var center = Center(Circle(initial, selector: false));
            var initialDot = Circle(initial, selector: true);
            var scale = initialDot.Width / 48;
            check(Near(Center(initialDot), Point(center, 69 * scale, MathF.PI / 3)),
                $"{name} starts on the inner 24-hour ring");
            state.Selection = Material3TimePickerSelection.Minute;
            using var start = Frame();
            var scheduled = fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue;
            check(Near(Center(Circle(start, selector: true)), Point(center, 101 * scale, MathF.PI / 3)) && scheduled,
                $"{name} uses the minute ring immediately and schedules the angle change");
            using var moving = Frame(.1001f);
            var expected = Point(center, 101 * scale, expectedAngle);
            var actual = Center(Circle(moving, selector: true));
            check(Near(actual, expected), $"{name} clock selector follows DefaultSpatial (expected {expected}, actual {actual})");
            var pixels = fixture.Render(moving);
            var witness = new UiVector2(expected.X + 14 * scale * MathF.Cos(expectedAngle), expected.Y + 14 * scale * MathF.Sin(expectedAngle));
            var offset = ((int)witness.Y * width + (int)witness.X) * 4;
            var pixel = new UiColor(System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(offset, 4)));
            check(pixel == ink, $"{name} paints the animated dot at its spring position in Vulkan ({pixel}, expected {ink})");

            state.Selection = Material3TimePickerSelection.Hour;
            using var snap = Frame(reduced: true);
            check(Near(Center(Circle(snap, selector: true)), Point(center, 69 * scale, MathF.PI / 3)),
                $"{name} returns to the inner hour mark immediately with host reduced motion");
        }
    }

    private sealed class PickerScreen(UiWidget layout) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            layout.Render(ui);
        }
    }
}
