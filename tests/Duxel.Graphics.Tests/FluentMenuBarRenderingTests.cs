using Duxel.Core;
using Duxel.Fluent2;

internal static class FluentMenuBarRenderingTests
{
    private const int Width = 320;
    private const int Height = 200;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        foreach (var (key, design) in new[] { ("light", Fluent2Theme.Light), ("dark", Fluent2Theme.Dark) })
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetDesign(design);
            fixture.Context.SetAccessibilityTree(tree);
            var statusVisible = new UiState<bool>(true);
            var viewCommands = new List<string>();
            using var bar = Fluent.MenuBar("Application menu",
                new("File", [new("new", "New"), UiMenuOption.Submenu("export", "Export",
                    [new("pdf", "Export as PDF"), new("png", "Export as PNG")]), new("save", "Save")], _ => { }, UiKey.F),
                new("Edit", [new("copy", "Copy")], _ => { }, UiKey.E),
                new("View", [UiMenuOption.Checkbox("status", "Status bar", statusVisible.Binding)], viewCommands.Add, UiKey.V));
            var canvas = design.Theme.WindowBg;
            byte[] Capture(string? name, UiInputState input, bool showBar = true)
            {
                var frame = fixture.Capture(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 12);
                    new UiControlContext(ui).Frame(new(0, 0, Width, Height), canvas, default, 0, 0);
                    if (showBar)
                        bar.Render(ui);
                }, input, prefersReducedMotion: true);
                if (name is not null)
                    fixture.WriteCapturePng(Path.Combine(output, $"fluent-menu-bar-{key}-{name}.png"), frame);
                return frame;
            }
            var baseline = Capture(null, Idle, showBar: false);
            var resting = Capture("rest", Idle);
            var topItems = tree.CaptureSnapshot().Elements.Where(element => element.Node.Role == UiAccessibilityRole.MenuItem)
                .Select(element => element.Node.Bounds).OrderBy(bounds => bounds.X).ToArray();
            check(topItems.Length == 3 && topItems.Select(bounds => bounds.Y).Distinct().Count() == 1,
                $"Fluent top-level menus form a horizontal row ({key})");
            if (topItems.Length != 3)
                continue;
            foreach (var bounds in topItems)
                check(SameGutters(baseline, resting, bounds) && !SamePixels(baseline, resting, bounds),
                    $"Fluent menu shows its label on the shared background without a resting fill or border ({key}, x={bounds.X})");

            var file = topItems[0];
            var hovered = Capture("hover", Idle with { MousePosition = new(file.X + file.Width / 2, file.Y + file.Height / 2) });
            check(!SameGutters(resting, hovered, file) && SamePixels(resting, hovered, topItems[1]),
                $"Only the hovered Fluent menu gets a background ({key})");
            Capture(null, Idle with { KeyEvents = [new(UiKey.F, true, KeyModifiers.Alt), new(UiKey.F, false, KeyModifiers.Alt)] });
            var opened = Capture("open", Idle);
            check(!SameGutters(resting, opened, file) &&
                !SamePixels(resting, opened, new(file.X, file.Y + file.Height + 8, 140, 60)) &&
                tree.CaptureSnapshot().Elements.Any(element => element.Node.Role == UiAccessibilityRole.Menu && element.Node.Name == "File"),
                $"Open Fluent menu keeps its highlight and paints its command popup ({key})");
            Capture(null, Idle with { KeyEvents = [new(UiKey.Escape, true, default)] });
            Click(Center(file));
            var overPopup = Capture("pointer-over-popup", Idle with { MousePosition = Center(Row("New")) });
            check(VisibleFill(resting, overPopup, file) && Edge(resting, topItems[1]) == Edge(overPopup, topItems[1]) &&
                Item("File").Node.Expansion == UiAccessibilityExpansionState.Expanded,
                $"File keeps a visible open background as the pointer moves into its popup ({key})");
            var edit = topItems[1];
            var switched = Capture(null, Idle with { MousePosition = Center(edit) });
            check(Edge(resting, file) == Edge(switched, file) && VisibleFill(resting, switched, edit) &&
                Item("Edit").Node.Expansion == UiAccessibilityExpansionState.Expanded,
                $"Switching menus moves the open background from File to Edit ({key})");
            var closed = Capture(null, Idle with { KeyEvents = [new(UiKey.Escape, true, default)] });
            check(Edge(resting, edit) == Edge(closed, edit) &&
                Item("Edit").Node.Expansion == UiAccessibilityExpansionState.Collapsed,
                $"Closing Edit clears its open background ({key})");
            Click(Center(file));
            Click(Center(Row("Export")));
            var firstCommand = Row("Export as PDF");
            var secondCommand = Row("Export as PNG");
            var pointerOpen = Capture("submenu-pointer-open", Idle with { MousePosition = Center(Row("Export")) });
            var mouse = Idle with { MousePosition = Center(secondCommand) };
            var pointerMoved = Capture("submenu-pointer-move", mouse);
            var keyboard = Capture("submenu-keyboard", mouse with { KeyEvents = [new(UiKey.UpArrow, true, default)] });
            var pointerAgain = Capture("submenu-pointer-again", mouse with
            {
                MousePosition = new(mouse.MousePosition.X + 1, mouse.MousePosition.Y)
            });
            var outline = design.Theme.Text.Rgba;
            check(Edge(pointerOpen, firstCommand) != outline && Edge(pointerMoved, firstCommand) != outline &&
                Edge(pointerMoved, secondCommand) != outline,
                $"Opening or moving within a submenu by mouse leaves the keyboard outline hidden ({key})");
            check(!SamePixels(pointerOpen, pointerMoved, secondCommand),
                $"Moving onto the second submenu command paints its hover state ({key})");
            check(Edge(keyboard, firstCommand) == outline && Edge(pointerAgain, firstCommand) != outline,
                $"The submenu paints the keyboard outline on navigation and clears it after mouse movement ({key})");

            Click(Center(secondCommand));
            var view = topItems[2];
            var viewPopup = new UiRect(view.X, view.Y + view.Height + 8, 140, 60);
            Click(Center(view));
            check(Item("Status bar").Node.ToggleState == UiAccessibilityToggleState.On, $"The View checkbox initially reflects the bound state ({key})");
            Click(Center(Row("Status bar")));
            var clickedClosed = Capture("checkbox-pointer-closed", Idle);
            check(!statusVisible.Value && viewCommands.SequenceEqual(["status"]),
                $"Clicking the View checkbox toggles the binding and invokes the command once ({key})");
            check(ViewClosed() && SamePixels(resting, clickedClosed, viewPopup),
                $"Clicking the View checkbox closes the popup and clears its pixels ({key})");

            Capture(null, Idle with { KeyEvents = [new(UiKey.V, true, KeyModifiers.Alt), new(UiKey.V, false, KeyModifiers.Alt)] });
            var reopened = Capture("checkbox-reopened", Idle);
            check(Item("Status bar").Node.ToggleState == UiAccessibilityToggleState.Off, $"Reopening View shows the checkbox unchecked ({key})");
            Capture(null, Idle with { KeyEvents = [new(UiKey.Enter, true, default), new(UiKey.Enter, false, default)] });
            var keyboardClosed = Capture("checkbox-keyboard-closed", Idle);
            check(statusVisible.Value && viewCommands.SequenceEqual(["status", "status"]),
                $"Pressing Enter on the View checkbox restores the binding and invokes the command once ({key})");
            check(ViewClosed() && SamePixels(resting, keyboardClosed, viewPopup),
                $"Pressing Enter on the View checkbox closes the popup and clears its pixels ({key})");
            check(!SamePixels(clickedClosed, reopened, viewPopup),
                $"Reopening View renders the checkbox popup again ({key})");

            void Click(UiVector2 position)
            {
                var input = Idle with { MousePosition = position };
                Capture(null, input with { LeftMousePressed = true, LeftMouseDown = true });
                Capture(null, input with { LeftMouseReleased = true });
            }
            UiAccessibilityElement Item(string name) => tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Role == UiAccessibilityRole.MenuItem && element.Node.Name == name);
            UiRect Row(string name) => Item(name).Node.Bounds;
            bool ViewClosed() => Item("View").Node.Expansion == UiAccessibilityExpansionState.Collapsed &&
                !tree.CaptureSnapshot().Elements.Any(element => element.Node.Role == UiAccessibilityRole.Menu && element.Node.Name == "View");
        }
    }

    private static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static uint Edge(byte[] pixels, UiRect bounds)
    {
        var x = (int)(bounds.X + bounds.Width - 3);
        var y = (int)(bounds.Y + bounds.Height / 2);
        return BitConverter.ToUInt32(pixels, (y * Width + x) * 4);
    }

    private static bool VisibleFill(byte[] rest, byte[] active, UiRect bounds)
    {
        var before = Edge(rest, bounds);
        var after = Edge(active, bounds);
        return Math.Abs((int)(before & 255) - (int)(after & 255)) >= 10;
    }

    private static bool SameGutters(byte[] before, byte[] after, UiRect bounds)
        => SamePixels(before, after, bounds with { Width = 6 }) &&
           SamePixels(before, after, bounds with { X = bounds.X + bounds.Width - 6, Width = 6 }) &&
           SamePixels(before, after, bounds with { Height = 5 }) &&
           SamePixels(before, after, bounds with { Y = bounds.Y + bounds.Height - 5, Height = 5 });

    private static bool SamePixels(byte[] before, byte[] after, UiRect region)
    {
        var length = (int)region.Width * 4;
        for (var y = (int)region.Y; y < (int)(region.Y + region.Height); y++)
        {
            var offset = (y * Width + (int)region.X) * 4;
            if (!before.AsSpan(offset, length).SequenceEqual(after.AsSpan(offset, length)))
                return false;
        }
        return true;
    }
}
