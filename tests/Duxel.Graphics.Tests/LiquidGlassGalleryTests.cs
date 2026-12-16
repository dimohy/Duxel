using Duxel.Core;
using Duxel.Gallery;

internal static class LiquidGlassGalleryTests
{
    internal static void Run(Action<bool, string> check)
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

        const string themeLabel = "Widget theme";
        const string search = "Search gallery menu";
        const string glass = "Liquid Glass";
        string? Theme() => Find(themeLabel, UiAccessibilityRole.ComboBox).Value;
        void Pick(string label)
        {
            Click(themeLabel, UiAccessibilityRole.ComboBox);
            Settle(5);
            Click(label, UiAccessibilityRole.Option);
            Settle(4);
            check(Theme() == label, $"Theme selector shows {label}");
        }

        Settle();
        check(Theme() == "All themes" && GlassGallery.All.Length == 21 &&
            GlassGallery.All.Count(example => example.IsWidget) == 20 &&
            GlassGallery.All.Select(example => example.Name).Distinct().Count() == 21,
            "All themes are available at startup, counting the 20 widgets separately from the sweep");
        check(!Seen("60 Fluent 2 widgets") && !Seen("159 Material 3 widgets")
            && !Visible().Any(node => node.Name == themeLabel && node.Role == UiAccessibilityRole.Label),
            "The closed theme selector does not repeat its label or present a row of counts");
        Click(themeLabel, UiAccessibilityRole.ComboBox);
        Settle(5);
        check(Find("All themes", UiAccessibilityRole.Option).Hint == "239 widgets across three themes"
            && Find("Fluent 2", UiAccessibilityRole.Option).Hint == "60 widgets"
            && Find("Material 3", UiAccessibilityRole.Option).Hint == "159 widgets"
            && Find(glass, UiAccessibilityRole.Option).Hint == "20 widgets · 1 effect",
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
            var box = Find(themeLabel, UiAccessibilityRole.ComboBox).Bounds;
            var field = Find(search, UiAccessibilityRole.SearchBox).Bounds;
            const int limit = 74;
            check(box.Width >= 135 && box.X >= field.X - 1 && box.X + box.Width <= field.X + field.Width + 1
                && box.Y + box.Height < field.Y && field.Y <= limit,
                $"The theme selector and search fit at {windowWidth} px ({box}, {field})");
        }
        foreach (var scale in new[] { 1.25f, 1.5f })
        {
            textScale = scale;
            width = 1120;
            Settle(4);
            var box = Find(themeLabel, UiAccessibilityRole.ComboBox).Bounds;
            var field = Find(search, UiAccessibilityRole.SearchBox).Bounds;
            check(Math.Abs(box.X - field.X) < 1 && Math.Abs(box.Width - field.Width) < 1
                && box.Y + box.Height < field.Y && field.Y < 110,
                $"The theme selector and search align without overlap at {scale:P0} text size");
            Pick(glass);
            Pick("All themes");
        }
        textScale = 1;
        width = 1440;
        Settle(4);
        Pick(glass);
        check(gallery.SelectedPage == "Liquid Glass / Button" && Seen("Play") && !Seen("Material 3 examples"),
            "Switching to Liquid Glass opens its first example and hides other themes");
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
        check(!Visible().Any(node => node.Name.EndsWith(" · Material 3", StringComparison.Ordinal)),
            "Search results obey the current theme");
        Pick("Fluent 2");
        check(gallery.SelectedPage == "Fluent" && Find(search, UiAccessibilityRole.SearchBox).Value == "Material.Button",
            "Changing themes keeps the search term for comparisons and selects the Fluent overview");
        Pick("Material 3");
        check(gallery.SelectedPage == "Material 3" && Seen("Button · Material 3"), "Results update when switching themes");
        Click(search, UiAccessibilityRole.SearchBox);
        Key(UiKey.Escape);
        Settle();
        Pick("Shared controls");
        check(gallery.SelectedPage == "개요", "Common pages remain accessible through the selector");
        Pick("All themes");
        check(gallery.SelectedPage == "개요", "Restoring all themes keeps the current destination");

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
            check(Theme() == glass && gallery.SelectedNavigationLabel == name &&
                gallery.NavigationLabelForPage(page) == name && gallery.SourceCountForPage(page) == tabs.Length &&
                gallery.ApisForPage(page).Contains("Glass." + name) && Seen("Edit YAML") && Seen("API reference"),
                $"{name} has a deep link, matching theme, source, YAML and API");
            string? previous = null;
            foreach (var caption in tabs)
            {
                if (caption != tabs[0])
                    Click(caption, UiAccessibilityRole.Tab);
                string? source = Find("C# example source", UiAccessibilityRole.Edit).Value;
                check(!string.IsNullOrEmpty(source) && source.Contains("Glass." + name, StringComparison.Ordinal)
                    && !System.Text.RegularExpressions.Regex.IsMatch(source, @"\b(?:Fluent|Material)\.")
                    && !source.Contains("GalleryText.", StringComparison.Ordinal)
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
        Settle();
        Click("Open navigation", UiAccessibilityRole.Button);
        Settle(10);
        Pick("Shared controls");
        check(gallery.CompactNavigationOpen, "A narrow theme change leaves the drawer open to choose a page");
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
