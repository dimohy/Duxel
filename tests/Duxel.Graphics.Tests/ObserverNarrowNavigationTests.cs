using Duxel.Core;
using Duxel.Gallery;

internal static class ObserverNarrowNavigationTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        using var screen = new ObserverScreen(ObserverServices.CreateWindows());
        ControlFontFixture.Configure(context);
        var fonts = GalleryText.ConfigureFonts(new());
        context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        context.SetTypographyFonts(fonts.Typography);
        context.SetAccessibilityTree(tree);
        UiInputState Input(UiVector2? point = null, bool down = false, bool pressed = false, bool released = false) =>
            new(point ?? new(-100, -100), down, false, pressed, released, false, false, 0, 0, [], [], default, default);
        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new(1f / 60, new(320, 900), new(1, 1)), input ?? Input(), new(0, 0, 320, 900), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement? Find(string name, UiAccessibilityRole role, string? group = null, bool currentOnly = false)
        {
            UiAccessibilityElement? result = null;
            void Visit(string? id)
            {
                while (id is not null && tree.TryGet(id, out var entry))
                {
                    if (entry.Node.Name == name && entry.Node.Role == role && (!currentOnly || entry.Node.IsCurrent == true)
                        && (group is null || (entry.Node.ParentId is { } parentId && tree.TryGet(parentId, out var parent)
                            && parent.Node.Name == group)))
                    {
                        if (result is not null)
                            throw new InvalidOperationException("Ambiguous Gallery control in compact navigation : " + name);
                        result = entry;
                    }
                    Visit(entry.FirstChild);
                    id = entry.Next;
                }
            }
            Visit(tree.Root.First);
            return result;
        }
        void Click(UiAccessibilityElement entry)
        {
            var rect = entry.Node.Bounds;
            var point = new UiVector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
            Frame(Input(point, down: true, pressed: true));
            Frame(Input(point, released: true));
        }
        void OpenNavigation()
        {
            if (screen.CompactNavigationOpen) return;
            var button = Find("탐색 메뉴 열기", UiAccessibilityRole.Button) ?? throw new InvalidOperationException("Compact navigation trigger is missing.");
            Click(button);
            context.State.AdvanceTime(.3f);
            Frame();
            check(screen.CompactNavigationOpen, "gallery compact navigation opens through its actual visible trigger");
        }
        Frame();
        check(!screen.CompactNavigationOpen && Find(screen.SelectedNavigationLabel, UiAccessibilityRole.Pane) is { } initial
            && initial.Node.LabeledBy is null && initial.Node.Bounds.Width >= 300,
            "gallery compact main content is named and uses the full available width while navigation is closed");
        OpenNavigation();
        var required = Fluent.RequiredComponentNames.ToArray().Concat(GalleryNavigation.AdditionalFluentComponents)
            .ToDictionary(static name => name, StringComparer.Ordinal);
        var missing = Fluent.MissingComponentNames.ToArray().ToHashSet(StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow;
        var added = new DateTimeOffset(2026, 12, 3, 10, 45, 26, TimeSpan.FromHours(9));
        check(!GalleryNavigation.IsNewMenu(added, added.AddTicks(-1))
            && GalleryNavigation.IsNewMenu(added, added)
            && GalleryNavigation.IsNewMenu(added, added.AddDays(7).AddTicks(-1))
            && !GalleryNavigation.IsNewMenu(added, added.AddDays(7))
            && !GalleryNavigation.IsNewMenu(null, added), "NEW badge lasts seven days from registration");
        var fluentWidgets = required.Keys.Count(name => name != "FluentProvider" && !missing.Contains(name));
        var materialWidgets = MaterialWidgetExamples.All.Count(example => example.IsWidget);
        var glassWidgets = GlassGallery.All.Count(example => example.IsWidget);
        var desktopWidgets = DeskGallery.All.Count(example => example.IsWidget);
        var effects = GlassGallery.All.Length - glassWidgets;
        var themeLabel = GalleryText.Get("Example filter");
        Click(Find(themeLabel, UiAccessibilityRole.ComboBox) ?? throw new InvalidOperationException(themeLabel));
        for (int step = 0; step < 6; step++) Frame();
        // The page's closed theme picker also publishes options named after the themes.
        // Only the filter owns the catalog counts and handles this click.
        UiAccessibilityElement? FilterOption(string name) =>
            Find(name, UiAccessibilityRole.Option, themeLabel) is { Node.Offscreen : false } item ? item : null;
        string? CountHint(string name) => FilterOption(name)?.Node.Hint;
        var visibleOptions = tree.CaptureSnapshot().Elements
            .Where(entry => entry.Node is { Role : UiAccessibilityRole.Option, Offscreen : false }).ToArray();
        check(Find(themeLabel, UiAccessibilityRole.ListBox) is { Node.Offscreen : false } list &&
            visibleOptions.Length == 5 && visibleOptions.All(item => item.Node.ParentId == list.Node.Id),
            "only the open example filter exposes visible options in compact navigation");
        check(CountHint("Fluent 2") == GalleryText.Format("{0} widgets", fluentWidgets) &&
            CountHint("Material 3") == GalleryText.Format("{0} widgets", materialWidgets) &&
            CountHint("Liquid Glass") == GalleryText.Format("macOS 27 · {0} widgets · {1} effect", glassWidgets + desktopWidgets, effects) &&
            CountHint("macOS") is null && CountHint("macOS style") is null &&
            CountHint(GalleryText.Get("All themes")) == GalleryText.Format("{0} widgets across three themes",
                fluentWidgets + materialWidgets + glassWidgets + desktopWidgets) &&
            FilterOption(GalleryText.Get("Shared controls")) is not null,
            $"compact example filter exposes all catalog counts ({fluentWidgets}, {materialWidgets}, {glassWidgets}, {desktopWidgets} and {effects} effect)");
        Click(FilterOption(GalleryText.Get("All themes")) ?? throw new InvalidOperationException(themeLabel));
        for (int step = 0; step < 6; step++) Frame();
        var navigation = tree.CaptureSnapshot().Elements;
        var fluentGroups = new[] { "Actions and navigation", "Input and selection", "Content and lists", "People",
            "Alerts and progress", "Text and graphics", "Themes and settings" }.Select(GalleryText.Get).ToHashSet(StringComparer.Ordinal);
        var componentTabs = navigation.Where(element => element.Node.Role == UiAccessibilityRole.Link && required.ContainsKey(element.Node.Name)
            && element.Node.ParentId is { } groupId && tree.TryGet(groupId, out var group) && fluentGroups.Contains(group.Node.Name)).ToArray();
        var actualNames = componentTabs.Select(element => element.Node.Name).ToHashSet(StringComparer.Ordinal);
        check(componentTabs.Length == required.Count && actualNames.SetEquals(required.Keys),
            $"gallery lists every Fluent component exactly once using its canonical name ({componentTabs.Length}/{required.Count}; missing {string.Join(", ", required.Keys.Except(actualNames))})");
        check(componentTabs.All(element =>
        {
            var component = required[element.Node.Name];
            DateTimeOffset? registered = component switch
            {
                "NavigationBar" => new(2026, 11, 20, 0, 0, 0, TimeSpan.FromHours(9)),
                "DataGrid" => new(2026, 11, 21, 0, 0, 0, TimeSpan.FromHours(9)),
                "ColorPicker" or "SwatchPicker" => new(2026, 12, 12, 14, 32, 0, TimeSpan.FromHours(9)),
                "InfoButton" or "TeachingPopover" => new(2026, 12, 12, 14, 44, 0, TimeSpan.FromHours(9)),
                _ => null
            };
            var badge = missing.Contains(component) ? GalleryText.Get("Planned")
                : GalleryNavigation.IsNewMenu(registered, now) ? GalleryText.Get("NEW") : null;
            return element.Node.Hint == badge;
        }), "gallery pending and NEW badges expose distinct status without changing component names or disabling navigation");
        string[] experiments = ["Sprite throughput", "Layers and caching", "Camera and picking", "GPU particle simulation", "Motion and easing"];
        var expectedNewBadge = GalleryNavigation.IsNewMenu(added, now) ? GalleryText.Get("NEW") : null;
        check(experiments.All(experiment => Find(GalleryText.Get(experiment), UiAccessibilityRole.Link)?.Node.Hint == expectedNewBadge
            && Find(GalleryText.Get(experiment), UiAccessibilityRole.Link) is not null),
            "each rendering experiment shows its registration badge within the NEW window");
        var curves = Find(GalleryText.Get("Bézier curves"), UiAccessibilityRole.Link);
        var curvesAdded = new DateTimeOffset(2026, 12, 12, 21, 8, 0, TimeSpan.FromHours(9));
        check(curves is not null && curves.Value.Node.Hint == (GalleryNavigation.IsNewMenu(curvesAdded, now) ? GalleryText.Get("NEW") : null),
            "the Bézier experiment has its own registration date");
        foreach (var lab in new[] { MaterialLabPage.PageTitle, PortableTexturePage.PageTitle, FontAtlasPage.PageTitle, LightGridPage.PageTitle })
        {
            var link = Find(GalleryText.Get(lab), UiAccessibilityRole.Link);
            var labAdded = lab switch
            {
                PortableTexturePage.PageTitle => new DateTimeOffset(2026, 12, 21, 9, 31, 0, TimeSpan.FromHours(9)),
                LightGridPage.PageTitle => new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(9)),
                _ => new DateTimeOffset(2026, 12, 20, 21, 14, 0, TimeSpan.FromHours(9))
            };
            check(link is not null && link.Value.Node.Hint == (GalleryNavigation.IsNewMenu(labAdded, now)
                ? GalleryText.Get("NEW") : null), lab + " has its own registration date");
        }
        var wind = Find(GalleryText.Get(WindpostPage.PageTitle), UiAccessibilityRole.Link);
        var windAdded = new DateTimeOffset(2026, 12, 13, 9, 12, 0, TimeSpan.FromHours(9));
        check(wind is not null && wind.Value.Node.Hint == (GalleryNavigation.IsNewMenu(windAdded, now) ? GalleryText.Get("NEW") : null),
            "the Windpost experiment has its own registration date");
        check(Find(GalleryText.Get("Rendering"), UiAccessibilityRole.Link) is { Node.Hint: null },
            "moving an existing destination does not reset its registration");
        foreach (var group in componentTabs.GroupBy(static element => element.Node.ParentId))
        {
            var names = group.Select(element => required[element.Node.Name]).ToArray();
            check(names.SequenceEqual(names.Order(StringComparer.Ordinal)), "gallery canonical component names are alphabetic inside their group : " + group.Key);
        }
        UiAccessibilityNode FilterPicker() => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Name == GalleryText.Get("Example filter") && element.Node.Role == UiAccessibilityRole.ComboBox).Node;
        var pickerBefore = FilterPicker().Bounds;
        check(Find("갤러리 탐색", UiAccessibilityRole.Navigation) is { } start && !start.Node.Offscreen
            && start.Node.Bounds.X < 120,
            "gallery narrow viewport exposes its grouped vertical navigation on the left");
        void Navigate(string page, string? group = null)
        {
            OpenNavigation();
            var label = screen.NavigationLabelForPage(page);
            var header = Find(label, UiAccessibilityRole.Link, group) ?? throw new InvalidOperationException("Missing page tab : " + page);
            if (!header.Node.Offscreen)
            {
                Click(header);
                check(screen.SelectedPage == page, "gallery compact visible destination selects its real page : " + page);
                OpenNavigation();
                return;
            }
            if (tree.RequestAction(header.Node.Id, header.RuntimeId, UiAccessibilityAction.ScrollIntoView, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Gallery page cannot scroll into view : " + page);
            Frame();
            Frame();
            header = Find(label, UiAccessibilityRole.Link, group)!.Value;
            if (header.Node.Offscreen)
                throw new InvalidOperationException("Gallery page remained outside the navigation viewport : " + page);
            Click(header);
            check(screen.SelectedPage == page && !screen.CompactNavigationOpen,
                "gallery compact destination selects its page and closes the modal navigation : " + page);
            OpenNavigation();
        }
        (string Page, string? Group)[] routes = [("컨테이너", null), (ImmediatePage.PageTitle, null), ("기존 API", null), ("Fluent", null),
            ("타이포그래피", GalleryText.Get("Text and graphics")), ("Material 3 / Text", GalleryText.Get("Material theme and typography")),
            ("입력·IME", null), ("Tooltip", null), ("가상 목록", null), ("렌더링", null), ("SVG", null), ("관찰 범위", null)];
        foreach (var (page, group) in routes)
        {
            Navigate(page, group);
            check(screen.SelectedPage == page && Find(screen.SelectedNavigationLabel, UiAccessibilityRole.Link, group, currentOnly: true) is not null
                && Find(screen.SelectedNavigationLabel, UiAccessibilityRole.Pane)!.Value.Node.Bounds.Height > 0,
                "gallery actual narrow sidebar navigation renders the persistent page in the same frame : " + page);
            Frame();
        }
        Navigate("개요");
        check(screen.SelectedPage == "개요" && screen.UpdateOnlyOnChange,
            "gallery sidebar navigation returns to its retained overview while preserving event-wait mode");
        foreach (var component in Fluent.MissingComponentNames.ToArray())
        {
            Navigate(component);
            check(screen.SelectedPage == component && tree.CaptureSnapshot().Elements.Any(static element => element.Node.Name == "아직 미구현됨"),
                "gallery planned component is navigable and explicitly reports no implementation : " + component);
        }
        var pickerAfter = FilterPicker();
        check(!pickerAfter.Offscreen && pickerAfter.Bounds == pickerBefore,
            "Gallery example filter stays fixed while the navigation scrolls through every planned component");
        var visibleDestination = tree.CaptureSnapshot().Elements.First(element => element.Node.Role == UiAccessibilityRole.Link
            && !element.Node.Offscreen && element.Node.Bounds.X < 120);
        check(tree.RequestAction(visibleDestination.Node.Id, visibleDestination.RuntimeId, UiAccessibilityAction.Focus, wait: false) == UiAccessibilityResult.Success,
            "gallery narrow navigation accepts focus on a visible destination");
        Frame();
        var selectedBeforeArrows = screen.SelectedPage;
        Frame(Input() with { KeyEvents = [new(UiKey.End, true, default)] });
        Frame();
        Frame();
        check(Find("측정 재사용", UiAccessibilityRole.Link) is { } final && !final.Node.Offscreen
            && context.State.FocusedId == final.Node.Id && screen.SelectedPage == selectedBeforeArrows,
            "gallery End reveals and focuses the final offscreen destination without changing its page");
        Frame(Input() with { KeyEvents = [new(UiKey.Home, true, default)] });
        Frame();
        Frame();
        check(Find(GalleryText.Get(SharedWidgetsPage.PageTitle), UiAccessibilityRole.Link) is { } first && !first.Node.Offscreen
            && context.State.FocusedId == first.Node.Id && screen.SelectedPage == selectedBeforeArrows,
            "gallery Home reveals and focuses the first offscreen destination without moving the fixed header");
    }
}
