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
        CheckTabRows(check);
        CheckDrawerItems(output, check);
        CheckDrawerItemAppearance(check);
        CheckPermanentDrawerSheet(check);
        CheckModalAndDismissibleDrawerSheets(check);
        CheckAdaptiveDestinations(output, check);
        CheckShortArrangements(output, check);
        CheckModalWideRail(output, check);
        CheckPersistentModalRail(output, check);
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
            var centered = ColorBounds(rest, b.Node.Bounds, InactiveIcon);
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
            var indicatorFits = selectionFill is { Width: >= 55 and <= 56, Height: 32 } &&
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
        using var narrow = Dux.SizedBox(Material.ShortNavigationBar("Narrow", selected.Binding, items), width: 248);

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
        check(cramped.All(row => Near(row.Width, 248f / 3) && row.Height > 64 && Near(row.Height, cramped[0].Height)),
            $"A narrow equal-weight bar wraps the long label and raises every item to the same height ({cramped[1]})");
    }

    private static void CheckModalWideRail(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var open = new UiState<bool>(true);
        var selected = new UiState<string?>("all");
        Material3NavigationItem[] items = [new("all", "모든 파일", Material3Symbol.Menu), new("recent", "최근 활동", Material3Symbol.More)];
        using var regular = Material.ModalWideNavigationRail("Modal destinations", open.Binding, selected.Binding, items,
            closeLabel: "닫기", reducedMotion: true, hideOnCollapse: true);
        using var guarded = Material.ModalWideNavigationRail("Modal destinations", open.Binding, selected.Binding, items,
            closeLabel: "닫기", dismissOnEscape: false, lightDismiss: false, reducedMotion: true, hideOnCollapse: true,
            dismissOnBack: false);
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
        fixture.WriteCapturePng(Path.Combine(output, "material-modal-wide-navigation.png"), pixels);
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

    private static void CheckPersistentModalRail(string output, Action<bool, string> check)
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
        using var screen = Dux.Column(new UiFlexOptions(Spacing: 8),
            Dux.SizedBox(Material.ModalWideNavigationRail(title, open.Binding, selected.Binding, items,
                closeLabel: "닫기", expandLabel: expand, reducedMotion: true), height: 180),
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
        fixture.WriteCapturePng(Path.Combine(output, "material-modal-rail-collapsed.png"), compact);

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
        Capture(time: .3f);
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
            var firstInk = ColorBounds(rendered, first.Node.Bounds with { Height = 29 }, Material3Theme.LightColors.Primary);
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
