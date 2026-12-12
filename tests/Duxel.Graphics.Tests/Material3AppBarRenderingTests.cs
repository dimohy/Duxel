using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3AppBarRenderingTests
{
    private const int Width = 500, Height = 260;
    private static readonly UiColor Rest = new(43, 85, 114);
    private static readonly UiColor Scrolled = new(103, 56, 135);
    private static readonly UiColor NavInk = new(185, 240, 64);
    private static readonly UiColor ActionInk = new(249, 148, 52);
    private static readonly UiColor TitleInk = new(240, 207, 220);
    private static readonly UiColor SubtitleInk = new(88, 218, 219);
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        fixture.WindowInsets = new(new(18, 24, 26, 32), default);
        var options = new Material3TopAppBarOptions(ContentPadding: new(3, 5, 9, 7), ContainerColor: Rest,
            ScrolledContainerColor: Scrolled, NavigationIconColor: NavInk, TitleColor: TitleInk,
            ActionIconColor: ActionInk, SubtitleColor: SubtitleInk);
        byte[] Frame(UiWidget bar, UiInputState? input = null, bool rtl = false, UiEdgeInsets consumed = default,
            float? deltaTime = null, bool screenReader = false) =>
            fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                using var direction = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
                using var window = ui.BeginWindowInsetsConsumption(consumed);
                bar.Render(ui);
            }, input ?? Idle, deltaTime: deltaTime, screenReaderEnabled: screenReader);
        UiRect Label(string text, UiAccessibilityRole role = UiAccessibilityRole.Label) => tree.CaptureSnapshot().Elements.Single(e =>
            e.Node.Role == role && e.Node.Name == text).Node.Bounds;
        UiAccessibilityNode ScrollPane() => tree.CaptureSnapshot().Elements.Single(e =>
            e.Node.Role == UiAccessibilityRole.Pane && e.Node.Name == "Scroll view").Node;
        UiRect Pane() => ScrollPane().Bounds;
        UiAccessibilityNode Command(string name) => tree.CaptureSnapshot().Elements
            .Single(e => e.Node.Name == name &&
                e.Node.Role is UiAccessibilityRole.Button or UiAccessibilityRole.Checkbox or UiAccessibilityRole.MenuItem).Node;
        bool HasCommand(string name) => tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == name);
        void ClickCommand(UiWidget bar, string name, bool rtl = false)
        {
            var bounds = Command(name).Bounds;
            var position = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            Frame(bar, Idle with { MousePosition = position, LeftMouseDown = true, LeftMousePressed = true }, rtl);
            Frame(bar, Idle with { MousePosition = position, LeftMouseReleased = true }, rtl);
            Frame(bar, rtl: rtl);
        }
        void DragBar(UiWidget bar, int startY, int endY, bool screenReader = false)
        {
            Frame(bar, Idle with { MousePosition = new(388, startY), LeftMouseDown = true,
                LeftMousePressed = true, IsTouchContact = true }, screenReader: screenReader);
            Frame(bar, Idle with { MousePosition = new(388, endY), LeftMouseDown = true,
                IsTouchContact = true }, screenReader: screenReader);
            Frame(bar, Idle with { MousePosition = new(388, endY), LeftMouseReleased = true,
                IsTouchContact = true }, screenReader: screenReader);
            Frame(bar, screenReader: screenReader);
        }

        (string Name, int DesignHeight, bool Subtitle, Func<UiWidget, UiWidget, UiWidget> Create)[] variants =
        [
            ("TopAppBar", 64, false, (nav, act) => Material.TopAppBar(options, "Title", nav, act)),
            ("CenterAlignedTopAppBar", 64, false, (nav, act) => Material.CenterAlignedTopAppBar(options, "Title", nav, act)),
            ("MediumTopAppBar", 112, false, (nav, act) => Material.MediumTopAppBar(options, "Title", nav, act)),
            ("LargeTopAppBar", 152, false, (nav, act) => Material.LargeTopAppBar(options, "Title", nav, act)),
            ("MediumFlexibleTopAppBar", 136, true, (nav, act) => Material.MediumFlexibleTopAppBar(options, "Title", "Subtitle", nav, act)),
            ("LargeFlexibleTopAppBar", 152, true, (nav, act) => Material.LargeFlexibleTopAppBar(options, "Title", "Subtitle", nav, act)),
            ("TwoRowsTopAppBar", 168, true, (nav, act) => Material.TwoRowsTopAppBar(options, "Title",
                Dux.SizedBox(Material.Text("Extra"), height: 32), "Subtitle", nav, act))
        ];
        foreach (var (name, designHeight, subtitle, create) in variants)
        {
            using var bar = create(Material.Text("Leading"), Material.Text("Actions"));
            var frame = Frame(bar);
            var nav = Label("Leading");
            var action = Label("Actions");
            var title = Label("Title");
            var height = designHeight + 36;
            check(Pixel(frame, 1, 1) == Rest.Rgba && Pixel(frame, Width - 2, height - 1) == Rest.Rgba &&
                Pixel(frame, 1, height) != Rest.Rgba && nav.X >= 18 && nav.Y >= 29 && action.X + action.Width <= Width - 26 &&
                HasInk(frame, nav, NavInk) && HasInk(frame, action, ActionInk) && HasInk(frame, title, TitleInk) &&
                (!subtitle || HasInk(frame, Label("Subtitle"), SubtitleInk)),
                $"{name} fills the top system inset and renders its own title, action and navigation colors (height={height}; {nav}; {action}; {title})");
        }

        using (var centered = Material.CenterAlignedTopAppBar(options with { ContentPadding = new(0) }, "Title",
            Dux.SizedBox(Material.IconButton("Navigation glyph", Material3Symbol.Menu, () => { }), width: 82),
            Material.IconButton("Action glyph", Material3Symbol.Check, () => { })))
        {
            var frame = Frame(centered, rtl: true, consumed: new(6, 10, 8, 0));
            var title = Label("Title");
            var nav = Label("Navigation glyph", UiAccessibilityRole.Button);
            var action = Label("Action glyph", UiAccessibilityRole.Button);
            check(MathF.Abs(title.X + title.Width / 2 - (12 + Width - 18) / 2f) < 1 &&
                nav.X > title.X && action.X < title.X && nav.Y >= 14 &&
                HasInk(frame, nav, NavInk) && HasInk(frame, action, ActionInk),
                $"The centered app bar mirrors and colors icon buttons inside the remaining system insets ({title}; {nav}; {action})");
        }

        var titleOptions = options with { ContentPadding = new(0), WindowInsets = new(0) };
        var defaults = new Material3TopAppBarOptions(WindowInsets: new(0));
        foreach (var dark in new[] { false, true })
        {
            var palette = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            using var textBar = Material.TopAppBar(defaults, "Title role", subtitle: "Subtitle role");
            using var widgetBar = Material.TopAppBar(
                new Material3AppBarTitleContent(Material.Text("Title role"), Material.Text("Subtitle role")), defaults);
            foreach (var (bar, kind) in new[] { (textBar, "text"), (widgetBar, "widget") })
            {
                var frame = Frame(bar);
                var subtitle = Label("Subtitle role");
                check(Pixel(frame, 1, 1) == palette.Surface.Rgba &&
                    HasInk(frame, Label("Title role"), palette.OnSurface) &&
                    HasInk(frame, subtitle, palette.OnSurfaceVariant!.Value) && !HasInk(frame, subtitle, palette.OnSurface),
                    $"The {(dark ? "dark" : "light")} app bar uses OnSurface for the title and OnSurfaceVariant for the {kind} subtitle");
            }
        }

        const string longTitle = "First line\nSecond line\nThird line";
        using (var wrapped = Material.TopAppBar(titleOptions, longTitle))
        {
            var frame = Frame(wrapped);
            var text = Label(longTitle);
            check(text.Y >= 0 && text.Height > 64 && Pixel(frame, 1, 70) == Rest.Rgba &&
                Pixel(frame, 1, 100) != Rest.Rgba, $"A wrapped text title can grow the single-row app bar ({text})");
        }

        using (var bar = Material.TopAppBar(titleOptions with { TitleAlignment = Material3AppBarTitleAlignment.Center },
            "Saved document views", subtitle: "Files"))
        {
            var frame = Frame(bar);
            var title = Label("Saved document views");
            var subtitle = Label("Files");
            check(MathF.Abs(title.X + title.Width / 2 - Width / 2f) < 1 &&
                MathF.Abs(subtitle.X + subtitle.Width / 2 - Width / 2f) < 1 &&
                title.Y < subtitle.Y && HasInk(frame, subtitle, SubtitleInk),
                $"The single-row app bar displays its centered title and subtitle without icon slots ({title}; {subtitle})");
        }

        using (var bar = Material.CenterAlignedTopAppBar(titleOptions, "Documents",
            Dux.SizedBox(Material.Text("Navigation"), width: 304),
            Dux.SizedBox(Material.Text("Go"), width: 42)))
        {
            Frame(bar);
            var title = Label("Documents");
            check(title.X == 312 && title.X + title.Width <= 450,
                $"The centered app bar shifts a title away from a wide navigation slot without moving its action slot ({title})");
        }

        using (var menuBar = Material.TopAppBar(titleOptions, "Workspace",
            Material.IconButton("Workspace navigation", Material3Symbol.Menu, () => { }),
            Material.IconButton("Workspace actions", Material3Symbol.More, () => { })))
        {
            Frame(menuBar);
            var navigation = Command("Workspace navigation").Bounds;
            var title = Label("Workspace");
            var normalAction = Command("Workspace actions").Bounds;
            check(navigation.X == 4 && title.X == navigation.X + navigation.Width + 4 &&
                normalAction.X + normalAction.Width == Width - 4,
                "The top app bar applies separate four-unit padding to the navigation, title, and action slots");
        }

        using (var narrowTop = Dux.SizedBox(Material.TopAppBar(titleOptions, "Narrow workspace",
            Material.IconButton("Narrow navigation", Material3Symbol.Menu, () => { }),
            Material.IconButton("Narrow actions", Material3Symbol.More, () => { })), width: 94))
        {
            Frame(narrowTop);
            var leading = Command("Narrow navigation").Bounds;
            var trailing = Command("Narrow actions").Bounds;
            Frame(narrowTop, rtl: true);
            var mirroredLeading = Command("Narrow navigation").Bounds;
            var mirroredTrailing = Command("Narrow actions").Bounds;
            check(leading.X == 4 && leading.X + leading.Width <= trailing.X &&
                trailing.X + trailing.Width == 90 && mirroredTrailing.X == 4 &&
                mirroredTrailing.X + mirroredTrailing.Width <= mirroredLeading.X &&
                mirroredLeading.X + mirroredLeading.Width == 90,
                $"Narrow top app bar slots stay apart and mirror their visible bounds ({leading}; {trailing}; {mirroredLeading}; {mirroredTrailing})");
        }

        using (var bar = Material.TopAppBar(titleOptions, "Documents", actions: Dux.Row(new UiFlexOptions(Spacing: 6),
            Material.Text("Find"), Material.Text("Share"))))
        {
            var frame = Frame(bar);
            var title = Label("Documents");
            var first = Label("Find");
            var last = Label("Share");
            check(HasInk(frame, title, TitleInk) && title.X == 16 && first.X > title.X + title.Width &&
                MathF.Abs(last.X - first.X - first.Width - 6) < 1 && last.X + last.Width == 496,
                $"An action row keeps its intrinsic width and leaves room for the app bar title ({title}; {first}; {last})");
        }

        using (var bar = Material.MediumFlexibleTopAppBar(titleOptions with { TitleAlignment = Material3AppBarTitleAlignment.End },
            "Material destinations", "Aligned"))
        {
            Frame(bar);
            var title = Label("Material destinations");
            var subtitle = Label("Aligned");
            var right = title.X + title.Width;
            Frame(bar, rtl: true);
            var mirroredTitle = Label("Material destinations");
            var mirroredSubtitle = Label("Aligned");
            check(right == 492 && MathF.Abs(right - subtitle.X - subtitle.Width) < 1 &&
                mirroredTitle.X == 8 && mirroredSubtitle.X == 8 && title.Y >= 64 && subtitle.Y + subtitle.Height <= 136,
                $"The expanded flexible app bar aligns both text lines to the logical end ({title}; {subtitle}; {mirroredTitle}; {mirroredSubtitle})");
        }

        using (var defaultHeight = Material.MediumTopAppBar(titleOptions with
        {
            ExpandedHeight = float.NaN,
            CollapsedHeight = float.PositiveInfinity
        }, "Default height"))
        {
            var frame = Frame(defaultHeight);
            check(Pixel(frame, 1, 111) == Rest.Rgba && Pixel(frame, 1, 112) != Rest.Rgba &&
                Label("Default height").Y >= 64, "Unspecified and infinite top app bar heights use the variant's expanded and collapsed defaults");
        }

        var offsetTitle = new Material3AppBarState();
        using (var shifting = Material.ScrollableAppBars(Material.TopAppBar(titleOptions, "Shifting title",
            Material.IconButton("Shifting navigation", Material3Symbol.Menu, () => { })),
            Dux.SizedBox(Material.Text("Scrollable content"), height: 620), Material3AppBarScrollMode.EnterAlways,
            new Material3AppBarScrollOptions(TopState: offsetTitle), height: 230, motion: Material3AppBarMotion.None))
        {
            Frame(shifting);
            var titleBefore = Label("Shifting title");
            var navBefore = Command("Shifting navigation").Bounds;
            offsetTitle.HeightOffset = -12;
            Frame(shifting);
            check(Label("Shifting title").Y == titleBefore.Y - 6 && Command("Shifting navigation").Bounds.Y == navBefore.Y - 6 &&
                Pane().Y == 52, "Single-row controls remain vertically centered in the shortened bar");
            offsetTitle.HeightOffset = -20;
            Frame(shifting);
            var clippedNavigation = Command("Shifting navigation").Bounds;
            check(clippedNavigation.Y == 0 && clippedNavigation.Height == 44 && Pane().Y == 44,
                $"A partially hidden single row clips its navigation hit region to the visible bar ({clippedNavigation})");
        }

        var expandedOffset = new Material3AppBarState();
        using (var shifting = Material.ScrollableAppBars(Material.LargeTopAppBar(titleOptions, "Moving expanded title",
            Material.IconButton("Fixed compact action", Material3Symbol.Menu, () => { })),
            Dux.SizedBox(Material.Text("Scrollable content"), height: 620), Material3AppBarScrollMode.EnterAlways,
            new Material3AppBarScrollOptions(TopState: expandedOffset), height: 230, motion: Material3AppBarMotion.None))
        {
            Frame(shifting);
            var title = Label("Moving expanded title");
            var fixedAction = Command("Fixed compact action").Bounds;
            expandedOffset.HeightOffset = -12;
            Frame(shifting);
            var shiftedTitle = Label("Moving expanded title");
            check(shiftedTitle.Y == title.Y - 12 && Command("Fixed compact action").Bounds == fixedAction && Pane().Y == 140,
                $"The expanded title tracks the shortening row by its baseline while the compact controls stay fixed ({title}; {shiftedTitle})");
        }

        using (var bar = Material.ScrollableAppBars(
            Material.TwoRowsTopAppBar(titleOptions, "Material destinations", "Files", expandedSubtitle: "Expanded details"),
            Dux.SizedBox(Material.Text("Content"), height: 600), Material3AppBarScrollMode.EnterAlways, height: 230, reducedMotion: true))
        {
            Frame(bar);
            var expandedTitle = Label("Material destinations");
            var expandedSubtitle = Label("Expanded details");
            Frame(bar, Idle with { MousePosition = new(200, 190), MouseWheel = -6 });
            Frame(bar);
            var collapsedTitle = Label("Files");
            var semanticNames = tree.CaptureSnapshot().Elements.Select(e => e.Node.Name).ToArray();
            check(expandedTitle.Y >= 64 && expandedSubtitle.Y > expandedTitle.Y && collapsedTitle.Y < 64 &&
                !semanticNames.Contains("Material destinations") && !semanticNames.Contains("Expanded details"),
                $"The two-row app bar exposes only the active title and subtitle as it collapses ({expandedTitle}; {expandedSubtitle}; {collapsedTitle})");
        }

        (string Name, Func<Material3AppBarTitleContent, Material3AppBarTitleContent, UiWidget> Create)[] customTitles =
        [
            ("TopAppBar", (title, _) => Material.TopAppBar(title, titleOptions)),
            ("CenterAlignedTopAppBar", (title, _) => Material.CenterAlignedTopAppBar(title, titleOptions)),
            ("MediumTopAppBar", (title, compact) => Material.MediumTopAppBar(title, compact, titleOptions)),
            ("LargeTopAppBar", (title, compact) => Material.LargeTopAppBar(title, compact, titleOptions)),
            ("MediumFlexibleTopAppBar", (title, compact) => Material.MediumFlexibleTopAppBar(title, compact, titleOptions)),
            ("LargeFlexibleTopAppBar", (title, compact) => Material.LargeFlexibleTopAppBar(title, compact, titleOptions)),
            ("TwoRowsTopAppBar", (title, compact) => Material.TwoRowsTopAppBar(title, compact, titleOptions))
        ];
        foreach (var (name, create) in customTitles)
        {
            var smallTitle = Material.Text("Compact widget");
            using var bar = create(new(Material.Text("Custom title"), Material.Text("Custom subtitle")), new(smallTitle));
            var frame = Frame(bar, rtl: true);
            var title = Label("Custom title");
            var secondary = Label("Custom subtitle");
            check(HasInk(frame, title, TitleInk) && HasInk(frame, secondary, SubtitleInk) &&
                title.Height > secondary.Height && title.Y < secondary.Y &&
                tree.CaptureSnapshot().Elements.All(e => e.Node.Name != "Compact widget"),
                $"{name} renders custom title widgets with their own Material typography, color and accessibility");
            if (name is "TopAppBar" or "CenterAlignedTopAppBar")
                smallTitle.Dispose();
        }

        using (var taller = Material.TopAppBar(
            new Material3AppBarTitleContent(Dux.SizedBox(Material.Text("Tall title"), height: 88)), titleOptions))
        {
            var frame = Frame(taller);
            check(HasInk(frame, Label("Tall title"), TitleInk) && Pixel(frame, 1, 87) == Rest.Rgba &&
                Pixel(frame, 1, 88) != Rest.Rgba, "A single-row custom title can increase the app bar's measured height");
        }

        var expandedClicks = 0;
        var compactClicks = 0;
        using (var pageWithTitleActions = Material.ScrollableAppBars(
            Material.TwoRowsTopAppBar(new Material3AppBarTitleContent(Material.TextButton("Expanded action", () => expandedClicks++),
                Material.Text("Details")), new Material3AppBarTitleContent(Material.TextButton("Compact action", () => compactClicks++)),
                titleOptions),
            Dux.SizedBox(Material.Text("Content"), height: 720), Material3AppBarScrollMode.EnterAlways, height: 230, reducedMotion: true))
        {
            Frame(pageWithTitleActions);
            Frame(pageWithTitleActions, Idle with { MousePosition = new(210, 180), MouseWheel = -.35f });
            Frame(pageWithTitleActions);
            VerifyClick(new UiVector2(40, 30));
            var outgoingHidden = tree.CaptureSnapshot().Elements.All(e => e.Node.Name != "Compact action");
            var active = Label("Expanded action", UiAccessibilityRole.Button);
            VerifyClick(new UiVector2(active.X + active.Width / 2, active.Y + active.Height / 4));
            Frame(pageWithTitleActions, Idle with { MousePosition = new(210, 180), MouseWheel = -6 });
            Frame(pageWithTitleActions);
            var compact = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Compact action").Node;
            var expandedHidden = tree.CaptureSnapshot().Elements.All(e => e.Node.Name != "Expanded action" && e.Node.Name != "Details");
            check(outgoingHidden && expandedHidden && expandedClicks == 1 && compactClicks == 0 && compact.Focused,
                $"Only the active custom title receives pointer and accessibility input, and collapse transfers focus ({expandedClicks}; {compactClicks}; {compact.Focused})");

            void VerifyClick(UiVector2 pointer)
            {
                Frame(pageWithTitleActions, Idle with { MousePosition = pointer, LeftMouseDown = true, LeftMousePressed = true });
                Frame(pageWithTitleActions, Idle with { MousePosition = pointer, LeftMouseReleased = true });
            }
        }

        var sharedTitle = Material.Text("Shared title");
        var rejected = false;
        try
        {
            using var invalid = Material.TwoRowsTopAppBar(new Material3AppBarTitleContent(sharedTitle),
                new Material3AppBarTitleContent(sharedTitle), titleOptions);
        }
        catch (ArgumentException) { rejected = true; }
        using (var bar = Material.TopAppBar(new Material3AppBarTitleContent(sharedTitle), titleOptions))
        {
            Frame(bar);
            check(rejected && Label("Shared title").Width > 0,
                "Duplicate custom title widgets are rejected before the app bar takes ownership");
        }

        var bottomOptions = new Material3BottomAppBarOptions(ContentPadding: new(5, 0, 7, 0), ContainerColor: Rest, ContentColor: ActionInk);
        foreach (var flexible in new[] { false, true })
        {
            using var bar = flexible
                ? Material.FlexibleBottomAppBar(bottomOptions, Material.Text("Actions"), Material.Text("End"), height: 64)
                : Material.BottomAppBar(bottomOptions, Material.Text("Actions"), Material.Text("End"));
            var frame = Frame(bar, rtl: true);
            var action = Label("Actions");
            var end = Label("End");
            var height = (flexible ? 64 : 80) + 32;
            check(Pixel(frame, 1, height - 1) == Rest.Rgba && Pixel(frame, 1, height) != Rest.Rgba &&
                action.X + action.Width <= Width - 26 && action.Y < height - 32 && action.X > end.X &&
                HasInk(frame, action, ActionInk) && HasInk(frame, end, ActionInk),
                $"The {(flexible ? "flexible " : "")}bottom app bar fills the bottom inset and mirrors its colored slots ({action}; {end})");
        }

        using (var bar = Material.BottomAppBar(new Material3BottomAppBarOptions(WindowInsets: new(0)),
            Material.Text("Default actions"), Material.FloatingActionButton("Create record", () => { },
                new Material3FabOptions(Symbol: Material3Symbol.Add, Elevation: Material3FabElevation.BottomAppBar))))
        {
            foreach (var rtl in new[] { false, true })
            {
                var frame = Frame(bar, rtl: rtl);
                var actions = Label("Default actions");
                var fab = Label("Create record", UiAccessibilityRole.Button);
                check((rtl ? actions.X + actions.Width == Width - 4 && fab.X == 16 :
                    actions.X == 4 && fab.X + fab.Width == Width - 16) &&
                    fab.Y == 12 && fab.Width == 56 && fab.Height == 56 &&
                    MathF.Abs(actions.Y + actions.Height / 2 - 42) <= 1 &&
                    Pixel(frame, 1, 79) == Material3Theme.DarkColors.SurfaceContainer.Rgba &&
                    Pixel(frame, 1, 80) != Material3Theme.DarkColors.SurfaceContainer.Rgba,
                    $"The standard bottom app bar centers its actions and anchors the FAB 12 from the top and 16 from the logical end, RTL={rtl} ({actions}; {fab})");
            }
        }

        var arrangedBottom = bottomOptions with { ContentPadding = null, WindowInsets = new(0) };
        using (var bar = Material.BottomAppBar(
            [Material.IconButton("Bottom left command", Material3Symbol.Check, () => { }),
             Dux.FlexSpacer(),
             Material.IconButton("Bottom right command", Material3Symbol.More, () => { })], arrangedBottom))
        {
            var frame = Frame(bar);
            var leading = Command("Bottom left command").Bounds;
            var trailing = Command("Bottom right command").Bounds;
            Frame(bar, rtl: true);
            var mirroredLeading = Command("Bottom left command").Bounds;
            var mirroredTrailing = Command("Bottom right command").Bounds;
            check(leading.X == 4 && trailing.X + trailing.Width == Width - 4 && leading.Y == 18 && trailing.Y == 18 &&
                mirroredTrailing.X == 4 && mirroredLeading.X + mirroredLeading.Width == Width - 4 && Pixel(frame, 1, 79) == Rest.Rgba,
                $"The direct bottom bar row supports weighted children, centers its controls, and mirrors the available width ({leading}; {trailing})");
        }

        using (var bar = Material.FlexibleBottomAppBar(
            [Material.Text("First"), Material.Text("Second"), Material.Text("Third")], arrangedBottom))
        {
            Frame(bar);
            var first = Label("First");
            var second = Label("Second");
            var third = Label("Third");
            Frame(bar, rtl: true);
            var mirroredFirst = Label("First");
            var mirroredThird = Label("Third");
            check(first.X == 16 && third.X + third.Width == Width - 16 &&
                MathF.Abs((second.X - first.X - first.Width) - (third.X - second.X - second.Width)) < 1 &&
                mirroredFirst.X + mirroredFirst.Width == Width - 16 && mirroredThird.X == 16,
                $"The flexible bottom app bar distributes its direct children with equal gaps and 16 DIP padding ({first}; {second}; {third})");
        }

        using (var bar = Material.FlexibleBottomAppBar([Material.Text("First"), Material.Text("Second"), Material.Text("Third")],
            arrangedBottom with { HorizontalArrangement = UiMainAxisAlignment.Center, Spacing = 32 }, height: 40))
        {
            var frame = Frame(bar);
            var first = Label("First");
            var second = Label("Second");
            var third = Label("Third");
            check(Pixel(frame, 1, 39) == Rest.Rgba && Pixel(frame, 1, 40) != Rest.Rgba &&
                MathF.Abs((first.X + third.X + third.Width) / 2 - Width / 2f) < 1 &&
                MathF.Abs(second.X - first.X - first.Width - 32) < 1 &&
                MathF.Abs(third.X - second.X - second.Width - 32) < 1,
                $"The flexible bottom app bar accepts the centered fixed spacing and a positive custom height ({first}; {second}; {third})");
        }

        using (var narrow = Dux.SizedBox(Material.FlexibleBottomAppBar(
            [Dux.SizedBox(Material.Text("First"), width: 110), Dux.SizedBox(Material.Text("Second"), width: 110)],
            arrangedBottom), width: 138))
        {
            var frame = Frame(narrow);
            check(HasInk(frame, Label("First"), ActionInk) && Pixel(frame, 137, 10) == Rest.Rgba &&
                Pixel(frame, 138, 10) != Rest.Rgba, "A narrow flexible bottom app bar clips overflowing actions to its surface");
        }

        foreach (var (design, colors, name) in new[]
        {
            (Material3Theme.Light, Material3Theme.LightColors, "light"),
            (Material3Theme.Dark, Material3Theme.DarkColors, "dark"),
            (Material3Theme.ExpressiveLight, Material3Theme.ExpressiveLightColors, "expressive light"),
            (Material3Theme.ExpressiveDark, Material3Theme.DarkColors, "expressive dark")
        })
        {
            fixture.Context.SetDesign(design);
            var themedBottomOptions = new Material3BottomAppBarOptions(WindowInsets: new(0));
            using var standard = Material.BottomAppBar([Material.Text("Surface text")], themedBottomOptions);
            using var flexible = Material.FlexibleBottomAppBar([Material.Text("Surface text")], themedBottomOptions, height: float.PositiveInfinity);
            var standardFrame = Frame(standard);
            var standardLabel = Label("Surface text");
            var flexibleFrame = Frame(flexible);
            var flexibleLabel = Label("Surface text");
            check(Pixel(standardFrame, 1, 79) == colors.SurfaceContainer.Rgba &&
                Pixel(standardFrame, 1, 80) != colors.SurfaceContainer.Rgba &&
                Pixel(flexibleFrame, 1, 63) == colors.SurfaceContainer.Rgba &&
                Pixel(flexibleFrame, 1, 64) != colors.SurfaceContainer.Rgba &&
                HasInk(standardFrame, standardLabel, colors.OnSurface) && HasInk(flexibleFrame, flexibleLabel, colors.OnSurface),
                $"Standard and flexible bottom app bars use their token heights and surface colors in {name}");

            var elevated = themedBottomOptions with { ContainerColor = colors.Surface, TonalElevation = 3 };
            using var tonal = Material.BottomAppBar([Material.Text("Elevated text")], elevated);
            var tonalFrame = Frame(tonal);
            var tint = Material3Theme.Blend(colors.Surface, colors.SurfaceTint ?? colors.Primary, (4.5f * MathF.Log(4) + 2) / 100);
            check(Pixel(tonalFrame, 1, 79) == tint.Rgba && HasInk(tonalFrame, Label("Elevated text"), colors.OnSurface),
                $"The bottom app bar applies tonal elevation to its Surface container in {name}");
        }
        fixture.Context.SetDesign(Material3Theme.Dark);

        var selection = new UiState<string>("");
        var checkedCommand = new UiState<bool>(false);
        Material3AppBarAction[] commands =
        [
            new("pin", "Pin command", Material3Symbol.Check) { Checked = checkedCommand.Binding },
            new("archive", "Archive command", Material3Symbol.Menu, Enabled: false),
            new("add", "Add command") { IconContent = Material.Icon(Material3Symbol.Add) }
        ];
        using (var responsive = Dux.SizedBox(Material.AppBarRow("Row overflow", selection.Binding, commands), width: 96))
        {
            Frame(responsive);
            check(Command("Pin command").Bounds.X == 0 && Command("Row overflow").Bounds.X == 48 &&
                !HasCommand("Archive command") && !HasCommand("Add command"),
                "An adaptive row fits a contiguous leading command and its overflow button with no extra spacing");
            ClickCommand(responsive, "Pin command");
            check(checkedCommand.Value && selection.Value == "pin" && Command("Pin command").Checked == true,
                "An inline app bar toggle updates the shared binding and accessible checked state");

            responsive.Options = responsive.Options with { Width = 48 };
            Frame(responsive);
            ClickCommand(responsive, "Row overflow");
            check(Command("Pin command").Role == UiAccessibilityRole.MenuItem &&
                Command("Archive command").Bounds.Y > Command("Pin command").Bounds.Y &&
                Command("Add command").Bounds.Y > Command("Archive command").Bounds.Y &&
                !Command("Archive command").Enabled,
                "Reducing the row to one slot exposes every command in source order with its enabled state");
            ClickCommand(responsive, "Pin command");
            check(!checkedCommand.Value && selection.Value == "pin" && !HasCommand("Pin command"),
                "Selecting the same command in overflow changes the shared toggle and dismisses the menu");

            responsive.Options = responsive.Options with { Width = 144 };
            Frame(responsive, rtl: true);
            check(!HasCommand("Row overflow") && Command("Pin command").Bounds.X == 96 &&
                Command("Archive command").Bounds.X == 48 && !Command("Archive command").Enabled &&
                Command("Add command").Bounds.X == 0,
                "Three commands fit exactly and reverse their physical placement in RTL");
            ClickCommand(responsive, "Add command", rtl: true);
            check(selection.Value == "add", "The custom inline icon retains its own command action");
        }

        using (var limited = Material.AppBarColumn("Column overflow", selection.Binding,
            [new("a", "First command", Material3Symbol.Check), new("b", "Second command", Material3Symbol.Menu),
             new("c", "Third command", Material3Symbol.Close)], maxItemCount: 2))
        {
            Frame(limited);
            check(Command("First command").Bounds.Y == 0 && Command("Column overflow").Bounds.Y == 48 &&
                !HasCommand("Second command") && !HasCommand("Third command"),
                "The column count limit reserves its last allowed slot for the overflow indicator");
        }

        var menuState = new Material3AppBarMenuState();
        var invokedInline = 0;
        var invokedInMenu = 0;
        var customInline = Material.IconButton("Inline edit", Material3Symbol.Check, () => invokedInline++);
        var customMenu = Material.TextButton("Menu edit", () =>
        {
            if (++invokedInMenu == 2)
                menuState.Dismiss();
        });
        var indicatorColor = new UiColor(71, 106, 139);
        using (var custom = Dux.SizedBox(Material.AppBarRow(
            new(State: menuState, Trigger: Material.AppBarOverflowIndicator("Styled overflow", menuState,
                new Material3IconButtonOptions { Colors = new(Container: indicatorColor) })), "Styled overflow", selection.Binding,
            [new("edit", "Edit settings") { InlineContent = customInline, MenuContent = customMenu },
             new("archive", "Archive files", Material3Symbol.Menu)]), width: 96))
        {
            Frame(custom);
            menuState.Show();
            Frame(custom);
            check(!menuState.IsShowing && HasCommand("Inline edit") && !HasCommand("Styled overflow"),
                "A controlled app bar clears an open request when all commands fit");
            custom.Options = custom.Options with { Width = 48 };
            var styled = Frame(custom);
            check(HasInk(styled, Command("Styled overflow").Bounds, indicatorColor),
                "A state-bound overflow indicator renders its supplied icon button colors");
            menuState.Show();
            Frame(custom, deltaTime: .2f);
            Frame(custom, deltaTime: .2f);
            check(menuState.IsShowing && HasCommand("Menu edit") && !HasCommand("Inline edit") &&
                Command("Menu edit").Bounds.Y < Command("Archive files").Bounds.Y,
                "Show opens the popup with the custom control ahead of the remaining standard command");
            ClickCommand(custom, "Menu edit");
            check(invokedInMenu == 1 && menuState.IsShowing,
                "An embedded menu control handles its own action and leaves the popup open");

            custom.Options = custom.Options with { Width = 96 };
            Frame(custom);
            check(!menuState.IsShowing && !HasCommand("Menu edit") && !customMenu.IsDisposed && HasCommand("Inline edit"),
                "Widening the bar closes its popup and keeps the original embedded control alive");
            ClickCommand(custom, "Inline edit");
            check(invokedInline == 1, "The arbitrary inline control handles its own action");
            custom.Options = custom.Options with { Width = 48 };
            Frame(custom);
            ClickCommand(custom, "Styled overflow");
            Frame(custom, deltaTime: .2f);
            ClickCommand(custom, "Menu edit");
            check(invokedInMenu == 2 && !menuState.IsShowing && !HasCommand("Menu edit"),
                "The retained control remains actionable after resize and can dismiss its own popup");

            menuState.Show();
            Frame(custom, deltaTime: .2f);
            Frame(custom, Idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] });
            Frame(custom);
            check(!menuState.IsShowing && !HasCommand("Menu edit"), "Escape updates the controlled menu state");
            var attachedTwice = false;
            try
            {
                using var other = Material.AppBarColumn(new(State: menuState), "Other overflow", selection.Binding,
                    [new("other", "Other command")], maxItemCount: 0);
            }
            catch (InvalidOperationException) { attachedTwice = true; }
            check(attachedTwice, "A menu state cannot be attached to two app bars at once");
        }
        check(customMenu.IsDisposed && customInline.IsDisposed, "Disposing the bar releases both custom widgets");
        using (var reattached = Material.AppBarColumn(new(State: menuState), "Reattached overflow", selection.Binding,
            [new("other", "Other command")], maxItemCount: 0))
        {
            menuState.Show();
            Frame(reattached, deltaTime: .2f);
            check(menuState.IsShowing && HasCommand("Other command"), "A released state can control a different app bar");
            menuState.Dismiss();
            Frame(reattached);
        }

        var touchExploration = new UiState<bool>(false);
        var exploredOffset = new UiState<float>(-28);
        var exploredState = new Material3AppBarState(-80, -28);
        using (var explorePage = Material.ScrollableAppBars(Material.TopAppBar(titleOptions, "Report title"),
            Dux.SizedBox(Material.Text("Report list"), height: 620), Material3AppBarScrollMode.Pinned,
            new Material3AppBarScrollOptions(BottomState: exploredState, BottomHeightOffset: exploredOffset.Binding)
            { BottomTouchExploration = touchExploration.Binding },
            height: 230, bottomBar: Material.BottomAppBar(arrangedBottom, Material.Text("Report actions")),
            hideBottomBarOnScroll: true, reducedMotion: true))
        {
            Frame(explorePage);
            check(Pane().Height == 114 && exploredState.HeightOffset == -28, "The bottom app bar starts partially hidden");
            Frame(explorePage, screenReader: true);
            var readingPane = ScrollPane();
            var readingActions = Label("Report actions");
            check(readingPane.Bounds.Height == 86 && readingActions.Y >= 150 && readingActions.Y + readingActions.Height <= 230 &&
                exploredState.HeightOffset == -28 && exploredOffset.Value == -28,
                $"An active host screen reader reveals the whole bottom app bar while preserving its height state ({readingPane.Bounds}; {readingActions})");
            Frame(explorePage, Idle with { MousePosition = new(200, 120), MouseWheel = -2 }, screenReader: true);
            Frame(explorePage, screenReader: true);
            var scrolledDuringExploration = ScrollPane().Scroll?.Offset.Y;
            check(scrolledDuringExploration > 0 && Pane().Height == 86 && exploredState.HeightOffset == -28 && exploredState.ContentOffset == 0,
                $"Scrolling during screen reader use moves the body and leaves the bottom app bar stationary ({scrolledDuringExploration}; {exploredState.ContentOffset})");

            Frame(explorePage);
            check(Pane().Height == 114 && exploredState.HeightOffset == -28,
                "When the screen reader stops, the bottom app bar resumes its prior position");
            touchExploration.Value = true;
            exploredOffset.Value = -12;
            Frame(explorePage);
            check(Pane().Height == 86 && exploredState.HeightOffset == -28 && exploredOffset.Value == -12,
                "The explicit exploration binding keeps the bar visible without overwriting a pending height command");
            touchExploration.Value = false;
            Frame(explorePage);
            check(Pane().Height == 98 && exploredState.HeightOffset == -12,
                "Disabling exploration applies the pending height command");
        }

        var topState = new Material3AppBarState(-200, -24, -6);
        var bottomState = new Material3AppBarState(-100, -20);
        var topHeightOffset = new UiState<float>(-24);
        var bottomHeightOffset = new UiState<float>(-20);
        var bodyPosition = new UiState<float>(120);
        var topCanScroll = new UiState<bool>(true);
        var bottomCanScroll = new UiState<bool>(true);
        using (var controlled = Material.ScrollableAppBars(
            Material.MediumTopAppBar(titleOptions, "Stateful title"),
            Dux.SizedBox(Material.Text("Scrollable content"), height: 700), Material3AppBarScrollMode.EnterAlways,
            new Material3AppBarScrollOptions(topState, bottomState, topHeightOffset.Binding, bottomHeightOffset.Binding,
                bodyPosition.Binding, topCanScroll.Binding, bottomCanScroll.Binding),
            height: 230, bottomBar: Material.BottomAppBar(arrangedBottom, Material.Text("Stateful bottom")),
            hideBottomBarOnScroll: true, reducedMotion: true, motion: Material3AppBarMotion.None))
        {
            var halfCollapsed = Frame(controlled);
            var initialState = ScrollPane();
            check(initialState.Bounds.Y == 88 && initialState.Bounds.Height == 82 && initialState.Scroll?.Offset.Y == 120 &&
                topState.HeightOffsetLimit == -48 && topState.CollapsedFraction == .5f && topState.OverlappedFraction == .125f &&
                bottomState.HeightOffsetLimit == -80 && bottomState.CollapsedFraction == .25f,
                $"App bar states restore both bar heights, expose measured limits, and position content ({initialState.Bounds})");
            check(Pixel(halfCollapsed, 1, 1) == new UiColor(68, 77, 121).Rgba,
                "A half-collapsed two-row top app bar interpolates its colors in Oklab at the FastOutLinearIn fraction");

            topState.HeightOffset = -600;
            bottomHeightOffset.Value = -10;
            bodyPosition.Value = 160;
            Frame(controlled);
            var updatedState = ScrollPane();
            check(topHeightOffset.Value == -48 && bottomState.HeightOffset == -10 &&
                updatedState.Bounds.Y == 64 && updatedState.Bounds.Height == 96 && updatedState.Scroll?.Offset.Y == 160,
                $"State setters and bindings update the scroll layout and write back clamped heights ({updatedState.Bounds})");

            Frame(controlled, Idle with { MousePosition = new(190, 120), MouseWheel = -1 });
            Frame(controlled);
            check(bodyPosition.Value > 160 && topState.ContentOffset < -6 && bottomState.ContentOffset < 0 &&
                bottomHeightOffset.Value < -10 && bottomHeightOffset.Value == bottomState.HeightOffset,
                "Scrolling publishes the content position, signed consumed offsets, and the hidden bottom height");

            topCanScroll.Value = bottomCanScroll.Value = false;
            var savedTop = (topState.HeightOffset, topState.ContentOffset);
            var savedBottom = (bottomState.HeightOffset, bottomState.ContentOffset);
            var savedBody = bodyPosition.Value;
            Frame(controlled, Idle with { MousePosition = new(190, 120), MouseWheel = 1 });
            Frame(controlled);
            check(bodyPosition.Value < savedBody && savedTop == (topState.HeightOffset, topState.ContentOffset) &&
                savedBottom == (bottomState.HeightOffset, bottomState.ContentOffset),
                "Disabling scroll reactions leaves both bar states fixed while the body scrolls");

            topHeightOffset.Value = bottomHeightOffset.Value = 0;
            Frame(controlled);
            savedBody = bodyPosition.Value;
            DragBar(controlled, 84, 60);
            check(topState.HeightOffset == -24 && bottomState.HeightOffset == 0 && bodyPosition.Value == savedBody,
                $"Direct top bar drag works while nested scrolling is disabled ({topState.HeightOffset}; {bodyPosition.Value})");
            DragBar(controlled, 176, 200);
            check(bottomState.HeightOffset == -24 && topState.HeightOffset == -24 && bodyPosition.Value == savedBody,
                $"Direct bottom bar drag works while nested scrolling is disabled ({bottomState.HeightOffset}; {bodyPosition.Value})");

            topHeightOffset.Value = bottomHeightOffset.Value = -24;
            Frame(controlled);
            Frame(controlled, screenReader: true);
            var exploredPane = Pane();
            DragBar(controlled, 176, 200, screenReader: true);
            check(bottomState.HeightOffset == -24 && Pane() == exploredPane && exploredPane.Height == 62,
                $"Touch exploration blocks direct bottom bar drag and presents the full bar ({bottomState.HeightOffset}; {exploredPane})");

            bodyPosition.Value = 2000;
            Frame(controlled);
            Frame(controlled);
            var finalScroll = ScrollPane().Scroll!.Value;
            check(bodyPosition.Value == finalScroll.Content.Y - finalScroll.Viewport.Y &&
                bodyPosition.Value == finalScroll.Offset.Y,
                "The content position binding receives the clamped end of the measured viewport");
        }

        using (var reversed = Material.ScrollableAppBars(Material.MediumTopAppBar(titleOptions, "Reverse bound title"),
            Dux.SizedBox(Material.Text("Reverse body"), height: 600), Material3AppBarScrollMode.Pinned,
            new Material3AppBarScrollOptions(TopState: topState, ContentPosition: bodyPosition.Binding),
            height: 240, reverseLayout: true))
        {
            bodyPosition.Value = 36;
            Frame(reversed);
            var scroll = ScrollPane().Scroll!.Value;
            check(topState.HeightOffset == 0 && bodyPosition.Value == 36 &&
                scroll.Offset.Y == scroll.Content.Y - scroll.Viewport.Y - 36,
                "A disposed viewport releases its app bar state and reversed bindings measure from the logical start");
            DragBar(reversed, 84, 60);
            check(topState.HeightOffset == 0 && bodyPosition.Value == 36,
                "A pinned top bar stays in place during a direct drag");
        }

        var scrollExternal = new UiState<bool>(true);
        var external = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.EnterAlways,
            new Material3AppBarScrollOptions(TopCanScroll: scrollExternal.Binding, BottomCanScroll: scrollExternal.Binding),
            reducedMotion: true, motion: Material3AppBarMotion.SnapOnly);
        var outsideView = new UiScrollView(Dux.SizedBox(Material.Text("Independent list"), height: 680),
            new UiScrollOptions(Height: 80) { AllowMouseContentDrag = true }) { NestedScrollConnection = external.Connection };
        var reboundBar = Material.MediumTopAppBar(titleOptions, "Reattached title");
        using (var separateBars = Dux.Column(new UiFlexOptions(),
            Material.ConnectTopAppBar(Material.MediumTopAppBar(titleOptions, "External title"), external), outsideView,
            Material.ConnectBottomAppBar(Material.FlexibleBottomAppBar(arrangedBottom, Material.Text("External actions")), external)))
        {
            Frame(separateBars);
            var before = Pane();
            var horizontalConsumed = external.Connection.OnPreScroll(UiScrollAxis.Horizontal, UiNestedScrollSource.Wheel, 60);
            Frame(separateBars, Idle with { MousePosition = new(150, 148), MouseWheel = -2 });
            Frame(separateBars);
            check(before.Y == 112 && Pane().Y == 64 && external.TopState.HeightOffset == -48 &&
                outsideView.Offset.Y == 0 && external.BottomState.HeightOffset == 0 && horizontalConsumed == 0,
                "A separately laid out top bar consumes a vertical wheel event before the independent list");

            Frame(separateBars, Idle with { MousePosition = new(150, 109), MouseWheel = -1 });
            Frame(separateBars);
            check(outsideView.Offset.Y > 0 && external.TopState.ContentOffset == -outsideView.Offset.Y &&
                external.BottomState.ContentOffset == -outsideView.Offset.Y &&
                external.BottomState.HeightOffset == -MathF.Min(64, outsideView.Offset.Y),
                "An independent scroll view publishes one content movement to the top and bottom bars");

            scrollExternal.Value = false;
            external.TopState.HeightOffset = -30;
            external.BottomState.HeightOffset = -30;
            Frame(separateBars);
            external.Connection.OnPostFling(UiScrollAxis.Vertical, 0, 0);
            Frame(separateBars);
            check(external.TopState.HeightOffset == -48 && external.BottomState.HeightOffset == 0,
                $"A nested release settles both bars even with scroll deltas disabled ({external.TopState.HeightOffset}; {external.BottomState.HeightOffset})");

            external.TopState.ContentOffset = -35;
            external.BottomState.ContentOffset = -35;
            external.Connection.OnPostFling(UiScrollAxis.Vertical, 0, 160);
            check(external.TopState.ContentOffset == -35 && external.BottomState.ContentOffset == -35,
                "A residual fling toward the end preserves both accumulated offsets");

            external.Connection.OnPostFling(UiScrollAxis.Vertical, 0, -160);
            check(external.TopState.ContentOffset == 0 && external.BottomState.ContentOffset == 0,
                $"A residual fling toward the start clears both endpoint offsets ({external.TopState.ContentOffset}; {external.BottomState.ContentOffset})");

            external.BottomState.HeightOffset = -32;
            external.BottomState.ContentOffset = -19;
            Frame(separateBars);
            external.Connection.OnPostFling(UiScrollAxis.Vertical, 0, -160);
            check(external.BottomState.ContentOffset == -19,
                "A bottom bar between its endpoints preserves its accumulated offset during a residual fling");
            Frame(separateBars);
            external.Connection.OnPostFling(UiScrollAxis.Vertical, 0, -160);
            check(external.BottomState.HeightOffset == -64 && external.BottomState.ContentOffset == 0,
                "A residual fling toward the start also clears the fully hidden bottom bar's accumulated offset");

            var rejectedAttachment = false;
            try { using var duplicate = Material.ConnectTopAppBar(reboundBar, external); }
            catch (InvalidOperationException) { rejectedAttachment = true; }
            check(rejectedAttachment, "One behavior cannot attach two top bars at the same time");
        }
        using (var reattached = Material.ConnectTopAppBar(reboundBar, external))
        {
            Frame(reattached);
            var previousOffset = external.TopState.HeightOffset;
            external.TopState.HeightOffset = 0;
            Frame(reattached);
            check(previousOffset == -48 && Label("Reattached title").Y >= 64,
                "Reattaching a released behavior preserves state and accepts an external height update");
        }

        var exitBehavior = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.ExitUntilCollapsed,
            motion: Material3AppBarMotion.None);
        using (var exitBar = Material.ConnectTopAppBar(Material.MediumTopAppBar(titleOptions, "Exit at list edge"), exitBehavior))
        {
            Frame(exitBar);
            exitBehavior.TopState.HeightOffset = -8;
            var connection = exitBehavior.Connection;
            var collapsing = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 12, 6);
            check(exitBehavior.TopState.HeightOffset == -20 && exitBehavior.TopState.ContentOffset == -12 && collapsing == 6,
                $"ExitUntilCollapsed uses child-consumed forward travel and returns only the offered remainder ({exitBehavior.TopState.HeightOffset}; {collapsing})");

            exitBehavior.TopState.HeightOffset = -20;
            var mixed = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 8, -5);
            check(exitBehavior.TopState.HeightOffset == -28 && mixed == 0,
                $"Forward movement already used by the child takes precedence over a reverse remainder ({exitBehavior.TopState.HeightOffset}; {mixed})");

            exitBehavior.TopState.HeightOffset = -8;
            var expanding = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, -10, -12);
            check(exitBehavior.TopState.HeightOffset == 0 && expanding == -8,
                "ExitUntilCollapsed expands with only the available reverse distance after the list moves");
        }

        var sharedReverse = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.EnterAlways,
            reverseLayout: true, motion: Material3AppBarMotion.None);
        using (var sharedBar = Material.ConnectTopAppBar(Material.MediumTopAppBar(titleOptions, "Shared reverse scroll"), sharedReverse))
        {
            Frame(sharedBar);
            var connection = sharedReverse.Connection;
            var collapse = connection.OnPreScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 18);
            connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 18, 0);
            check(collapse == 0 && sharedReverse.TopState.HeightOffset == -18 && sharedReverse.TopState.ContentOffset == -18,
                "The shared reverse mode moves the app bar and gives the full forward input to the list");
            var expand = connection.OnPreScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, -8);
            var remainder = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 0, -8);
            check(expand == 0 && remainder == 0 && sharedReverse.TopState.HeightOffset == -10,
                $"A shared reverse input moves the app bar once and leaves its remainder for the parent ({sharedReverse.TopState.HeightOffset}; {remainder})");
            connection.OnPreScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, -20);
            var atEnd = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 0, -20);
            check(sharedReverse.TopState.HeightOffset == 0 && atEnd == 0,
                $"A fully revealed app bar passes the remaining reverse input to its parent ({atEnd})");
        }

        var priorityListPosition = new UiState<float>(110);
        var priorityReverse = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.EnterAlways,
            new Material3AppBarScrollOptions(ContentPosition: priorityListPosition.Binding) { ShareReverseScroll = false },
            reverseLayout: true, motion: Material3AppBarMotion.None);
        using (var priorityReversePanel = Dux.Column(new UiFlexOptions(),
            Material.ConnectTopAppBar(Material.MediumTopAppBar(titleOptions, "Priority reverse scroll"), priorityReverse),
            Material.AppBarScrollView(Dux.SizedBox(Material.Text("Priority list rows"), height: 670),
                priorityReverse, height: 110)))
        {
            Frame(priorityReversePanel);
            var priorityInitialList = Pane();
            Frame(priorityReversePanel, Idle with { MousePosition = new(210, priorityInitialList.Y + 34), MouseWheel = -.25f });
            Frame(priorityReversePanel);
            check(priorityListPosition.Value == 110 && priorityReverse.TopState.HeightOffset is < 0 and > -48 &&
                priorityReverse.TopState.ContentOffset == 0,
                $"App-bar-first mode consumes the reverse list's wheel input while collapsing ({priorityListPosition.Value}; {priorityReverse.TopState.HeightOffset})");

            priorityReverse.TopState.HeightOffset = -48;
            Frame(priorityReversePanel);
            var priorityCollapsedList = Pane();
            Frame(priorityReversePanel, Idle with { MousePosition = new(210, priorityCollapsedList.Y + 34), MouseWheel = -.25f });
            Frame(priorityReversePanel);
            check(priorityListPosition.Value is > 0 and < 110 && priorityReverse.TopState.HeightOffset == -48 &&
                priorityReverse.TopState.ContentOffset < 0,
                $"The collapsed app bar gives the next wheel input to the reversed list ({priorityListPosition.Value}; {priorityReverse.TopState.ContentOffset})");

            var priorityScrolledPosition = priorityListPosition.Value;
            Frame(priorityReversePanel, Idle with { MousePosition = new(210, priorityCollapsedList.Y + 34), MouseWheel = .25f });
            Frame(priorityReversePanel);
            check(priorityListPosition.Value == priorityScrolledPosition && priorityReverse.TopState.HeightOffset is < 0 and > -48,
                "Reversed wheel movement reveals the app bar before moving the list again");

            priorityReverse.Connection.OnPostFling(UiScrollAxis.Vertical, 0, -120);
            check(priorityReverse.TopState.ContentOffset == 0,
                "App-bar-first mode resets the accumulated offset after a fling toward the upper edge");
        }

        var lateBehavior = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.Pinned, reducedMotion: true);
        using (var preScrolled = new UiScrollView(Dux.SizedBox(Material.Text("Pre-scrolled list"), height: 640), new(Height: 120))
        {
            NestedScrollConnection = lateBehavior.Connection,
            Offset = new(0, 110)
        })
        {
            Frame(preScrolled);
            using var lateBar = Material.ConnectTopAppBar(Material.TopAppBar(titleOptions, "Late app bar"), lateBehavior);
            var joined = Frame(lateBar);
            check(preScrolled.Offset.Y == 110 && lateBehavior.TopState.ContentOffset == 0 &&
                lateBehavior.TopState.OverlappedFraction == 1 && Pixel(joined, 1, 1) == Scrolled.Rgba,
                $"Attaching a bar to an already scrolled viewport picks up its overlap and surface color ({lateBehavior.TopState.OverlappedFraction})");
        }

        var customBehavior = new Material3AppBarScrollBehavior(Material3AppBarScrollMode.EnterAlways, reducedMotion: true,
            motion: Material3AppBarMotion.None);
        var nestedList = new UiScrollView(Dux.SizedBox(Material.Text("Nested custom list"), height: 660), new(Height: 100));
        var customViewport = new AppBarTestViewport(nestedList, customBehavior.Connection);
        using (var composed = Dux.Column(new UiFlexOptions(),
            Material.ConnectTopAppBar(Material.MediumTopAppBar(titleOptions, "Custom viewport bar"), customBehavior), customViewport))
        {
            Frame(composed);
            Frame(composed, Idle with { MousePosition = new(140, 160), MouseWheel = -2 });
            Frame(composed);
            check(customBehavior.TopState.HeightOffset == -48 && nestedList.Offset.Y == 0 && customViewport.Offset == 0,
                "A connection on a custom viewport sees its descendant's wheel input before the list moves");

            Frame(composed, Idle with { MousePosition = new(140, 127), LeftMouseDown = true, LeftMousePressed = true, IsTouchContact = true });
            Frame(composed, Idle with { MousePosition = new(140, 96), LeftMouseDown = true, IsTouchContact = true });
            Frame(composed, Idle with { MousePosition = new(140, 81), LeftMouseReleased = true, IsTouchContact = true });
            Frame(composed);
            check(nestedList.Offset.Y > 0 && customViewport.Offset < .001f &&
                MathF.Abs(customBehavior.TopState.ContentOffset + nestedList.Offset.Y) < .001f,
                $"The custom viewport's connection receives its nested list's touch movement exactly once ({nestedList.Offset.Y}; {customViewport.Offset}; {customBehavior.TopState.ContentOffset})");
        }

        using var live = Material.TopAppBar(options with { ContentPadding = new(0), ExpandedHeight = 72 }, "Title",
            Material.Text("Leading"));
        Frame(live);
        var initial = Label("Leading");
        fixture.WindowInsets = new(new(30, 38, 9, 16), default);
        var resized = Frame(live);
        var moved = Label("Leading");
        check(moved.X - initial.X == 12 && moved.Y - initial.Y == 14 && Pixel(resized, 1, 109) == Rest.Rgba &&
            Pixel(resized, 1, 110) != Rest.Rgba, "The same top app bar picks up changed window insets without a stale measurement");

        using var page = Material.ScrollableAppBars(
            Material.MediumTopAppBar(options with { ExpandedHeight = 128, CollapsedHeight = 68,
                WindowInsets = new(10, 18, 14, 0), ContentPadding = new(0) }, "Collapsible title"),
            Dux.SizedBox(Material.Text("Content"), height: 700), Material3AppBarScrollMode.EnterAlways, height: 230, reducedMotion: true);
        var expanded = Frame(page);
        var initialPane = Pane();
        Frame(page, Idle with { MousePosition = new(200, 190), MouseWheel = -6 });
        var collapsed = Frame(page);
        var collapsedPane = Pane();
        check(initialPane.Y == 146 && collapsedPane.Y == 86 && Pixel(expanded, 2, 8) == Rest.Rgba &&
            Pixel(collapsed, 2, 8) == Scrolled.Rgba && Label("Collapsible title").Y >= 18,
            $"A scrolled top app bar retains its top inset and custom collapsed height and uses the scrolled color ({initialPane}; {collapsedPane})");
        fixture.WriteCapturePng(Path.Combine(output, "material-app-bar-scrolled-insets.png"), collapsed);

        var singleState = new Material3AppBarState();
        using var single = Material.ScrollableAppBars(Material.TopAppBar(titleOptions, "Single row"),
            Dux.SizedBox(Material.Text("Content"), height: 700), Material3AppBarScrollMode.Pinned,
            new Material3AppBarScrollOptions(TopState: singleState), height: 230);
        var restingSingle = Frame(single);
        singleState.ContentOffset = -20;
        Frame(single);
        var moving = Frame(single, deltaTime: .05f);
        var settled = Frame(single, deltaTime: .5f);
        check(Pixel(restingSingle, 1, 1) == Rest.Rgba && Pixel(moving, 1, 1) == new UiColor(84, 70, 127).Rgba &&
            Pixel(settled, 1, 1) == Scrolled.Rgba,
            $"The overlap color uses the DefaultEffects spring and settles onto the configured color ({Pixel(moving, 1, 1):X8})");
    }

    private static uint Pixel(byte[] frame, int x, int y) =>
        BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * Width + x) * 4, 4));

    private static bool HasInk(byte[] frame, UiRect bounds, UiColor color)
    {
        for (var y = (int)bounds.Y; y < bounds.Y + bounds.Height && y < Height; y++)
            for (var x = (int)bounds.X; x < bounds.X + bounds.Width && x < Width; x++)
                if (Pixel(frame, x, y) == color.Rgba)
                    return true;
        return false;
    }

    private sealed class AppBarTestViewport(UiWidget content, IUiNestedScrollConnection connection)
        : UiMultiChildWidget([content])
    {
        private readonly UiVerticalScrollViewport _viewport = new() { Connection = connection };
        internal float Offset => _viewport.Offset;

        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(new(Width, 100));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var size = MeasureContent(new(ui));
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            using (_viewport.Begin(ui, bounds, maximum: 200))
                ui.RenderParentDataChild(content, null, bounds with { Y = bounds.Y - _viewport.Offset }, bounds);
            ui.FinishLayoutBox(origin, size);
        }

        protected override void OnDispose() => _viewport.Dispose();
    }
}
