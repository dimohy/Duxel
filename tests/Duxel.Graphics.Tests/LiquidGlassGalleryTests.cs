using Duxel.Core;
using Duxel.Gallery;

internal static class LiquidGlassGalleryTests
{
    internal static void Run(Action<bool, string> check, bool sharedOnly = false)
    {
        using var locale = GalleryText.Use(GalleryLanguage.English);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var clipboard = new SingleLineInsertionTests.Clipboard("");
        context.SetClipboard(clipboard);
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        float width = 1440, height = 1160, textScale = 1;
        int lenses = 0;
        void Frame(UiInputState? input = null, float deltaSeconds = .033f)
        {
            context.NewFrame(new(deltaSeconds, new(width, height), new(1, 1))
            {
                SupportsBackdropFilters = true
            }, input ?? idle, new(0, 0, width, height), UiTextSettings.Default with
            {
                Scale = textScale
            });
            context.Render(gallery);
            using var data = context.GetDrawData();
            lenses = 0;
            foreach (var list in data.DrawLists.AsSpan())
                foreach (ref readonly var command in list.Commands.AsSpan())
                    if (command.UserData is UiBackdropFilterDraw && command.CircleCutoutIndexPlusOne == 0)
                        lenses++;
        }

        void Settle(int frames = 2)
        {
            for (var i = 0; i < frames; i++)
                Frame();
        }

        UiAccessibilityNode[] Visible() => tree.CaptureSnapshot().Elements.Select(element => element.Node)
            .Where(node => !node.Offscreen && node.Bounds.Width > 0 && node.Bounds.Height > 0).ToArray();
        bool Seen(string label) => Visible().Any(node => node.Name == label);
        UiAccessibilityNode Find(string name, UiAccessibilityRole? role = null)
        {
            var nodes = Visible();
            var hits = nodes.Where(node => node.Name == name && (role is null || node.Role == role)).ToArray();
            if (hits.Length != 1)
                throw new InvalidOperationException($"Expected one visible {name} ({role}), found {hits.Length}. " +
                    string.Join(", ", (hits.Length == 0 ? nodes : hits).Select(node => $"{node.Role}:{node.Name}")));
            return hits[0];
        }

        void Click(string label, UiAccessibilityRole? role = null)
        {
            var bounds = Find(label, role).Bounds;
            var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            Frame(idle with
            {
                MousePosition = point,
                LeftMouseDown = true,
                LeftMousePressed = true
            });
            Frame(idle with
            {
                MousePosition = point,
                LeftMouseReleased = true
            });
            Settle();
        }

        void Type(string text) => Frame(idle with
        {
            CharEvents = text.Select(character => new UiCharEvent(character)).ToArray()
        });
        void Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Frame(idle with
            {
                KeyEvents = [new(key, true, modifiers)]
            });
            Frame(idle with
            {
                KeyEvents = [new(key, false, modifiers)]
            });
        }

        const string filterLabel = "Example filter";
        const string search = "Search gallery menu";
        const string glass = "Liquid Glass";
        // Include off-screen links and collapsible groups. A filter, an implicit scroll-to or
        // changing the sidebar presentation all change this snapshot.
        string[] Sidebar() => tree.CaptureSnapshot().Elements.Select(e => e.Node)
            .Where(n => n.Role == UiAccessibilityRole.Link && n.Bounds.X < GalleryNavigation.PaneWidth ||
                n.Role == UiAccessibilityRole.Button && n.Expansion is not null && n.Bounds.X < GalleryNavigation.PaneWidth)
            .Select(n => $"{n.Id}|{n.Name}|{n.Bounds}|{n.Expansion}|{n.IsCurrent}|{n.Offscreen}").ToArray();

        if (sharedOnly)
        {
            check(Widget.Themes.Select(theme => theme.Name).SequenceEqual(["Fluent 2", "Material 3", glass])
                && Widget.DefaultTheme.Name == "Fluent 2", "The Windows Gallery discovers all included packages and prefers Fluent 2");
            // A regular Gallery page inherits the shell until a local design
            // is chosen. Changing its renderer must not rebuild the example.
            gallery.SelectedPage = "위젯 배치";
            Settle(6);
            const string visual = "Visual transform (keep layout size)";
            const string reset = "Reset shared margins";
            Click(visual, UiAccessibilityRole.Checkbox);
            Click(reset, UiAccessibilityRole.Button);
            var resetHeights = new HashSet<float>();
            var checkboxId = Find(visual, UiAccessibilityRole.Checkbox).Id;
            foreach (var theme in Widget.Themes)
            {
                gallery.GalleryTheme = theme;
                Settle(6);
                var box = Find(visual, UiAccessibilityRole.Checkbox);
                resetHeights.Add(Find(reset, UiAccessibilityRole.Button).Bounds.Height);
                check(box.Id == checkboxId && box.Checked == true &&
                    Find("Shared left margin", UiAccessibilityRole.Slider).Range?.Value == 0 &&
                    gallery.WidgetTheme == theme && Filter() == "All themes" &&
                    Find("Widget theme", UiAccessibilityRole.ComboBox).Value == theme.Name,
                    $"Widget layout inherits {theme.Name} and retains the transform and margins");
                check(Visible().Any(n => n.Role == UiAccessibilityRole.Edit &&
                    n.Value?.Contains("Widget.Button(", StringComparison.Ordinal) == true &&
                    !n.Value.Contains("Fluent.Button(", StringComparison.Ordinal)),
                    $"Widget layout shows the common Button source under {theme.Name}");
                check(gallery.ThemeForPage("위젯 배치") == (theme, true) &&
                    gallery.ThemeForPage("Fluent") == (Widget.GetTheme("Fluent 2"), false) &&
                    gallery.ThemeForPage("Material 3") == (Widget.GetTheme("Material 3"), false) &&
                    gallery.ThemeForPage(GlassGallery.All[0].Page) == (Widget.GetTheme(glass), false),
                    $"{theme.Name} keeps dedicated examples on their original design");
            }
            check(resetHeights.Count == 3, "Widget layout uses three different button geometries");
            Click("Widget theme", UiAccessibilityRole.ComboBox);
            Settle(5);
            Click("Fluent 2", UiAccessibilityRole.Option);
            Settle(5);
            check(gallery.GalleryTheme.Name == glass && gallery.WidgetTheme == Widget.DefaultTheme &&
                Find(visual, UiAccessibilityRole.Checkbox).Checked == true &&
                Find("Shared left margin", UiAccessibilityRole.Slider).Range?.Value == 0 &&
                Filter() == "All themes", "Widget layout overrides the example design without changing the shell or filter");
            gallery.GalleryTheme = Widget.DefaultTheme;
            gallery.SelectedPage = SharedWidgetsPage.PageTitle;
            Settle(6);
            const string field = "Display name";
            const string notification = "Allow notifications";
            const string sound = "Play a sound";
            const string level = "Notification volume";
            string source = Find("C# example source", UiAccessibilityRole.Edit).Value ?? "";
            check(source.Contains("using Duxel.Core;") && source.Contains("Widget.TextField(") &&
                !source.Contains("Duxel.Fluent2") && !source.Contains("Duxel.Material3") && !source.Contains("Duxel.LiquidGlass"),
                "The shared example requires no theme-specific imports");
            var originalId = Find(field, UiAccessibilityRole.Edit).Id;
            Click(field, UiAccessibilityRole.Edit);
            Key(UiKey.A, KeyModifiers.Ctrl);
            Type("Seoul");
            Settle();
            check(Find(field, UiAccessibilityRole.Edit).Value == "Seoul", "Edit the shared text field");
            Click(notification, UiAccessibilityRole.Switch);
            Click(sound, UiAccessibilityRole.Checkbox);
            Click("Grid", UiAccessibilityRole.RadioButton);
            Click("Frequency", UiAccessibilityRole.ComboBox);
            Settle(6);
            Click("Once a week", UiAccessibilityRole.Option);
            Click(level, UiAccessibilityRole.Slider);
            var volume = Find(level, UiAccessibilityRole.Slider).Range?.Value;
            check(volume is > 40 and < 60, $"The level is adjustable ({volume})");
            Click("Apply", UiAccessibilityRole.Button);

            var sizes = new HashSet<float>();
            var menuBefore = Sidebar();
            var pickerBefore = Find(filterLabel, UiAccessibilityRole.ComboBox).Bounds;
            check(menuBefore.Length >= gallery.PageTitles.Count(), "The sidebar contains the full catalog");
            foreach (var themeName in new[] { "Liquid Glass", "Fluent 2", "Material 3", "Liquid Glass" })
            {
                if (gallery.WidgetTheme.Name != themeName) Click(themeName, UiAccessibilityRole.RadioButton);
                Settle(8);
                check(gallery.SelectedPage == SharedWidgetsPage.PageTitle && gallery.WidgetTheme.Name == themeName && Filter() == "All themes",
                    $"Changing to {themeName} keeps the shared page selected");
                check(menuBefore.SequenceEqual(Sidebar()) && pickerBefore == Find(filterLabel, UiAccessibilityRole.ComboBox).Bounds,
                    $"{themeName} keeps sidebar entries, order, expansion, selection, width and position");
                var edit = Find(field, UiAccessibilityRole.Edit);
                sizes.Add(edit.Bounds.Height);
                check(edit.Id == originalId && edit.Value == "Seoul",
                    $"{themeName} preserves the editor value and identity ({edit.Id} / {edit.Value})");
                check(Find(notification, UiAccessibilityRole.Switch).Checked == false &&
                    Find(sound, UiAccessibilityRole.Checkbox).Checked == false,
                    $"{themeName} preserves the switch and checkbox");
                check(Find("Grid", UiAccessibilityRole.RadioButton).Selected == true &&
                    Find("Frequency", UiAccessibilityRole.ComboBox).Value == "Once a week",
                    $"{themeName} preserves the segment and menu selection");
                check(Find(level, UiAccessibilityRole.Slider).Range?.Value == volume && Seen("Applied 1 times"),
                    $"{themeName} preserves the slider and invokes Apply exactly once");
            }
            check(sizes.Count == 3, "The shared field adopts all three control geometries");
            foreach (var chrome in Widget.Themes)
            {
                gallery.GalleryTheme = chrome;
                Settle(8);
                var navigation = Sidebar();
                var geometry = Find(filterLabel, UiAccessibilityRole.ComboBox).Bounds;
                var fieldSizes = new HashSet<float>();
                foreach (var body in Widget.Themes)
                {
                    if (gallery.WidgetTheme != body) Click(body.Name, UiAccessibilityRole.RadioButton);
                    Settle(6);
                    var edit = Find(field, UiAccessibilityRole.Edit);
                    fieldSizes.Add(edit.Bounds.Height);
                    check(gallery.WidgetTheme == body && Filter() == "All themes" && gallery.GalleryTheme == chrome &&
                        gallery.SelectedPage == SharedWidgetsPage.PageTitle && edit.Id == originalId && edit.Value == "Seoul" &&
                        Find(filterLabel, UiAccessibilityRole.ComboBox).Bounds == geometry && navigation.SequenceEqual(Sidebar()),
                        $"Independent Gallery and widget designs: {chrome.Name} / {body.Name}");
                }
                check(fieldSizes.Count == 3, $"All three designs render inside {chrome.Name} navigation");
            }
            gallery.GalleryTheme = Widget.DefaultTheme;
            Settle(6);
            Click("Reset", UiAccessibilityRole.Button);
            check(Find(field, UiAccessibilityRole.Edit).Value == "Duxel" &&
                Find("List", UiAccessibilityRole.RadioButton).Selected == true &&
                Find(notification, UiAccessibilityRole.Switch).Checked == true && Seen("Applied 0 times"),
                "Reset updates every retained control after repeated changes");
            foreach (var page in gallery.PageTitles.Where(p => p.StartsWith(SharedControlPage.Prefix, StringComparison.Ordinal)))
            {
                gallery.SelectedPage = page;
                Settle(5);
                var example = Find("C# example source", UiAccessibilityRole.Edit).Value ?? "";
                check(example.StartsWith("using Duxel.Core;", StringComparison.Ordinal) &&
                    example.Split("using ").Length == 2 && example.Contains("\nUiWidget example = ", StringComparison.Ordinal) &&
                    !example.Contains("Func<UiWidget>", StringComparison.Ordinal) && !example.Contains("GalleryText.", StringComparison.Ordinal),
                    $"{page} needs one import and no Gallery factory");
                check(gallery.ApisForPage(page).SequenceEqual([page]) &&
                    example.Contains(page, StringComparison.Ordinal) &&
                    Seen("Edit YAML") && Seen("API reference"), $"{page} is a live example with its own source, YAML and API");
                var lesson = GalleryYamlLesson.For(page, gallery.ApisForPage(page))!;
                var yaml = lesson.Read();
                check(lesson.Title == page && yaml.Contains(page[SharedControlPage.Prefix.Length..] + ":", StringComparison.Ordinal)
                    && !yaml.Contains("using:", StringComparison.Ordinal) && !yaml.Contains("Widget.", StringComparison.Ordinal)
                    && !yaml.Contains("Dux.", StringComparison.Ordinal),
                    $"{page} opens a short YAML example without imports or prefixes");
                var beforePage = Sidebar();
                if (page == "Widget.TextField")
                {
                    Click(field, UiAccessibilityRole.Edit);
                    Key(UiKey.A, KeyModifiers.Ctrl);
                    Type("Busan");
                }
                if (page == "Widget.Button") Click("Apply", UiAccessibilityRole.Button);
                if (page == "Widget.Switch") Click(notification, UiAccessibilityRole.Switch);
                if (page == "Widget.Checkbox") Click(sound, UiAccessibilityRole.Checkbox);
                if (page is "Widget.RadioGroup" or "Widget.SegmentedControl") Click("Grid", UiAccessibilityRole.RadioButton);
                if (page == "Widget.Select")
                {
                    Click("Frequency", UiAccessibilityRole.ComboBox);
                    Settle(6);
                    Click("Once a week", UiAccessibilityRole.Option);
                }
                if (page is "Widget.ProgressBar" or "Widget.Slider") Click(level, UiAccessibilityRole.Slider);
                Settle(4);
                foreach (var theme in new[] { "Fluent 2", "Material 3", glass })
                {
                    Click("Widget theme", UiAccessibilityRole.ComboBox);
                    Settle(5);
                    Click(theme, UiAccessibilityRole.Option);
                    Settle(5);
                    check(gallery.WidgetTheme.Name == theme && Filter() == "All themes",
                        $"{page} switches the example to {theme} without filtering the menu");
                    check(gallery.SelectedPage == page && beforePage.SequenceEqual(Sidebar()) && page switch
                    {
                        "Widget.TextField" => Find(field, UiAccessibilityRole.Edit).Value == "Busan",
                        "Widget.Switch" => Find(notification, UiAccessibilityRole.Switch).Checked == false,
                        "Widget.Checkbox" => Find(sound, UiAccessibilityRole.Checkbox).Checked == false,
                        "Widget.Button" => Seen("Applied 1 times"),
                        "Widget.RadioGroup" or "Widget.SegmentedControl" => Find("Grid", UiAccessibilityRole.RadioButton).Selected == true,
                        "Widget.Select" => Find("Frequency", UiAccessibilityRole.ComboBox).Value == "Once a week",
                        "Widget.ProgressBar" or "Widget.Slider" => Find(level, UiAccessibilityRole.Slider).Range?.Value is > 40 and < 60,
                        "Widget.Text" => Seen("Profile name") && Seen("Duxel"),
                        _ => false
                    }, $"{page} keeps its value and navigation under {theme}");
                    if (page == "Widget.RadioGroup")
                    {
                        check(!Find("Details", UiAccessibilityRole.RadioButton).Enabled,
                            $"Disabled radio under {theme}");
                        Click("Grid", UiAccessibilityRole.RadioButton);
                        Key(UiKey.DownArrow);
                        check(Find("List", UiAccessibilityRole.RadioButton).Selected == true,
                            $"Radio selection skips the disabled item under {theme}");
                        Key(UiKey.UpArrow);
                        check(Find("Grid", UiAccessibilityRole.RadioButton).Selected == true,
                            $"Radio selection reverses under {theme}");
                    }
                }
            }
            return;
        }

        string? Filter() => Find(filterLabel, UiAccessibilityRole.ComboBox).Value;
        void Pick(string label)
        {
            Click(filterLabel, UiAccessibilityRole.ComboBox);
            Settle(5);
            Click(label, UiAccessibilityRole.Option);
            Settle(4);
            check(Filter() == label, $"Example filter shows {label}");
        }

        Settle();
        var names = GlassGallery.All.Where(e => e.IsWidget).Select(e => e.Name)
            .Concat(DeskGallery.All.Where(e => e.IsWidget).Select(e => e.Name)).ToArray();
        check(Filter() == "All themes" && names.Length >= 33 &&
            names.Distinct(StringComparer.Ordinal).Count() == names.Length &&
            GlassGallery.All.Single(e => !e.IsWidget).Name == "SweepPage" &&
            DeskGallery.All.Single(e => !e.IsWidget).Name == "Appearance" &&
            names.All(name => GalleryApiIndex.Find("Glass." + name) is not null),
            "Unique public controls exclude appearance settings and the sweep animation");
        check(!Seen("60 Fluent 2 widgets") && !Seen("159 Material 3 widgets")
            && !Visible().Any(node => node.Name == filterLabel && node.Role == UiAccessibilityRole.Label),
            "The closed example filter does not repeat its label or present a row of counts");
        Click(filterLabel, UiAccessibilityRole.ComboBox);
        Settle(5);
        check(Visible().Count(node => node.Role == UiAccessibilityRole.Option) == 5
            && Find("All themes", UiAccessibilityRole.Option).Hint == $"{60 + 159 + names.Length} widgets across three themes"
            && Seen("Shared controls")
            && !Visible().Any(node => node.Role == UiAccessibilityRole.Option && node.Name is "macOS style" or "macOS")
            && Find("Fluent 2", UiAccessibilityRole.Option).Hint == "60 widgets"
            && Find("Material 3", UiAccessibilityRole.Option).Hint == "159 widgets"
            && Find(glass, UiAccessibilityRole.Option).Hint == $"macOS 27 · {names.Length} widgets · 1 effect",
            "Per-theme counts are available in the open list without counting the sweep as a widget");
        Key(UiKey.Escape);
        Settle(5);
        check(!Seen("Duxel Gallery") && !Seen("Duxel logo") && !Seen($"Version {GalleryNavigation.DisplayVersion}") &&
            GalleryNavigation.WindowTitle == $"Duxel Gallery {Ui.ProductVersion}" &&
            GalleryNavigation.LocalizedTitle == GalleryNavigation.WindowTitle, "The title owns the application name and version");
        foreach (int windowWidth in new[] { 1440, 1280, 1024, 800, 656 })
        {
            width = windowWidth;
            Settle(4);
            var box = Find(filterLabel, UiAccessibilityRole.ComboBox).Bounds;
            var field = Find(search, UiAccessibilityRole.SearchBox).Bounds;
            const int limit = 74;
            check(box.Width >= 135 && box.X >= field.X - 1 && box.X + box.Width <= field.X + field.Width + 1
                && box.Y + box.Height < field.Y && field.Y <= limit,
                $"The example filter and search fit at {windowWidth} px ({box}, {field})");
        }
        foreach (var scale in new[] { 1.25f, 1.5f })
        {
            textScale = scale;
            width = 1120;
            Settle(4);
            var box = Find(filterLabel, UiAccessibilityRole.ComboBox).Bounds;
            var field = Find(search, UiAccessibilityRole.SearchBox).Bounds;
            check(Math.Abs(box.X - field.X) < 1 && Math.Abs(box.Width - field.Width) < 1
                && box.Y + box.Height < field.Y && field.Y < 110,
                $"The example filter and search align without overlap at {scale:P0} text size");
            Pick(glass);
            Pick("Fluent 2");
        }
        textScale = 1;
        width = 1440;
        Settle(4);
        string[] Links() => tree.CaptureSnapshot().Elements.Select(e => e.Node)
            .Where(n => n.Role == UiAccessibilityRole.Link && n.Bounds.X < GalleryNavigation.PaneWidth)
            .Select(n => n.Id.ToString()).Order().ToArray();
        gallery.WidgetTheme = Widget.GetTheme("Material 3");
        foreach (var shell in Widget.Themes)
        {
            gallery.GalleryTheme = shell;
            Settle(6);
            Pick("All themes");
            var all = Links();
            var sets = new List<string>();
            foreach (var (filter, landing) in new[]
            {
                ("Shared controls", SharedWidgetsPage.PageTitle), ("Fluent 2", "Fluent"),
                ("Material 3", "Material 3"), (glass, GlassGallery.All[0].Page)
            })
            {
                Pick(filter);
                var links = Links();
                sets.AddRange(links);
                check(links.Length > 0 && links.Length < all.Length && gallery.SelectedPage == landing &&
                    gallery.WidgetTheme.Name == "Material 3" && gallery.GalleryTheme == shell,
                    $"{shell.Name} filters to {filter} with its own page and retains both themes");
            }
            check(sets.Order().SequenceEqual(all), $"{shell.Name} partitions the entire navigation without duplicates");
            var current = gallery.SelectedPage;
            Pick("All themes");
            check(Links().SequenceEqual(all) && gallery.SelectedPage == current, "Restoring all themes keeps the chosen example");
            Pick("Fluent 2");
        }
        gallery.GalleryTheme = Widget.DefaultTheme;
        gallery.WidgetTheme = Widget.DefaultTheme;
        Settle(6);
        Pick(glass);
        foreach (var entry in DeskGallery.All.Where(e => e.IsWidget))
        {
            gallery.SelectedPage = entry.Page;
            Settle(4);
            string snippet = Find("C# example source", UiAccessibilityRole.Edit).Value ?? "";
            check(snippet.Contains("UiWidget example = ", StringComparison.Ordinal)
                && snippet.Contains("Glass." + entry.Name, StringComparison.Ordinal)
                && !snippet.Contains("Func<UiWidget>", StringComparison.Ordinal)
                && !snippet.Contains("GalleryText.", StringComparison.Ordinal),
                $"The desktop {entry.Name} sample shows a directly usable declaration");
        }
        gallery.SelectedPage = "macOS / Appearance";
        Settle(5);
        check(gallery.SelectedPage == "macOS / Appearance" && Seen("Appearance settings"),
            "The same menu opens the macOS appearance page");
        foreach (var name in new[] { "Button", "Switch", "Checkbox" })
        {
            check(gallery.NavigationLabelForPage(GlassGallery.Prefix + name) == name &&
                gallery.PageTitles.Count(p => p == GlassGallery.Prefix + name || p == DeskGallery.Prefix + name) == 1,
                $"A single Liquid Glass page covers {name} and its variants");
        }
        Click(search, UiAccessibilityRole.SearchBox);
        Type("Glass.DateReel");
        Settle();
        check(Seen("DateReel · Liquid Glass"), "Qualified API search finds the date reel within Liquid Glass");
        Key(UiKey.Enter);
        Settle(6);
        check(gallery.SelectedPage == "Liquid Glass / DateReel" &&
            Visible().Any(node => node.IsCurrent && node.Name == "DateReel") &&
            string.IsNullOrEmpty(Find(search, UiAccessibilityRole.SearchBox).Value),
            "Enter opens the first result, expands the category and reveals the matching row");
        Click(search, UiAccessibilityRole.SearchBox);
        Type("Material.Button");
        Settle();
        check(!Seen("Button · Material 3"), "Liquid Glass excludes Material results");
        foreach (var name in new[] { "Shared controls", "Material 3", "Fluent 2", "All themes", glass })
        {
            Pick(name);
            bool includes = name is "Material 3" or "All themes";
            check(Find(search, UiAccessibilityRole.SearchBox).Value == "Material.Button" &&
                Seen("Button · Material 3") == includes && gallery.WidgetTheme == Widget.DefaultTheme,
                $"{name} preserves the query and refreshes the result set");
        }
        Click(search, UiAccessibilityRole.SearchBox);
        Key(UiKey.Escape);
        Settle(6);
        gallery.SelectedPage = "Liquid Glass / DateReel";
        Settle(6);
        Pick("All themes");
        check(gallery.SelectedPage == "Liquid Glass / DateReel" && Visible().Any(n => n.IsCurrent && n.Name == "DateReel"),
            "Restoring all examples reveals the current destination");
        Pick("Fluent 2");

        int count = 0;
        foreach (var (name, tabs) in new (string Name, string[] Captions)[]
        {
            ("Button", ["Play", "Size and tint", "Tinted", "Link", "Scrim", "Corners", "Pull", "Custom content"]),
            ("ActionButton", ["Deploy", "Reset and retry"]),
            ("SlideToConfirm", ["Alarm", "Compact", "Pull to send"]),
            ("ButtonGroup", ["Toolbar", "Split button", "Vertical", "Keyboard"]),
            ("Tabs", ["Distance", "Tools", "Icons", "No lens"]),
            ("Badge", ["New", "App tiles", "Palette", "Product", "Dock", "Tint and speed", "Inline badge"]),
            ("Card", ["Weather and calendar", "Home screen", "Frost"]),
            ("Accordion", ["Pills", "Tiles", "Multiple"]),
            ("RangeSlider", ["Brightness", "Colors", "Lens comparison"]),
            ("Switch", ["Notifications", "Colors", "Sizes"]),
            ("Checkbox", ["Remember this device", "Colors", "Sizes"]),
            ("Select", ["Delivery", "Controlled"]),
            ("Input", ["Email", "Clear", "Number"]),
            ("Search", ["Search", "Suggestions"]),
            ("DateReel", ["Send at", "Weekdays", "24-hour clock"]),
            ("DropdownMenu", ["Options", "Stretch", "Toolbar", "Keep open"]),
            ("Menu", ["Submenus", "Placement", "View", "Toolbar", "Nested"]),
            ("Popover", ["Remind me", "Modal"]),
            ("Dialog", ["Form", "Stack", "Alert", "Inline", "Confirm"]),
            ("Toaster", ["Notify", "Types", "Message", "Update"]),
            ("SweepPage", ["Payment", "Direction and color", "Band"]),
        })
        {
            var page = GlassGallery.Prefix + name;
            gallery.SelectedPage = page;
            Settle(3);
            var label = name;
            check(Filter() == glass && gallery.WidgetTheme == Widget.DefaultTheme && gallery.SelectedNavigationLabel == label &&
                gallery.NavigationLabelForPage(page) == label && gallery.SourceCountForPage(page) == tabs.Length &&
                gallery.ApisForPage(page).Contains("Glass." + name) && Seen("Edit YAML") && Seen("API reference"),
                $"{name} has a deep link, source, YAML and API without changing the global selection");
            string? previous = null;
            foreach (var caption in tabs)
            {
                if (caption != tabs[0])
                    Click(caption, UiAccessibilityRole.Tab);
                string? source = Find("C# example source", UiAccessibilityRole.Edit).Value;
                check(!string.IsNullOrEmpty(source) && source.Contains("Glass." + name, StringComparison.Ordinal)
                    && !System.Text.RegularExpressions.Regex.IsMatch(source, @"\b(?:Fluent|Material)\.")
                    && !source.Contains("GalleryText.", StringComparison.Ordinal)
                    && !source.Contains("UiFluent", StringComparison.Ordinal)
                    && source != previous && (tabs.Length == 1 || Find(caption, UiAccessibilityRole.Tab).Selected == true),
                    $"{name} / {caption} displays its own implementation");
                if (name == "Card" && caption == "Frost")
                {
                    foreach (var mode in new[] { "Edge", "Lens", "Reverse", "Radial" })
                    {
                        Click(mode, UiAccessibilityRole.RadioButton);
                        check(Find(mode, UiAccessibilityRole.RadioButton).Selected == true &&
                            Find("Clear glass", UiAccessibilityRole.Card).Bounds.Width > 0 &&
                            Find("Frosted", UiAccessibilityRole.Card).Bounds.Width > 0 && lenses >= 2 &&
                            Find("C# example source", UiAccessibilityRole.Edit).Value == source,
                            $"Switching to {mode} keeps both lenses and the same sample active");
                    }
                }
                previous = source;
                count++;
            }
            if (name == "Button")
            {
                Click("Size and tint", UiAccessibilityRole.Tab);
                check(lenses > 0, "The Gallery submits glass filters without an incompatible mask");
                Click("API reference", UiAccessibilityRole.Button);
                check(Seen("Glass.Button") && Seen("Back to example"), "The reference resolves the correct Button overloads");
                Click("Back to example", UiAccessibilityRole.Button);
                check(Find("Size and tint", UiAccessibilityRole.Tab).Selected == true, "Back preserves the example tab");
            }
        }
        check(count == 76, "Covered 36 live examples, 19 additional source examples and 21 Duxel examples");

        width = 390;
        height = 844;
        gallery.SelectedPage = "Liquid Glass / Button";
        Settle(6);
        Click("Play", UiAccessibilityRole.Tab);
        Key(UiKey.End);
        Key(UiKey.Enter);
        Settle(15);
        check(Find("Custom content", UiAccessibilityRole.Tab).Selected == true,
            "End and Enter reveal and activate the last Liquid Glass example on a narrow screen");
        Key(UiKey.Home);
        Key(UiKey.Enter);
        Settle(15);
        check(Find("Play", UiAccessibilityRole.Tab).Selected == true,
            "Home restores the first example without changing keyboard focus");
        Click("Open navigation", UiAccessibilityRole.Button);
        Settle(10);
        Pick("Material 3");
        check(gallery.CompactNavigationOpen, "A narrow filter change leaves the drawer open to choose a page");
        Pick(glass);
        Click(search, UiAccessibilityRole.SearchBox);
        Type("Glass.Toaster");
        Settle();
        Click("Toaster · Liquid Glass", UiAccessibilityRole.Button);
        Settle(12);
        check(!gallery.CompactNavigationOpen && gallery.SelectedPage == "Liquid Glass / Toaster" && Seen("Notify"),
            "Choosing a result closes the drawer and exposes the requested example");
    }
}
