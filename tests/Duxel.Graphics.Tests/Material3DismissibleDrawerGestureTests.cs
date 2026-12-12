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

        var rest = Button().Node.Bounds.X;
        open.Value = true;
        Frame(view, Idle, delta: .01f);
        Frame(view, Idle, delta: .05f);
        var spatial = new UiSpringCurve(.9, 700);
        var openTravel = 200 + spatial.Sample(-200, 0, .05).Position;
        check(Math.Abs(Button().Node.Bounds.X - rest - openTravel) < .1,
            "Dismissible drawer moves its page along the DefaultSpatial opening spring");

        Settle(view);
        open.Value = false;
        Frame(view, Idle, delta: .01f);
        Frame(view, Idle, delta: .05f);
        var closeTravel = new UiSpringCurve(1, 3800).Sample(200, 0, .05).Position;
        check(Math.Abs(Button().Node.Bounds.X - rest - closeTravel) < .1,
            "Dismissible drawer closing through its binding moves the page along FastEffects");

        Settle(view);
        Press(view, new(46, 130));
        Move(view, new(106, 130), delta: .2f);
        Release(view, new(106, 130), delta: .15f);
        Frame(view, Idle, delta: .05f);
        var returnTravel = spatial.Sample(60, 0, .05).Position;
        check(!open.Value && Math.Abs(Button().Node.Bounds.X - rest - returnTravel) < .1,
            "A released short swipe returns the dismissible drawer to its closed anchor with DefaultSpatial");

        Settle(view);
        open.Value = true;
        Settle(view);
        var group = Group();
        var focused = tree.CaptureSnapshot().Elements.Where(item => item.Node.Focused).Select(item => item.Node.Name).FirstOrDefault();
        check(focused == "Close", $"Opening the inline drawer transfers keyboard focus to its first visible control ({focused})");
        Escape(down: true);
        check(open.Value, "The inline drawer waits for the unmodified Escape key release");
        Escape(down: false);
        Settle(view);
        check(!open.Value && !HasPane(), "An Escape release within the inline drawer closes it");

        open.Value = true;
        Settle(view);
        var page = Button();
        tree.RequestAction(page.Node.Id, page.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Frame(view, Idle);
        Escape(down: false);
        check(open.Value && Button().Node.Focused, "Escape on the adjacent page leaves an open inline drawer available");

        group = Group();
        var result = tree.RequestAction(group.Node.Id, group.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Settle(view);
        check(group.Node.DismissLabel == "Close" && result == UiAccessibilityResult.Success && !open.Value && !HasPane(),
            "The accessible inline pane exposes a dismiss action that closes its binding");

        CheckBackPreview(rtl: false);
        CheckBackPreview(rtl: true);
        CheckPageTranslation(rtl: false);
        CheckPageTranslation(rtl: true);
        CheckStandaloneSheetBack();

        void CheckPageTranslation(bool rtl)
        {
            const string startLabel = "Page start button";
            const string endLabel = "Page end button";
            var activationCount = 0;
            var fullPage = Dux.Row(new UiFlexOptions { MirrorInRightToLeft = true },
                Dux.SizedBox(Material.TextButton(startLabel, () => { }), width: 86),
                Dux.Expanded(Dux.SizedBox()),
                Dux.SizedBox(Material.TextButton(endLabel, () => activationCount++), width: 86));
            open.Value = false;
            using var host = Dux.SizedBox(Material.DismissibleNavigationDrawer(pane, binding,
                Material.Text("Drawer content"), fullPage, options, width: 200), height: 174);
            Settle(host, rtl);
            var atRest = FindButton(startLabel).Bounds;
            var farButton = FindButton(endLabel);
            open.Value = true;
            Settle(host, rtl);
            Frame(host, Idle, rtl);
            var displaced = FindButton(startLabel).Bounds;
            var clippedEnd = tree.CaptureSnapshot().Elements.Where(item => item.Node.Name == endLabel)
                .All(item => item.Node.Offscreen);
            var offset = rtl ? -200 : 200;
            check(!farButton.Offscreen && MathF.Abs(displaced.X - atRest.X - offset) < .01f &&
                displaced.Width == atRest.Width && clippedEnd,
                $"Opening the dismissible drawer translates a full-width page and clips its trailing controls (RTL={rtl}; {atRest}; {displaced}; trailing clipped={clippedEnd})");
            var priorEnd = farButton.Bounds;
            var click = new UiVector2(priorEnd.X + priorEnd.Width * .5f, priorEnd.Y + priorEnd.Height * .5f);
            Press(host, click, rtl);
            Release(host, click, rtl);
            open.Value = false;
            Settle(host, rtl);
            Frame(host, Idle, rtl);
            check(activationCount == 0 && FindButton(startLabel).Bounds == atRest &&
                FindButton(endLabel).Bounds == priorEnd && !FindButton(endLabel).Offscreen,
                $"Clipped page controls stay inert and return to their original positions when the drawer closes (RTL={rtl})");

            UiAccessibilityNode FindButton(string name) => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name).Node;
        }

        void CheckStandaloneSheetBack()
        {
            open.Value = true;
            using var host = Dux.SizedBox(Dux.Align(Material.DismissibleDrawerSheet(pane, binding,
                Material.Text("Drawer content"), options, width: 200)), width: Width - 24, height: 174);
            Settle(host);
            Frame(host, Idle);
            var initial = Group().Node.Bounds;
            Frame(host, Idle with { MousePosition = new(3, 92), LeftMouseDown = true, LeftMousePressed = true,
                IsTouchContact = true }, delta: .04f);
            var preview = Frame(host, Idle with { MousePosition = new(39, 92), LeftMouseDown = true,
                IsTouchContact = true }, delta: .04f);
            var grown = Group().Node.Bounds;
            var extendedX = (int)(initial.X + initial.Width) + 2;
            check(open.Value && grown.Width > initial.Width && grown.Height < initial.Height &&
                Pixel(preview, extendedX, 92) == drawerFill.Rgba,
                $"A standalone dismissible sheet grows beyond its original allocation within the parent viewport ({initial}; {grown})");
            Frame(host, Idle with { MousePosition = new(39, 92), LeftMouseReleased = true, IsTouchContact = true }, delta: .04f);
            Settle(host);
            check(Group().Node.Bounds == initial && open.Value, "Canceling Back restores the standalone dismissible sheet");
        }

        void CheckBackPreview(bool rtl)
        {
            open.Value = true;
            Settle(view, rtl);
            Frame(view, Idle, rtl);
            var drawer = Group().Node.Bounds;
            var page = Button().Node.Bounds;
            var from = rtl ? Width - 3 : 3;
            var direction = rtl ? -1 : 1;
            Touch(from, down: true, press: true);
            var preview = Touch(from + 36 * direction, down: true);
            var growing = Group().Node.Bounds;
            var extendedX = rtl ? (int)drawer.X - 2 : (int)(drawer.X + drawer.Width) + 2;
            check(open.Value && growing.Width > drawer.Width && growing.Height < drawer.Height &&
                Button().Node.Bounds == page && Pixel(preview, extendedX, 92) == drawerFill.Rgba,
                $"A start-edge Back preview grows the dismissible drawer over the page without moving it (RTL={rtl}; {drawer}; {growing})");
            Touch(from + 36 * direction, release: true);
            Settle(view, rtl);
            check(open.Value && Group().Node.Bounds == drawer && Button().Node.Bounds == page,
                $"A short dismissible drawer Back gesture restores the open layout (RTL={rtl})");

            var opposite = Width - from;
            Touch(opposite, down: true, press: true);
            Touch(opposite - 80 * direction, down: true);
            var shrinking = Group().Node.Bounds;
            check(open.Value && shrinking.Width < drawer.Width && shrinking.Height < drawer.Height &&
                Button().Node.Bounds == page,
                $"An opposite-edge Back preview shrinks the dismissible drawer without moving its page (RTL={rtl}; {shrinking})");
            Touch(opposite - 80 * direction, release: true);
            // Present the intermediate frames while the retained outer paint still uses the Back body.
            for (var frame = 0; frame < 8; frame++)
                Frame(view, Idle, rtl, delta: 1f / 60);
            Settle(view, rtl);
            check(!open.Value && !HasPane(), $"A committed edge Back closes the dismissible drawer (RTL={rtl})");

            byte[] Touch(float x, bool down = false, bool press = false, bool release = false) =>
                Frame(view, Idle with { MousePosition = new(x, 92), LeftMouseDown = down, LeftMousePressed = press,
                    LeftMouseReleased = release, IsTouchContact = true }, rtl, delta: .04f);
        }

        UiWidget MakeDrawer(bool gesturesEnabled) => Dux.SizedBox(Material.DismissibleNavigationDrawer(pane,
            binding, Material.Text("Drawer content"), Material.TextButton(pageAction, () => pageClicks++),
            options, gesturesEnabled, width: 200), height: 174);

        UiAccessibilityElement Button() => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == UiAccessibilityRole.Button && item.Node.Name == pageAction);

        bool HasPane() => tree.CaptureSnapshot().Elements.Any(
            item => item.Node.Role == UiAccessibilityRole.Group && item.Node.Name == pane);

        UiAccessibilityElement Group() => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == UiAccessibilityRole.Group && item.Node.Name == pane);

        void Escape(bool down) => Frame(view, Idle with { KeyEvents = [new(UiKey.Escape, down, KeyModifiers.None)] });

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
