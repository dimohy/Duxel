using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3DismissibleDrawerGestureTests
{
    private const int Width = 420, Height = 240;
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var open = new UiState<bool>(false);
        var changes = new List<bool>();
        var binding = new UiBinding<bool>(() => open.Value, value => { open.Value = value; changes.Add(value); });
        var pageClicks = 0;
        var drawerFill = new UiColor(33, 110, 87);
        var background = new UiColor(236, 202, 170);
        const string pane = "Sliding destinations";
        const string pageAction = "Page action";
        var options = new Material3NavigationDrawerSheetOptions(
            Surface: new(ContainerColor: drawerFill), PaneTitle: pane);
        using var view = MakeDrawer(gesturesEnabled: true);
        using var disabled = MakeDrawer(gesturesEnabled: false);
        Frame(view, Idle);

        Press(view, new(46, 130));
        var opening = Move(view, new(146, 130));
        var previewPane = HasPane();
        var previewPage = Button().Node.Bounds;
        check(!open.Value && changes.Count == 0 && !previewPane &&
            Pixel(opening, 110, 52) == drawerFill.Rgba && Pixel(opening, 114, 52) != drawerFill.Rgba &&
            previewPage.X >= 112,
            $"Dismissible drawer follows a held drag and displaces the page without publishing its open state ({open.Value}; {changes.Count}; {previewPane}; {previewPage}; pixels {Pixel(opening, 110, 52):X8}/{Pixel(opening, 114, 52):X8})");
        Frame(view, Idle);
        var cancelled = Settle(view);
        check(!open.Value && changes.Count == 0 && !HasPane() &&
            Pixel(cancelled, 36, 52) == background.Rgba && Button().Node.Bounds.X < 100,
            "Dismissible drawer returns to its previous anchor when the pointer is cancelled");

        Press(view, new(46, 130));
        Move(view, new(102, 130));
        Release(view, new(102, 130));
        Settle(view);
        check(!open.Value && changes.Count == 0, "Dismissible drawer ignores a slow drag below half its width");

        var button = Button().Node.Bounds;
        var inside = new UiVector2(button.X + button.Width / 2, button.Y + button.Height / 2);
        Press(view, inside);
        Move(view, inside with { X = inside.X + 126 });
        Release(view, inside with { X = inside.X + 126 });
        Settle(view);
        check(open.Value && changes.SequenceEqual([true]) && HasPane() && pageClicks == 0 &&
            Button().Node.Bounds.X >= 212,
            "Dismissible drawer commits past its midpoint and the gesture takes precedence over the pending page click");

        Press(view, new(174, 130));
        var closing = Move(view, new(44, 130));
        check(open.Value && Pixel(closing, 80, 54) == drawerFill.Rgba && Pixel(closing, 84, 54) == background.Rgba,
            "Dismissible drawer moves toward its logical start during a closing drag");
        Release(view, new(44, 130));
        Settle(view);
        check(!open.Value && changes.SequenceEqual([true, false]) && !HasPane(),
            "Dismissible drawer commits a closing drag exactly once and restores the page");

        button = Button().Node.Bounds;
        inside = new(button.X + button.Width / 2, button.Y + button.Height / 2);
        Press(view, inside);
        Release(view, inside);
        check(pageClicks == 1, "Dismissible drawer keeps the ordinary page tap available");

        Press(view, new(46, 130));
        Move(view, new(82, 130), delta: .03f);
        Release(view, new(82, 130), delta: .025f);
        Settle(view);
        check(open.Value && changes.SequenceEqual([true, false, true]),
            "Dismissible drawer accepts a fast opening gesture below its positional threshold");

        open.Value = false;
        Settle(view, rtl: true);
        Press(view, new(365, 130), rtl: true);
        var mirrored = Move(view, new(237, 130), rtl: true);
        check(!open.Value && Pixel(mirrored, 282, 52) == drawerFill.Rgba &&
            Pixel(mirrored, 278, 52) != drawerFill.Rgba,
            $"Dismissible drawer reveals from the right edge in RTL ({open.Value}; pixels {Pixel(mirrored, 282, 52):X8}/{Pixel(mirrored, 278, 52):X8})");
        Release(view, new(237, 130), rtl: true);
        Settle(view, rtl: true);
        check(open.Value && HasPane(), "Dismissible drawer commits a leftward opening swipe in RTL");

        open.Value = false;
        Settle(disabled);
        Press(disabled, new(46, 130));
        Move(disabled, new(177, 130));
        Release(disabled, new(177, 130));
        Settle(disabled);
        check(!open.Value && changes.Count == 4, "Dismissible drawer honors disabled gestures while keeping the binding available");

        Press(view, new(46, 90));
        Move(view, new(55, 161));
        Move(view, new(181, 163));
        Release(view, new(181, 163));
        check(!open.Value && changes.Count == 4, "Dismissible drawer leaves a vertical gesture with the page");

        UiWidget MakeDrawer(bool gesturesEnabled) => Dux.SizedBox(Material.DismissibleNavigationDrawer(pane,
            binding, Material.Text("Drawer content"), Material.TextButton(pageAction, () => pageClicks++),
            options, gesturesEnabled, width: 200), height: 174);

        UiAccessibilityElement Button() => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == UiAccessibilityRole.Button && item.Node.Name == pageAction);

        bool HasPane() => tree.CaptureSnapshot().Elements.Any(
            item => item.Node.Role == UiAccessibilityRole.Group && item.Node.Name == pane);

        byte[] Settle(UiWidget widget, bool rtl = false)
        {
            Frame(widget, Idle, rtl);
            return Frame(widget, Idle, rtl);
        }

        void Press(UiWidget widget, UiVector2 point, bool rtl = false)
            => Frame(widget, Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true }, rtl);

        byte[] Move(UiWidget widget, UiVector2 point, bool rtl = false, float delta = .45f)
            => Frame(widget, Idle with { MousePosition = point, LeftMouseDown = true }, rtl, delta);

        void Release(UiWidget widget, UiVector2 point, bool rtl = false, float delta = .45f)
            => Frame(widget, Idle with { MousePosition = point, LeftMouseReleased = true }, rtl, delta);

        byte[] Frame(UiWidget widget, UiInputState input, bool rtl = false, float delta = .45f) =>
            fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), background, ui.WhiteTextureId);
                widget.Render(ui);
            }, input, deltaTime: delta);
    }

    private static uint Pixel(byte[] pixels, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
}
