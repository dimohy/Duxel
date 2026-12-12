using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3GroupedRippleRenderingTests
{
    private const int Width = 620;
    private const int Height = 190;
    private const string First = "다운로드한 항목만";
    private const string Second = "최근 항목";
    private const string Disabled = "사용 불가";

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        UiWidget? current = null;
        var rtl = false;

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            current!.Render(ui);
        }

        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == name && item.Node.Role == role);

        void Tap(UiVector2 position)
        {
            using var batch = fixture.Build(Draw, null, orderedInputs:
                [Pointer(position, down: true, pressed: true), Pointer(position, released: true)]);
        }

        void WaitForSettlement()
        {
            for (var i = 0; i < 25; i++)
                using (fixture.Build(Draw)) { }
        }

        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            foreach (var rightToLeft in new[] { false, true })
            {
                rtl = rightToLeft;
                CheckSingle(dark);
                CheckMulti(dark);
                foreach (var style in Enum.GetValues<Material3SplitButtonStyle>())
                    CheckSplit(style, dark);
            }
        }
        rtl = false;
        CheckKeyboard();
        CheckScrolled();
        CheckJoinedSizing(check);

        void CheckKeyboard()
        {
            var choice = new UiState<string?>("first");
            using var row = Material.SingleChoiceSegmentedButtonRow("Keyboard filters", choice.Binding,
                [Material.SegmentedButton("first", First), Material.SegmentedButton("second", Second)], width: 300);
            current = row;
            using (fixture.Build(Draw)) { }
            var first = Find(First, UiAccessibilityRole.RadioButton);
            check(tree.RequestAction(first.Node.Id, first.RuntimeId, UiAccessibilityAction.Focus, wait: false) == UiAccessibilityResult.Success,
                "The segmented control accepts accessibility focus for the keyboard ripple test");
            using (fixture.Build(Draw)) { }
            var keyboard = Pointer(new(-100, -100)) with { IsTouchContact = false };
            using (fixture.Build(Draw, keyboard with { KeyEvents = [new(UiKey.Space, true, default)] })) { }
            using (var frame = fixture.Build(Draw))
                check(Waves(frame) is [var wave] && Math.Abs(Center(wave.Rect).X - (Center(first.Node.Bounds).X + .25f)) < .05f,
                    "Holding Space starts the selected segment's ripple at its center");
            using (fixture.Build(Draw, keyboard with { KeyEvents = [new(UiKey.Space, false, default)] })) { }
        }

        void CheckScrolled()
        {
            var selected = new UiState<string?>("last");
            using var row = (UiSegmentedControlWidget)Material.SingleChoiceSegmentedButtonRow("Scrollable filters", selected.Binding,
                [Material.SegmentedButton("first", First), Material.SegmentedButton("second", Second),
                 Material.SegmentedButton("last", "Archived reports")], width: 174);
            row.Options = row.Options with { IsFixedWidth = false };
            current = row;
            _ = fixture.Capture(Draw);
            var viewport = Find("Scrollable filters", UiAccessibilityRole.RadioGroup).Node.Bounds;
            var last = Find("Archived reports", UiAccessibilityRole.RadioButton).Node.Bounds;
            var point = new UiVector2(last.X + 16, Center(last).Y);
            var offset = row.ScrollOffset;
            using (fixture.Build(Draw, Pointer(point, down: true, pressed: true))) { }
            using (var frame = fixture.Build(Draw, Pointer(point, down: true)))
            {
                var waves = WaveRecords(frame.TextureUpdates.Where(update => update.PaintGroup is not null)
                    .SelectMany(update => update.PaintGroup!.Content.DrawLists));
                check(offset > 0 && waves is [var wave] &&
                    Math.Abs(Center(wave.Rect).X - (point.X - viewport.X + offset)) < 10,
                    "A scrolled, captured segment translates its input to the offscreen content coordinates");
            }
            using (fixture.Build(Draw, Pointer(point, released: true))) { }
        }

        void CheckSingle(bool dark)
        {
            var selected = new UiState<string?>("first");
            using var row = Material.SingleChoiceSegmentedButtonRow("Filters", selected.Binding,
                [Material.SegmentedButton("first", First), Material.SegmentedButton("second", Second),
                 Material.SegmentedButton("disabled", Disabled, enabled: false)], width: 516);
            current = row;
            var rest = fixture.Capture(Draw);
            var first = Find(First, UiAccessibilityRole.RadioButton).Node.Bounds;
            var second = Find(Second, UiAccessibilityRole.RadioButton);
            Tap(Center(first));
            using (var frame = fixture.Build(Draw))
            {
                var wave = Waves(frame).Single();
                var pressed = fixture.Render(frame);
                var geometry = Compare(rest, pressed, Face(first));
                check(selected.Value == "first" && geometry.Outside == 0 && geometry.Changed > 100 &&
                    Math.Abs(Center(wave.Rect).X - Center(first).X) < .05f,
                    $"Single-choice press stays in its rounded segment after a coalesced tap (dark={dark}, rtl={rtl})");
                if (!rtl)
                    fixture.WriteCapturePng(Path.Combine(output, dark ? "segmented-ripple-dark.png" : "segmented-ripple-light.png"), pressed);
            }
            check(tree.RequestAction(second.Node.Id, second.RuntimeId, UiAccessibilityAction.Select, wait: false)
                == UiAccessibilityResult.Success, $"Single-choice accepts accessibility selection (dark={dark}, rtl={rtl})");
            using (var frame = fixture.Build(Draw))
                check(selected.Value == "second" && Waves(frame).Length == 2,
                    $"Accessibility selection creates a centered ripple without retiring the previous segment (dark={dark}, rtl={rtl})");
            WaitForSettlement();
            Tap(Center(Find(Disabled, UiAccessibilityRole.RadioButton).Node.Bounds));
            using (var frame = fixture.Build(Draw))
                check(selected.Value == "second" && Waves(frame).Length == 0 && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                    $"Disabled single-choice segment starts no animation and changes no value (dark={dark}, rtl={rtl})");
        }

        void CheckMulti(bool dark)
        {
            var firstValue = new UiState<bool>(false);
            var secondValue = new UiState<bool>(false);
            const float overlap = 1;
            using var row = Material.MultiChoiceSegmentedButtonRow(
                [Material.MultiChoiceSegmentedButton(First, firstValue.Binding),
                 Material.MultiChoiceSegmentedButton(Second, secondValue.Binding)], width: 380, space: overlap);
            current = row;
            var rest = fixture.Capture(Draw);
            var first = Find(First, UiAccessibilityRole.Checkbox).Node.Bounds;
            var second = Find(Second, UiAccessibilityRole.Checkbox).Node.Bounds;
            Tap(Center(first));
            using (var frame = fixture.Build(Draw))
            {
                var pressed = fixture.Render(frame);
                var face = Face(first);
                face = face with { X = face.X - (rtl ? overlap / 2 : 0), Width = face.Width + overlap / 2 };
                var geometry = Compare(rest, pressed, face);
                check(firstValue.Value && !secondValue.Value && Waves(frame).Length == 1 &&
                    geometry.Outside == 0 && geometry.Changed > 100,
                    $"Multi-choice press and selection stay in the toggled segment (dark={dark}, rtl={rtl})");
            }
            Tap(Center(second));
            using (var frame = fixture.Build(Draw))
                check(firstValue.Value && secondValue.Value && Waves(frame).Length == 2,
                    $"Multi-choice segments can toggle and animate independently (dark={dark}, rtl={rtl})");
        }

        void CheckSplit(Material3SplitButtonStyle style, bool dark)
        {
            var calls = 0;
            var checkedState = new UiState<bool>(false);
            var withoutShadow = new Material3SplitButtonPartOptions { Elevation = new() };
            using var row = Material.SplitButtonLayout(First, () => calls++, Second, checkedState.Binding,
                new Material3SplitButtonOptions(Style: style, Leading: withoutShadow, Trailing: withoutShadow));
            current = row;
            var rest = fixture.Capture(Draw);
            var first = Find(First, UiAccessibilityRole.Button).Node.Bounds;
            var second = Find(Second, UiAccessibilityRole.Button).Node.Bounds;
            var firstFace = Face(first);
            var secondFace = Face(second);
            Tap(Center(first));
            using (var frame = fixture.Build(Draw))
            {
                var geometry = Compare(rest, fixture.Render(frame), firstFace);
                check(calls == 1 && !checkedState.Value && Waves(frame).Length == 1 &&
                    geometry.Outside == 0 && geometry.Changed > 120,
                    $"Split {style} lead ripple preserves the gap and the other face (dark={dark}, rtl={rtl}, spill={geometry.Outside})");
            }
            WaitForSettlement();
            Tap(Center(second));
            using (var frame = fixture.Build(Draw))
            {
                var captured = fixture.Render(frame);
                var geometry = Compare(rest, captured, secondFace);
                check(calls == 1 && checkedState.Value && Waves(frame).Length == 1 && geometry.Outside == 0,
                    $"Split {style} trailing ripple stays in the newly checked face (dark={dark}, rtl={rtl}, spill={geometry.Outside})");
                if (!rtl && style == Material3SplitButtonStyle.Tonal)
                    fixture.WriteCapturePng(Path.Combine(output, dark ? "split-ripple-dark.png" : "split-ripple-light.png"), captured);
            }
        }
    }

    internal static void CheckJoinedSizing(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(600, 132));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        const string narrow = "I";
        const string tall = "높은 항목";
        const string wide = "다운로드한 문서와 최근에 사용한 파일";
        var selected = new UiState<string?>("middle");
        var firstToggle = new UiState<bool>(false);
        var middleToggle = new UiState<bool>(true);
        var lastToggle = new UiState<bool>(false);
        var precision = new Material3SegmentedButtonOptions(Colors: new(Inactive: new(Container: new(7, 112, 83))))
        { PrecisionPointerSizing = true };
        const float space = 4;
        UiWidget? current = null;
        var rtl = false;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            current!.Render(ui);
        }
        UiAccessibilityNode Find(string name, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == role && element.Node.Name == name).Node;

        Material3SegmentedButtonOptions TallOptions() => new()
        {
            Content = new(Label: Dux.SizedBox(width: 6, height: 54)),
        };

        using var single = Material.SingleChoiceSegmentedButtonRow("Intrinsic radio row", selected.Binding,
            [Material.SegmentedButton("first", narrow, precision),
             Material.SegmentedButton("middle", tall, TallOptions()),
             Material.SegmentedButton("last", "i", new Material3SegmentedButtonOptions())], 0, space);
        using var multi = Material.MultiChoiceSegmentedButtonRow(
            [Material.MultiChoiceSegmentedButton(narrow, firstToggle.Binding, precision),
             Material.MultiChoiceSegmentedButton(tall, middleToggle.Binding, TallOptions()),
             Material.MultiChoiceSegmentedButton("i", lastToggle.Binding)], 0, space);
        using var wideSingle = Material.SingleChoiceSegmentedButtonRow("Long label radio row", selected.Binding,
            [Material.SegmentedButton("first", narrow, new Material3SegmentedButtonOptions()),
             Material.SegmentedButton("middle", wide, new Material3SegmentedButtonOptions()),
             Material.SegmentedButton("last", "i", new Material3SegmentedButtonOptions())], 0, space);
        using var wideMulti = Material.MultiChoiceSegmentedButtonRow(
            [Material.MultiChoiceSegmentedButton(narrow, firstToggle.Binding),
             Material.MultiChoiceSegmentedButton(wide, middleToggle.Binding),
             Material.MultiChoiceSegmentedButton("i", lastToggle.Binding)], 0, space);

        foreach (var rightToLeft in new[] { false, true })
        {
            rtl = rightToLeft;
            current = single;
            var radioPixels = fixture.Capture(Draw);
            var radio = Read(tall, UiAccessibilityRole.RadioButton);
            current = multi;
            var togglePixels = fixture.Capture(Draw);
            var toggle = Read(tall, UiAccessibilityRole.Checkbox);
            const float minFace = 58;
            check(radio == toggle && Close(radio.First.Width + space / 2, minFace) &&
                Close(radio.Middle.Width + space, minFace) && Close(radio.Last.Width + space / 2, minFace) &&
                Close(UnionWidth(radio), minFace * 3 - space * 2),
                $"Segmented variants share 58 DIP natural faces and account for both outline joins (rtl={rtl}, {radio}, {toggle})");
            check(radio.First.Height == 48 && radio.Middle.Height == 70 && radio.Last.Height == 48 &&
                Close(CenterY(radio.First), CenterY(radio.Middle)) && Close(CenterY(radio.Last), CenterY(radio.Middle)) &&
                (radio.First.X > radio.Last.X) == rtl,
                $"A tall custom segment keeps its own height and centers its shorter neighbors (rtl={rtl})");
            check(HasPrecisionInset(radioPixels, radio.First) && HasPrecisionInset(togglePixels, toggle.First),
                $"Both precision-pointer faces paint within a 36 DIP band inside the 48 DIP hit target (rtl={rtl})");

            current = wideSingle;
            using (fixture.Build(Draw)) { }
            var naturalRadio = Read(wide, UiAccessibilityRole.RadioButton);
            current = wideMulti;
            using (fixture.Build(Draw)) { }
            var naturalToggle = Read(wide, UiAccessibilityRole.Checkbox);
            check(naturalRadio == naturalToggle && UnionWidth(naturalRadio) > UnionWidth(radio) &&
                Close(naturalRadio.First.Width + space / 2, naturalRadio.Middle.Width + space) &&
                Close(naturalRadio.Last.Width, naturalRadio.First.Width),
                $"Both natural rows allocate the same face width from the longest Korean label (rtl={rtl}, {naturalRadio}, {naturalToggle})");
        }

        (UiRect First, UiRect Middle, UiRect Last) Read(string middle, UiAccessibilityRole role)
            => (Find(narrow, role).Bounds, Find(middle, role).Bounds, Find("i", role).Bounds);
        static float CenterY(UiRect rect) => rect.Y + rect.Height / 2;
        static bool Close(float left, float right) => MathF.Abs(left - right) < .05f;
        static float UnionWidth((UiRect First, UiRect Middle, UiRect Last) group)
            => MathF.Max(group.First.X + group.First.Width, group.Last.X + group.Last.Width)
                - MathF.Min(group.First.X, group.Last.X);
        static bool HasPrecisionInset(byte[] pixels, UiRect slot)
        {
            const int width = 600;
            var x = (int)(slot.X + slot.Width / 2);
            var top = (int)slot.Y;
            bool Green(int y) => pixels.AsSpan((y * width + x) * 4, 3).SequenceEqual(new byte[] { 7, 112, 83 });
            return !Green(top + 4) && Green(top + 8) && Green(top + 39) && !Green(top + 44);
        }
    }

    private static UiRect Face(UiRect bounds) => bounds with { Y = bounds.Y + 4, Height = bounds.Height - 8 };

    private static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static UiInputState Pointer(UiVector2 position, bool down = false, bool pressed = false, bool released = false)
        => new UiInputState(position, down, false, pressed, released, false, false, 0, 0, [], [], default, default)
        { IsTouchContact = true };

    private static UiRectFilledPrimitive[] Waves(UiDrawData frame) => WaveRecords(frame.DrawLists);

    private static UiRectFilledPrimitive[] WaveRecords(IEnumerable<UiDrawList> lists) => lists
        .Where(list => list.RectFilledPrimitives is not null)
        .SelectMany(list => list.RectFilledPrimitives!).Where(primitive => primitive.CornerRadius < -10).ToArray();

    private static (int Changed, int Outside) Compare(byte[] rest, byte[] active, UiRect face)
    {
        var changed = 0;
        var outside = 0;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var offset = (y * Width + x) * 4;
                if (BinaryPrimitives.ReadUInt32LittleEndian(rest.AsSpan(offset, 4)) ==
                    BinaryPrimitives.ReadUInt32LittleEndian(active.AsSpan(offset, 4)))
                    continue;
                changed++;
                if (x + 1 <= face.X || x >= face.X + face.Width || y + 1 <= face.Y || y >= face.Y + face.Height)
                    outside++;
            }
        return (changed, outside);
    }
}

