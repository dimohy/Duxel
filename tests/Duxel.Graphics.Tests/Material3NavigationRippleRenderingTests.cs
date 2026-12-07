using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3NavigationRippleRenderingTests
{
    private const int Width = 640;
    private const int Height = 220;
    private const string First = "다운로드한 항목만";
    private const string Second = "최근 항목";

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        using var empty = Material.Text("");
        UiWidget current = empty;

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            current.Render(ui);
        }

        UiAccessibilityElement Find(string label, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(element => element.Node.Name == label && element.Node.Role == role);

        void TapInput(UiVector2 position)
        {
            using var frame = fixture.Build(Draw, null, orderedInputs:
                [Pointer(position, down: true, pressed: true), Pointer(position, released: true)]);
        }

        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            CheckTabs(nameof(Material.PrimaryTabRow), Material.PrimaryTabRow, false, dark);
            CheckTabs(nameof(Material.SecondaryTabRow), Material.SecondaryTabRow, false, dark);
            CheckTabs(nameof(Material.PrimaryScrollableTabRow), (label, selected, items) =>
                Material.PrimaryScrollableTabRow(label, selected, items), true, dark);
            CheckTabs(nameof(Material.SecondaryScrollableTabRow), (label, selected, items) =>
                Material.SecondaryScrollableTabRow(label, selected, items), true, dark);

            CheckDestinations(nameof(Material.NavigationBar), Material.NavigationBar, Material.NavigationBarItem, false, dark);
            CheckDestinations(nameof(Material.ShortNavigationBar), Material.ShortNavigationBar, Material.ShortNavigationBarItem, true, dark);
            CheckDestinations(nameof(Material.NavigationRail), Material.NavigationRail, Material.NavigationRailItem, false, dark);
            CheckDestinations(nameof(Material.WideNavigationRail), Material.WideNavigationRail, Material.WideNavigationRailItem, true, dark);
        }

        void CheckTabs(string name, Func<string, UiBinding<int>, string[], UiWidget> create, bool scroll, bool dark)
        {
            var selected = new UiState<int>(0);
            var tabs = create(name, selected.Binding, [First, Second, "보관함", "공유 문서"]);
            using var root = scroll ? Dux.SizedBox(tabs, width: 235) : tabs;
            current = root;
            var rest = fixture.Capture(Draw);
            var first = Find(First, UiAccessibilityRole.Tab);
            var bounds = first.Node.Bounds;
            var origin = new UiVector2(bounds.X + 8, bounds.Y + 8);
            TapInput(origin);
            byte[] active;
            using (var frame = fixture.Build(Draw))
            {
                check(RippleRecords(frame).Length == 1 && selected.Value == 0,
                    $"{name} shows even a coalesced tap on the selected tab (dark={dark})");
                active = fixture.Render(frame);
            }
            check(Pixel(rest, (int)bounds.X + 3, (int)bounds.Y + 2) != Pixel(active, (int)bounds.X + 3, (int)bounds.Y + 2) &&
                Pixel(rest, (int)bounds.X + 3, (int)bounds.Y - 1) == Pixel(active, (int)bounds.X + 3, (int)bounds.Y - 1),
                $"{name} paints the top corner and stays inside its rectangular tab bounds (dark={dark})");
            if (!scroll)
            {
                var second = Find(Second, UiAccessibilityRole.Tab);
                check(tree.RequestAction(second.Node.Id, second.RuntimeId, UiAccessibilityAction.Select, wait: false)
                    == UiAccessibilityResult.Success, $"{name} accepts an accessibility selection (dark={dark})");
                using var selection = fixture.Build(Draw);
                check(selected.Value == 1 && RippleRecords(selection).Length == 2,
                    $"{name} changes the bound value and shows the newly selected tab's ripple (dark={dark})");
            }
        }

        void CheckDestinations(string name, Func<string, UiBinding<string?>, UiTabOption[], UiWidget> create,
            Func<string, string, Material3Symbol, bool, UiTabOption> option, bool inlineIcon, bool dark)
        {
            var selected = new UiState<string?>("first");
            using var destinations = create(name, selected.Binding,
                [option("first", First, Material3Symbol.More, true), option("second", Second, Material3Symbol.Check, true),
                 option("disabled", "사용 불가", Material3Symbol.Close, false)]);
            current = destinations;
            var rest = fixture.Capture(Draw);
            var bounds = Find(First, UiAccessibilityRole.Tab).Node.Bounds;
            var origin = new UiVector2(bounds.X + bounds.Width * .5f, bounds.Y + bounds.Height - 8);
            TapInput(origin);
            for (var i = 0; i < 11; i++)
                using (fixture.Build(Draw)) { }
            var highlighted = fixture.Capture(Draw);
            var indicatorTop = inlineIcon ? bounds.Y + (bounds.Height - 40) * .5f : bounds.Y + (bounds.Height - 56) * .5f;
            var indicatorBottom = indicatorTop + (inlineIcon ? 40 : 32);
            var changed = 0;
            var spill = 0;
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                {
                    if (Pixel(rest, x, y) == Pixel(highlighted, x, y))
                        continue;
                    changed++;
                    if (y < indicatorTop || y >= indicatorBottom ||
                        x < bounds.X || x >= bounds.X + bounds.Width)
                        spill++;
                }
            check(selected.Value == "first" && changed > 200 && spill == 0,
                $"{name} confines ripples triggered by the label to the indicator (dark={dark}, changed={changed}, outside={spill})");
            if (name == nameof(Material.NavigationBar))
                fixture.WriteCapturePng(Path.Combine(output, dark ? "navigation-ripple-dark.png" : "navigation-ripple-light.png"), highlighted);
            var next = Find(Second, UiAccessibilityRole.Tab).Node.Bounds;
            TapInput(new(next.X + next.Width * .5f, next.Y + next.Height - 8));
            using (var frame = fixture.Build(Draw))
                check(selected.Value == "second" && RippleRecords(frame).Length == 2,
                    $"{name} keeps label hit testing and animates a second item independently (dark={dark})");
            var disabled = Find("사용 불가", UiAccessibilityRole.Tab).Node.Bounds;
            for (var i = 0; i < 24; i++)
                using (fixture.Build(Draw)) { }
            TapInput(new(disabled.X + disabled.Width * .5f, disabled.Y + disabled.Height - 8));
            using (var frame = fixture.Build(Draw))
                check(selected.Value == "second" && RippleRecords(frame).Length == 0 &&
                    fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                    $"{name} ignores a disabled item's press and returns to event waiting (dark={dark})");
        }
    }

    private static UiInputState Pointer(UiVector2 position, bool down = false, bool pressed = false, bool released = false)
        => new UiInputState(position, down, false, pressed, released, false, false, 0, 0, [], [], default, default)
        { IsTouchContact = true };

    private static UiRectFilledPrimitive[] RippleRecords(UiDrawData frame) =>
        frame.DrawLists.Where(list => list.RectFilledPrimitives is not null)
            .SelectMany(list => list.RectFilledPrimitives!).Where(primitive => primitive.CornerRadius < -10).ToArray();

    private static uint Pixel(byte[] pixels, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
}

