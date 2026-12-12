using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3NavigationDestinationTests
{
    private const int Width = 420;
    private const int Height = 250;
    private static readonly UiColor SelectedIcon = new(27, 164, 97);
    private static readonly UiColor InactiveIcon = new(58, 106, 215);
    private static readonly UiColor TextInk = new(230, 124, 48);
    private static readonly UiColor Surface = new(126, 62, 167);
    private static readonly UiInputState Idle = new(new(-200, -200), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        CheckDestinations(Material.NavigationBar, "bar");
        CheckDestinations(Material.NavigationRail, "rail");
        CheckNavigationBarSurface(check);
        CheckShortNavigationBarSurface(check);
        CheckNavigationRailSurface(check);
        CheckScopedIndicatorMotion(check);
        CheckCustomBarIconLayout(output, check);
        CheckCustomRailIconLayout(check);
        CheckCustomDestinationLabels(output, check);
        CheckTabRows(check);
        CheckTabRowIndicatorsAndScroll(check);
        CheckTabRowViewport(check);
        CheckTabRowAppearance(check);
        CheckStandaloneTabs(check);
        CheckDrawerItems(output, check);
        CheckDrawerItemAppearance(check);
        CheckPermanentDrawerSheet(check);
        CheckModalAndDismissibleDrawerSheets(check);
        CheckAdaptiveDestinations(output, check);
        CheckAdaptiveIconDimensions(check);
        CheckShortArrangements(output, check);
        CheckDirectShortNavigation(output, check);
        CheckDirectStandardNavigation(output, check);
        CheckDirectWideNavigation(output, check);
        CheckWideRailIndicatorPadding(output, check);
        CheckWideRailArrangements(check);
        CheckWideRailGeometryMotion(check);
        CheckModalWideRail(output, check);
        CheckModalWideRail(output, check, direct: true);
        CheckModalWideRailThemeShape(check);
        CheckAdaptiveModalWideRail(output, check);
        CheckModalWideRailOverflow(output, check);
        CheckModalWideRailSurfaceSwipe(output, check);
        CheckPersistentModalRail(output, check);
        CheckPersistentModalRail(output, check, direct: true);
        CheckPersistentModalRailInsets(output, check);
        CheckPredictiveNavigationBack(output, check);

        void CheckDestinations(Func<string, UiBinding<string?>, Material3NavigationItem[], bool, UiWidget> create, string name)
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            fixture.Context.SetDesign(Material3Theme.Dark);
            const string first = "모든 파일";
            const string second = "다운로드한 항목만";
            var selected = new UiState<string?>("first");
            var source = new UiInteractionSource();
            var colors = new Material3NavigationItemColors(SelectedIcon, TextInk, Surface, InactiveIcon, TextInk);
            Material3NavigationItem[] items =
            [
                new("first", first, Material3Symbol.More, AlwaysShowLabel: false, SelectedSymbol: Material3Symbol.Check, Colors: colors),
                new("second", second, Material3Symbol.More, AlwaysShowLabel: false, SelectedSymbol: Material3Symbol.Check,
                    Colors: colors, InteractionSource: source),
                new("disabled", "사용 불가", Material3Symbol.More, Enabled: false, IconOnly: true, Colors: colors)
            ];
            using var animated = create(name, selected.Binding, items, false);
            UiWidget active = animated;
            byte[] Capture(UiInputState? input = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                active.Render(ui);
            }, input ?? Idle);
            UiAccessibilityElement Find(string title) => tree.CaptureSnapshot().Elements.Single(
                element => element.Node.Role == UiAccessibilityRole.Tab && element.Node.Name == title);

            var rest = Capture();
            var a = Find(first);
            var b = Find(second);
            var disabled = Find("사용 불가");
            var centered = ColorBounds(rest, b.Node.Bounds, InactiveIcon, tolerance: 56);
            check(a.Node.Selected == true && b.Node.Selected == false && !disabled.Node.Enabled &&
                ColorBounds(rest, a.Node.Bounds, TextInk).Width > 0 && ColorBounds(rest, b.Node.Bounds, TextInk).Width == 0 &&
                centered.Width > 0 && MathF.Abs(centered.Y + centered.Height / 2 - (b.Node.Bounds.Y + b.Node.Bounds.Height / 2)) <= 2,
                $"A navigation {name} shows only the selected label and centers the remaining icons ({centered})");

            var point = new UiVector2(b.Node.Bounds.X + b.Node.Bounds.Width / 2, b.Node.Bounds.Y + b.Node.Bounds.Height - 5);
            var pressed = Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true };
            Capture(pressed);
            check((source.Active & UiInteraction.Press) != 0 && selected.Value == "first",
                $"The navigation {name} publishes a press even while the pointer is in a hidden label's area");
            Capture(Idle with { MousePosition = point, LeftMouseReleased = true });
            var moving = Capture();
            check(selected.Value == "second" && Find(second).Node.Selected == true &&
                !moving.AsSpan().SequenceEqual(rest) && ColorBounds(moving, b.Node.Bounds, SelectedIcon).Width == 0 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue,
                $"The navigation {name} updates the selection and schedules the intermediate icon color and position");
            fixture.Context.State.AdvanceTime(.5f);
            var settled = Capture();
            var activated = ColorBounds(settled, b.Node.Bounds, SelectedIcon);
            var selectedLabel = ColorBounds(settled, b.Node.Bounds, TextInk);
            var selectionFill = ColorBounds(settled, b.Node.Bounds, Surface);
            // The rounded leading/trailing edges can cover a partial pixel at a fractional center.
            var indicatorFits = selectionFill is { Width: >= 54 and <= 56, Height: 32 } &&
                MathF.Abs(selectionFill.X + selectionFill.Width / 2 - (b.Node.Bounds.X + b.Node.Bounds.Width / 2)) <= 1;
            check(Find(second).Node.Bounds == b.Node.Bounds && Find(first).Node.Bounds == a.Node.Bounds &&
                activated.Y < centered.Y && selectedLabel.Y > activated.Y + activated.Height &&
                selectedLabel.Width > 32 && ColorBounds(settled, a.Node.Bounds, TextInk).Width == 0 &&
                indicatorFits && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"The navigation {name} settles to the centered 56×32 indicator and full Korean label without moving its hit targets ({selectionFill}; icon {activated}; label {selectedLabel}; next {fixture.Context.State.NextScheduledFrameTimeSeconds})");
            fixture.WriteCapturePng(Path.Combine(output, $"material-nav-reveal-{name}.png"), settled);

            using var reduced = create(name, selected.Binding, items, true);
            active = reduced;
            Capture();
            selected.Value = "first";
            var snapped = Capture();
            check(ColorBounds(snapped, Find(first).Node.Bounds, TextInk).Width > 0 &&
                ColorBounds(snapped, Find(second).Node.Bounds, TextInk).Width == 0 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"Reduced motion snaps the navigation {name} label, icon and indicator on the first frame");
        }
    }

    private static void CheckScopedIndicatorMotion(Action<bool, string> check)
    {
        var slow = new Material3SpringSpec(.9, 55);
        var fast = new Material3SpringSpec(.9, 2400);
        foreach (var kind in new[] { "navigation bar", "navigation rail", "short bar", "wide rail" })
        {
            var adaptive = kind is "short bar" or "wide rail";
            var low = Samples(kind, slow, slow, fast);
            var defaultFast = Samples(kind, fast, slow, fast);
            var fastFast = Samples(kind, slow, fast, fast);
            var slowEffects = Samples(kind, fast, fast, slow);
            var allFast = Samples(kind, fast, fast, fast);
            check(adaptive
                    ? defaultFast > low && fastFast == low && slowEffects == allFast
                    : defaultFast == low && fastFast > low && slowEffects < allFast,
                $"Nested theme motion uses the Android selection springs for {kind} ({low}/{defaultFast}/{fastFast}/{slowEffects}/{allFast})");
        }

        static int Samples(string kind, Material3SpringSpec defaultSpatial, Material3SpringSpec fastSpatial, Material3SpringSpec effects)
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
            fixture.Context.SetDesign(Material3Theme.Light);
            var state = new UiState<string?>("other");
            var indicator = new UiColor(245, 18, 25);
            var colors = new Material3NavigationItemColors(default(UiColor), default(UiColor), indicator, default(UiColor), default(UiColor))
            {
                SelectedStartLabel = default(UiColor)
            };
            Material3NavigationItem[] items =
            [
                new("other", "Other", Material3Symbol.Menu, Colors: colors with { Indicator = default(UiColor) }),
                new("files", "Files", Material3Symbol.More, Colors: colors)
            ];
            var nav = kind switch
            {
                "short bar" => Material.ShortNavigationBar(kind, state.Binding, items),
                "wide rail" => Material.WideNavigationRail(kind, state.Binding, items),
                "navigation rail" => Material.NavigationRail(kind, state.Binding, items),
                _ => Material.NavigationBar(kind, state.Binding, items),
            };
            using var root = Material.MaterialExpressiveTheme(Material.MaterialTheme(nav,
                new() { SpringScheme = new(DefaultEffects: effects) }),
                new Material3ThemeOptions { SpringScheme = new(DefaultSpatial: defaultSpatial, FastSpatial: fastSpatial) });
            byte[] Capture() => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                root.Render(ui);
            }, Idle, deltaTime: .03f);
            Capture();
            state.Value = "files";
            Capture();
            var pixels = Capture();
            var visible = 0;
            for (var index = 0; index < pixels.Length; index += 4)
            {
                var red = pixels[index];
                if (red - pixels[index + 1] > 50 && red - pixels[index + 2] > 50)
                    visible++;
            }
            return visible;
        }
    }

    private static void CheckCustomRailIconLayout(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var selected = new UiState<string?>("account");
        var activeIcon = new UiColor(31, 176, 103);
        var passiveIcon = new UiColor(76, 131, 217);
        var activeFill = new UiColor(117, 70, 148);
        var iconOnlyFill = new UiColor(142, 74, 119);
        UiWidget Icon(float width, float height, UiColor color) => Material.Surface(Dux.SizedBox(Material.Text(" "),
            width: width, height: height), new Material3SurfaceOptions(ContainerColor: color));
        Material3NavigationItem[] items =
        [
            new("account", "계정 설정", Material3Symbol.Menu, AlwaysShowLabel: false, Colors: new(SelectedLabel: TextInk, Indicator: activeFill))
            {
                IconContent = Icon(18, 14, passiveIcon),
                SelectedIconContent = Icon(66, 50, activeIcon)
            },
            new("menu", "메뉴", Material3Symbol.More, IconOnly: true, Colors: new(Indicator: iconOnlyFill))
            {
                IconContent = Icon(28, 18, passiveIcon)
            }
        ];
        using var rail = Material.NavigationRail("Rail icon dimensions", selected.Binding, items, reducedMotion: true);
        byte[] Capture() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            rail.Render(ui);
        }, Idle);
        UiRect Find(string name) => tree.CaptureSnapshot().Elements.Single(e =>
            e.Node.Name == name && e.Node.Role == UiAccessibilityRole.Tab).Node.Bounds;
        var pixels = Capture();
        var account = Find("계정 설정");
        var menu = Find("메뉴");
        var icon = ColorBounds(pixels, account, activeIcon);
        var indicator = ColorBounds(pixels, account, activeFill);
        var text = ColorBounds(pixels, account, TextInk);
        check(account is { Width: 98, Height: 82 } && menu is { Width: 80, Height: 56 } && menu.X - account.X == 9 &&
            menu.Y - account.Y - account.Height == 4 && icon is { Width: 66, Height: 50 } &&
            indicator is { Width: >= 96 and <= 98, Height: 58 } && icon.Y - indicator.Y == 4 &&
            indicator.X + indicator.Width / 2 == icon.X + icon.Width / 2 && text.Y > icon.Y + icon.Height,
            $"The rail measures the selected icon for its indicator and label and centers the narrower sibling ({account}; {menu}; {icon}; {indicator}; {text})");

        selected.Value = "menu";
        pixels = Capture();
        account = Find("계정 설정");
        menu = Find("메뉴");
        var iconOnly = ColorBounds(pixels, menu, iconOnlyFill);
        var unselected = ColorBounds(pixels, account, passiveIcon);
        check(account is { Width: 80, Height: 56 } && menu.Y - account.Y == 60 &&
            unselected is { Width: 18, Height: 14 } && unselected.Y - account.Y == 21 &&
            iconOnly is { Width: >= 58 and <= 60, Height: 50 } && iconOnly.Y - menu.Y == 3 &&
            iconOnly.X + iconOnly.Width / 2 == menu.X + menu.Width / 2 && ColorBounds(pixels, account, TextInk) == default,
            $"Switching rail selection remeasures both items and uses the icon-only indicator padding ({account}; {menu}; {iconOnly}; {unselected})");
    }

    private static void CheckNavigationBarSurface(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);

        var backdrop = new UiColor(19, 51, 85);
        var fill = new UiColor(192, 228, 213);
        var ink = new UiColor(12, 74, 91);
        var screen = new UiRect(0, 0, Width, Height);
        var selected = new UiState<string?>("first");
        Material3NavigationItem[] Items() => [new("first", "First stop", Material3Symbol.Menu),
            new("second", "Second stop", Material3Symbol.More)];
        using var standard = Material.NavigationBar("Standard", selected.Binding, Items(), reducedMotion: true);
        using var custom = Material.NavigationBar("Configured", selected.Binding, Items(),
            new(ContainerColor: fill, ContentColor: ink, WindowInsets: new(9, 6, 15, 12)), reducedMotion: true);

        byte[] Capture(UiWidget child) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(screen, backdrop, ui.WhiteTextureId);
            child.Render(ui);
        }, Idle);
        UiRect FindTab(string name) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == UiAccessibilityRole.Tab && element.Node.Name == name).Node.Bounds;

        fixture.WindowInsets = new(new(17, 21, 29, 13), new(0, 0, 0, 54));
        var frame = Capture(standard);
        var light = ColorBounds(frame, screen, Material3Theme.LightColors.SurfaceContainer);
        var first = FindTab("First stop");
        var second = FindTab("Second stop");
        check(light is { X: 12, Y: 12, Width: 396, Height: 93 } && first is { X: 29, Y: 12, Width: 171, Height: 80 } &&
            second.X + second.Width == 379,
            $"NavigationBar uses light SurfaceContainer over the horizontal and bottom system insets ({light}; {first}; {second})");

        fixture.Context.SetDesign(Material3Theme.Dark);
        fixture.WindowInsets = new(new(6, 30, 15, 2), new(0, 0, 0, 75));
        frame = Capture(standard);
        var dark = ColorBounds(frame, screen, Material3Theme.DarkColors.SurfaceContainer);
        first = FindTab("First stop");
        check(dark is { X: 12, Y: 12, Width: 396, Height: 82 } && first is { X: 18, Y: 12, Width: 183.5f, Height: 80 },
            $"NavigationBar remeasures when the host insets change and switches its surface with the theme ({dark}; {first})");

        fixture.Context.SetDesign(Material3Theme.Light);
        frame = Capture(custom);
        var outer = ColorBounds(frame, screen, fill);
        first = FindTab("First stop");
        var activeInk = ColorBounds(frame, screen, Material3Theme.LightColors.Secondary!.Value);
        check(outer is { X: 12, Y: 12, Width: 396, Height: 98 } && first is { X: 21, Y: 18, Width: 182, Height: 80 } &&
            activeInk.Width > 0 && ColorBounds(frame, screen, ink) == default,
            $"Explicit insets and surface color replace the host defaults while items keep their color roles ({outer}; {first})");

        using var arbitrary = Material.NavigationBar(Material.Text("Direct content"),
            new(ContainerColor: fill, ContentColor: ink, TonalElevation: 6, WindowInsets: new(0)));
        frame = Capture(arbitrary);
        outer = ColorBounds(frame, screen, fill);
        var text = ColorBounds(frame, screen, ink);
        check(outer is { X: 12, Y: 12, Width: 396, Height: 80 } && text.Width > 15 && text.Y > 34 && text.Y < 58,
            $"Custom content inherits its surface ink, stays vertically centered, and can opt out of window insets ({outer}; {text})");

        var scheme = Material3Theme.LightColors;
        var tinted = NavigationBarTint(scheme.Surface, scheme.SurfaceTint ?? scheme.Primary, 6);
        using var tonal = Material.NavigationBar(Material.Text("Tonal surface"),
            new(ContainerColor: scheme.Surface, TonalElevation: 6, WindowInsets: new(0)));
        using var blockedTone = Material.TonalElevationScope(Material.NavigationBar(Material.Text("Flat surface"),
            new(ContainerColor: scheme.Surface, TonalElevation: 6, WindowInsets: new(0))), false);
        check(ColorBounds(Capture(tonal), screen, tinted) is { Width: 396, Height: 80 } &&
            ColorBounds(Capture(blockedTone), screen, scheme.Surface) is { Width: 396, Height: 80 },
            "Tonal elevation tints only the theme Surface role and respects a disabled tonal scope");

        var clear = new UiColor(0, 0, 0, 0);
        using var transparent = Material.NavigationBar(Material.Text("On transparent"),
            new(ContainerColor: clear, ContentColor: ink, WindowInsets: new(0)));
        frame = Capture(transparent);
        check(ColorBounds(frame, screen, backdrop) == screen && ColorBounds(frame, screen, ink).Width > 15,
            "A transparent navigation bar retains its content colors and leaves the underlying pixels visible");

        using var nested = Dux.Column(new UiFlexOptions(Spacing: 4),
            Material.NavigationBar(Material.NavigationBar(Material.Text("Shared label"),
                    new(ContainerColor: clear, WindowInsets: new(9, 0, 0, 14))),
                new(ContainerColor: clear, ContentColor: ink, WindowInsets: new(9, 0, 0, 14))),
            Material.NavigationBar(Material.Text("Shared label"), new(ContainerColor: fill, ContentColor: ink, WindowInsets: new(9, 0, 0, 14))));
        frame = Capture(nested);
        var siblingSurface = ColorBounds(frame, screen, fill);
        var nestedText = ColorBounds(frame, new(0, 0, Width, 108), ink);
        var siblingText = ColorBounds(frame, new(0, 108, Width, 110), ink);
        check(siblingSurface is { X: 12, Y: 110, Width: 396, Height: 94 } && nestedText.Width > 15 &&
            (nestedText with { Y = nestedText.Y + 98 }) == siblingText,
            $"Nested bars consume shared insets once, inherit content color, and restore insets for siblings ({siblingSurface}; {nestedText}; {siblingText})");

        var childInk = new UiColor(132, 47, 69);
        using var nestedSurface = Material.NavigationBar(Material.Surface(Material.Text("Local color"),
                new Material3SurfaceOptions(ContainerColor: clear, ContentColor: childInk)),
            new(ContainerColor: fill, ContentColor: ink, WindowInsets: new(0)));
        frame = Capture(nestedSurface);
        check(ColorBounds(frame, screen, childInk).Width > 15 && ColorBounds(frame, screen, ink) == default,
            "Custom bar content can override the inherited ink in a nested Material Surface");

        static UiColor NavigationBarTint(UiColor surface, UiColor tint, float elevation)
        {
            var alpha = (4.5 * Math.Log(elevation + 1) + 2) / 100;
            byte Mix(int shift) => (byte)Math.Round((byte)(surface.Rgba >> shift) * (1 - alpha) + (byte)(tint.Rgba >> shift) * alpha);
            return new(Mix(0), Mix(8), Mix(16));
        }
    }

    private static void CheckShortNavigationBarSurface(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var backdrop = new UiColor(19, 51, 85);
        var fill = new UiColor(201, 219, 228);
        var ink = new UiColor(16, 82, 96);
        var screen = new UiRect(0, 0, Width, Height);
        var selected = new UiState<string?>("first");
        Material3NavigationItem[] Items() =>
            [new("first", "First", Material3Symbol.Menu), new("second", "Second", Material3Symbol.More)];
        using var automatic = Material.ShortNavigationBar("Automatic", selected.Binding, Items(), reducedMotion: true);
        using var custom = Material.ShortNavigationBar("Custom", selected.Binding, Items(),
            new(ContainerColor: fill, ContentColor: ink, WindowInsets: new(9, 6, 15, 12)), reducedMotion: true);
        using var direct = Material.ShortNavigationBar(Material.Text("Direct content"),
            new(ContainerColor: fill, ContentColor: ink, WindowInsets: new(0)));
        using var legacy = Material.ShortNavigationBar("Legacy", new UiState<int>(0).Binding, ["First", "Second"]);

        byte[] Capture(UiWidget widget, bool rtl = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.GetWindowDrawList().AddRectFilled(screen, backdrop, ui.WhiteTextureId);
            widget.Render(ui);
        }, Idle);
        UiRect First() => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == UiAccessibilityRole.Tab && element.Node.Name == "First").Node.Bounds;

        fixture.WindowInsets = new(new(17, 21, 29, 13), new(0, 0, 0, 54));
        var frame = Capture(automatic);
        var surface = ColorBounds(frame, screen, Material3Theme.LightColors.SurfaceContainer);
        check(surface is { X: 12, Y: 12, Width: 396, Height: 77 } && First() is { X: 29, Y: 12, Width: 175, Height: 64 },
            $"ShortNavigationBar fills the window inset areas and keeps destinations in a 64 DIP row ({surface}; {First()})");

        fixture.Context.SetDesign(Material3Theme.Dark);
        fixture.WindowInsets = new(new(6, 30, 14, 2), new(0, 0, 0, 75));
        frame = Capture(automatic, rtl: true);
        surface = ColorBounds(frame, screen, Material3Theme.DarkColors.SurfaceContainer);
        check(surface is { X: 12, Y: 12, Width: 396, Height: 66 } && First() is { X: 206, Y: 12, Width: 188, Height: 64 },
            $"ShortNavigationBar updates host insets and preserves physical inset sides in RTL ({surface}; {First()})");

        frame = Capture(custom);
        surface = ColorBounds(frame, screen, fill);
        check(surface is { X: 12, Y: 12, Width: 396, Height: 82 } && First() is { X: 21, Y: 18, Width: 186, Height: 64 } &&
            ColorBounds(frame, screen, ink) == default,
            $"Explicit short bar insets replace the host defaults and preserve destination ink roles ({surface}; {First()})");

        frame = Capture(direct);
        surface = ColorBounds(frame, screen, fill);
        var text = ColorBounds(frame, screen, ink);
        check(surface is { X: 12, Y: 12, Width: 396, Height: 64 } && text.Width > 15 && text.Y > 29 && text.Y < 54,
            $"Short bar direct content inherits its configured color and can opt out of host insets ({surface}; {text})");

        Capture(legacy);
        check(First() is { X: 18, Y: 12, Width: 188, Height: 64 },
            $"The label-array overload uses the same default insets and equal-width layout ({First()})");
    }

    private static void CheckNavigationRailSurface(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.WindowInsets = new(new(14, 16, 27, 10), new(0, 0, 0, 72));
        var selected = new UiState<string?>("files");
        var backdrop = new UiColor(19, 51, 85);
        var fill = new UiColor(188, 223, 208);
        var headerFill = new UiColor(204, 189, 225);
        var ink = new UiColor(30, 61, 105);
        var screen = new UiRect(0, 0, Width, Height);
        Material3NavigationItem[] Items() => [new("files", "Files", Material3Symbol.Menu), new("more", "More", Material3Symbol.More)];

        byte[] Capture(UiWidget widget, bool rtl = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(screen, backdrop, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            widget.Render(ui);
        }, Idle);
        UiAccessibilityElement Find(UiAccessibilityRole role, string name) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == role && element.Node.Name == name);

        using var standard = Material.NavigationRail("Standard rail", selected.Binding, Items(), reducedMotion: true);
        var frame = Capture(standard);
        var rail = ColorBounds(frame, screen, Material3Theme.LightColors.Surface);
        var first = Find(UiAccessibilityRole.Tab, "Files").Node.Bounds;
        var second = Find(UiAccessibilityRole.Tab, "More").Node.Bounds;
        check(rail is { X: 12, Y: 12, Width: 94, Height: 226 } && first is { X: 26, Y: 32, Width: 80, Height: 56 } &&
            second.Y == 92,
            $"NavigationRail fills the bounded height and uses vertical and start system insets with the base gaps ({rail}; {first}; {second})");

        fixture.Context.SetDesign(Material3Theme.Dark);
        frame = Capture(standard, rtl: true);
        rail = ColorBounds(frame, screen, Material3Theme.DarkColors.Surface);
        first = Find(UiAccessibilityRole.Tab, "Files").Node.Bounds;
        check(rail is { X: 12, Y: 12, Width: 107, Height: 226 } && first is { X: 12, Y: 32, Width: 80, Height: 56 },
            $"NavigationRail mirrors its system start inset in RTL and resolves the dark Surface role ({rail}; {first})");

        fixture.Context.SetDesign(Material3Theme.Light);
        var activations = 0;
        var header = Material.Surface("Rail shortcut", Dux.SizedBox(Material.Text("Add"), width: 32, height: 18),
            () => activations++, new Material3SurfaceOptions(ContainerColor: headerFill), padding: 0);
        using var custom = Dux.SizedBox(Material.NavigationRail("Configured rail", selected.Binding, Items(),
            new Material3NavigationRailOptions(fill, ink, new(9, 7, 17, 11), header), reducedMotion: true), height: 220);
        frame = Capture(custom);
        rail = ColorBounds(frame, screen, fill);
        var button = Find(UiAccessibilityRole.Button, "Rail shortcut");
        var marker = ColorBounds(frame, screen, headerFill);
        first = Find(UiAccessibilityRole.Tab, "Files").Node.Bounds;
        check(rail is { X: 12, Y: 12, Width: 106, Height: 220 } && marker is { X: 37, Y: 23, Width: 48, Height: 48 } &&
            ColorBounds(frame, button.Node.Bounds, ink).Width > 5 && first is { X: 21, Y: 87, Width: 80, Height: 56 },
            $"NavigationRail paints explicit insets and centers a header with the configured ink and reference gap ({rail}; {marker}; {first})");
        tree.RequestAction(button.Node.Id, button.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Capture(custom);
        check(activations == 1 && selected.Value == "files" && Find(UiAccessibilityRole.Tab, "Files").Node.Selected == true,
            "The navigation rail header can be invoked independently of destination selection");

        using var customContent = Material.NavigationRail(Material.Text("Status"),
            new Material3NavigationRailOptions(new(0, 0, 0, 0), ink, new(0)));
        frame = Capture(customContent);
        var text = ColorBounds(frame, screen, ink);
        check(ColorBounds(frame, screen, backdrop) == screen && text is { Width: > 15, X: > 25, Y: >= 16 and < 26 },
            $"An empty inset and transparent rail preserve centered custom content ({text})");
    }

    private static void CheckCustomBarIconLayout(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        const string label = "다운로드한 항목";
        const string otherLabel = "최근 파일";
        const string iconOnlyLabel = "검색";
        var checkedKey = new UiState<string?>("files");
        var indicatorInk = new UiColor(123, 56, 167);
        var peerInk = new UiColor(47, 181, 224);
        UiWidget Icon(float width, float height, UiColor color) => Material.Surface(
            Dux.SizedBox(width: width, height: height), new Material3SurfaceOptions(ContainerColor: color));
        var colors = new Material3NavigationItemColors(SelectedIcon, TextInk, indicatorInk, InactiveIcon, TextInk);
        var selectedIconSize = Dux.SizedBox(width: 40, height: 40);
        var selectedIcon = Material.Surface(selectedIconSize, new Material3SurfaceOptions(ContainerColor: SelectedIcon));
        var items = new Material3NavigationItem[]
        {
            new("files", label, Material3Symbol.Menu, AlwaysShowLabel: false, Colors: colors)
                { IconContent = Icon(18, 12, InactiveIcon), SelectedIconContent = selectedIcon },
            new("recent", otherLabel, Material3Symbol.More, Colors: colors),
            new("search", iconOnlyLabel, Material3Symbol.Menu, IconOnly: true, Colors: colors)
                { IconContent = Icon(30, 20, peerInk) }
        };
        using var bar = Dux.SizedBox(Material.NavigationBar("Custom icon dimensions", checkedKey.Binding, items, reducedMotion: true),
            width: 360);
        var rtl = false;
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            bar.Render(ui);
        }, Idle);
        UiRect Item(string name) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == UiAccessibilityRole.Tab && item.Node.Name == name).Node.Bounds;

        var shown = Frame();
        var first = Item(label);
        var recent = Item(otherLabel);
        var search = Item(iconOnlyLabel);
        check(MathF.Abs(first.Width - recent.Width) < .1f && MathF.Abs(first.Width - search.Width) < .1f &&
            MathF.Abs(recent.X - first.X - first.Width - 8) < .1f &&
            MathF.Abs(search.X + search.Width - first.X - 360) < .1f,
            $"A bounded navigation bar distributes the available width in equal lanes with 8-DIP gaps ({first}, {recent}, {search})");
        var activeIcon = ColorBounds(shown, first, SelectedIcon);
        var activeIndicator = ColorBounds(shown, first, indicatorInk);
        var text = ColorBounds(shown, first, TextInk);
        check(activeIcon is { Width: 40, Height: 40 } && activeIndicator is { Width: >= 71 and <= 73, Height: 48 } &&
            MathF.Abs(activeIcon.Y - activeIndicator.Y - 4) <= 1 && text.Width > 30 && text.Y > activeIcon.Y + activeIcon.Height,
            $"The navigation bar sizes the indicator and places the Korean label from the selected 40-DIP icon ({activeIcon}, {activeIndicator}, {text})");
        fixture.WriteCapturePng(Path.Combine(output, "material-nav-custom-icon.png"), shown);

        checkedKey.Value = "search";
        var iconOnly = Frame();
        var inactiveBounds = Item(label);
        var inactive = ColorBounds(iconOnly, inactiveBounds, InactiveIcon);
        var selectedOnly = ColorBounds(iconOnly, Item(iconOnlyLabel), peerInk);
        var compactIndicator = ColorBounds(iconOnly, Item(iconOnlyLabel), indicatorInk);
        check(inactive is { Width: 18, Height: 12 } && ColorBounds(iconOnly, Item(label), TextInk) == default &&
            MathF.Abs(inactive.Y + inactive.Height / 2 - (inactiveBounds.Y + inactiveBounds.Height / 2)) <= 1 &&
            selectedOnly is { Width: 30, Height: 20 } && compactIndicator is { Width: >= 61 and <= 63, Height: 28 } &&
            ColorBounds(iconOnly, Item(iconOnlyLabel), TextInk) == default,
            $"Unselected and icon-only destinations use their own sizes while keeping their accessible labels ({inactive}, {selectedOnly}, {compactIndicator})");

        rtl = true;
        var mirrored = Frame();
        var mirroredSearch = Item(iconOnlyLabel);
        var mirroredFill = ColorBounds(mirrored, mirroredSearch, indicatorInk);
        check(Item(label).X > Item(otherLabel).X && Item(otherLabel).X > mirroredSearch.X &&
            MathF.Abs(mirroredFill.Width - compactIndicator.Width) <= 1 && mirroredFill.Height == compactIndicator.Height &&
            MathF.Abs(mirroredFill.X + mirroredFill.Width / 2 - (mirroredSearch.X + mirroredSearch.Width / 2)) <= 1,
            $"RTL mirrors the equal lanes with the same icon-only indicator geometry ({mirroredSearch}, {mirroredFill})");

        rtl = false;
        selectedIconSize.Options = new(40, 64);
        checkedKey.Value = "files";
        var grown = Frame();
        var tallerItem = Item(label);
        var tallerIcon = ColorBounds(grown, tallerItem, SelectedIcon);
        var tallerLabel = ColorBounds(grown, tallerItem, TextInk);
        check(tallerItem.Height > first.Height && tallerItem.Height == Item(otherLabel).Height &&
            tallerIcon.Height == 64 && tallerLabel.Y > tallerIcon.Y + tallerIcon.Height,
            $"A taller selected icon remeasures the entire bar so every destination shares its height and the label stays below ({tallerItem}, {tallerIcon}, {tallerLabel})");
    }

    private static void CheckCustomDestinationLabels(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        const string accessibleLabel = "즐겨찾는 자료";
        const string visualName = "내부 라벨";
        var nameFill = new UiColor(36, 120, 175);
        var colors = new Material3NavigationItemColors(SelectedIcon, TextInk, Surface, InactiveIcon, TextInk);
        var selection = new UiState<string?>("other");
        var customPress = new UiInteractionSource();
        var nestedActivations = 0;
        var custom = Dux.SizedBox(Material.Surface(visualName, Material.Text("자료"), () => nestedActivations++,
            options: new(ContainerColor: nameFill), padding: 0), width: 62, height: 46);
        Material3NavigationItem[] barItems =
        [
            new("custom", accessibleLabel, Material3Symbol.Check, AlwaysShowLabel: false,
                Colors: colors, InteractionSource: customPress) { LabelContent = custom },
            new("other", "최근 활동", Material3Symbol.More, Colors: colors)
        ];
        using var bar = Material.NavigationBar("Custom navigation labels", selection.Binding, barItems);
        UiWidget active = bar;
        byte[] Capture(UiInputState? input = null, Action<UiPooledList<UiTextureUpdate>>? uploads = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            active.Render(ui);
        }, input ?? Idle, observeTextureUploads: uploads);
        UiRect Item() => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == UiAccessibilityRole.Tab && item.Node.Name == accessibleLabel).Node.Bounds;

        var hidden = Capture();
        var hiddenBounds = Item();
        check(ColorBounds(hidden, hiddenBounds, nameFill) == default && hiddenBounds.Height == 86,
            $"A custom label reserves its measured height while hidden and keeps the accessible name ({hiddenBounds})");
        selection.Value = "custom";
        Capture();
        var fadeCapture = false;
        fixture.Context.State.AdvanceTime(.025f);
        var fading = Capture(uploads: updates => fadeCapture =
            updates.Any(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup));
        check(fadeCapture && !hidden.AsSpan().SequenceEqual(fading) && fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue,
            "A custom navigation label composites its entire subtree during the selection fade");
        fixture.Context.State.AdvanceTime(.5f);
        var selected = Capture();
        var icon = ColorBounds(selected, Item(), SelectedIcon, tolerance: 20);
        var label = ColorBounds(selected, Item(), nameFill);
        var insideText = ColorBounds(selected, label, TextInk, tolerance: 35);
        check(icon.Width > 0 && label is { Width: >= 60 and <= 62, Height: 46 } && label.Y > icon.Y + icon.Height &&
            insideText.Width > 8 && Item() == hiddenBounds,
            $"The selected widget label sits below the icon at its own measured size and inherits the label text color ({icon}; {label}; {insideText})");
        fixture.WriteCapturePng(Path.Combine(output, "material-nav-custom-label.png"), selected);

        var point = new UiVector2(label.X + label.Width / 2, label.Y + label.Height / 2);
        Capture(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        var pressed = (customPress.Active & UiInteraction.Press) != 0;
        Capture(Idle with { MousePosition = point, LeftMouseReleased = true });
        check(pressed && nestedActivations == 0 &&
            !tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == visualName),
            "A custom navigation label forwards the pointer to its destination and exposes no duplicate child action");

        foreach (var kind in new[] { "rail", "short bar", "wide rail" })
        {
            selection.Value = "custom";
            Material3NavigationItem[] items =
            [
                new("custom", accessibleLabel, Material3Symbol.Check, Colors: colors)
                {
                    LabelContent = Material.Surface(Dux.SizedBox(width: 36, height: 18),
                        new Material3SurfaceOptions(ContainerColor: nameFill))
                },
                new("other", "최근 활동", Material3Symbol.More, Colors: colors)
            ];
            using var variant = kind switch
            {
                "rail" => Material.NavigationRail(kind, selection.Binding, items, reducedMotion: true),
                "short bar" => Material.ShortNavigationBar(kind, selection.Binding,
                    [items[0] with { IconPosition = Material3NavigationIconPosition.Start }, items[1]], reducedMotion: true),
                _ => Material.WideNavigationRail(kind, selection.Binding, items, expanded: new UiState<bool>(true).Binding, reducedMotion: true)
            };
            active = variant;
            var frame = Capture();
            var labelMark = ColorBounds(frame, Item(), nameFill);
            var leadingIcon = ColorBounds(frame, Item(), SelectedIcon, tolerance: 20);
            var afterIcon = kind == "rail" ? labelMark.Y > leadingIcon.Y + leadingIcon.Height
                : labelMark.X > leadingIcon.X + leadingIcon.Width;
            check(labelMark is { Width: >= 35 and <= 36, Height: 18 } && leadingIcon.Width > 0 && afterIcon,
                $"A {kind} measures and places the custom label in its own destination geometry ({leadingIcon}; {labelMark})");
        }
    }

    private static void CheckDrawerItems(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        const string firstLabel = "모든 파일";
        const string secondLabel = "최근에 내려받은 파일";
        const string unavailable = "사용 불가";
        var badgeInk = new UiColor(207, 39, 120);
        var restingFill = new UiColor(231, 216, 244);
        var colors = new Material3NavigationDrawerItemColors(SelectedContainer: Surface, UnselectedContainer: restingFill,
            SelectedIcon: SelectedIcon, UnselectedIcon: InactiveIcon, SelectedText: TextInk,
            UnselectedText: TextInk, SelectedBadge: badgeInk, UnselectedBadge: badgeInk);
        var selection = new UiState<string?>("all");
        var recent = selection.Binding.Map(key => key == "recent", (key, active) => active ? "recent" : key);
        var recentClicks = 0;
        var source = new UiInteractionSource();
        using var page = Material.PermanentDrawerSheet(Dux.Column(new UiFlexOptions(Spacing: 3),
            Material.NavigationDrawerItem(firstLabel, "all", selection.Binding,
                icon: Material.Icon(Material3Symbol.Menu), badge: Material.Text("12"),
                options: new(Colors: colors, Corners: new(TopEnd: new(28)), ReducedMotion: true)),
            Material.NavigationDrawerItem(secondLabel, Material.Text(secondLabel), recent, () =>
            {
                recent.Value = true;
                recentClicks++;
            }, icon: Material.Icon(Material3Symbol.Check), options: new(Colors: colors, ReducedMotion: true), interactionSource: source),
            Material.NavigationDrawerItem(unavailable, "unavailable", selection.Binding, enabled: false)), width: 248);

        byte[] Frame(UiInputState? input = null, bool rtl = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            page.Render(ui);
        }, input ?? Idle);
        UiAccessibilityElement Find(string title) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == UiAccessibilityRole.Tab && item.Node.Name == title);
        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width * .5f, bounds.Y + bounds.Height * .5f);

        var initial = Frame();
        var first = Find(firstLabel).Node;
        var second = Find(secondLabel).Node;
        var disabled = Find(unavailable).Node;
        var icon = ColorBounds(initial, first.Bounds, SelectedIcon);
        // BodyLarge has antialiased glyph edges even at the darkest pixel of some strokes.
        var text = ColorBounds(initial, first.Bounds, TextInk, tolerance: 20);
        var badge = ColorBounds(initial, first.Bounds, badgeInk);
        check(first.Selected == true && second.Selected == false && !disabled.Enabled && first.Bounds.Width == 224 && first.Bounds.Height == 56,
            $"Material drawer items expose enabled and selected tab semantics and fill the sheet at 56 units ({first.Bounds})");
        check(icon.Width > 0 && text.Width > 10 && badge.Width > 0 && icon.X + icon.Width < text.X && text.X + text.Width < badge.X &&
            ColorBounds(initial, second.Bounds, InactiveIcon).Width > 0 && ColorBounds(initial, second.Bounds, restingFill).Height == 56,
            $"Material drawer items paint independent icon, text, badge and container roles ({icon}; {text}; {badge})");
        check(Pixel(initial, first.Bounds.X + 2, first.Bounds.Y + 2) == Surface.Rgba &&
            Pixel(initial, first.Bounds.X + first.Bounds.Width - 3, first.Bounds.Y + 2) != Surface.Rgba,
            "Material drawer items paint a custom logical corner independently of the opposite corner");
        var mirrored = Frame(rtl: true);
        var mirroredBounds = Find(firstLabel).Node.Bounds;
        var rtlIcon = ColorBounds(mirrored, mirroredBounds, SelectedIcon);
        var rtlText = ColorBounds(mirrored, mirroredBounds, TextInk, tolerance: 20);
        var rtlBadge = ColorBounds(mirrored, mirroredBounds, badgeInk);
        check(rtlIcon.Width > 0 && rtlText.Width > 10 && rtlBadge.Width > 0 &&
            rtlIcon.X > rtlText.X + rtlText.Width && rtlText.X > rtlBadge.X + rtlBadge.Width &&
            MathF.Abs((text.X - first.Bounds.X) - (mirroredBounds.X + mirroredBounds.Width - rtlText.X - rtlText.Width)) <= 2 &&
            Pixel(mirrored, mirroredBounds.X + 2, mirroredBounds.Y + 2) != Surface.Rgba &&
            Pixel(mirrored, mirroredBounds.X + mirroredBounds.Width - 3, mirroredBounds.Y + 2) == Surface.Rgba,
            $"Material drawer items mirror logical padding, icon, label, badge and the custom corner in RTL ({rtlIcon}; {rtlText}; {rtlBadge})");
        fixture.WriteCapturePng(Path.Combine(output, "material-drawer-items-ltr.png"), initial);
        fixture.WriteCapturePng(Path.Combine(output, "material-drawer-items-rtl.png"), mirrored);

        Frame();
        var point = Center(Find(secondLabel).Node.Bounds);
        Frame(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        check(selection.Value == "all" && (source.Active & UiInteraction.Press) != 0,
            "Material drawer item pointer press publishes interaction before selection");
        Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        var settled = Frame();
        check(selection.Value == "recent" && recentClicks == 1 && Find(secondLabel).Node.Selected == true &&
            ColorBounds(settled, second.Bounds, SelectedIcon).Width > 0,
            "Material drawer item release runs the controlled click once and shows the newly selected state");

        var corner = new UiVector2(first.Bounds.X + first.Bounds.Width - 2, first.Bounds.Y + 1);
        Frame(Idle with { MousePosition = corner, LeftMouseDown = true, LeftMousePressed = true });
        Frame(Idle with { MousePosition = corner, LeftMouseReleased = true });
        var disabledPoint = Center(Find(unavailable).Node.Bounds);
        Frame(Idle with { MousePosition = disabledPoint, LeftMouseDown = true, LeftMousePressed = true });
        Frame(Idle with { MousePosition = disabledPoint, LeftMouseReleased = true });
        check(selection.Value == "recent" && recentClicks == 1 && Find(unavailable).Node.Selected == false,
            "Material drawer items ignore a pointer outside the custom outline and on the disabled row");

        var firstTarget = Find(firstLabel);
        tree.RequestAction(firstTarget.Node.Id, firstTarget.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Frame();
        Frame(Idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] });
        Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
        check(selection.Value == "all" && Find(firstLabel).Node.Selected == true,
            "Material drawer item keyboard activation commits the shared destination binding");
        var recentTarget = Find(secondLabel);
        var action = tree.RequestAction(recentTarget.Node.Id, recentTarget.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Frame();
        check(action == UiAccessibilityResult.Success && selection.Value == "recent" && recentClicks == 2 &&
            Find(secondLabel).Node.Selected == true, "Material drawer item accessibility Select runs the controlled action");
    }

    private static void CheckDrawerItemAppearance(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var selection = new UiState<string?>("destination");
        const string label = "다운로드";
        var polygon = new Material3SurfacePolygon(vertices: [new(0, 0), new(.87f, 0), new(1, .6f), new(1, 1), new(0, 1)]);
        using var row = Dux.SizedBox(Material.NavigationDrawerItem(label, "destination", selection.Binding,
            badge: Material.Text("12"), options: new(Polygon: polygon)), width: 215);
        var custom = Material3Theme.LightColors with
        {
            SecondaryContainer = Surface,
            OnSecondaryContainer = SelectedIcon,
            OnSurfaceVariant = TextInk
        };
        (string Name, UiCompiledDesign Design, Material3ColorScheme Colors)[] themes =
        [
            ("light", Material3Theme.Light, Material3Theme.LightColors),
            ("dark", Material3Theme.Dark, Material3Theme.DarkColors),
            ("expressive light", Material3Theme.ExpressiveLight, Material3Theme.ExpressiveLightColors),
            ("expressive dark", Material3Theme.ExpressiveDark, Material3Theme.DarkColors),
            ("custom", Material3Theme.Create(custom), custom)
        ];
        foreach (var (name, design, colors) in themes)
        {
            fixture.Context.SetDesign(design);
            selection.Value = "destination";
            var selected = Frame();
            var bounds = tree.CaptureSnapshot().Elements.Single(
                item => item.Node.Role == UiAccessibilityRole.Tab && item.Node.Name == label).Node.Bounds;
            var container = colors.SecondaryContainer ?? colors.PrimaryContainer;
            var onContainer = colors.OnSecondaryContainer ?? colors.OnPrimaryContainer;
            var start = bounds with { Width = bounds.Width * .5f };
            var end = bounds with { X = start.X + start.Width, Width = start.Width };
            check(Pixel(selected, bounds.X + 2, bounds.Y + 2) == container.Rgba &&
                Pixel(selected, bounds.X + bounds.Width - 3, bounds.Y + 2) == colors.Surface.Rgba &&
                ColorBounds(selected, start, onContainer).Width > 10 && ColorBounds(selected, end, onContainer).Width > 0,
                $"Material drawer item {name} theme applies the selected container and default text and badge roles to a polygon");

            selection.Value = null;
            var unselected = Frame();
            var content = colors.OnSurfaceVariant ?? colors.OnSurface;
            check(Pixel(unselected, bounds.X + 2, bounds.Y + 2) == colors.Surface.Rgba &&
                ColorBounds(unselected, start, content).Width > 10 && ColorBounds(unselected, end, content).Width > 0,
                $"Material drawer item {name} theme has a transparent unselected container and default text and badge roles");
        }

        selection.Value = "destination";
        var baseSize = Frame();
        var inheritedSize = Frame(new(FontSize: 24, LineHeight: 32, Weight: UiTextWeight.Semibold));
        var rowBounds = tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == UiAccessibilityRole.Tab && item.Node.Name == label).Node.Bounds;
        var leadingHalf = rowBounds with { Width = rowBounds.Width * .5f };
        var trailingHalf = rowBounds with { X = leadingHalf.X + leadingHalf.Width, Width = leadingHalf.Width };
        check(ColorBounds(inheritedSize, leadingHalf, SelectedIcon).Width > ColorBounds(baseSize, leadingHalf, SelectedIcon).Width + 10 &&
            ColorBounds(inheritedSize, trailingHalf, SelectedIcon).Width > ColorBounds(baseSize, trailingHalf, SelectedIcon).Width + 2,
            "Material drawer item label and badge inherit the caller's text style");

        byte[] Frame(UiTextDefaults defaults = default) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var typography = ui.BeginTextDefaults(defaults);
            row.Render(ui);
        }, Idle);
    }

    private static void CheckPermanentDrawerSheet(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var selection = new UiState<string?>("all");
        const string paneName = "File navigation";
        const string itemName = "All files";
        const string pageAction = "Open file";
        var backdrop = new UiColor(40, 89, 101);
        var activated = 0;
        var options = new Material3NavigationDrawerSheetOptions(ContentPadding: new(3, 4, 5, 6), PaneTitle: paneName);
        UiWidget Content() => Material.NavigationDrawerItem(itemName, "all", selection.Binding);
        using var drawer = Dux.SizedBox(Material.PermanentNavigationDrawer(Content(),
            Material.TextButton(pageAction, () => activated++), options, width: 236), height: 188);
        using var shaped = Dux.SizedBox(Material.PermanentDrawerSheet(
            Dux.Column(new UiFlexOptions(Spacing: 4), Content(), Material.Text("File drawer")),
            options with
            {
                WindowInsets = new(5, 7, 8, 9),
                Surface = new(ContainerColor: Surface, ContentColor: TextInk, Corners: new(TopEnd: new(24)))
            }, width: 236), height: 188);
        using var tinted = Dux.SizedBox(Material.PermanentDrawerSheet(Content(), options with
        {
            WindowInsets = new UiEdgeInsets(0),
            Surface = new(TonalElevation: 3)
        }, width: 236), height: 188);
        using var separatePanes = Dux.Column(new UiFlexOptions(Spacing: 4),
            Dux.SizedBox(Material.PermanentDrawerSheet(Content(), options, width: 158), height: 82),
            Dux.SizedBox(Material.PermanentNavigationDrawer(Content(), Material.Text(pageAction), options, width: 158),
                height: 82));
        var automatic = options with { ContentPadding = new UiEdgeInsets(0), WindowInsets = new UiEdgeInsets(0) };
        using var adaptiveSheets = Dux.Column(new UiFlexOptions(Spacing: 4),
            Dux.SizedBox(Material.PermanentDrawerSheet(Material.Text(itemName), automatic with { PaneTitle = "Compact sheet" }),
                height: 56),
            Dux.SizedBox(Material.PermanentDrawerSheet(Dux.SizedBox(Material.Text(itemName), width: 292),
                automatic with { PaneTitle = "Intermediate sheet" }), height: 56),
            Dux.SizedBox(Material.PermanentDrawerSheet(Content(), automatic with { PaneTitle = "Full sheet" }),
                height: 56));
        using var constrainedSheet = Dux.SizedBox(Material.PermanentDrawerSheet(Content(), automatic), width: 180, height: 85);
        using var adaptiveDrawer = Dux.SizedBox(Material.PermanentNavigationDrawer(Material.Text(itemName),
            Material.TextButton(pageAction, () => activated++), automatic), height: 85);

        fixture.WindowInsets = new(new(17, 11, 29, 13), new(0, 0, 0, 45));
        var standard = Frame(drawer);
        var pane = Find(paneName, UiAccessibilityRole.Pane).Node;
        var row = Find(itemName, UiAccessibilityRole.Tab).Node;
        var surface = Material3Theme.LightColors.Surface.Rgba;
        check(pane.Bounds is { Width: 236, Height: 188 } && row.ParentId == pane.Id &&
            Pixel(standard, pane.Bounds.X + 110, pane.Bounds.Y + 150) == surface,
            $"Permanent Material drawer sheet fills its bounded height, exposes a named pane and paints the standard Surface role ({pane.Bounds})");
        check(row.Bounds.X - pane.Bounds.X == 20 && row.Bounds.Y - pane.Bounds.Y == 15 && row.Bounds.Width == 211,
            $"Permanent Material drawer sheet adds system bar insets at start and vertically ({row.Bounds})");

        var mirrored = Frame(drawer, rtl: true);
        var rtlPane = Find(paneName, UiAccessibilityRole.Pane).Node;
        var rtlRow = Find(itemName, UiAccessibilityRole.Tab).Node;
        check(rtlPane.Bounds.X > pane.Bounds.X && rtlRow.Bounds.X - rtlPane.Bounds.X == 3 && rtlRow.Bounds.Width == 199 &&
            Pixel(mirrored, rtlPane.Bounds.X + 110, rtlPane.Bounds.Y + 150) == surface,
            $"Permanent Material drawer sheet mirrors the layout and uses the right system bar as its start inset ({rtlPane.Bounds}; {rtlRow.Bounds})");
        var action = Find(pageAction, UiAccessibilityRole.Button);
        tree.RequestAction(action.Node.Id, action.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame(drawer, rtl: true);
        check(activated == 1, "Permanent Material navigation drawer keeps the page interactive");

        fixture.WindowInsets = new(new(21, 16, 29, 13), default);
        Frame(drawer);
        var updated = Find(itemName, UiAccessibilityRole.Tab).Node.Bounds;
        check(updated.X - row.Bounds.X == 4 && updated.Y - row.Bounds.Y == 5,
            "Permanent Material drawer sheet applies live window insets to the same retained item");

        var custom = Frame(shaped);
        var customPane = Find(paneName, UiAccessibilityRole.Pane).Node.Bounds;
        var customRow = Find(itemName, UiAccessibilityRole.Tab).Node.Bounds;
        check(customRow.X - customPane.X == 8 && customRow.Y - customPane.Y == 11 && customRow.Width == 215 &&
            Pixel(custom, customPane.X + 2, customPane.Y + 2) == Surface.Rgba &&
            Pixel(custom, customPane.X + customPane.Width - 3, customPane.Y + 2) != Surface.Rgba &&
            ColorBounds(custom, customPane, TextInk).Width > 12,
            $"Permanent Material drawer sheet honors explicit insets, surface and text colors, and the logical end corner ({customRow})");

        var elevated = Frame(tinted);
        var elevatedPane = Find(paneName, UiAccessibilityRole.Pane).Node.Bounds;
        var elevatedRow = Find(itemName, UiAccessibilityRole.Tab).Node.Bounds;
        check(elevatedRow.X - elevatedPane.X == 3 && elevatedRow.Y - elevatedPane.Y == 4 &&
            Pixel(elevated, elevatedPane.X + 110, elevatedPane.Y + 150) != surface &&
            Pixel(elevated, elevatedPane.X + 110, elevatedPane.Y + 150) != backdrop.Rgba,
            "Permanent Material drawer sheet can suppress automatic insets and tint its default surface by tonal elevation");

        Frame(separatePanes);
        var nodes = tree.CaptureSnapshot().Elements.Select(item => item.Node).ToArray();
        var panels = nodes.Where(node => node.Role == UiAccessibilityRole.Pane && node.Name == paneName).ToArray();
        check(panels.Length == 2 && panels[0].Id != panels[1].Id
            && panels.All(panel => nodes.Count(node => node.Role == UiAccessibilityRole.Tab && node.ParentId == panel.Id) == 1),
            "Permanent Material drawer sheets give separate panes and their destination tabs distinct accessibility IDs");

        Frame(adaptiveSheets);
        var compact = Find("Compact sheet", UiAccessibilityRole.Pane).Node.Bounds;
        var intermediate = Find("Intermediate sheet", UiAccessibilityRole.Pane).Node.Bounds;
        var full = Find("Full sheet", UiAccessibilityRole.Pane).Node.Bounds;
        check(compact.Width == 240 && intermediate.Width == 292 && full.Width == 360,
            $"Permanent Material drawer sheets measure content between the reference minimum and maximum widths ({compact.Width}; {intermediate.Width}; {full.Width})");
        Frame(constrainedSheet);
        check(Find(paneName, UiAccessibilityRole.Pane).Node.Bounds.Width == 180 &&
            Find(itemName, UiAccessibilityRole.Tab).Node.Bounds.Width == 180,
            "Permanent Material drawer sheet respects a parent narrower than the reference minimum");
        Frame(adaptiveDrawer);
        var automaticPane = Find(paneName, UiAccessibilityRole.Pane).Node.Bounds;
        check(automaticPane.Width == 240 && Find(pageAction, UiAccessibilityRole.Button).Node.Bounds.X >= automaticPane.X + automaticPane.Width,
            "Permanent Material navigation drawer places the body beside its automatically measured panel");

        byte[] Frame(UiWidget view, bool rtl = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), backdrop, ui.WhiteTextureId);
            view.Render(ui);
        }, Idle);

        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Role == role && item.Node.Name == name);
    }

    private static void CheckModalAndDismissibleDrawerSheets(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var backing = new UiColor(96, 166, 180);
        var scrim = new UiColor(33, 52, 72);
        var modalOpen = new UiState<bool>(true);
        var customOpen = new UiState<bool>(true);
        var inlineOpen = new UiState<bool>(true);
        var inlinePageClicks = 0;
        const string modalName = "Modal navigation";
        const string customName = "Customized navigation";
        const string inlineName = "Inline navigation";
        const string choiceName = "All files";
        var options = new Material3NavigationDrawerSheetOptions(
            Surface: new(ContainerColor: Surface, ContentColor: TextInk, Corners: new(TopEnd: new(24)),
                Border: new(2, SelectedIcon)),
            WindowInsets: new(9, 6, 18, 0), ContentPadding: new(3, 4, 5, 0), PaneTitle: customName);
        using var modal = Material.ModalNavigationDrawer(modalName, modalOpen.Binding,
            Material.TextButton(choiceName, () => { }), Material.Text("Page contents"), width: 220);
        using var custom = Material.ModalDrawerSheet(modalName, customOpen.Binding,
            Material.TextButton(choiceName, () => { }), options, width: 220, scrimColor: scrim);
        using var inline = Dux.SizedBox(Material.DismissibleNavigationDrawer(inlineName, inlineOpen.Binding,
            Material.TextButton(choiceName, () => { }), Material.TextButton("Page action", () => inlinePageClicks++),
            width: 220), height: 186);

        var first = Settle(modal);
        var modalBounds = Find(modalName, UiAccessibilityRole.Dialog).Node.Bounds;
        var firstItem = Find(choiceName, UiAccessibilityRole.Button).Node.Bounds;
        var modalColor = Material3Theme.LightColors.SurfaceContainerLow ?? Material3Theme.LightColors.SurfaceContainer;
        check(Pixel(first, modalBounds.X + 2, modalBounds.Y + 2) == modalColor.Rgba &&
            Pixel(first, modalBounds.X + modalBounds.Width - 3, modalBounds.Y + 2) != modalColor.Rgba &&
            Pixel(first, modalBounds.X + modalBounds.Width - 3, modalBounds.Y + 24) == modalColor.Rgba,
            $"Modal Material drawer paints SurfaceContainerLow and rounds only the logical end ({modalBounds})");

        fixture.WindowInsets = new(new(16, 10, 25, 8), new(0, 0, 0, 42));
        Frame(modal);
        var insetItem = Find(choiceName, UiAccessibilityRole.Button).Node.Bounds;
        check(insetItem.X - firstItem.X == 16 && insetItem.Y - firstItem.Y == 10,
            $"Modal Material drawer updates its body for system bar insets ({firstItem}; {insetItem})");

        var mirrored = Frame(modal, rtl: true);
        var mirroredBounds = Find(modalName, UiAccessibilityRole.Dialog).Node.Bounds;
        check(mirroredBounds.X > modalBounds.X &&
            Pixel(mirrored, mirroredBounds.X + 2, mirroredBounds.Y + 2) != modalColor.Rgba &&
            Pixel(mirrored, mirroredBounds.X + mirroredBounds.Width - 3, mirroredBounds.Y + 2) == modalColor.Rgba,
            "Modal Material drawer moves to the right and mirrors the logical end corners in RTL");

        var customPixels = Settle(custom);
        var customBounds = Find(customName, UiAccessibilityRole.Dialog).Node.Bounds;
        var customItem = Find(choiceName, UiAccessibilityRole.Button).Node.Bounds;
        check(Pixel(customPixels, Width - 20, Height - 20) == scrim.Rgba &&
            Pixel(customPixels, customBounds.X + 5, customBounds.Y + 5) == Surface.Rgba &&
            Pixel(customPixels, customBounds.X + customBounds.Width - 3, customBounds.Y + 2) == scrim.Rgba &&
            customItem.X - customBounds.X == 24 && ColorBounds(customPixels, customBounds, TextInk, tolerance: 20).Width > 0 &&
            ColorBounds(customPixels, customBounds with { Width = 3 }, SelectedIcon, tolerance: 20).Height > 80,
            $"Modal Material drawer honors the explicit scrim, pane title, colors, border and insets ({customItem})");

        var outside = new UiVector2(Width - 15, Height - 15);
        Frame(custom, Idle with { MousePosition = outside, LeftMouseDown = true, LeftMousePressed = true });
        Frame(custom, Idle with { MousePosition = outside, LeftMouseReleased = true });
        check(!customOpen.Value, "Modal Material drawer still dismisses on a press and release on the custom scrim");

        var inlinePixels = Settle(inline);
        var inlineBounds = Find(inlineName, UiAccessibilityRole.Group).Node.Bounds;
        var standardFill = Material3Theme.LightColors.Surface.Rgba;
        check(Pixel(inlinePixels, inlineBounds.X + 2, inlineBounds.Y + 2) == standardFill &&
            Pixel(inlinePixels, inlineBounds.X + inlineBounds.Width - 3, inlineBounds.Y + 2) == standardFill &&
            Pixel(inlinePixels, Width - 20, Height - 20) == backing.Rgba,
            $"Dismissible Material drawer uses a rectangular Surface without a modal scrim ({inlineBounds})");
        var action = Find("Page action", UiAccessibilityRole.Button);
        tree.RequestAction(action.Node.Id, action.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame(inline);
        check(inlinePageClicks == 1 && inlineOpen.Value, "Dismissible Material drawer keeps the adjacent page interactive");

        byte[] Frame(UiWidget widget, UiInputState? input = null, bool rtl = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), backing, ui.WhiteTextureId);
            widget.Render(ui);
        }, input ?? Idle);
        byte[] Settle(UiWidget widget)
        {
            Frame(widget);
            fixture.Context.State.AdvanceTime(.6f);
            return Frame(widget);
        }

        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Name == name && item.Node.Role == role);
    }

    private static void CheckAdaptiveIconDimensions(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var selected = new UiState<string?>("custom");
        var expanded = new UiState<bool>(false);
        var iconColor = new UiColor(36, 168, 121);
        var labelColor = new UiColor(103, 74, 177);
        UiWidget Box(float width, float height, UiColor color) => Material.Surface(Dux.SizedBox(Material.Text(" "),
            width: width, height: height), new Material3SurfaceOptions(ContainerColor: color));
        Material3NavigationItem[] Items(Material3NavigationIconPosition? placement = null) =>
        [
            new("custom", "Custom", Material3Symbol.Menu, Colors: new(Indicator: Surface), IconPosition: placement)
            {
                IconContent = Box(14, 12, iconColor),
                SelectedIconContent = Box(42, 26, iconColor),
                LabelContent = Box(30, 18, labelColor)
            },
            new("peer", "Peer", Material3Symbol.More)
        ];
        using var top = Material.ShortNavigationBar("Top icons", selected.Binding, Items(), reducedMotion: true);
        using var start = Material.ShortNavigationBar("Start icons", selected.Binding,
            Items(Material3NavigationIconPosition.Start), reducedMotion: true, arrangement: Material3ShortNavigationBarArrangement.Centered);
        using var rail = Material.WideNavigationRail("Adaptive icons", selected.Binding, Items(), expanded.Binding, reducedMotion: true);
        using var narrow = Dux.SizedBox(Material.ShortNavigationBar("Narrow icons", selected.Binding, Items(), reducedMotion: true),
            width: 96);

        (UiRect Icon, UiRect Label, UiRect Indicator) Capture(UiWidget widget, bool rtl = false)
        {
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                widget.Render(ui);
            }, Idle);
            var bounds = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Custom" && e.Node.Role == UiAccessibilityRole.Tab).Node.Bounds;
            return (ColorBounds(pixels, bounds, iconColor), ColorBounds(pixels, bounds, labelColor), ColorBounds(pixels, bounds, Surface));
        }

        var above = Capture(top);
        check(above.Icon is { Width: 42, Height: 26 } && above.Indicator is { Width: >= 72 and <= 74, Height: 34 } &&
            above.Label.Y == above.Icon.Y + above.Icon.Height + 8,
            $"ShortNavigationBar tracks custom top icon dimensions and label offset ({above})");

        var cramped = Capture(narrow);
        check(cramped.Icon is { Width: 16, Height: 26 } && cramped.Indicator is { Width: >= 46 and <= 48, Height: 34 } &&
            cramped.Icon.X >= cramped.Indicator.X + 15 && cramped.Label.Y == cramped.Icon.Y + cramped.Icon.Height + 8,
            $"Narrow top destinations measure the icon inside the indicator padding before placing the label ({cramped})");

        var inline = Capture(start, rtl: true);
        check(inline.Icon is { Width: 42, Height: 26 } && inline.Indicator is { Width: >= 106 and <= 108, Height: 42 } &&
            inline.Icon.X == inline.Label.X + inline.Label.Width + 4,
            $"Centered short destinations measure and mirror the full custom icon and label in RTL ({inline})");

        var collapsed = Capture(rail);
        expanded.Value = true;
        var wide = Capture(rail);
        check(collapsed.Indicator is { Width: >= 72 and <= 74, Height: 34 } && collapsed.Label.Y > collapsed.Icon.Y + collapsed.Icon.Height &&
            wide.Icon is { Width: 42, Height: 26 } && wide.Indicator is { Width: >= 110 and <= 112, Height: 58 } &&
            wide.Label.X == wide.Icon.X + wide.Icon.Width + 8,
            $"WideNavigationRail retains actual icon bounds when changing from top to start placement ({collapsed}; {wide})");

        selected.Value = "peer";
        var unselected = Capture(rail);
        check(unselected.Icon is { Width: 14, Height: 12 } && unselected.Label.X == unselected.Icon.X + unselected.Icon.Width + 8,
            $"Changing wide rail selection remeasures the inline lane for the unselected icon ({unselected})");
    }

    private static void CheckAdaptiveDestinations(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        const string first = "모든 파일";
        const string second = "다운로드한 항목만";
        var selected = new UiState<string?>("first");
        var expanded = new UiState<bool>(false);
        var colors = new Material3NavigationItemColors(SelectedIcon, TextInk, Surface, InactiveIcon, TextInk);
        Material3NavigationItem[] items =
        [
            new("first", first, Material3Symbol.Check, Colors: colors),
            new("second", second, Material3Symbol.More, Colors: colors)
        ];
        using var shortBar = Material.ShortNavigationBar("Short", selected.Binding,
            [items[0], items[1] with { IconPosition = Material3NavigationIconPosition.Start }], reducedMotion: true);
        using var wideRail = Material.WideNavigationRail("Wide", selected.Binding, items, expanded.Binding);

        byte[] Capture(UiWidget widget, bool rtl = false, bool reduced = false, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            widget.Render(ui);
        }, input ?? Idle, prefersReducedMotion: reduced);
        UiAccessibilityElement Find(string title) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == UiAccessibilityRole.Tab && element.Node.Name == title);

        var shortTop = Capture(shortBar);
        var topBounds = Find(first).Node.Bounds;
        var topIcon = ColorBounds(shortTop, topBounds, SelectedIcon);
        var topLabel = ColorBounds(shortTop, topBounds, TextInk);
        var topIndicator = ColorBounds(shortTop, topBounds, Surface);
        // The fully opaque bounds can lose one pixel on each antialiased edge.
        var centeredIndicator = MathF.Abs(topIndicator.X + topIndicator.Width / 2 - (topBounds.X + topBounds.Width / 2)) <= 1;
        check(topBounds.Height >= 64 && topIndicator is { Width: >= 54 and <= 56, Height: 32 } && centeredIndicator &&
            topIcon.Width > 0 && topLabel.Y > topIcon.Y + topIcon.Height,
            $"Short navigation defaults to the icon above the label with a 56×32 indicator ({topIndicator})");

        selected.Value = "second";
        var shortStart = Capture(shortBar);
        var startBounds = Find(second).Node.Bounds;
        var startIcon = ColorBounds(shortStart, startBounds, SelectedIcon);
        var startLabel = ColorBounds(shortStart, startBounds, TextInk);
        var startIndicator = ColorBounds(shortStart, startBounds, Surface);
        check(startIcon.Width > 0 && startLabel.X > startIcon.X + startIcon.Width && startLabel.Width > 80 &&
            startIndicator.Width > 56 && startIndicator.Height == 40,
            $"Short navigation Start places the full Korean label beside the icon inside a 40-high indicator ({startIndicator})");

        var shortRtl = Capture(shortBar, rtl: true);
        var rtlBounds = Find(second).Node.Bounds;
        var rtlIcon = ColorBounds(shortRtl, rtlBounds, SelectedIcon);
        var rtlLabel = ColorBounds(shortRtl, rtlBounds, TextInk);
        check(rtlIcon.Width > 0 && rtlIcon.X > rtlLabel.X + rtlLabel.Width && rtlLabel.Width == startLabel.Width,
            "Short navigation mirrors the Start placement in right-to-left layouts");
        fixture.WriteCapturePng(Path.Combine(output, "material-short-navigation.png"), shortStart);

        using var defaultInkBar = Material.ShortNavigationBar("Short default ink", selected.Binding,
            [items[0] with { Colors = null }, items[1] with { Colors = null, IconPosition = Material3NavigationIconPosition.Start }],
            reducedMotion: true);
        var defaultStart = Capture(defaultInkBar);
        var defaultStartBounds = Find(second).Node.Bounds;
        var insideIndicator = Material3Theme.DarkColors.OnSecondaryContainer!.Value;
        var inkArea = defaultStartBounds with { X = defaultStartBounds.X + 48, Width = defaultStartBounds.Width - 48 };
        check(ColorBounds(defaultStart, inkArea, insideIndicator).Width > 70,
            "A selected label inside the short navigation pill uses the on-container color token");

        selected.Value = "first";
        var collapsed = Capture(wideRail);
        var collapsedItem = Find(first);
        var compactBounds = collapsedItem.Node.Bounds;
        var compactIcon = ColorBounds(collapsed, compactBounds, SelectedIcon);
        var compactLabel = ColorBounds(collapsed, compactBounds, TextInk);
        check(compactBounds.Width == 96 && compactLabel.Y > compactIcon.Y + compactIcon.Height && compactIcon.Width > 0,
            $"A collapsed wide rail starts at its compact width with the label under the icon ({compactBounds})");

        expanded.Value = true;
        Capture(wideRail);
        fixture.Context.State.AdvanceTime(.05f);
        var transition = Capture(wideRail);
        var intermediate = Find(first);
        var movingIcon = ColorBounds(transition, intermediate.Node.Bounds, SelectedIcon);
        check(intermediate.Node.Bounds.Width > compactBounds.Width && intermediate.Node.Bounds.Width < 220 &&
            movingIcon.Width > 0 && movingIcon.Y > compactIcon.Y && fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue,
            $"The wide rail interpolates its width and icon position on the same frame ({intermediate.Node.Bounds}; icon {movingIcon})");
        check(ColorBounds(transition, intermediate.Node.Bounds, TextInk) == default,
            "A wide rail text label fades while moving between the top and leading icon layouts");

        fixture.Context.State.AdvanceTime(.6f);
        var open = Capture(wideRail);
        var expandedItem = Find(first);
        var wideBounds = expandedItem.Node.Bounds;
        var wideIcon = ColorBounds(open, wideBounds, SelectedIcon);
        var wideLabel = ColorBounds(open, wideBounds, TextInk);
        var wideIndicator = ColorBounds(open, wideBounds, Surface);
        check(wideBounds.Width >= 220 && wideIcon.Width > 0 && wideLabel.X > wideIcon.X + wideIcon.Width &&
            wideIndicator.Height == 56 && expandedItem.RuntimeId == collapsedItem.RuntimeId && expandedItem.Node.Selected == true &&
            fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            $"The expanded rail settles to its 56-high leading indicator and preserves selection identity ({wideBounds}; {wideIndicator})");

        expanded.Value = false;
        Capture(wideRail);
        fixture.Context.State.AdvanceTime(.05f);
        var collapsing = Capture(wideRail);
        var closingBounds = Find(first).Node.Bounds;
        check(closingBounds.Width is > 96 and < 220 && ColorBounds(collapsing, closingBounds, TextInk) == default &&
            ColorBounds(collapsing, closingBounds, SelectedIcon).Width > 0,
            $"The closing rail fades the label and keeps the icon visible until the top layout returns ({closingBounds})");
        expanded.Value = true;
        Capture(wideRail, reduced: true);

        var next = Find(second).Node.Bounds;
        var point = new UiVector2(next.X + next.Width - 5, next.Y + next.Height / 2);
        Capture(wideRail, input: Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        Capture(wideRail, input: Idle with { MousePosition = point, LeftMouseReleased = true });
        check(selected.Value == "second" && Find(second).Node.Selected == true,
            "Clicking beyond a wide rail item's label still selects that destination");
        expanded.Value = false;
        Capture(wideRail, reduced: true);
        check(Find(second).Node.Selected == true && Find(second).Node.Bounds.Width == compactBounds.Width &&
            fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "Reduced motion collapses the wide rail immediately and keeps its selection");
        fixture.WriteCapturePng(Path.Combine(output, "material-wide-navigation-collapsed.png"), collapsed);
        fixture.WriteCapturePng(Path.Combine(output, "material-wide-navigation-expanded.png"), open);
    }

    private static void CheckShortArrangements(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var selected = new UiState<string?>("home");
        const string longLabel = "다운로드한 항목만 표시합니다";
        Material3NavigationItem[] items =
        [new("home", "홈", Material3Symbol.Menu), new("downloads", longLabel, Material3Symbol.More, IconPosition: Material3NavigationIconPosition.Start),
            new("recent", "최근", Material3Symbol.Add)];
        using var equal = Material.ShortNavigationBar("Equal", selected.Binding, items, reducedMotion: true);
        using var centered = Material.ShortNavigationBar("Centered", selected.Binding, items, reducedMotion: true,
            arrangement: Material3ShortNavigationBarArrangement.Centered);
        using var narrow = Dux.SizedBox(Material.ShortNavigationBar("Narrow", selected.Binding, items), width: 156);

        byte[] Capture(UiWidget widget, bool rtl = false, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            widget.Render(ui);
        }, input ?? Idle);
        UiAccessibilityNode Find(string label) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == UiAccessibilityRole.Tab && element.Node.Name == label).Node;
        UiRect[] Bounds() => [Find("홈").Bounds, Find(longLabel).Bounds, Find("최근").Bounds];
        static float Right(UiRect item) => item.X + item.Width;
        static bool Near(float value, float expected) => MathF.Abs(value - expected) < .1f;

        Capture(equal);
        var dense = Bounds();
        check(dense.All(row => Near(row.Width, 132)) && Near(dense[0].X, 12) && Near(Right(dense[2]), Width - 12),
            $"Equal weight spans the full bar in equal input areas ({dense[0]}, {dense[2]})");

        var image = Capture(centered);
        var grouped = Bounds();
        check(Near(grouped[0].Width, 79.2f) && Near(grouped[2].Width, 79.2f) && Near(grouped[1].Width, 132) &&
            Near(grouped[0].X, Width - Right(grouped[2])) && grouped[0].X > dense[0].X,
            $"Centered navigation grows for a long localized label up to the equal-width limit and balances its margins ({grouped[0]}, {grouped[1]}, {grouped[2]})");
        fixture.WriteCapturePng(Path.Combine(output, "material-short-navigation-centered.png"), image);

        Capture(centered, rtl: true);
        var rtl = Bounds();
        check(Enumerable.Range(0, grouped.Length).All(index => Near(rtl[index].X, Width - Right(grouped[index]))),
            "Centered navigation mirrors the measured item rectangles and side margins in right-to-left layouts");
        var point = new UiVector2(rtl[2].X + 3, rtl[2].Y + rtl[2].Height / 2);
        Capture(centered, rtl: true, input: Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        Capture(centered, rtl: true, input: Idle with { MousePosition = point, LeftMouseReleased = true });
        check(selected.Value == "recent" && Find("최근").Selected == true,
            "Pointer selection follows the rearranged tab, including the space next to its indicator");

        Capture(narrow);
        var cramped = Bounds();
        check(cramped.All(row => Near(row.Width, 156f / 3) && row.Height > 64 && Near(row.Height, cramped[0].Height)),
            $"A narrow equal-weight bar wraps the long label and raises every item to the same height ({cramped[1]})");
    }

    private static void CheckDirectShortNavigation(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var selected = new UiState<int>(0);
        var activations = 0;
        var selectedLabel = new UiColor(224, 127, 183);
        var startLabel = new UiColor(128, 226, 185);
        const string home = "홈";
        const string downloads = "다운로드한 항목만 표시합니다. 최근 항목에서 다시 볼 수 있습니다.";
        const string blocked = "사용 불가";
        UiWidget Item(int index, string label, bool enabled = true, bool iconOnly = false, bool start = false)
            => Material.ShortNavigationBarItem(label,
                new UiBinding<bool>(() => selected.Value == index, value => { if (value) selected.Value = index; }),
                () => { activations++; selected.Value = index; }, Material.Icon(Material3Symbol.Menu, size: 20),
                enabled: enabled, options: new(start ? Material3NavigationIconPosition.Start : Material3NavigationIconPosition.Top,
                    new(SelectedLabel: selectedLabel, Indicator: Surface) { SelectedStartLabel = startLabel }, iconOnly, ReducedMotion: true));

        byte[] Capture(UiWidget widget, bool rtl = false, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            widget.Render(ui);
        }, input ?? Idle);
        UiAccessibilityElement Element(string label, UiAccessibilityRole role)
            => tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == role && element.Node.Name == label);
        UiAccessibilityElement Tab(string label) => Element(label, UiAccessibilityRole.Tab);
        static float Right(UiRect rect) => rect.X + rect.Width;
        static bool Near(float a, float b) => MathF.Abs(a - b) < .1f;

        using var row = Dux.SizedBox(Material.ShortNavigationBar(
            [Item(0, home), Item(1, downloads, start: true), Item(2, blocked, enabled: false)],
            arrangement: Material3ShortNavigationBarArrangement.Centered, label: "Direct destinations"), width: 300);
        var frame = Capture(row);
        var group = Element("Direct destinations", UiAccessibilityRole.TabList).Node;
        var first = Tab(home).Node;
        var second = Tab(downloads).Node;
        var third = Tab(blocked).Node;
        check(first.ParentId == group.Id && second.ParentId == group.Id && third.ParentId == group.Id &&
            first.Selected == true && !third.Enabled && Near(second.Bounds.Width, 100) &&
            Near(first.Bounds.X - group.Bounds.X, Right(group.Bounds) - Right(third.Bounds)) &&
            Near(first.Bounds.Height, second.Bounds.Height) && first.Bounds.Height > 64 &&
            ColorBounds(frame, first.Bounds, selectedLabel).Width > 0,
            $"Direct short-bar children share centered lanes, common height and selection group ({group.Bounds}; {first.Bounds}; {second.Bounds})");

        var requested = Tab(downloads);
        var request = tree.RequestAction(requested.Node.Id, requested.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Capture(row, rtl: true);
        frame = Capture(row, rtl: true);
        var rtl = Tab(downloads).Node;
        var highlight = ColorBounds(frame, rtl.Bounds, Surface);
        var labelInk = ColorBounds(frame, rtl.Bounds, startLabel);
        check(request == UiAccessibilityResult.Success && selected.Value == 1 && rtl.Selected == true && activations == 1 &&
            Tab(home).Node.Selected == false && ColorBounds(frame, Tab(home).Node.Bounds, Surface) == default &&
            Near(Tab(home).Node.Bounds.X, group.Bounds.X + Right(group.Bounds) - Right(first.Bounds)) &&
            highlight.Width > 0 && labelInk.Width > 0 && labelInk.X >= highlight.X && Right(labelInk) <= Right(highlight),
            $"Direct destination activation uses the caller action and applies its start label color in RTL ({highlight}; {labelInk})");
        fixture.WriteCapturePng(Path.Combine(output, "material-short-navigation-direct.png"), frame);

        void Press(UiRect bounds)
        {
            var point = new UiVector2(bounds.X + 3, bounds.Y + bounds.Height / 2);
            Capture(row, rtl: true, input: Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Capture(row, rtl: true, input: Idle with { MousePosition = point, LeftMouseReleased = true });
        }
        Press(rtl.Bounds);
        Press(Tab(blocked).Node.Bounds);
        check(activations == 2 && selected.Value == 1 && Tab(downloads).Node.Selected == true &&
            Tab(blocked).Node.Selected == false, "A selected destination can be activated again and a disabled one ignores input");

        var homeTarget = Tab(home);
        tree.RequestAction(homeTarget.Node.Id, homeTarget.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Capture(row, rtl: true);
        var focused = Tab(home).Node.Focused;
        Capture(row, rtl: true, input: Idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] });
        Capture(row, rtl: true, input: Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
        Capture(row, rtl: true);
        check(focused && activations == 3 && selected.Value == 0 && Tab(home).Node.Selected == true,
            "A focused standalone navigation item activates from the keyboard in RTL");
        selected.Value = 1;

        for (var count = 3; count <= 7; count++)
        {
            const float width = 392;
            using var bar = Dux.SizedBox(Material.ShortNavigationBar(
                Enumerable.Range(0, count).Select(index => Item(index, $"Destination {index}", iconOnly: true)).ToArray(),
                arrangement: Material3ShortNavigationBarArrangement.Centered, label: "Boundary destinations"), width: width);
            Capture(bar);
            var bounds = Element("Boundary destinations", UiAccessibilityRole.TabList).Node.Bounds;
            var leading = Tab("Destination 0").Node.Bounds;
            var trailing = Tab($"Destination {count - 1}").Node.Bounds;
            var occupied = width * (count == 7 ? 1 : (count + 3) / 10f);
            check(Near(leading.Width, occupied / count) && Near(trailing.Width, leading.Width) &&
                Near(leading.X - bounds.X, (width - occupied) / 2) && Near(Right(bounds) - Right(trailing), (width - occupied) / 2),
                $"Centered direct short-bar has reference width and margins with {count} items ({leading}; {trailing})");
        }

        using var bare = Item(1, "Icon only start", iconOnly: true, start: true);
        frame = Capture(bare);
        var iconOnly = Tab("Icon only start").Node;
        var iconIndicator = ColorBounds(frame, iconOnly.Bounds, Surface);
        check(iconOnly.Selected == true && iconIndicator.Height == 36 && ColorBounds(frame, iconOnly.Bounds, startLabel) == default,
            $"Icon-only start item has an accessible name and a 16 DIP taller indicator than its 20 DIP icon ({iconIndicator})");

        using var natural = Material.ShortNavigationBar([Item(0, home, iconOnly: true), Item(1, downloads, iconOnly: true)],
            new(WindowInsets: new(0)), label: "Natural width");
        using var empty = Material.ShortNavigationBar([], new(WindowInsets: new(0)), label: "Empty short bar");
        UiVector2 naturalSize = default, emptySize = default;
        fixture.Capture(ui =>
        {
            var context = new UiControlContext(ui);
            naturalSize = context.MeasureConstrained(natural, new(0, float.PositiveInfinity, 0, 120));
            emptySize = context.MeasureConstrained(empty, new(0, 392, 0, 120));
        }, Idle);
        check(naturalSize == new UiVector2(104, 64) && emptySize == new UiVector2(392, 64),
            $"Unbounded short bars keep natural child widths and an empty bounded bar keeps its 64 DIP height ({naturalSize}; {emptySize})");
    }

    private static void CheckDirectStandardNavigation(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var selected = new UiState<int>(0);
        var clicks = 0;
        var headerActions = 0;
        var dividerInk = new UiColor(110, 156, 186);
        var labelInk = new UiColor(222, 144, 178);
        var iconInk = new UiColor(44, 193, 142);
        var noLabel = new Material3NavigationItemOptions(Colors: new(Indicator: Surface), IconOnly: true, ReducedMotion: true);
        var reveal = new Material3NavigationItemOptions(Colors: new(SelectedLabel: labelInk, Indicator: Surface),
            AlwaysShowLabel: false, ReducedMotion: true);
        UiBinding<bool> Selection(int index) => new(() => selected.Value == index, value => { if (value) selected.Value = index; });
        void Activate(int index) { selected.Value = index; clicks++; }
        static UiWidget Swatch(float width, float height, UiColor ink) => Material.Surface(
            Dux.SizedBox(Material.Text(" "), width: width, height: height), new Material3SurfaceOptions(ContainerColor: ink));
        using var bar = Material.NavigationBar(
            [
                Material.NavigationBarItem("Bar home", Selection(0), () => Activate(0), Material.Icon(Material3Symbol.Menu), options: reveal),
                Swatch(42, 18, dividerInk),
                Material.NavigationBarItem("Bar files", Selection(1), () => Activate(1), Swatch(42, 26, iconInk),
                    Material.Text("다운로드한 항목"), options: reveal)
            ], new(WindowInsets: new(0)), label: "Direct standard bar");
        using var rail = Dux.SizedBox(Material.NavigationRail(
            [
                Material.NavigationRailItem("Rail files", Selection(1), () => Activate(1), Swatch(42, 26, iconInk),
                    Dux.SizedBox(Material.Text("다운로드한 항목"), width: 104), options: reveal),
                Material.NavigationRailItem("Rail home", Selection(0), () => Activate(0), Material.Icon(Material3Symbol.Menu), options: noLabel)
            ], new(WindowInsets: new(8, 3, 12, 5),
                Header: Material.IconButton("Rail action", Material3Symbol.Add, () => headerActions++)), label: "Direct standard rail"), height: 218);

        byte[] Capture(UiWidget widget, bool rtl = false, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            widget.Render(ui);
        }, input ?? Idle);
        UiAccessibilityElement Element(string name, UiAccessibilityRole role)
            => tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == role && element.Node.Name == name);
        UiAccessibilityElement Tab(string name) => Element(name, UiAccessibilityRole.Tab);
        static float Right(UiRect bounds) => bounds.X + bounds.Width;

        var frame = Capture(bar);
        var group = Element("Direct standard bar", UiAccessibilityRole.TabList).Node;
        var home = Tab("Bar home").Node;
        var files = Tab("Bar files").Node;
        var divider = ColorBounds(frame, group.Bounds, dividerInk);
        check(home.ParentId == group.Id && files.ParentId == group.Id && home.Bounds.Width == 169 && files.Bounds.Width == 169 &&
            divider is { Width: 42, Height: 18 } && divider.X - Right(home.Bounds) == 8 && files.Bounds.X - Right(divider) == 8 &&
            ColorBounds(frame, files.Bounds, labelInk) == default,
            $"Direct bar items share the width left by fixed content and show the selected label only ({home.Bounds}; {divider}; {files.Bounds})");
        var target = Tab("Bar files");
        var pick = tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Capture(bar, rtl: true);
        frame = Capture(bar, rtl: true);
        var rtlFiles = Tab("Bar files").Node;
        var selectedIcon = ColorBounds(frame, rtlFiles.Bounds, iconInk);
        var selectedLabel = ColorBounds(frame, rtlFiles.Bounds, labelInk);
        var indicator = ColorBounds(frame, rtlFiles.Bounds, Surface);
        check(pick == UiAccessibilityResult.Success && selected.Value == 1 && clicks == 1 && rtlFiles.Selected == true &&
            rtlFiles.Bounds.X == home.Bounds.X && Tab("Bar home").Node.Selected == false &&
            indicator is { Width: >= 72 and <= 74, Height: 34 } && selectedIcon is { Width: 42, Height: 26 } &&
            selectedLabel.Width > 40 && selectedLabel.Y >= selectedIcon.Y + selectedIcon.Height + 8,
            $"Direct bar selection keeps the custom icon and label inside the mirrored lane ({indicator}; {selectedIcon}; {selectedLabel})");
        fixture.WriteCapturePng(Path.Combine(output, "material-navigation-standard-direct.png"), frame);

        frame = Capture(rail);
        var railGroup = Element("Direct standard rail", UiAccessibilityRole.TabList).Node;
        var header = Element("Rail action", UiAccessibilityRole.Button);
        var railFiles = Tab("Rail files").Node;
        var railHome = Tab("Rail home").Node;
        check(railFiles.ParentId == railGroup.Id && railHome.ParentId == railGroup.Id && header.Node.ParentId != railGroup.Id &&
            railFiles.Bounds.Y == header.Node.Bounds.Y + header.Node.Bounds.Height + 16 &&
            railHome.Bounds.Y == railFiles.Bounds.Y + railFiles.Bounds.Height + 4 &&
            railHome.Bounds.X - railFiles.Bounds.X == (railFiles.Bounds.Width - railHome.Bounds.Width) / 2 &&
            ColorBounds(frame, railFiles.Bounds, labelInk).Width > 40,
            $"Direct rail items are centered independently below the separate header ({header.Node.Bounds}; {railFiles.Bounds}; {railHome.Bounds})");

        tree.RequestAction(header.Node.Id, header.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Capture(rail);
        var railTarget = Tab("Rail home");
        tree.RequestAction(railTarget.Node.Id, railTarget.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Capture(rail);
        var focused = Tab("Rail home").Node.Focused;
        Capture(rail, input: Idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] });
        Capture(rail, input: Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
        tree.RequestAction(header.Node.Id, header.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Capture(rail);
        frame = Capture(rail);
        var iconOnly = Tab("Rail home").Node;
        var railIndicator = ColorBounds(frame, iconOnly.Bounds, Surface);
        var hiddenLabel = ColorBounds(frame, Tab("Rail files").Node.Bounds, labelInk);
        check(headerActions == 1 && focused && clicks == 2 && selected.Value == 0 && iconOnly.Selected == true && iconOnly.Bounds.Height == 56 &&
            railIndicator is { Height: >= 54 and <= 56 } && hiddenLabel == default,
            $"Keyboard selection keeps the icon-only rail item's accessible name and the header action independent " +
            $"(header={headerActions}, focused={focused}, clicks={clicks}, selected={selected.Value}, " +
            $"node={iconOnly.Selected}, indicator={railIndicator}, label={hiddenLabel})");

        using var compactRail = Dux.SizedBox(Material.NavigationRail(
            [
                Material.NavigationRailItem("Compact rail item", Selection(0), () => Activate(0),
                    Material.Icon(Material3Symbol.Menu), options: noLabel)
            ], new(WindowInsets: new(0), Header: Material.IconButton("Compact rail header", Material3Symbol.Add, () => headerActions++)),
            label: "Compact rail"), height: 104);
        Capture(compactRail);
        var compactHeader = Element("Compact rail header", UiAccessibilityRole.Button).Node.Bounds;
        var compactItem = Tab("Compact rail item").Node.Bounds;
        check(compactHeader.Height == 48 && compactItem.Y == compactHeader.Y + 64 && compactItem.Height == 32,
            $"A height-limited rail reserves the header and measures its destinations in the remaining space ({compactHeader}; {compactItem})");
    }

    private static void CheckDirectWideNavigation(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var expanded = new UiState<bool>(false);
        var selected = new UiState<bool>(true);
        var clicks = 0;
        var fill = new UiColor(43, 72, 94);
        var headerInk = new UiColor(242, 173, 112);
        var iconInk = new UiColor(41, 175, 123);
        var labelInk = new UiColor(188, 142, 227);
        UiWidget Swatch(float width, float height, UiColor ink) => Material.Surface(
            Dux.SizedBox(Material.Text(" "), width: width, height: height), new Material3SurfaceOptions(ContainerColor: ink));
        using var rail = Material.WideNavigationRail(
            [
                Material.WideNavigationRailItem("직접 탐색", selected.Binding, () => { selected.Value = true; clicks++; },
                    Swatch(30, 24, iconInk), expanded.Binding, Swatch(38, 18, labelInk),
                    options: new(Colors: new(Indicator: Surface))),
                Material.WideNavigationRailItem("고정된 아이콘", new UiState<bool>(false).Binding, () => clicks++,
                    Material.Icon(Material3Symbol.More), expanded.Binding, enabled: false,
                    options: new(IconPosition: Material3NavigationIconPosition.Top, ReducedMotion: true))
            ], expanded.Binding, new(ContainerColor: fill, ContentColor: headerInk,
                WindowInsets: new(8, 6, 12, 10), ContentPadding: new(0, 4, 0, 0), Header: Material.Text("Rail header"),
                Arrangement: UiMainAxisAlignment.End), label: "Direct wide rail");

        byte[] Capture(bool rtl = false, float? deltaTime = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            rail.Render(ui);
        }, Idle, deltaTime: deltaTime);
        UiAccessibilityElement Item() => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == UiAccessibilityRole.Tab && element.Node.Name == "직접 탐색");

        var frame = Capture();
        var collapsed = Item();
        var topIcon = ColorBounds(frame, collapsed.Node.Bounds, iconInk);
        var topLabel = ColorBounds(frame, collapsed.Node.Bounds, labelInk);
        var background = ColorBounds(frame, new(0, 0, Width, Height), fill);
        var header = ColorBounds(frame, background, headerInk);
        check(background is { X: 12, Y: 12, Width: 116, Height: 226 } && collapsed.Node.Bounds.Width == 96 &&
            header.Width > 35 && header.X >= background.X + 8 && topIcon.Y + topIcon.Height < topLabel.Y &&
            collapsed.Node.Bounds.Y > header.Y + header.Height + 40,
            $"A collapsed direct rail reserves insets, inherits header ink, and places the item group at the end ({background}; {header}; {collapsed.Node.Bounds})");

        expanded.Value = true;
        Capture(rtl: true);
        var motion = Capture(rtl: true, deltaTime: .05f);
        var moving = Item();
        check(topLabel.Width == 38 && moving.Node.Bounds.Width is > 96 and < 220 &&
            ColorBounds(motion, moving.Node.Bounds, labelInk) == default &&
            ColorBounds(motion, moving.Node.Bounds, iconInk).Width == 30,
            $"A custom wide rail label fades as a group while the icon remains visible ({moving.Node.Bounds})");
        frame = Capture(rtl: true, deltaTime: .6f);
        var wide = Item();
        var icon = ColorBounds(frame, wide.Node.Bounds, iconInk);
        var label = ColorBounds(frame, wide.Node.Bounds, labelInk);
        check(wide.RuntimeId == collapsed.RuntimeId && wide.Node.Bounds.Width == 220 &&
            icon is { Width: 30, Height: 24 } && label is { Width: 38, Height: 18 } &&
            icon.X == label.X + label.Width + 8 && wide.Node.Selected == true,
            $"The expanded direct rail keeps the accessible item and mirrors the measured icon and label ({icon}; {label}; {wide.Node.Bounds})");
        fixture.WriteCapturePng(Path.Combine(output, "material-wide-rail-direct.png"), frame);
        var request = tree.RequestAction(wide.Node.Id, wide.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Capture(rtl: true);
        check(request == UiAccessibilityResult.Success && clicks == 1 && Item().Node.Selected == true &&
            tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "고정된 아이콘" && e.Node.Role == UiAccessibilityRole.Tab).Node.Enabled == false,
            "A direct wide-rail destination exposes its selection action while a disabled one remains unavailable");
    }

    private static void CheckWideRailIndicatorPadding(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var expanded = new UiState<bool>(false);
        var selected = new UiState<bool>(true);
        var iconInk = new UiColor(34, 187, 124);
        var labelInk = new UiColor(195, 107, 177);
        var startInk = new UiColor(241, 192, 97);
        UiWidget Swatch(float width, float height, UiColor ink) => Material.Surface(
            Dux.SizedBox(Material.Text(" "), width: width, height: height), new Material3SurfaceOptions(ContainerColor: ink));
        var padding = new Material3WideNavigationRailIndicatorPadding(Collapsed: new(12, 5, 8, 9),
            Expanded: new(28, 11, 6, 5));
        var itemColors = new Material3NavigationItemColors(SelectedLabel: labelInk, Indicator: Surface)
            { SelectedStartLabel = startInk };
        var options = new Material3WideNavigationRailItemOptions(Colors: itemColors, ReducedMotion: true)
            { IndicatorPadding = padding };
        var surface = new Material3WideNavigationRailOptions(WindowInsets: new(0), ContentPadding: new(0));
        using var rail = Material.WideNavigationRail(
            [
                Material.WideNavigationRailItem("Padded destination", selected.Binding, () => { }, Swatch(30, 24, iconInk),
                    expanded.Binding, Swatch(38, 18, labelInk), options: options),
                Material.WideNavigationRailItem("Start label ink", selected.Binding, () => { }, Material.Icon(Material3Symbol.Menu),
                    expanded.Binding, options: options)
            ], expanded.Binding, surface, reducedMotion: true);
        using var pinned = Material.WideNavigationRail(
            [Material.WideNavigationRailItem("Pinned top", selected.Binding, () => { }, Swatch(30, 24, iconInk),
                expanded.Binding, Material.Text("Compare"), options: options with { IconPosition = Material3NavigationIconPosition.Top }),
             Material.WideNavigationRailItem("Pinned start", selected.Binding, () => { }, Swatch(30, 24, iconInk),
                expanded.Binding, Material.Text("Compare"), options: options with { IconPosition = Material3NavigationIconPosition.Start })],
            expanded.Binding, surface, reducedMotion: true);
        using var iconOnly = Material.WideNavigationRail(
            [Material.WideNavigationRailItem("Icon only", selected.Binding, () => { }, Swatch(24, 24, iconInk), expanded.Binding,
                options: options with { IconOnly = true })],
            expanded.Binding, surface, reducedMotion: true);

        byte[] Capture(UiWidget widget, bool rtl = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            widget.Render(ui);
        }, Idle);
        UiRect Find(string label) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == UiAccessibilityRole.Tab && element.Node.Name == label).Node.Bounds;
        static float Right(UiRect bounds) => bounds.X + bounds.Width;
        static bool Near(float value, float target) => MathF.Abs(value - target) <= 1;

        var frame = Capture(rail);
        var item = Find("Padded destination");
        var icon = ColorBounds(frame, item, iconInk);
        var indicator = ColorBounds(frame, item, Surface);
        var label = ColorBounds(frame, item, labelInk);
        check(indicator is { Width: >= 48 and <= 50, Height: 38 } && Near(icon.X - indicator.X, 12) &&
            Near(icon.Y - indicator.Y, 5) && label.Y - icon.Y - icon.Height == 13,
            $"Collapsed wide rail measures and paints each edge of the configured indicator padding ({indicator}; {icon}; {label})");

        expanded.Value = true;
        frame = Capture(rail, rtl: true);
        item = Find("Padded destination");
        icon = ColorBounds(frame, item, iconInk);
        indicator = ColorBounds(frame, item, Surface);
        label = ColorBounds(frame, item, labelInk);
        check(indicator is { Width: >= 108 and <= 110, Height: 40 } && Near(Right(indicator) - Right(icon), 28) &&
            Near(icon.Y - indicator.Y, 11) && icon.X - Right(label) == 8 &&
            ColorBounds(frame, Find("Start label ink"), startInk).Width > 20,
            $"Expanded wide rail mirrors its logical insets and paints the start-aligned label color ({indicator}; {icon}; {label})");
        fixture.WriteCapturePng(Path.Combine(output, "material-wide-rail-indicator-padding.png"), frame);

        frame = Capture(pinned);
        item = Find("Pinned top");
        icon = ColorBounds(frame, item, iconInk);
        indicator = ColorBounds(frame, item, Surface);
        label = ColorBounds(frame, item, labelInk, tolerance: 35);
        check(indicator is { Width: >= 48 and <= 50, Height: 38 } && Near(icon.X - indicator.X, 12) &&
            label.Y - icon.Y - icon.Height >= 13,
            $"A pinned top icon keeps its top padding when the rail expands ({indicator}; {icon}; {label})");
        var startItem = Find("Pinned start");
        var startIcon = ColorBounds(frame, startItem, iconInk);
        var startLabel = ColorBounds(frame, startItem, startInk, tolerance: 35);
        check(label.Width > 0 && startLabel.Width > label.Width && startLabel.X >= Right(startIcon) + 8,
            $"Fixed top and start positions retain their own label typography and selected ink ({label}; {startLabel})");

        foreach (var rtl in new[] { false, true })
        {
            frame = Capture(iconOnly, rtl);
            item = Find("Icon only");
            icon = ColorBounds(frame, item, iconInk);
            indicator = ColorBounds(frame, item, Surface);
            // Antialiasing can leave the outermost pixels partially transparent.
            check(item.Width == 220 && indicator.Width is >= 54 and <= 56 && indicator.Width == indicator.Height &&
                Near(icon.X + icon.Width / 2, item.X + item.Width / 2) &&
                Near(indicator.X + indicator.Width / 2, item.X + item.Width / 2) &&
                ColorBounds(frame, indicator with { Width = 3, Height = 3 }, Surface) == default &&
                ColorBounds(frame, item, labelInk) == default && ColorBounds(frame, item, startInk) == default,
                $"An icon-only wide rail item keeps its circular indicator centered without painting a label (RTL={rtl}; {item}; {icon}; {indicator})");
        }
    }

    private static void CheckWideRailGeometryMotion(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        foreach (var (direct, wideLabel) in new[] { (false, false), (false, true), (true, false), (true, true) })
        {
            var expanded = new UiState<bool>(false);
            var selected = new UiState<string?>("large");
            var selectedItem = new UiState<bool>(true);
            var otherItem = new UiState<bool>(false);
            UiWidget Label() => Dux.SizedBox(Material.Text(wideLabel ? "긴 이름의 탐색 항목" : "문서"),
                width: wideLabel ? 304 : 40, height: 20);
            using var rail = direct
                ? Material.WideNavigationRail(
                    [
                        Material.WideNavigationRailItem("Large", selectedItem.Binding, () => { }, Material.Icon(Material3Symbol.Menu),
                            expanded.Binding, labelContent: Label()),
                        Material.WideNavigationRailItem("Other", otherItem.Binding, () => { }, Material.Icon(Material3Symbol.Check),
                            expanded.Binding)
                    ], expanded.Binding)
                : Material.WideNavigationRail("Wide", selected.Binding,
                    [new("large", "Large", Material3Symbol.Menu) { LabelContent = Label() },
                     new("other", "Other", Material3Symbol.Check)], expanded.Binding);

            (float Width, float Gap) Draw(float delta)
            {
                using var data = fixture.Build(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 0);
                    rail.Render(ui);
                }, Idle, deltaTime: delta);
                var elements = tree.CaptureSnapshot().Elements;
                var large = elements.Single(e => e.Node.Role == UiAccessibilityRole.Tab && e.Node.Name == "Large").Node.Bounds;
                var other = elements.Single(e => e.Node.Role == UiAccessibilityRole.Tab && e.Node.Name == "Other").Node.Bounds;
                return (large.Width, other.Y - (large.Y + large.Height));
            }

            var compact = Draw(.016f);
            expanded.Value = true;
            Draw(.016f);
            var opening = Draw(.0805f);
            // At 80 ms, the Compose 96→220 and 96→360 widths are 178.48 and 271.61 DIP.
            check(compact == (96, 4) && opening == (wideLabel ? 272 : 178, 1),
                $"Wide rail (direct: {direct}, long label: {wideLabel}) samples width and spacing independently ({compact}; {opening})");
            expanded.Value = false;
            var reversing = Draw(.0001f);
            var closed = Draw(.6f);
            check(reversing.Width == opening.Width && closed == compact,
                $"Wide rail (direct: {direct}, long label: {wideLabel}) keeps its last width on reversal ({reversing}; {closed})");
        }
    }

    private static void CheckWideRailArrangements(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var expanded = new UiState<bool>(true);
        var surface = new UiColor(44, 77, 104);
        (UiMainAxisAlignment Arrangement, float FirstY, float SecondY)[] cases =
        [
            (UiMainAxisAlignment.Start, 82, 138),
            (UiMainAxisAlignment.Center, 75, 131),
            (UiMainAxisAlignment.End, 126, 182),
            (UiMainAxisAlignment.SpaceBetween, 82, 182),
            (UiMainAxisAlignment.SpaceAround, 93, 171),
            (UiMainAxisAlignment.SpaceEvenly, 82 + 44f / 3, 138 + 88f / 3)
        ];
        foreach (var (arrangement, firstY, secondY) in cases)
        {
            using var rail = Material.WideNavigationRail(
                [Item("First"), Item("Second")], expanded.Binding, new(ContainerColor: surface,
                    WindowInsets: new(10, 16, 6, 4), ContentPadding: new(30, 8, 10, 8),
                    Header: arrangement == UiMainAxisAlignment.Center ? null : Dux.SizedBox(Material.Text("Header"), width: 500, height: 18),
                    Arrangement: arrangement), reducedMotion: true);
            var frame = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                rail.Render(ui);
            }, Idle);
            var items = tree.CaptureSnapshot().Elements;
            var first = items.Single(e => e.Node.Role == UiAccessibilityRole.Tab && e.Node.Name == "First").Node.Bounds;
            var second = items.Single(e => e.Node.Role == UiAccessibilityRole.Tab && e.Node.Name == "Second").Node.Bounds;
            var railBounds = ColorBounds(frame, new(0, 0, Width, Height), surface);
            check(MathF.Abs(first.Y - firstY) < 1 && MathF.Abs(second.Y - secondY) < 1 &&
                (arrangement == UiMainAxisAlignment.Center || railBounds.Width == 376),
                $"Wide rail {arrangement} keeps the expected vertical positions and limits internal padding to the surface width ({first}; {second}; {railBounds})");
        }

        UiWidget Item(string name) => Material.WideNavigationRailItem(name, new UiState<bool>(false).Binding, () => { },
            Material.Icon(Material3Symbol.Menu), expanded.Binding, options: new(ReducedMotion: true));
    }

    private static void CheckModalWideRailThemeShape(Action<bool, string> check)
    {
        var fill = new UiColor(23, 110, 145);
        var colors = Material3Theme.LightColors with { SurfaceContainer = fill };
        var cut = new Material3ThemeShape(Corners: new(TopStart: new(30), TopEnd: new(6)), CutCorners: true);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        foreach (var rtl in new[] { false, true })
        foreach (var themeShape in new[] { false, true })
        foreach (var direct in new[] { false, true })
        {
            var open = new UiState<bool>(true);
            var selected = new UiState<string?>("all");
            // The direct overload supplies a square outline only when verifying explicit precedence.
            var explicitOutline = direct && themeShape;
            UiWidget rail = direct ? Material.ModalWideNavigationRail("Scoped rail", open.Binding,
                [Material.Text("모든 문서")], new(ModalContainerColor: fill,
                    ModalCorners: explicitOutline ? new Material3SurfaceCorners() : null),
                width: 224, reducedMotion: true, hideOnCollapse: true)
                : Material.ModalWideNavigationRail("Scoped rail", open.Binding, selected.Binding,
                    [new("all", "모든 문서", Material3Symbol.Menu)], width: 224, reducedMotion: true, hideOnCollapse: true);
            using var root = Material.MaterialTheme(rail, new(Colors: colors, Shapes: themeShape ? new(Large: cut) : null));
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                root.Render(ui);
            }, Idle, prefersReducedMotion: true);
            var surface = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Scoped rail" && e.Node.Role == UiAccessibilityRole.Dialog).Node.Bounds;
            bool HasFill(float x, float y) =>
                BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(((int)y * Width + (int)x) * 4, 4)) == fill.Rgba;
            var start = rtl ? surface.X + surface.Width - 8 : surface.X + 7;
            var end = rtl ? surface.X + 7 : surface.X + surface.Width - 8;
            check(HasFill(start, surface.Y + 7) == (!themeShape || explicitOutline) && HasFill(end, surface.Y + 7),
                $"Modal wide rail respects the Large role, the 16-unit default and explicit corners (RTL={rtl}, themed={themeShape}, direct={direct})");
        }
    }

    private static void CheckModalWideRail(string output, Action<bool, string> check, bool direct = false)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var open = new UiState<bool>(true);
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items = [new("all", "모든 파일", Material3Symbol.Menu), new("recent", "최근 활동", Material3Symbol.More)];
        UiWidget Rail(bool dismiss)
        {
            if (!direct)
                return Material.ModalWideNavigationRail("Modal destinations", open.Binding, selected.Binding, items,
                    closeLabel: "닫기", dismissOnEscape: dismiss, lightDismiss: dismiss, reducedMotion: true, hideOnCollapse: true,
                    dismissOnBack: dismiss);
            var children = Array.ConvertAll(items, item =>
                Material.WideNavigationRailItem(item.Label, new UiBinding<bool>(() => selected.Value == item.Value,
                        active => { if (active) selected.Value = item.Value; }), () => selected.Value = item.Value,
                    Material.Icon(item.Symbol), open.Binding, options: new(ReducedMotion: true)));
            return Material.ModalWideNavigationRail("Modal destinations", open.Binding, children,
                new(WindowInsets: new(0), ContentPadding: new(0), Header: Material.Text("Direct modal header"), ExpandedHeaderTopPadding: 7),
                width: 280, closeLabel: "닫기", dismissOnEscape: dismiss, lightDismiss: dismiss, reducedMotion: true, hideOnCollapse: true,
                dismissOnBack: dismiss);
        }
        using var regular = Rail(dismiss: true);
        using var guarded = Rail(dismiss: false);
        var outside = 0;
        using var background = Material.Button("Background", () => outside++);
        UiWidget rail = regular;

        byte[] Capture(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            ui.SetCursorScreenPos(new(304, 24));
            background.Render(ui);
            rail.Render(ui);
        }, input ?? Idle);
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Role == role && element.Node.Name == name);
        void KeyEscape() => Capture(Idle with { KeyEvents = [new(UiKey.Escape, true, default)] });
        void ClickBackdrop()
        {
            var point = new UiVector2(350, 42);
            Capture(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Capture(Idle with { MousePosition = point, LeftMouseReleased = true });
        }

        Capture();
        var pixels = Capture();
        var dialog = Find("Modal destinations", UiAccessibilityRole.Dialog).Node;
        var target = Find("최근 활동", UiAccessibilityRole.Tab);
        check(dialog.Bounds.Width == 280 && target.Node.Bounds.Width >= 220 && target.Node.Enabled &&
            Find("모든 파일", UiAccessibilityRole.Tab).Node.Selected == true,
            $"The modal rail opens as a dialog containing expanded navigation items ({dialog.Bounds}; {target.Node.Bounds})");
        var surface = Material3Theme.DarkColors.SurfaceContainer.Rgba;
        uint Pixel(int x, int y) => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
        check(Pixel(250, 200) == surface && Pixel(1, 1) != surface && Pixel(278, 248) != surface,
            "The modal rail paints the expanded surface token with rounded top and bottom corners");
        fixture.WriteCapturePng(Path.Combine(output, direct ? "material-modal-wide-direct-boundaries.png" : "material-modal-wide-navigation.png"), pixels);
        var requested = tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Capture();
        KeyEscape();
        check(requested == UiAccessibilityResult.Success && selected.Value == "recent" && !open.Value,
            "The modal rail updates its selection and Escape dismisses the dialog");

        open.Value = true;
        Capture();
        check(Find("최근 활동", UiAccessibilityRole.Tab).Node.Selected == true,
            "Reopening the modal rail restores its selected destination from the binding");
        ClickBackdrop();
        check(!open.Value && outside == 0, "Light dismissal closes the modal rail without forwarding the click to the background");

        rail = guarded;
        open.Value = true;
        Capture();
        KeyEscape();
        Capture(Idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] });
        Capture(Idle with { KeyEvents = [new(UiKey.LeftArrow, true, KeyModifiers.Alt)] });
        ClickBackdrop();
        check(open.Value && outside == 0, "The modal rail honors disabled Escape, Back, and backdrop dismissal");
        var close = Find("닫기", UiAccessibilityRole.Button);
        var closed = tree.RequestAction(close.Node.Id, close.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Capture();
        check(closed == UiAccessibilityResult.Success && !open.Value,
            "The explicit close action remains accessible when indirect dismissal is disabled");
    }

    private static void CheckAdaptiveModalWideRail(string output, Action<bool, string> check)
    {
        var headerInk = new UiColor(23, 182, 160);
        var narrow = Measure(Width, headerWidth: 44);
        var wide = Measure(Width, headerWidth: 312, headerTopPadding: 12, rtl: true, openFromCompact: true);
        var noPadding = Measure(Width, headerWidth: 312, rtl: true);
        var capped = Measure(Width, headerWidth: 500);
        var constrained = Measure(180, headerWidth: 312);
        var longLabel = Measure(Width, headerWidth: 44, destination: "Documents and shared project files");
        check(narrow.Dialog.Width == 220 && wide.Dialog.Width == 336 && capped.Dialog.Width == 360 && constrained.Dialog.Width == 180,
            $"The direct modal rail uses intrinsic header width within its 220–360 DIP range and available viewport ({narrow.Dialog}; {wide.Dialog}; {capped.Dialog}; {constrained.Dialog})");
        check(wide.Dialog.X == Width - wide.Dialog.Width && wide.Header.Width == 312 &&
            wide.Header.Y == noPadding.Header.Y + 12 && wide.Item.Y == noPadding.Item.Y + 12,
            $"The direct modal rail mirrors its surface and reserves expanded header padding before the destinations ({wide.Header}; {noPadding.Header}; {wide.Item})");
        check(longLabel.Dialog.Width > narrow.Dialog.Width && longLabel.Dialog.Width <= 360 && longLabel.Item.Height == 56,
            $"A wider destination label also increases the modal width while retaining one-line layout ({longLabel.Dialog}; {longLabel.Item})");

        (UiRect Dialog, UiRect Header, UiRect Item) Measure(int width, float headerWidth, float headerTopPadding = 0,
            bool rtl = false, string destination = "Files", bool openFromCompact = false)
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, Height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            fixture.Context.SetDesign(Material3Theme.Dark);
            var open = new UiState<bool>(!openFromCompact);
            var header = Material.Surface(Dux.SizedBox(Material.Text(" "), width: headerWidth, height: 18),
                new Material3SurfaceOptions(ContainerColor: headerInk));
            using var rail = Material.ModalWideNavigationRail("Adaptive destinations", open.Binding,
                [Material.WideNavigationRailItem(destination, new UiState<bool>(true).Binding, () => { },
                    Material.Icon(Material3Symbol.Menu), open.Binding)],
                new(WindowInsets: new(0), ContentPadding: new(0), Header: header, ExpandedHeaderTopPadding: headerTopPadding),
                reducedMotion: true, hideOnCollapse: !openFromCompact);
            byte[] Capture() => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                rail.Render(ui);
            }, Idle);
            if (openFromCompact)
            {
                Capture();
                var opener = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Open navigation rail");
                tree.RequestAction(opener.Node.Id, opener.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            }
            var pixels = Capture();
            var snapshot = tree.CaptureSnapshot();
            var dialog = snapshot.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Dialog).Node.Bounds;
            var item = snapshot.Elements.Single(e => e.Node.Role == UiAccessibilityRole.Tab).Node.Bounds;
            var headerPixels = width == Width ? ColorBounds(pixels, dialog, headerInk) : default;
            if (headerTopPadding > 0)
                fixture.WriteCapturePng(Path.Combine(output, "material-modal-wide-adaptive-rtl.png"), pixels);
            return (dialog, headerPixels, item);
        }
    }

    private static void CheckModalWideRailOverflow(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var open = new UiState<bool>(true);
        var selected = new UiState<int>(0);
        var items = new UiWidget[9];
        for (var index = 0; index < items.Length; index++)
        {
            var destination = index;
            items[index] = Material.WideNavigationRailItem($"Menu item {destination}",
                selected.Binding.Map(value => value == destination, (value, active) => active ? destination : value),
                () => selected.Value = destination, Material.Icon(Material3Symbol.Menu), open.Binding,
                options: new(ReducedMotion: true));
        }
        using var rail = Material.ModalWideNavigationRail("Scrollable destinations", open.Binding, items,
            new(WindowInsets: new(0), ContentPadding: new(0), Header: Material.Text("Destination header")),
            reducedMotion: true, hideOnCollapse: true);

        byte[] Capture(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            rail.Render(ui);
        }, input ?? Idle);
        UiAccessibilityNode Find(string name) => tree.CaptureSnapshot().Elements.Single(e =>
            e.Node.Role == UiAccessibilityRole.Tab && e.Node.Name == name).Node;
        Capture();
        check(Find("Menu item 8").Offscreen && !Find("Menu item 0").Offscreen,
            "An overflowing direct modal wide rail retains its offscreen destinations in a scrollable viewport");
        Capture(Idle with { MousePosition = new(100, 150), MouseWheel = -24 });
        var scrolled = Capture();
        var last = Find("Menu item 8");
        var point = new UiVector2(last.Bounds.X + last.Bounds.Width / 2, last.Bounds.Y + last.Bounds.Height / 2);
        check(!last.Offscreen && last.Bounds.Height == 56 && Find("Menu item 0").Offscreen,
            $"Wheel scrolling reaches the final full-size modal destination ({last.Bounds})");
        Capture(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        Capture(Idle with { MousePosition = point, LeftMouseReleased = true });
        check(open.Value && selected.Value == 8 && Find("Menu item 8").Selected == true,
            "The final destination remains clickable and selected after scrolling without closing the modal");
        fixture.WriteCapturePng(Path.Combine(output, "material-modal-wide-overflow.png"), scrolled);
    }

    private static void CheckModalWideRailSurfaceSwipe(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var open = new UiState<bool>(true);
        var selected = new UiState<bool>(true);
        var clicks = 0;
        using var touchRail = Rail(standalone: true, mouse: false);
        using var mouseRail = Rail(standalone: true, mouse: true);
        using var persistentRail = Rail(standalone: false, mouse: true);
        UiWidget active = touchRail;
        var rtl = false;
        UiWidget Rail(bool standalone, bool mouse) => Material.ModalWideNavigationRail("Surface swipe", open.Binding,
            [Material.WideNavigationRailItem("Files", selected.Binding, () => clicks++, Material.Icon(Material3Symbol.Menu),
                open.Binding, options: new(ReducedMotion: true))],
            new(WindowInsets: new(0), ContentPadding: new(0)), width: 260, lightDismiss: false,
            hideOnCollapse: standalone, dismissOnBack: false, allowMouseBackGesture: mouse);
        byte[] Frame(UiInputState? input = null, float time = 1f / 60) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            active.Render(ui);
        }, input ?? Idle, deltaTime: time);
        UiRect Dialog() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Dialog).Node.Bounds;
        byte[] Pointer(float x, bool down, bool press = false, bool release = false, bool touch = true) => Frame(Idle with
        {
            MousePosition = new(x, 160), IsTouchContact = touch, LeftMouseDown = down,
            LeftMousePressed = press, LeftMouseReleased = release
        }, time: .16f);
        void Settle() => Frame(time: .65f);

        Frame();
        Settle();
        var rest = Dialog();
        Pointer(210, true, press: true);
        var pixels = Pointer(155, true);
        var preview = Dialog();
        var fill = ColorBounds(pixels, new(0, 0, Width, Height), Material3Theme.DarkColors.SurfaceContainer);
        check(open.Value && MathF.Abs(preview.X + preview.Width - (rest.X + rest.Width - 55)) < 1 &&
            preview.Height == rest.Height && fill.Width < rest.Width && fill.Height > rest.Height - 4,
            $"A standalone rail follows a short touch drag across its surface without scaling it ({preview}; {fill}; {rest})");
        fixture.WriteCapturePng(Path.Combine(output, "material-modal-wide-surface-swipe.png"), pixels);
        Pointer(155, false, release: true);
        Settle();
        check(open.Value && Dialog() == rest && clicks == 0,
            "A short surface drag restores the rail and does not activate a destination");

        Pointer(375, true, press: true);
        Pointer(180, true);
        Pointer(180, false, release: true);
        Pointer(210, true, press: true, touch: false);
        Pointer(55, true, touch: false);
        Pointer(55, false, release: true, touch: false);
        check(open.Value && Dialog() == rest, "The standalone rail ignores backdrop drags and mouse drags without opt-in");

        Pointer(210, true, press: true);
        Pointer(55, true);
        Pointer(55, false, release: true);
        check(!open.Value && selected.Value && clicks == 0 &&
            !tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Dialog),
            "A touch drag beyond half the standalone rail width dismisses it and keeps its selected destination");
        Settle();

        active = mouseRail;
        rtl = true;
        open.Value = true;
        Frame();
        Settle();
        var rtlRest = Dialog();
        Pointer(210, true, press: true, touch: false);
        Pointer(365, true, touch: false);
        var rtlPreview = Dialog();
        Pointer(365, false, release: true, touch: false);
        check(rtlPreview.X > rtlRest.X && !open.Value, "The opted-in mouse drag closes a standalone RTL rail toward the right");
        Settle();

        active = persistentRail;
        rtl = false;
        open.Value = true;
        Frame();
        Settle();
        Pointer(210, true, press: true);
        Pointer(55, true);
        Pointer(55, false, release: true);
        check(open.Value && Dialog() == rest, "A rail that stays visible when collapsed ignores swipes inside the modal surface");
    }

    private static void CheckPersistentModalRail(string output, Action<bool, string> check, bool direct = false)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var open = new UiState<bool>(false);
        var selected = new UiState<string?>("all");
        const string title = "Retained rail";
        const string recent = "최근 활동";
        const string expand = "레일 펼치기";
        Material3NavigationItem[] items = [new("all", "모든 파일", Material3Symbol.Menu), new("recent", recent, Material3Symbol.More)];
        var modalColor = new UiColor(65, 111, 125);
        var control = direct ? Material.ModalWideNavigationRail(title, open.Binding, Array.ConvertAll(items, item =>
                Material.WideNavigationRailItem(item.Label, new UiBinding<bool>(() => selected.Value == item.Value,
                        value => { if (value) selected.Value = item.Value; }), () => selected.Value = item.Value,
                    Material.Icon(item.Symbol), open.Binding, options: new(ReducedMotion: true))),
                new(ModalContainerColor: modalColor, WindowInsets: new(0), ContentPadding: new(0)),
                closeLabel: "닫기", expandLabel: expand, reducedMotion: true)
            : Material.ModalWideNavigationRail(title, open.Binding, selected.Binding, items,
                closeLabel: "닫기", expandLabel: expand, reducedMotion: true);
        using var screen = Dux.Column(new UiFlexOptions(Spacing: 8),
            Dux.SizedBox(control, height: 180),
            Dux.SizedBox(Material.Button("Body marker", () => { }), height: 36));
        byte[] Capture(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            screen.Render(ui);
        }, input ?? Idle);
        UiAccessibilityElement[] FindAll(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Where(element => element.Node.Role == role && element.Node.Name == name).ToArray();
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => FindAll(name, role).Single();
        void Key(UiKey key, KeyModifiers modifiers = default, bool down = true) =>
            Capture(Idle with { KeyEvents = [new(key, down, modifiers)] });

        var compact = Capture();
        var collapsed = Find(recent, UiAccessibilityRole.Tab);
        var marker = Find("Body marker", UiAccessibilityRole.Button).Node.Bounds;
        check(!open.Value && collapsed.Node.Bounds.Width == 96 && FindAll(title, UiAccessibilityRole.Dialog).Length == 0,
            $"A retained modal rail shows its collapsed destinations inline at 96 DIP ({collapsed.Node.Bounds})");
        fixture.WriteCapturePng(Path.Combine(output, direct ? "material-modal-direct-rail-collapsed.png" : "material-modal-rail-collapsed.png"), compact);

        Key(UiKey.Tab);
        check(Find(expand, UiAccessibilityRole.Button).Node.Focused,
            "Tab reaches the compact rail's expansion control");
        Key(UiKey.Enter);
        Key(UiKey.Enter, down: false);
        var target = Find(recent, UiAccessibilityRole.Tab);
        var dialog = Find(title, UiAccessibilityRole.Dialog);
        check(open.Value && target.Node.Bounds.Width > collapsed.Node.Bounds.Width &&
            Find("Body marker", UiAccessibilityRole.Button).Node.Bounds == marker &&
            Find("닫기", UiAccessibilityRole.Button).Node.Focused,
            $"Opening the modal moves the destinations into one dialog without shifting the page ({dialog.Node.Bounds})");
        if (direct)
        {
            var modalFrame = Capture();
            var modalFill = ColorBounds(modalFrame, dialog.Node.Bounds, modalColor);
            check(modalFill.Width >= dialog.Node.Bounds.Width - 2 && modalFill.Height > 160,
                $"The direct modal rail paints its configured modal color ({modalFill})");
        }
        var action = tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Capture();
        Key(UiKey.BrowserBack);
        Key(UiKey.BrowserBack, down: false);
        Capture();
        check(action == UiAccessibilityResult.Success && selected.Value == "recent" && !open.Value &&
            Find(recent, UiAccessibilityRole.Tab).Node.Selected == true && Find(expand, UiAccessibilityRole.Button).Node.Focused &&
            Find("Body marker", UiAccessibilityRole.Button).Node.Bounds == marker,
            "Back restores focus to the compact expansion control and keeps the selected destination and page layout");

        Key(UiKey.Enter);
        Key(UiKey.Enter, down: false);
        check(open.Value && Find(recent, UiAccessibilityRole.Tab).Node.Selected == true,
            "Reopening from the compact rail keeps the same selection");
        Key(UiKey.LeftArrow, KeyModifiers.Alt);
        Key(UiKey.LeftArrow, KeyModifiers.Alt, down: false);
        check(!open.Value && FindAll(title, UiAccessibilityRole.Dialog).Length == 0,
            "Desktop Alt+Left dismisses the modal rail and reveals its compact destinations");
    }

    private static void CheckPersistentModalRailInsets(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var system = new UiEdgeInsets(18, 30, 32, 12);
        var fill = new UiColor(53, 84, 111);
        const string title = "Persistent rail with insets";
        const string expand = "Expand inset rail";
        const string second = "Recent";
        (bool Rtl, UiEdgeInsets? Override, UiEdgeInsets Consumed, UiEdgeInsets Expected)[] cases =
        [
            (false, null, default, new(18, 30, 0, 12)),
            (true, null, default, new(0, 30, 32, 12)),
            (false, new(8, 9, 14, 5), new(3, 4, 0, 0), new(5, 5, 14, 5)),
            (false, new(), default, new())
        ];
        foreach (var (rtl, overridden, consumed, expected) in cases)
        {
            var open = new UiState<bool>(false);
            var selected = new UiState<string?>("files");
            using var screen = Dux.Column(new UiFlexOptions(),
                Dux.SizedBox(Material.ModalWideNavigationRail(title, open.Binding,
                    [Item("Files", "files"), Item(second, "recent")],
                    new(ContainerColor: fill, WindowInsets: overridden, ContentPadding: new(0)),
                    expandLabel: expand, reducedMotion: true), height: 218),
                Dux.SizedBox(Material.Button("Page below inset rail", () => { }), height: 28));

            UiWidget Item(string label, string value) => Material.WideNavigationRailItem(label,
                selected.Binding.Map(current => current == value, (current, active) => active ? value : current),
                () => selected.Value = value, Material.Icon(Material3Symbol.Menu), open.Binding, options: new(ReducedMotion: true));
            byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                using var parentInsets = ui.BeginWindowInsetsConsumption(consumed);
                screen.Render(ui);
            }, input ?? Idle);
            UiAccessibilityElement Find(string label, UiAccessibilityRole role) =>
                tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == label && e.Node.Role == role);

            fixture.WindowInsets = new(system, default);
            var pixels = Frame();
            var opener = Find(expand, UiAccessibilityRole.Button);
            var first = Find("Files", UiAccessibilityRole.Tab).Node.Bounds;
            var marker = Find("Page below inset rail", UiAccessibilityRole.Button).Node.Bounds;
            var surface = ColorBounds(pixels, new(0, 0, Width, Height), fill);
            check(surface.Width == 96 + expected.Left + expected.Right &&
                first.X - surface.X == expected.Left && first.Y - surface.Y == expected.Top + 56 && first.Width == 96 &&
                Near(opener.Node.Bounds.X + opener.Node.Bounds.Width / 2, surface.X + expected.Left + 48) &&
                Near(opener.Node.Bounds.Y + opener.Node.Bounds.Height / 2, surface.Y + expected.Top + 28),
                $"The compact opener and destinations share the remaining window insets once (RTL={rtl}; insets {expected}; {opener.Node.Bounds}; {first})");

            var activation = tree.RequestAction(opener.Node.Id, opener.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            Frame();
            var modal = Find(title, UiAccessibilityRole.Dialog).Node.Bounds;
            var dismiss = Find("Close", UiAccessibilityRole.Button).Node;
            var target = Find(second, UiAccessibilityRole.Tab);
            check(activation == UiAccessibilityResult.Success && open.Value && dismiss.Focused &&
                dismiss.Bounds.Y >= modal.Y + expected.Top + 12 &&
                Near(target.Node.Bounds.X, modal.X + expected.Left + 12) &&
                Find("Page below inset rail", UiAccessibilityRole.Button).Node.Bounds == marker,
                $"The modal places its close control and destinations inside the safe area without moving the page ({dismiss.Bounds}; {target.Node.Bounds})");
            tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.Select, wait: false);
            Frame();
            fixture.WindowInsets = new(system, new(0, 0, 0, 120));
            Frame();
            var obstructed = Find(second, UiAccessibilityRole.Tab).Node;
            check(obstructed.Offscreen || obstructed.Bounds.Y + obstructed.Bounds.Height <= Height - 120,
                $"A newly opened input pane leaves the modal's accessible destination above the obstruction ({obstructed.Bounds})");
            fixture.WindowInsets = new(system, default);
            Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] });
            Frame();
            var restored = Find(expand, UiAccessibilityRole.Button).Node;
            check(!open.Value && restored.Focused && restored.Bounds == opener.Node.Bounds &&
                Find(second, UiAccessibilityRole.Tab).Node.Selected == true &&
                Find("Page below inset rail", UiAccessibilityRole.Button).Node.Bounds == marker,
                "Closing restores focus to the inset-aware opener and keeps the selected item and page layout");
            if (rtl)
                fixture.WriteCapturePng(Path.Combine(output, "material-modal-wide-rail-insets-rtl.png"), pixels);
        }
        fixture.WindowInsets = default;

        static bool Near(float actual, float expected) => MathF.Abs(actual - expected) < 1;
    }

    private static void CheckPredictiveNavigationBack(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var open = new UiState<bool>(true);
        var selected = new UiState<string?>("recent");
        const string title = "Predictive navigation";
        Material3NavigationItem[] destinations = [new("recent", "최근 활동", Material3Symbol.More)];
        using var rail = Material.ModalWideNavigationRail(title, open.Binding, selected.Binding, destinations,
            allowMouseBackGesture: true, hideOnCollapse: true);
        using var drawer = Material.ModalDrawerSheet(title, open.Binding,
            Material.Button("Drawer destination", () => { }), width: 280);
        UiWidget active = rail;
        var rtl = false;
        byte[] Capture(UiInputState? input = null, float time = 1f / 60, bool reduced = false) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            active.Render(ui);
        }, input ?? Idle, deltaTime: time, prefersReducedMotion: reduced);
        UiRect Bounds(UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == role).Node.Bounds;
        static bool Near(float a, float b) => MathF.Abs(a - b) < .02f;
        UiInputState Pointer(float x, bool down, bool press = false, bool release = false, bool touch = false) =>
            Idle with { MousePosition = new(x, Height / 2), LeftMouseDown = down, LeftMousePressed = press,
                LeftMouseReleased = release, IsTouchContact = touch };

        Capture();
        Capture(time: .3f);
        var rest = Bounds(UiAccessibilityRole.Dialog);
        var item = Bounds(UiAccessibilityRole.Tab);
        Capture(Pointer(2, true, press: true));
        var preview = Capture(Pointer(37, true));
        var near = Bounds(UiAccessibilityRole.Dialog);
        var scaledItem = Bounds(UiAccessibilityRole.Tab);
        var expectedScale = near.Height / rest.Height;
        check(open.Value && Near(near.X, rest.X) && near.Width > rest.Width && near.Height < rest.Height &&
            Near(scaledItem.Width / item.Width, expectedScale) && Near(scaledItem.Height / item.Height, expectedScale),
            $"Predictive rail back grows from the near edge while its contents keep their aspect ratio ({near}; {scaledItem})");
        var fill = ColorBounds(preview, new(0, 0, Width, Height), Material3Theme.DarkColors.SurfaceContainer);
        check(fill.Width > rest.Width && MathF.Abs(fill.Height - near.Height) < 4,
            $"Vulkan paints the predictive rail silhouette at the accessible geometry ({fill}; {near})");
        fixture.WriteCapturePng(Path.Combine(output, "material-predictive-back-rail.png"), preview);
        Capture(Pointer(37, false, release: true));
        Capture(time: .08f);
        var returning = Bounds(UiAccessibilityRole.Dialog);
        Capture(time: .25f);
        check(open.Value && returning.Height > near.Height && returning.Height < rest.Height && Bounds(UiAccessibilityRole.Dialog) == rest &&
            selected.Value == "recent", "A short edge drag returns the rail to its open geometry and preserves selection");

        Capture(Pointer(Width - 2, true, press: true));
        Capture(Pointer(Width - 90, true));
        var far = Bounds(UiAccessibilityRole.Dialog);
        check(open.Value && far.Width < rest.Width && far.Height < rest.Height,
            "A predictive gesture from the opposite edge shrinks the rail before commit");
        Capture(Pointer(Width - 90, false, release: true));
        check(!open.Value && selected.Value == "recent" && !tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Dialog),
            "A completed edge drag dismisses the rail once and preserves its bound selection");
        var exiting = Capture(time: .07f);
        var exitingFill = ColorBounds(exiting, new(0, 0, Width, Height), Material3Theme.DarkColors.SurfaceContainer);
        var settled = Capture(time: .3f);
        check(exitingFill.Width > 0 && exitingFill.Width < far.Width &&
            ColorBounds(settled, new(0, 0, Width, Height), Material3Theme.DarkColors.SurfaceContainer) == default,
            "The committed rail keeps both paint layers during its exit and retires the snapshot afterward");

        rtl = true;
        open.Value = true;
        Capture();
        Capture(time: .3f);
        var rtlRest = Bounds(UiAccessibilityRole.Dialog);
        Capture(Pointer(Width - 2, true, press: true, touch: true));
        Capture(Pointer(Width - 37, true, touch: true));
        var right = Bounds(UiAccessibilityRole.Dialog);
        Capture(); // Loss of direct contact must cancel even without a release event.
        Capture(time: .25f);
        check(right.Width > rtlRest.Width && Near(right.X + right.Width, rtlRest.X + rtlRest.Width) &&
            open.Value && Bounds(UiAccessibilityRole.Dialog) == rtlRest,
            "Touch on the right anchors an RTL rail to that edge and a contact cancellation restores it");

        open.Value = false;
        Capture(time: .3f);
        active = drawer;
        rtl = false;
        open.Value = true;
        Capture();
        Capture(time: .65f);
        var drawerRest = Bounds(UiAccessibilityRole.Dialog);
        Capture(Pointer(2, true, press: true));
        Capture(Pointer(37, true));
        check(Bounds(UiAccessibilityRole.Dialog) == drawerRest, "A navigation drawer uses touch only unless mouse back is explicitly enabled");
        Capture(Pointer(37, false, release: true));
        Capture(Pointer(2, true, press: true, touch: true));
        Capture(Pointer(37, true, touch: true));
        var drawerMoving = Bounds(UiAccessibilityRole.Dialog);
        check(Near((drawerMoving.Width - drawerRest.Width) * 4, drawerRest.Height - drawerMoving.Height),
            $"Android's same-edge drawer expands horizontally by 12 DIP for up to 48 DIP of vertical shrink ({drawerMoving})");
        Capture(Pointer(90, true, touch: true), reduced: true);
        var reducedGeometry = Bounds(UiAccessibilityRole.Dialog);
        Capture(Pointer(90, false, release: true, touch: true), reduced: true);
        check(reducedGeometry == drawerRest && !open.Value,
            "Reduced motion keeps the navigation drawer at its resting geometry and still commits dismissal");
    }

    private static void CheckTabRows(Action<bool, string> check)
    {
        Func<Material3TabItem[], UiBinding<string?>, UiWidget>[] factories =
        [
            (items, selection) => Material.PrimaryTabRow("Primary tabs", items, selection, reducedMotion: true),
            (items, selection) => Material.SecondaryTabRow("Secondary tabs", items, selection, reducedMotion: true),
            (items, selection) => Material.PrimaryScrollableTabRow("Scrollable primary tabs", items, selection, reducedMotion: true),
            (items, selection) => Material.SecondaryScrollableTabRow("Scrollable secondary tabs", items, selection, reducedMotion: true)
        ];
        for (var index = 0; index < factories.Length; index++)
        {
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            fixture.Context.SetDesign(Material3Theme.Light);
            var selected = new UiState<string?>("above");
            Material3TabItem[] items =
            [
                new("above", "모든 파일", Material3Symbol.Menu),
                new("disabled", "사용 불가", Enabled: false),
                new("leading", "최근 내려받은 활동", Material3Symbol.More, LeadingIcon: true),
                new("icon-only", "알림", Material3Symbol.Check, IconOnly: true)
            ];
            var scroll = index >= 2;
            using var page = Dux.SizedBox(factories[index](items, selected.Binding), width: scroll ? 215 : 376);
            var rightToLeft = false;
            byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 12);
                using var direction = ui.BeginFluentProvider(null, direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                page.Render(ui);
            }, input ?? Idle);
            UiAccessibilityElement Tab(string title) => tree.CaptureSnapshot().Elements.Single(
                item => item.Node.Role == UiAccessibilityRole.Tab && item.Node.Name == title);
            void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });

            var rendered = Frame();
            var first = Tab(items[0].Label);
            var disabled = Tab(items[1].Label);
            var leading = Tab(items[2].Label);
            var iconOnly = Tab(items[3].Label);
            var ink = index % 2 == 0 ? Material3Theme.LightColors.Primary : Material3Theme.LightColors.OnSurface;
            var firstInk = ColorBounds(rendered, first.Node.Bounds with { Height = 29 }, ink);
            check(first.Node.Selected == true && !disabled.Node.Enabled && iconOnly.Node.Name == items[3].Label && firstInk.Width > 0,
                $"The configured Material tabs keep stable labels, selection and the stacked icon (row {index})");
            check(scroll ? iconOnly.Node.Offscreen : first.Node.Bounds.Width == disabled.Node.Bounds.Width &&
                first.Node.Bounds.Width == leading.Node.Bounds.Width && first.Node.Bounds.Width == 94,
                $"The configured Material tabs have equal fixed widths or a clipped scrolling viewport (row {index})");

            tree.RequestAction(first.Node.Id, first.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            Frame();
            Key(UiKey.RightArrow);
            check(Tab(items[2].Label).Node.Focused && selected.Value == "above",
                $"The configured Material tabs skip disabled items without selecting on focus (row {index})");
            Key(UiKey.Enter);
            check(selected.Value == "leading" && Tab(items[2].Label).Node.Selected == true && !Tab(items[2].Label).Node.Offscreen,
                $"The configured Material tabs commit the focused key and keep it visible (row {index})");

            if (!scroll)
            {
                rightToLeft = true;
                Frame();
                var firstRtl = Tab(items[0].Label).Node;
                var lastRtl = Tab(items[3].Label).Node;
                check(firstRtl.Bounds.X > lastRtl.Bounds.X && firstRtl.Bounds.Width == first.Node.Bounds.Width &&
                    Tab(items[2].Label).Node.Selected == true,
                    $"The configured Material tabs mirror their slots without changing the selected value (row {index})");
            }
        }
    }

    private static void CheckTabRowIndicatorsAndScroll(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var selected = new UiState<string?>("A");
        Material3TabItem[] items = [new("A", "A"), new("Long", "A wider tab title"), new("C", "C")];
        byte[] Frame(UiWidget row) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            row.Render(ui);
        }, Idle);
        UiRect Bounds(string label, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            item => item.Node.Name == label && item.Node.Role == role).Node.Bounds;
        UiRect Indicator(byte[] frame, string label)
        {
            var tab = Bounds(label, UiAccessibilityRole.Tab);
            return ColorBounds(frame, new(tab.X, tab.Y + tab.Height - 3, tab.Width, 3), Material3Theme.LightColors.Primary);
        }

        using (var row = Dux.SizedBox(Material.PrimaryTabRow("Primary indicator", items, selected.Binding, reducedMotion: true), width: 360))
        {
            var shortIndicator = Indicator(Frame(row), "A");
            selected.Value = "Long";
            var longIndicator = Indicator(Frame(row), "A wider tab title");
            check(shortIndicator.Width is >= 22 and <= 24 && longIndicator.Width > shortIndicator.Width && longIndicator.Width < 120,
                $"The primary indicator grows with the selected content rather than the equal tab lanes ({shortIndicator}, {longIndicator})");
        }
        using (var row = Dux.SizedBox(Material.SecondaryTabRow("Secondary indicator", items, selected.Binding, reducedMotion: true), width: 360))
        {
            var ink = Indicator(Frame(row), "A wider tab title");
            check(ink.Width == 120 && ink.Height == 3, $"The secondary indicator spans the lane with its rectangular 3-unit stroke ({ink})");
        }

        selected.Value = "A";
        var labels = new UiState<int>(0);
        using (var row = Dux.SizedBox(Material.PrimaryScrollableTabRow("Default scroll tabs", labels.Binding, ["A", "B", "C"]), width: 300))
        {
            Frame(row);
            var group = Bounds("Default scroll tabs", UiAccessibilityRole.TabList);
            var first = Bounds("A", UiAccessibilityRole.Tab);
            check(first.X - group.X == 52 && first.Width == 90, "Scrollable Material tabs use the 52-unit edge and 90-unit minimum");
        }
        using (var row = Dux.SizedBox(Material.SecondaryScrollableTabRow("Custom scroll tabs", items, selected.Binding,
            new Material3TabRowScrollOptions(EdgePadding: 20, MinimumTabWidth: 104), reducedMotion: true), width: 244))
        {
            Frame(row);
            var group = Bounds("Custom scroll tabs", UiAccessibilityRole.TabList);
            var first = Bounds("A", UiAccessibilityRole.Tab);
            check(first.X - group.X == 20 && first.Width == 104, "Custom tab edge padding and minimum width are applied before scrolling");
            selected.Value = "Long";
            Frame(row);
            var centered = Bounds("A wider tab title", UiAccessibilityRole.Tab);
            check(MathF.Abs(centered.X + centered.Width / 2 - (group.X + group.Width / 2)) <= 1,
                "An externally selected scrollable tab is centered in its viewport");
        }
    }

    private static void CheckTabRowViewport(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var rtl = false;
        byte[] Frame(UiWidget row, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var flow = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            row.Render(ui);
        }, input ?? Idle);
        UiAccessibilityNode Node(string name) =>
            tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name).Node;
        var selected = new UiState<string?>("first");
        var wideLabel = string.Join(" ", Enumerable.Repeat("Section overview", 8));
        Material3TabItem[] wideItems = [new("first", wideLabel), new("last", "Last short tab")];
        var wideOffset = new UiState<float>(0);
        using (var row = Dux.SizedBox(Material.PrimaryScrollableTabRow("Wide tabs", wideItems, selected.Binding,
            new Material3TabRowScrollOptions { Offset = wideOffset.Binding }, reducedMotion: true), width: 200))
        {
            fixture.Context.SetDesign(Material3Theme.Light);
            Frame(row);
            var group = Node("Wide tabs");
            check(group.Bounds is { Width: 200, Height: 48 } && group.Scroll is { HorizontalContentWidth: > 600 } &&
                !tree.CaptureSnapshot().Elements.Any(item => item.Node.Name is "Previous tabs" or "Next tabs"),
                "The default scrollable Material row preserves wide intrinsic labels and has no edge menus");
            var wheel = new UiVector2(group.Bounds.X + 80, group.Bounds.Y + 15);
            var scrolled = Frame(row, Idle with { MousePosition = wheel, MouseWheelHorizontal = 1 });
            var offset = Node("Wide tabs").Scroll?.HorizontalOffset;
            var divider = Pixel(scrolled, group.Bounds.X + 1, group.Bounds.Y + group.Bounds.Height - 1);
            var dividerToken = (Material3Theme.LightColors.OutlineVariant ?? Material3Theme.LightColors.Outline).Rgba;
            check(offset == 48 && wideOffset.Value == 48 && selected.Value == "first" && divider == dividerToken,
                $"The default viewport scrolls immediately and retains its stationary bottom divider ({offset}, {divider:X8}/{dividerToken:X8})");
        }
        Material3TabItem[] shortItems = [new("first", "A")];
        foreach (var dark in new[] { false, true })
        {
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            rtl = dark;
            using var row = Dux.SizedBox(Material.SecondaryScrollableTabRow("Short tabs", shortItems, selected.Binding,
                new Material3TabRowScrollOptions(16, 90), reducedMotion: true), width: 300);
            var frame = Frame(row);
            var group = Node("Short tabs");
            var tab = Node("A").Bounds;
            var surface = Pixel(frame, group.Bounds.X + 150, group.Bounds.Y + 4);
            var divider = Pixel(frame, group.Bounds.X + 150, group.Bounds.Y + group.Bounds.Height - 1);
            var indicator = ColorBounds(frame, new(tab.X, tab.Y + tab.Height - 3, tab.Width, 3), colors.Primary);
            check(group.Scroll is null && group.Bounds.Width == 300 && tab.Width == 90 &&
                tab.X - group.Bounds.X == (dark ? 194 : 16) &&
                surface == colors.Surface.Rgba && divider == (colors.OutlineVariant ?? colors.Outline).Rgba &&
                indicator.Width == 90,
                $"A short Material scroll row fills the surface with an anchored strip, divider and full indicator (dark={dark}, group={group.Bounds}, tab={tab}, surface={surface:X8}/{colors.Surface.Rgba:X8}, divider={divider:X8}/{(colors.OutlineVariant ?? colors.Outline).Rgba:X8}, indicator={indicator})");
        }
        rtl = false;
        var animating = new UiState<bool>(false);
        var scrollOptions = new Material3TabRowScrollOptions(20, 104)
        {
            ShowEdgeActions = true,
            ShowOverlayScrollbar = true,
            IsAnimating = animating.Binding
        };
        Material3TabItem[] items = [new("first", "First"), new("middle", "Middle"), new("last", "Last")];
        selected.Value = "last";
        using (var row = Dux.SizedBox(Material.PrimaryScrollableTabRow("With desktop controls", items, selected.Binding,
            scrollOptions, "Earlier entries", "Later entries"), width: 220))
        {
            Frame(row);
            var initial = Node("With desktop controls");
            check(animating.Value && initial.Scroll is { HorizontalOffset: 0 } &&
                Node("Later entries").Role == UiAccessibilityRole.Button,
                "Initial selection animates toward the selected tab and explicit desktop edge controls remain available");
            Frame(row);
            check(Node("With desktop controls").Scroll is { HorizontalOffset: > 0 } && selected.Value == "last",
                "The first layout uses the tab row's selection scroll motion without changing its selection");
        }
    }

    private static void CheckTabRowAppearance(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var selected = new UiState<string?>("Second");
        Material3TabItem[] items = [new("First", "First"), new("Second", "Second"), new("Third", "Third")];
        UiColor surface = new(220, 202, 250), content = new(22, 73, 87), divider = new(40, 128, 62), indicator = new(193, 48, 65);
        var rtl = false;

        byte[] Frame(UiWidget row, UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var flow = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            row.Render(ui);
        }, input ?? Idle);
        UiRect Bounds(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Name == name && element.Node.Role == role).Node.Bounds;

        using (var row = Dux.SizedBox(Material.PrimaryTabRow("Styled tabs", items, selected.Binding,
            new Material3TabRowAppearance(surface, content, divider, indicator) { MatchIndicatorContent = false, IndicatorHeight = 5 },
            reducedMotion: true), width: 300))
        {
            var frame = Frame(row);
            var group = Bounds("Styled tabs", UiAccessibilityRole.TabList);
            var second = Bounds("Second", UiAccessibilityRole.Tab);
            check(Pixel(frame, group.X + 1, group.Y + 1) == surface.Rgba && ColorBounds(frame, second, content, 18).Width > 0,
                "Material tab row uses the configured shared surface and tab label color");
            check(Pixel(frame, group.X + 2, group.Y + group.Height - 1) == divider.Rgba &&
                ColorBounds(frame, second, indicator) is { Height: 5, Width: > 90 },
                "The styled indicator spans its tab above the row divider and respects the requested height");
        }
        using (var row = Dux.SizedBox(Material.SecondaryScrollableTabRow("Tab slots", items, selected.Binding,
            new Material3TabRowAppearance(ContainerColor: surface)
            {
                Divider = Material.HorizontalDivider(new Material3DividerOptions(Thickness: 4, Color: divider)),
                Indicator = Material.HorizontalDivider(new Material3DividerOptions(Thickness: 6, Color: indicator))
            }, new Material3TabRowScrollOptions(EdgePadding: 16, MinimumTabWidth: 90), reducedMotion: true), width: 244))
        {
            var frame = Frame(row);
            var group = Bounds("Tab slots", UiAccessibilityRole.TabList);
            var second = Bounds("Second", UiAccessibilityRole.Tab);
            check(Pixel(frame, group.X + 2, group.Y + group.Height - 3) == divider.Rgba &&
                ColorBounds(frame, second, indicator) is { Width: 90, Height: 6 },
                "Scrollable tab rows draw divider and indicator widgets in their measured bottom bands");
        }
        using (var row = Dux.SizedBox(Material.SecondaryTabRow("Plain tabs", items, selected.Binding,
            new Material3TabRowAppearance(surface, content, divider, indicator, ShowDivider: false, ShowIndicator: false)), width: 300))
        {
            var frame = Frame(row);
            var group = Bounds("Plain tabs", UiAccessibilityRole.TabList);
            var second = Bounds("Second", UiAccessibilityRole.Tab);
            check(Pixel(frame, group.X + 2, group.Y + group.Height - 1) == surface.Rgba &&
                Pixel(frame, second.X + second.Width / 2, second.Y + second.Height - 1) == surface.Rgba,
                "A tab row can omit both decorations without removing its selected tab");
        }
        var layout = new Material3TabIndicatorLayout();
        var layoutMeasured = false;
        var hide = false;
        layout.Calculate = request =>
        {
            var first = request.GetTabPosition(0);
            var last = request.GetTabPosition(2);
            layoutMeasured = request.TabCount == 3 && request.SelectedIndex == 1 && request.RowWidth == 300 &&
                request.ViewportWidth == 300 && first.Start == 0 && last.Start == 200 && last.End == 300 &&
                first.ContentWidth is >= 24 and <= 100 && request.DefaultBounds == new UiRect(100, request.RowHeight - 3, 100, 3);
            return hide ? null : new(first.Start + 8, 2, last.End - first.Start - 24, 7);
        };
        using (var row = Dux.SizedBox(Material.SecondaryTabRow("Custom indicator tabs", items, selected.Binding,
            new Material3TabRowAppearance(IndicatorColor: indicator) { IndicatorLayout = layout }), width: 300))
        {
            var frame = Frame(row);
            var group = Bounds("Custom indicator tabs", UiAccessibilityRole.TabList);
            check(layoutMeasured && ColorBounds(frame, group, indicator) == new UiRect(group.X + 8, group.Y + 2, 276, 7),
                "Tab indicator layout exposes every tab's geometry and paints the returned rectangle");
            rtl = true;
            frame = Frame(row);
            group = Bounds("Custom indicator tabs", UiAccessibilityRole.TabList);
            check(layoutMeasured && ColorBounds(frame, group, indicator) == new UiRect(group.X + 16, group.Y + 2, 276, 7),
                "A fixed tab indicator mirrors the custom logical bounds in RTL");
            hide = true;
            frame = Frame(row);
            check(ColorBounds(frame, group, indicator).Width == 0,
                "A custom layout can omit the indicator for the current pass");
        }
        var offset = new UiState<float>(30);
        layout.Calculate = request =>
        {
            var tab = request.GetTabPosition(request.SelectedIndex);
            layoutMeasured = request.TabCount == 3 && request.RowWidth == 302 && request.ViewportWidth == 244 &&
                tab.Start == 106 && tab.Width == 90;
            return new(tab.Start + 10, 2, 36, 7);
        };
        using (var row = Dux.SizedBox(Material.SecondaryScrollableTabRow("Custom scrolling indicator", items, selected.Binding,
            new Material3TabRowAppearance(IndicatorColor: indicator) { IndicatorLayout = layout },
            new Material3TabRowScrollOptions(16, 90) { Offset = offset.Binding }), width: 244))
        {
            var frame = Frame(row);
            var group = Bounds("Custom scrolling indicator", UiAccessibilityRole.TabList);
            check(layoutMeasured && ColorBounds(frame, group, indicator) == new UiRect(group.X + 122, group.Y + 2, 36, 7),
                "Custom indicator geometry is measured in content coordinates and translated by RTL scrolling");
        }

        rtl = false;
        selected.Value = "body";
        var interaction = new UiInteractionSource();
        UiColor active = new(149, 52, 81), inactive = new(40, 85, 136);
        Material3TabItem[] customItems =
        [
            new("body", "Body tab")
            {
                Content = Dux.SizedBox(Material.Text("Visible body"), width: 92, height: 24),
                SelectedContentColor = active,
                UnselectedContentColor = inactive
            },
            new("label", "Label tab", Material3Symbol.Check, LeadingIcon: true)
            {
                TextContent = Material.Text("Visible label"),
                SelectedContentColor = active,
                UnselectedContentColor = inactive,
                InteractionSource = interaction
            }
        ];
        var bodyWidth = 0f;
        layout.Calculate = request =>
        {
            bodyWidth = request.GetTabPosition(0).ContentWidth;
            return request.DefaultBounds;
        };
        using (var row = Dux.SizedBox(Material.PrimaryTabRow("Custom contents", customItems, selected.Binding,
            new Material3TabRowAppearance { IndicatorLayout = layout }, reducedMotion: true), width: 340))
        {
            var frame = Frame(row);
            var body = Bounds("Body tab", UiAccessibilityRole.Tab);
            var label = Bounds("Label tab", UiAccessibilityRole.Tab);
            check(bodyWidth == 60 && ColorBounds(frame, body, active, 18).Width > 0 &&
                ColorBounds(frame, label, inactive, 18).Width > 0,
                "Material tab content and leading-icon label slots use their measured width and their selection colors");
            check(!tree.CaptureSnapshot().Elements.Any(element => element.Node.Name is "Visible body" or "Visible label"),
                "Custom tab content contributes one named accessible tab");
            var point = new UiVector2(label.X + label.Width / 2, label.Y + 12);
            Frame(row, Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            check((interaction.Active & UiInteraction.Press) != 0 && selected.Value == "body",
                "Pressing a custom tab reports the interaction before selecting it");
            frame = Frame(row, Idle with { MousePosition = point, LeftMouseReleased = true });
            check(selected.Value == "label" && (interaction.Active & UiInteraction.Press) == 0 &&
                ColorBounds(frame, label, active, 18).Width > 0 && ColorBounds(frame, body, inactive, 18).Width > 0,
                "Releasing a custom tab selects it and applies the two configured tints");
        }
    }

    private static void CheckStandaloneTabs(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var selected = new UiState<bool>(false);
        var leadingSelected = new UiState<bool>(false);
        var source = new UiInteractionSource();
        var selectedInk = new UiColor(150, 55, 85);
        var inactiveInk = new UiColor(32, 101, 125);
        var iconInk = new UiColor(32, 150, 74);
        var clickCount = 0;
        var leadingClicks = 0;
        var disabledClicks = 0;
        using var view = Dux.Column(new UiFlexOptions(Spacing: 8),
            Dux.SizedBox(Material.Tab("Stacked tab", selected.Binding, () =>
            {
                clickCount++;
                if (clickCount > 1)
                    selected.Value = true;
            }, new Material3TabOptions(ReducedMotion: true, SelectedContentColor: selectedInk,
                UnselectedContentColor: inactiveInk, InteractionSource: source), Material3Symbol.Check), width: 180),
            Dux.SizedBox(Material.LeadingIconTab("Leading tab", leadingSelected.Binding, () =>
            {
                leadingClicks++;
                leadingSelected.Value = true;
            }, new Material3TabOptions(ReducedMotion: true, SelectedContentColor: selectedInk, UnselectedContentColor: inactiveInk),
                textContent: Material.Text("Visible label"), iconContent: Material.HorizontalDivider(
                    new Material3DividerOptions(Length: 18, Thickness: 4, Color: iconInk))), width: 180),
            Material.Tab("Disabled body tab", selected.Binding, () => disabledClicks++,
                new Material3TabOptions(Enabled: false), content: Material.Text("Hidden from accessibility")));
        var rtl = false;
        byte[] Frame(UiInputState? input = null) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            using var flow = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            view.Render(ui);
        }, input ?? Idle);
        UiAccessibilityElement TabNode(string label) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Name == label && element.Node.Role == UiAccessibilityRole.Tab);

        var frame = Frame();
        var stacked = TabNode("Stacked tab");
        var leading = TabNode("Leading tab");
        var disabled = TabNode("Disabled body tab");
        var rect = stacked.Node.Bounds;
        var leadingRect = leading.Node.Bounds;
        var leadingIcon = ColorBounds(frame, leadingRect, iconInk);
        var stackedInk = ColorBounds(frame, rect, inactiveInk, 15);
        check(rect.Height == 72 && leadingRect.Height == 48 && stackedInk.Height > 30,
            "Standalone stacked and leading tabs follow the reference 72 and 48 unit geometries");
        check(leadingIcon.Width == 18 && leadingIcon.X < leadingRect.X + leadingRect.Width / 2 &&
            ColorBounds(frame, leadingRect, inactiveInk, 18).Width > 0,
            "A standalone leading tab lays out its measured custom icon before its text");
        check(disabled.Node is { Enabled: false, Selected: false } &&
            tree.CaptureSnapshot().Elements.All(element => element.Node.Role != UiAccessibilityRole.TabList &&
                element.Node.Name is not ("Visible label" or "Hidden from accessibility")) &&
            tree.RequestAction(disabled.Node.Id, disabled.RuntimeId, UiAccessibilityAction.Select, wait: false) == UiAccessibilityResult.Disabled,
            "Standalone tabs publish their own names and selection without an extra tab list or child target");
        var point = new UiVector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        var hovered = Frame(Idle with { MousePosition = point });
        check(Pixel(frame, rect.X + 3, rect.Y + 3) != Pixel(hovered, rect.X + 3, rect.Y + 3) &&
            Pixel(frame, rect.X - 2, rect.Y + 3) == Pixel(hovered, rect.X - 2, rect.Y + 3) &&
            (source.Active & UiInteraction.Hover) != 0,
            "The standalone hover state changes the tab surface and keeps its state layer within the tab");
        Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        check((source.Active & UiInteraction.Press) != 0 && clickCount == 0,
            "Standalone Material tab reports pointer press and waits for release");
        Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        check(clickCount == 1 && !selected.Value && TabNode("Stacked tab").Node.Selected == false,
            "Releasing a controlled tab calls the action without overriding the caller's selection");
        tree.RequestAction(stacked.Node.Id, stacked.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Frame();
        Frame(Idle with { KeyEvents = [new(UiKey.Space, true, KeyModifiers.None)] });
        frame = Frame(Idle with { KeyEvents = [new(UiKey.Space, false, KeyModifiers.None)] });
        check(clickCount == 2 && selected.Value && TabNode("Stacked tab").Node is { Selected: true, Focused: true } &&
            ColorBounds(frame, rect, selectedInk, 18).Width > 0,
            "Keyboard activation keeps focus and publishes the caller's new selected color and state");
        var action = tree.RequestAction(leading.Node.Id, leading.RuntimeId, UiAccessibilityAction.Select, wait: false);
        rtl = true;
        frame = Frame();
        leadingRect = TabNode("Leading tab").Node.Bounds;
        check(action == UiAccessibilityResult.Success && leadingClicks == 1 && disabledClicks == 0 &&
            TabNode("Leading tab").Node.Selected == true && ColorBounds(frame, leadingRect, iconInk).X > leadingRect.X + leadingRect.Width / 2,
            "Accessibility selection activates the independent tab and mirrors the leading icon in RTL");

        using var wrapped = Dux.SizedBox(Material.Tab("First second last", selected.Binding, () => { },
            new Material3TabOptions(ReducedMotion: true, SelectedContentColor: selectedInk), Material3Symbol.Check), width: 96);
        frame = fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            wrapped.Render(ui);
        }, Idle);
        var wrappedRect = TabNode("First second last").Node.Bounds;
        var lower = wrappedRect with { Y = wrappedRect.Y + 36, Height = wrappedRect.Height - 36 };
        check(wrappedRect.Width == 96 && wrappedRect.Height > 72 && ColorBounds(frame, lower, selectedInk, 18).Height >= 38,
            "A narrow stacked tab grows for the wrapped label and paints its separate lines above the bottom edge");
    }

    private static uint Pixel(byte[] pixels, float x, float y) =>
        BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(((int)y * Width + (int)x) * 4, 4));

    private static UiRect ColorBounds(byte[] pixels, UiRect region, UiColor color, int tolerance = 0)
    {
        var left = (int)(region.X + region.Width);
        var right = -1;
        var top = (int)(region.Y + region.Height);
        var bottom = -1;
        for (var y = (int)region.Y; y < (int)(region.Y + region.Height); y++)
            for (var x = (int)region.X; x < (int)(region.X + region.Width); x++)
            {
                var pixel = BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
                if (pixel != color.Rgba && (tolerance == 0 ||
                    !Within(0) || !Within(8) || !Within(16) || !Within(24)))
                    continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);

                bool Within(int shift) => Math.Abs((byte)(pixel >> shift) - (byte)(color.Rgba >> shift)) <= tolerance;
            }
        return right < left ? default : new(left, top, right - left + 1, bottom - top + 1);
    }
}
