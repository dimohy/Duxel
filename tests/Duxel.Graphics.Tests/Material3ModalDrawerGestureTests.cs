using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ModalDrawerGestureTests
{
    private const int Width = 420, Height = 240;
    private static readonly UiColor Drawer = new(33, 110, 87);
    private static readonly UiColor Page = new(236, 202, 170);
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var open = new UiState<bool>(false);
        var writes = new List<bool>();
        var allowChanges = true;
        var binding = new UiBinding<bool>(() => open.Value, value =>
        {
            writes.Add(value);
            if (allowChanges) open.Value = value;
        });
        const string pane = "Modal destinations";
        const string pageAction = "Act on page";
        using var view = MakeDrawer(gesturesEnabled: true);
        using var disabled = MakeDrawer(gesturesEnabled: false);
        UiWidget MakeDrawer(bool gesturesEnabled) => Material.ModalNavigationDrawer(pane, binding,
            Material.Text("Drawer content"),
            Material.TextButton(pageAction, static () => { }),
            new Material3NavigationDrawerSheetOptions(Surface: new(ContainerColor: Drawer), PaneTitle: pane),
            gesturesEnabled,
            width: 200, scrimColor: new UiColor(0, 0, 0));
        var current = view;

        Settle();
        var pageBounds = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == pageAction).Node.Bounds;
        Press(new(44, 146));
        var opening = Move(new(144, 146));
        var scrimRed = Pixel(opening, 320, 170) & 0xFF;
        check(!open.Value && writes.Count == 0 && !HasPane() && Pixel(opening, 80, 160) == Drawer.Rgba &&
            Pixel(opening, 120, 160) != Drawer.Rgba && scrimRed >= 105 && scrimRed <= 132 &&
            tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == pageAction && item.Node.Bounds == pageBounds),
            "Modal drawer previews a held swipe and proportionate scrim without moving the page");
        Frame(Idle);
        var cancelled = Settle();
        check(!open.Value && writes.Count == 0 && !HasPane() && Pixel(cancelled, 80, 160) == Page.Rgba &&
            Pixel(cancelled, 320, 170) == Page.Rgba, "Modal drawer returns to its closed anchor after pointer cancellation");

        Press(new(36, 146));
        Move(new(166, 146));
        Release(new(166, 146));
        Settle();
        check(open.Value && writes.SequenceEqual([true]) && HasPane(),
            "Modal drawer commits its open anchor once after crossing the midpoint");
        check(tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == pageAction && item.Node.Bounds == pageBounds),
            "The modal preview transform does not displace page accessibility bounds after release");

        open.Value = true;
        writes.Clear();
        Settle();
        Press(new(170, 146));
        var closing = Move(new(40, 146));
        check(open.Value && writes.Count == 0 && Pixel(closing, 50, 160) == Drawer.Rgba &&
            Pixel(closing, 92, 160) != Drawer.Rgba,
            "Modal drawer follows a held closing swipe while the open binding is unchanged");
        Release(new(40, 146));
        Settle();
        check(!open.Value && writes.SequenceEqual([false]) && !HasPane(),
            "Modal drawer commits its closed anchor once after crossing the midpoint");
        check(tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == pageAction && item.Node.Bounds == pageBounds),
            "Closing the modal restores the original page accessibility bounds");

        open.Value = false;
        writes.Clear();
        Settle(rightToLeft: true);
        Press(new(374, 146), rightToLeft: true);
        var mirrored = Move(new(244, 146), rightToLeft: true);
        check(!open.Value && Pixel(mirrored, 330, 160) == Drawer.Rgba && Pixel(mirrored, 260, 160) != Drawer.Rgba,
            "Modal drawer previews leftward opening from the logical start in RTL");
        Release(new(244, 146), rightToLeft: true);
        Settle(rightToLeft: true);
        check(open.Value && writes.SequenceEqual([true]) && HasPane(),
            "Modal drawer commits the open anchor after a leftward swipe in RTL");

        open.Value = false;
        allowChanges = false;
        writes.Clear();
        Settle();
        Press(new(36, 146));
        Move(new(166, 146));
        Release(new(166, 146));
        var refused = Settle();
        check(!open.Value && writes.SequenceEqual([true]) && !HasPane() &&
            Pixel(refused, 80, 160) == Page.Rgba && Pixel(refused, 320, 170) == Page.Rgba,
            "Modal drawer restores its closed anchor after the binding vetoes opening");

        allowChanges = true;
        writes.Clear();
        current = disabled;
        Settle();
        Press(new(36, 146));
        Move(new(166, 146));
        Release(new(166, 146));
        Settle();
        check(!open.Value && writes.Count == 0 && !HasPane(),
            "Modal drawer with gestures disabled does not open by swiping");

        open.Value = true;
        Settle();
        Press(new(320, 146));
        Release(new(320, 146));
        Settle();
        check(open.Value && writes.Count == 0 && HasPane(),
            "Modal drawer with gestures disabled keeps its scrim while ignoring taps on it");

        var dialog = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == pane && item.Node.Role == UiAccessibilityRole.Dialog);
        tree.RequestAction(dialog.Node.Id, dialog.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Settle();
        check(dialog.Node.DismissLabel == "Close" && !open.Value && writes.SequenceEqual([false]) && !HasPane(),
            "Modal drawer exposes an accessible close action even when gestures are disabled");

        current = view;
        Settle();
        open.Value = true;
        Frame(Idle, delta: .01f);
        var entering = Frame(Idle, delta: .05f);
        var openingEdge = 200 + new UiSpringCurve(.9, 700).Sample(-200, 0, .05).Position;
        check(Math.Abs(RightEdge(entering) - openingEdge) < 2 &&
            Math.Abs((Pixel(entering, 320, 170) & 0xff) - (Page.Rgba & 0xff) * (1 - openingEdge / 200)) < 4,
            "Modal drawer opens with the standard DefaultSpatial spring and derives scrim opacity from the offset");

        Settle();
        open.Value = false;
        Frame(Idle, delta: .01f);
        var exiting = Frame(Idle, delta: .05f);
        var closingEdge = new UiSpringCurve(1, 3800).Sample(200, 0, .05).Position;
        check(Math.Abs(RightEdge(exiting) - closingEdge) < 2 &&
            Math.Abs((Pixel(exiting, 320, 170) & 0xff) - (Page.Rgba & 0xff) * (1 - closingEdge / 200)) < 4,
            "Programmatic modal close uses FastEffects while the scrim follows the closing offset");

        Settle();
        fixture.Context.SetDesign(Material3Theme.ExpressiveLight);
        open.Value = true;
        Frame(Idle, delta: .01f);
        var expressiveOpening = Frame(Idle, delta: .05f);
        var expressiveEdge = 200 + new UiSpringCurve(.8, 380).Sample(-200, 0, .05).Position;
        check(Math.Abs(RightEdge(expressiveOpening) - expressiveEdge) < 2,
            "The Expressive theme applies its own DefaultSpatial motion to the same modal drawer");
        var bounced = Frame(Idle, delta: .21f);
        check(RightEdge(bounced) > 200 && Pixel(bounced, 0, 160) == Drawer.Rgba,
            "The Expressive modal covers the left edge even when its opening spring overshoots");
        var reducedOpening = Frame(Idle, delta: .01f, reduced: true);
        check(RightEdge(reducedOpening) == 200 && HasPane(),
            "Switching to host reduced motion places the modal at its destination immediately");
        open.Value = false;
        Frame(Idle, rightToLeft: true, reduced: true);
        open.Value = true;
        Frame(Idle, rightToLeft: true, delta: .01f);
        var rtlBounce = Frame(Idle, rightToLeft: true, delta: .26f);
        check(Pixel(rtlBounce, 218, 160) == Drawer.Rgba && Pixel(rtlBounce, Width - 1, 160) == Drawer.Rgba,
            "The Expressive modal also covers the logical start edge during RTL overshoot");

        using var compact = Material.ModalNavigationDrawer("Files", binding, Material.Text("Short"), Material.Text("Page"),
            new Material3NavigationDrawerSheetOptions(PaneTitle: pane));
        using var wider = Material.ModalDrawerSheet(pane, binding,
            Dux.SizedBox(Material.Text("Wider"), width: 260), new Material3NavigationDrawerSheetOptions(PaneTitle: pane));
        using var capped = Material.ModalDrawerSheet(pane, binding,
            Dux.SizedBox(Material.Text("Capped"), width: 400), new Material3NavigationDrawerSheetOptions(PaneTitle: pane));
        using var inline = Dux.SizedBox(Material.DismissibleNavigationDrawer(pane, binding,
            Dux.SizedBox(Material.Text("Narrow"), width: 240), Material.Text("Page")), width: 210, height: 186);
        CheckWidth(compact, UiAccessibilityRole.Dialog, 240, "Modal drawer uses the Material minimum for short content");
        CheckWidth(wider, UiAccessibilityRole.Dialog, 284, "Modal drawer fits its content and padding inside the Material range");
        CheckWidth(capped, UiAccessibilityRole.Dialog, 360, "Modal drawer width stops at the Material maximum");
        CheckWidth(inline, UiAccessibilityRole.Group, 210, "Dismissible drawer respects a parent narrower than the Material minimum");

        open.Value = false;
        current = view;
        Settle();
        open.Value = true;
        Settle();
        Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] });
        check(open.Value && HasPane(), "A modal navigation drawer stays open on Escape key-down");
        Frame(Idle with { KeyEvents = [new(UiKey.Escape, false, KeyModifiers.None)] });
        Settle();
        check(!open.Value && !HasPane(), "A modal navigation drawer closes on Escape key-up");

        var scopedOpen = new UiState<bool>(true);
        var outsideClicks = 0;
        const string scopedName = "Panel navigation";
        const string outsideLabel = "Outside";
        using var bounded = Dux.Row(new(CrossAxisAlignment: UiCrossAxisAlignment.Start),
            Dux.SizedBox(Material.ModalNavigationDrawer(scopedName, scopedOpen.Binding, Material.Text("Files"),
                Material.Text("Panel contents"), new Material3NavigationDrawerSheetOptions(PaneTitle: scopedName),
                width: 180, scrimColor: new UiColor(0, 0, 0)), width: 270, height: 176),
            Material.TextButton(outsideLabel, () => outsideClicks++));
        current = bounded;
        var scopedPixels = Frame(Idle, reduced: true);
        var scopedPane = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == scopedName && item.Node.Role == UiAccessibilityRole.Dialog);
        check(scopedPane.Node.Bounds == new UiRect(12, 12, 180, 176) &&
            Pixel(scopedPixels, 235, 150) == new UiColor(0, 0, 0).Rgba && Pixel(scopedPixels, 305, 150) == Page.Rgba,
            $"A modal drawer in a bounded panel anchors to that panel and clips its scrim there ({scopedPane.Node.Bounds})");

        var outside = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == outsideLabel).Node.Bounds;
        var outsidePoint = new UiVector2(outside.X + outside.Width / 2, outside.Y + outside.Height / 2);
        Press(outsidePoint);
        Release(outsidePoint);
        check(scopedOpen.Value && outsideClicks == 1, "A control outside the bounded modal panel stays interactive");
        Press(new(235, 150));
        Release(new(235, 150));
        var scopedExit = Frame(Idle, delta: .05f);
        check(!scopedOpen.Value && Pixel(scopedExit, 235, 150) != Page.Rgba && Pixel(scopedExit, 305, 150) == Page.Rgba,
            "A tap inside the panel dismisses it and the exit scrim stays within the same panel");
        Settle();
        Press(new(22, 216));
        Move(new(170, 216));
        Release(new(170, 216));
        Settle();
        check(!scopedOpen.Value, "A horizontal drag outside the panel does not open its closed drawer");

        void CheckWidth(UiWidget widget, UiAccessibilityRole role, float expected, string description)
        {
            current = widget;
            Frame(Idle, reduced: true);
            var bounds = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == pane && item.Node.Role == role).Node.Bounds;
            check(MathF.Abs(bounds.Width - expected) < .01f, $"{description} ({bounds.Width})");
        }

        int RightEdge(byte[] pixels)
        {
            for (var x = Width - 1; x >= 0; x--)
                if (Pixel(pixels, x, 160) == Drawer.Rgba)
                    return x + 1;
            return 0;
        }

        bool HasPane() => tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == pane && item.Node.Role == UiAccessibilityRole.Dialog);

        byte[] Settle(bool rightToLeft = false)
        {
            Frame(Idle, rightToLeft);
            return Frame(Idle, rightToLeft);
        }

        void Press(UiVector2 point, bool rightToLeft = false) =>
            Frame(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true }, rightToLeft);

        byte[] Move(UiVector2 point, bool rightToLeft = false) =>
            Frame(Idle with { MousePosition = point, LeftMouseDown = true }, rightToLeft);

        void Release(UiVector2 point, bool rightToLeft = false) =>
            Frame(Idle with { MousePosition = point, LeftMouseReleased = true }, rightToLeft);

        byte[] Frame(UiInputState input, bool rightToLeft = false, float delta = .45f, bool reduced = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null,
                direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Page, ui.WhiteTextureId);
            current.Render(ui);
        }, input, deltaTime: delta, prefersReducedMotion: reduced);
    }

    private static uint Pixel(byte[] pixels, int x, int y) =>
        BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
}
