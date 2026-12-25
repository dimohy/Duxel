using Duxel.Core;
using Duxel.Material3;
using Duxel.Svg;

namespace Duxel.Gallery;

[UiFluentIcon("navigation", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct GalleryNavigationIcon;
[UiFluentIcon("edit", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct GalleryInputIcon;
[UiFluentIcon("apps", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct GalleryContentIcon;
[UiFluentIcon("people", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct GalleryPeopleIcon;
[UiFluentIcon("alert", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct GalleryFeedbackIcon;
[UiFluentIcon("image", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct GalleryMediaIcon;
[UiFluentIcon("calendar", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct GalleryCalendarIcon;

internal enum GalleryTheme { All, Common, Fluent, Material, Glass }

internal enum GalleryDestinationKind { Overview, Fluent, Duxel, Integration, Diagnostics }

internal sealed record GalleryDestination(string Key, string Label, string Page, string Section, string Category, bool Planned,
    GalleryTheme Theme = GalleryTheme.Common);

/// <summary>Canonical component routes borrow persistent example pages; menu state never owns those pages.</summary>
internal sealed class GalleryNavigation : IDisposable
{
    internal const int InitialWindowWidth = 1440;
    internal const float PaneWidth = 360;
    internal static string DisplayVersion => Ui.ProductVersion;
    internal static string WindowTitle => $"Duxel Gallery {DisplayVersion}";
    internal static string LocalizedTitle => $"{GalleryText.Get("Duxel Gallery")} {DisplayVersion}";

    private sealed record Route(string Key, string Label, string Page, DateTimeOffset? RegisteredAt = null);
    private static readonly TimeSpan NewMenuDuration = TimeSpan.FromDays(7);
    private readonly UiSizedBox _root;
    private readonly SvgStore? _logoStore;
    private readonly UiBinding<string?> _selection;
    private readonly Dictionary<string, Route> _routes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _pageKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _apis = new(StringComparer.Ordinal);
    internal string[] ApisForPage(string page) => _apis[page];
    private readonly UiFluentNav _navigation;
    private readonly GalleryMenuSearch _search;
    private readonly UiScrollView _scroll;
    private readonly Dictionary<string, GalleryTheme> _themes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GalleryTheme> _groupThemes = new(StringComparer.Ordinal);
    private readonly Action<string> _showLanding;
    internal GalleryTheme Theme { get; private set; }
    private readonly Action<string> _openSearchResult;
    private bool _clearSearchAfterSelection;
    private readonly Dictionary<string, GalleryDestinationKind> _pageKinds = new(StringComparer.Ordinal);
    private readonly List<GalleryDestination> _destinations = [];

    internal IReadOnlyList<GalleryDestination> Destinations => _destinations;
    // These public entry points supplement the documented design-site inventory.
    internal static IReadOnlyList<string> AdditionalFluentComponents { get; } =
        [nameof(Fluent.DataGrid), nameof(Fluent.MenuBar), nameof(Fluent.ColorPicker), nameof(Fluent.SwatchPicker),
         nameof(Fluent.InfoButton), nameof(Fluent.TeachingPopover)];

    internal static bool IsNewMenu(DateTimeOffset? registeredAt, DateTimeOffset now) =>
        registeredAt is { } added && now >= added && now - added < NewMenuDuration;

    private static DateTimeOffset? FluentMenuRegisteredAt(string component) => component switch
    {
        "NavigationBar" => new(2026, 11, 20, 0, 0, 0, TimeSpan.FromHours(9)),
        "DataGrid" => new(2026, 11, 21, 0, 0, 0, TimeSpan.FromHours(9)),
        "ColorPicker" or "SwatchPicker" => new(2026, 12, 12, 14, 32, 0, TimeSpan.FromHours(9)),
        "InfoButton" or "TeachingPopover" => new(2026, 12, 12, 14, 44, 0, TimeSpan.FromHours(9)),
        _ => null
    };

    internal static DateTimeOffset MaterialMenuRegisteredAt(string component) => component switch
    {
        nameof(Material.DropdownMenuTrailingIcon)
            => new(2026, 12, 12, 8, 59, 43, TimeSpan.FromHours(9)),
        nameof(Material.TonalElevationScope)
            => new(2026, 12, 4, 7, 32, 45, TimeSpan.FromHours(9)),
        nameof(Material.ExposedDropdownMenuBox) or nameof(Material.ExposedDropdownMenu)
            or nameof(Material.DropdownMenuGroup) or nameof(Material.DropdownMenuPopup)
            => new(2026, 12, 4, 0, 16, 14, TimeSpan.FromHours(9)),
        nameof(Material.Scrim) or nameof(Material.VerticalDragHandle)
            => new(2026, 12, 4, 0, 30, 23, TimeSpan.FromHours(9)),
        nameof(Material.MultiChoiceSegmentedButtonRow) or nameof(Material.MultiChoiceSegmentedButton) or nameof(Material.BottomSheetScaffold)
            => new(2026, 12, 4, 0, 48, 43, TimeSpan.FromHours(9)),
        nameof(Material.ToggleFloatingActionButton) or nameof(Material.FloatingActionButtonMenu)
            or nameof(Material.FloatingActionButtonMenuItem) or nameof(Material.AppBarOverflowIndicator)
            => new(2026, 12, 4, 1, 3, 34, TimeSpan.FromHours(9)),
        nameof(Material.HorizontalCenteredHeroCarousel) or nameof(Material.HorizontalMultiBrowseCarousel)
            or nameof(Material.HorizontalUncontainedCarousel)
            => new(2026, 12, 4, 1, 29, 6, TimeSpan.FromHours(9)),
        nameof(Material.CarouselItem) => new(2026, 12, 5, 9, 46, 56, TimeSpan.FromHours(9)),
        nameof(Material.CarouselParallaxScrollEffect) => new(2026, 12, 5, 9, 55, 24, TimeSpan.FromHours(9)),
        "Nested carousel scroll" => new(2026, 12, 5, 10, 20, 34, TimeSpan.FromHours(9)),
        "Virtual carousel scroll" => new(2026, 12, 5, 13, 43, 54, TimeSpan.FromHours(9)),
        "Carousel in a custom viewport" => new(2026, 12, 5, 14, 2, 57, TimeSpan.FromHours(9)),
        nameof(Material.SwipeToDismissBox) or nameof(Material.PullToRefreshBox)
            => new(2026, 12, 4, 1, 47, 52, TimeSpan.FromHours(9)),
        nameof(Material.Label) or nameof(Material.ProvideTextStyle) or nameof(Material.MaterialExpressiveTheme)
            or nameof(Material.SplitButtonLayout)
            => new(2026, 12, 4, 2, 16, 36, TimeSpan.FromHours(9)),
        nameof(Material.ScrollableAppBars)
            => new(2026, 12, 4, 3, 31, 31, TimeSpan.FromHours(9)),
        nameof(Material.ScrollableFloatingToolbar)
            => new(2026, 12, 6, 7, 28, 22, TimeSpan.FromHours(9)),
        nameof(Material.TimePickerDialogTitle) or nameof(Material.TimePickerDisplayModeToggle)
            or nameof(Material.TimePickerScrollDisplayModeToggle)
            => new(2026, 12, 9, 2, 36, 0, TimeSpan.FromHours(9)),
        _ => new(2026, 12, 3, 22, 55, 0, TimeSpan.FromHours(9))
    };

    internal GalleryNavigation(IEnumerable<string> pages, string[] planned, UiBinding<string?> selection,
        IEnumerable<string> layoutComponents, Action<string>? openSearchResult = null, Action<string>? showLanding = null)
    {
        _selection = selection;
        _showLanding = showLanding ?? (key => selection.Value = key);
        _openSearchResult = openSearchResult ?? (key => _selection.Value = key);
        var registered = pages.ToArray();
        var available = registered.ToHashSet(StringComparer.Ordinal);
        if (available.Count != registered.Length)
            throw new InvalidOperationException("Gallery destinations must have unique page titles.");
        var pending = planned.ToHashSet(StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow;
        var home = UiMenuIcon.Create<HomeTabIcon, HomeTabFilledIcon>();
        var settings = UiMenuIcon.Create<SettingsTabIcon, SettingsTabFilledIcon>();
        var navigation = UiMenuIcon.Create<GalleryNavigationIcon, GalleryNavigationIcon>();
        var input = UiMenuIcon.Create<GalleryInputIcon, GalleryInputIcon>();
        var content = UiMenuIcon.Create<GalleryContentIcon, GalleryContentIcon>();
        var people = UiMenuIcon.Create<GalleryPeopleIcon, GalleryPeopleIcon>();
        var feedback = UiMenuIcon.Create<GalleryFeedbackIcon, GalleryFeedbackIcon>();
        var media = UiMenuIcon.Create<GalleryMediaIcon, GalleryMediaIcon>();
        (string Label, string Description, UiMenuIcon Icon, string[] Components)[] groups =
        [
            ("Actions and navigation", "Commands, links, and page navigation", navigation, ["Breadcrumb", "Button", "Link", "Menu", "MenuBar", "Nav", "NavigationBar", "TabList", "Toolbar"]),
            ("Input and selection", "Input, validation, selection, and value adjustment", input, ["Checkbox", "ColorPicker", "Combobox", "Dropdown", "Field", "Input", "Label", "RadioGroup", "Rating", "SearchBox", "SegmentedControl", "Select", "Slider", "SpinButton", "SwatchPicker", "Switch", "TagPicker", "Textarea", "TextField"]),
            ("Content and lists", "Content layout, lists, and hierarchies", content, ["Accordion", "Card", "CardNudge", "Carousel", "DataGrid", "Divider", "List", "Tag", "Tree"]),
            ("People", "Avatars, profiles, and badges", people, ["Avatar", "AvatarGroup", "Badge", "Persona"]),
            ("Alerts and progress", "Notices, pop-ups, help, and loading", feedback, ["ActivityIndicator", "Dialog", "Drawer", "HeadsUpDisplay", "InfoButton", "InfoLabel", "MessageBar", "Popover", "ProgressBar", "ProgressIndicator", "Shimmer", "Skeleton", "Spinner", "TeachingPopover", "Toast", "Tooltip"]),
            ("Text and graphics", "Fonts, icons, and images", media, ["Icon", "Image", "Text"]),
            ("Themes and settings", "Design and shared settings", settings, ["FluentProvider"])
        ];
        var components = groups.SelectMany(static group => group.Components).ToArray();
        if (components.Distinct(StringComparer.Ordinal).Count() != components.Length
            || !Fluent.RequiredComponentNames.ToArray().Concat(AdditionalFluentComponents).ToHashSet(StringComparer.Ordinal).SetEquals(components))
            throw new InvalidOperationException("Gallery groups must cover each Fluent destination exactly once.");
        var componentPages = CatalogPage.Groups.SelectMany(static group => group.Components.Select(component => (component, group.Page)))
            .ToDictionary(static entry => entry.component, static entry => entry.Page, StringComparer.Ordinal);
        var sections = new List<UiNavGroup>();
        var section = string.Empty;
        var theme = GalleryTheme.Common;
        void AddHeader(string key, string text, string? caption = null)
        {
            theme = key switch
            {
                "section-fluent" => GalleryTheme.Fluent,
                "section-material" => GalleryTheme.Material,
                "section-glass" => GalleryTheme.Glass,
                _ => GalleryTheme.Common
            };
            _groupThemes.Add(key, theme);
            section = GalleryText.Get(text);
            sections.Add(UiNavGroup.SectionHeader(key, caption ?? section));
        }
        void AddSection(string label, string description, UiMenuIcon icon, IEnumerable<Route> routes, bool preferredPage = false, GalleryDestinationKind kind = GalleryDestinationKind.Fluent, bool labelsLocalized = false)
        {
            var entries = routes.Select(route => route with { Label = labelsLocalized || kind == GalleryDestinationKind.Fluent ? route.Label : GalleryText.Get(route.Label) }).ToArray();
            var badge = new UiNavBadge(GalleryText.Get("Planned"), new(UiBadgeSize.Small, Appearance: UiBadgeAppearance.Tint, Color: UiBadgeColor.Severe));
            var newBadge = new UiNavBadge(GalleryText.Get("NEW"), new(UiBadgeSize.Small, Appearance : UiBadgeAppearance.Tint, Color : UiBadgeColor.Success));
            _groupThemes.Add("group-" + sections.Count, theme);
            sections.Add(new("group-" + sections.Count, GalleryText.Get(label), entries.Select(route => new UiNavItem(route.Key, route.Label,
                Badge: pending.Contains(route.Page) ? badge : IsNewMenu(route.RegisteredAt, now) ? newBadge : null)).ToArray(), icon, GalleryText.Get(description)));
            foreach (var route in entries)
            {
                if (!available.Contains(route.Page))
                    throw new InvalidOperationException("Gallery component route has no example page : " + route.Page);
                if (route.RegisteredAt is not null && pending.Contains(route.Page))
                    throw new InvalidOperationException("A planned route cannot have a menu registration time.");
                _routes.Add(route.Key, route);
                _themes.Add(route.Key, theme);
                _destinations.Add(new(route.Key, route.Label, route.Page, section, GalleryText.Get(label), pending.Contains(route.Page), theme));
                _pageKinds.Add(route.Page, kind);
                if (preferredPage)
                    _pageKeys[route.Page] = route.Key;
                else
                    _pageKeys.TryAdd(route.Page, route.Key);
            }
        }
        AddSection("Get started", "Introduction and examples", home,
            [new("개요", "Overview", "개요"), new("관찰 범위", "Feature index", "관찰 범위"),
             new(GalleryYamlPage.PageTitle, GalleryYamlPage.PageTitle, GalleryYamlPage.PageTitle,
                 new(2026, 12, 12, 19, 29, 0, TimeSpan.FromHours(9)))],
            preferredPage: true, kind: GalleryDestinationKind.Overview);
        AddSection("Immediate-mode GUI", "Draw and update controls in C# each frame", media,
            [new(ImmediatePage.PageTitle, ImmediatePage.PageTitle, ImmediatePage.PageTitle,
                new(2026, 12, 15, 0, 0, 0, TimeSpan.FromHours(9))),
             new("기존 API", "Widgets and input", "기존 API")],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddSection("Combined examples", "Interactive examples with complete workflows", content,
            [new(ProjectBoardPage.PageTitle, GalleryText.Format("{0} · Fluent 2", GalleryText.Get(ProjectBoardPage.PageTitle)), ProjectBoardPage.PageTitle),
             new(DocumentLibraryPage.PageTitle, GalleryText.Format("{0} · Material 3", GalleryText.Get(DocumentLibraryPage.PageTitle)), DocumentLibraryPage.PageTitle),
             new(SupportInboxPage.PageTitle, GalleryText.Format("{0} · Fluent 2", GalleryText.Get(SupportInboxPage.PageTitle)), SupportInboxPage.PageTitle,
                 new(2026, 12, 12, 20, 37, 0, TimeSpan.FromHours(9))),
             new(OrderDeskPage.PageTitle, GalleryText.Format("{0} · Material 3", GalleryText.Get(OrderDeskPage.PageTitle)), OrderDeskPage.PageTitle,
                 new(2026, 12, 12, 20, 58, 0, TimeSpan.FromHours(9))),
             new("Moonlake", GalleryText.Get("Moonlake"), "Moonlake")],
            preferredPage: true, kind: GalleryDestinationKind.Integration, labelsLocalized: true);
        AddHeader("section-rendering-api", "Rendering APIs");
        var renderingRegisteredAt = new DateTimeOffset(2026, 12, 3, 10, 45, 26, TimeSpan.FromHours(9));
        AddSection("Rendering experiments", "Drawing cost, caching, cameras, GPU and motion", media,
            [new("Sprite throughput", "Sprite throughput", "Sprite throughput", renderingRegisteredAt),
             new("Layers and caching", "Layers and caching", "Layers and caching", renderingRegisteredAt),
             new("Camera and picking", "Camera and picking", "Camera and picking", renderingRegisteredAt),
             new("GPU particle simulation", "GPU particle simulation", "GPU particle simulation", renderingRegisteredAt),
             new("Motion and easing", "Motion and easing", "Motion and easing", renderingRegisteredAt),
             new(BezierPage.PageTitle, BezierPage.PageTitle, BezierPage.PageTitle,
                 new(2026, 12, 12, 21, 8, 0, TimeSpan.FromHours(9))),
             new(WindpostPage.PageTitle, WindpostPage.PageTitle, WindpostPage.PageTitle,
                 new(2026, 12, 13, 9, 12, 0, TimeSpan.FromHours(9))),
             new(LightGridPage.PageTitle, LightGridPage.PageTitle, LightGridPage.PageTitle,
                 new(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(9))),
             new(MaterialLabPage.PageTitle, MaterialLabPage.PageTitle, MaterialLabPage.PageTitle,
                 new(2026, 12, 20, 21, 14, 0, TimeSpan.FromHours(9))),
             new(PortableTexturePage.PageTitle, PortableTexturePage.PageTitle, PortableTexturePage.PageTitle,
                 new(2026, 12, 21, 9, 31, 0, TimeSpan.FromHours(9))),
             new(FontAtlasPage.PageTitle, FontAtlasPage.PageTitle, FontAtlasPage.PageTitle,
                 new(2026, 12, 20, 21, 14, 0, TimeSpan.FromHours(9)))],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddSection("Clipping, masks and projection", "Inspect coverage, grouping and compositing", media,
            [new("렌더링", "Rendering", "렌더링")],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddHeader("section-fluent", "Fluent controls");
        foreach (var group in groups)
            AddSection(group.Label, group.Description, group.Icon, group.Components.Order(StringComparer.Ordinal).Select(component =>
                new Route(component, component, available.Contains(component) ? component
                    : component is "TabList" or "Menu" ? "컨테이너" : componentPages[component], FluentMenuRegisteredAt(component))));
        AddSection("Fluent control examples", "Compare Fluent controls and selection patterns", content,
            [new("Fluent", "Fluent control sampler", "Fluent"), new("선택 목록", "Selection lists", "선택 목록")],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddHeader("section-material", "Material 3");
        AddSection("Material 3 examples", "Themes and controls for Android-style apps", content,
            [new("Material 3", "Combined Material 3 example", "Material 3", new(2026, 12, 3, 21, 18, 0, TimeSpan.FromHours(9)))],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        foreach (var group in MaterialWidgetExamples.All.GroupBy(static example => example.Group, StringComparer.Ordinal))
            AddSection(group.Key, "Open a Material 3 widget example", content,
                group.OrderBy(static example => example.Name, StringComparer.Ordinal)
                    .Select(example => new Route(example.Page, example.Name, example.Page, MaterialMenuRegisteredAt(example.Name))),
                preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
        var glassCount = GlassGallery.All.Count(example => example.IsWidget && !pending.Contains(example.Page));
        var glassEffects = GlassGallery.All.Count(example => !example.IsWidget && !pending.Contains(example.Page));
        var glassSummary = GalleryText.Format("Liquid Glass · Widgets {0} · Effects {1}", glassCount, glassEffects);
        AddHeader("section-glass", "Liquid Glass", glassSummary);
        foreach (var group in GlassGallery.All.GroupBy(static example => example.Group, StringComparer.Ordinal))
        {
            var (icon, hint) = group.Key switch
            {
                GlassGallery.Actions => (navigation, "Press, slide or switch views"),
                GlassGallery.Content => (content, "Frosted surfaces and expandable panels"),
                GlassGallery.Fields => (input, "Type, search or spin a reel"),
                GlassGallery.Feedback => (feedback, "Pop-ups, dialogs and notifications"),
                GlassGallery.Effects => (media, "Waves from a button or a screen edge"),
                _ => throw new InvalidOperationException("Unregistered Liquid Glass category: " + group.Key)
            };
            AddSection(group.Key, hint, icon,
                group.Select(static example => new Route(example.Page, example.Name, example.Page,
                    new(2026, 12, 16, 8, 30, 0, TimeSpan.FromHours(9)))),
                preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
        }
        AddHeader("section-duxel", "Duxel widgets");
        AddSection("Layout widgets", "Layout, transforms, virtualization, and input", content,
            layoutComponents.Select(static name => new Route(name, name, name)),
            preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
        AddSection("Date and time", "Dates, times, ranges, and holidays", UiMenuIcon.Create<GalleryCalendarIcon, GalleryCalendarIcon>(),
            [new("Calendar", "Calendar", "Calendar"), new("DatePicker", "DatePicker", "DatePicker"),
             new("DateTimePicker", "DateTimePicker", "DateTimePicker"), new("RangeCalendar", "RangeCalendar", "RangeCalendar"),
             new("TimePicker", "TimePicker", "TimePicker"),
             new("공휴일 제공자", GalleryText.Get("Holiday provider"), "공휴일 제공자")],
            preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
        AddSection("Documents and graphics", "Duxel document and vector widgets", media,
            [new("CodeView", "CodeView", "CodeView", new(2026, 11, 23, 0, 0, 0, TimeSpan.FromHours(9))),
             new("CodeEditor", "CodeEditor", "CodeEditor", new(2026, 12, 12, 19, 54, 0, TimeSpan.FromHours(9))), new("SVG", "SVG", "SVG"), new("Markdown", "Markdown", "Markdown"),
             new("MarkdownLabel", "MarkdownLabel", "MarkdownLabel", new(2026, 12, 12, 20, 22, 0, TimeSpan.FromHours(9))),
             new("Localization", "Localization", "Localization")],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddSection("Motion", "Transitions and reduced motion", media,
            [new("Animation", "Animation", "Animation", new(2026, 11, 23, 0, 0, 0, TimeSpan.FromHours(9)))], preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddSection("UI composition and input", "Layouts, YAML components, transforms, virtualization, and pop-up input", content,
            [new("컨테이너", "Layout examples", "컨테이너"), new(YamlComponentsPage.Title, YamlComponentsPage.Title, YamlComponentsPage.Title),
             new("배치 통합", "Layout integration", "배치 통합"), new("입력·IME", "Input and IME", "입력·IME"),
             new("위젯 배치", "Widget transforms", "위젯 배치"),
             new("가상 목록", "Virtual list", "가상 목록"), new("가상 그리드", "Virtual grid", "가상 그리드"),
             new("팝업 입력", "Pop-up input", "팝업 입력")],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddHeader("section-integration", "System integration");
        AddSection("Files and folders", "Operating system file and folder selection", settings,
            [new("파일 대화 상자", "File dialogs", "파일 대화 상자", new(2026, 11, 21, 0, 0, 0, TimeSpan.FromHours(9)))],
            preferredPage: true, kind: GalleryDestinationKind.Integration);
        AddHeader("section-development", "Development tools");
        AddSection("Rendering and diagnostics", "Drawing, caching, and repaint regions", settings,
            [new("갱신 관찰", "Repaint observer", "갱신 관찰"), new("측정 재사용", "Measurement reuse", "측정 재사용")], preferredPage: true, kind: GalleryDestinationKind.Diagnostics);
        if (_routes.Values.Select(static route => route.Page).Distinct(StringComparer.Ordinal).Count() != _routes.Count)
            throw new InvalidOperationException("Each Gallery destination must have its own example page.");
        if (!available.SetEquals(_pageKeys.Keys))
            throw new InvalidOperationException("Gallery pages without navigation routes: " +
                string.Join(", ", available.Except(_pageKeys.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal)));
        _navigation = Fluent.Nav(GalleryText.Get("Gallery navigation"), selection, sections.ToArray(), new(Width: PaneWidth));
        var scroll = _scroll = Dux.ScrollView(_navigation);
        scroll.AccessibleName = GalleryText.Get("Gallery navigation");
        var apiNames = MaterialWidgetExamples.All.ToDictionary(example => example.Page,
            example => $"Material.{example.Name} {example.ApiText}", StringComparer.Ordinal);
        foreach (var destination in _destinations)
        {
            var keys = GalleryApiGuide.Keys(destination.Key, _pageKinds[destination.Page]);
            _apis.Add(destination.Page, keys);
            apiNames[destination.Page] = string.Join(" ", keys.Select(k => k + " " + GalleryApiIndex.Keywords(k))
                .Prepend(apiNames.GetValueOrDefault(destination.Page)));
        }
        _search = new(scroll, _destinations, apiNames, OpenSearchResult);
        var searchLabel = GalleryText.Get("Search gallery menu");
        var searchBox = Fluent.SearchBox(searchLabel, new UiBinding<string>(() => _search.Query, _search.SetQuery),
            options: new(Width: PaneWidth - 16, Appearance: UiInputAppearance.FilledDarker, Placeholder: searchLabel, ClearLabel: GalleryText.Get("Clear search")));
        searchBox.Submitted = _search.OpenFirst;
        searchBox.EscapePressed = () => _search.SetQuery(string.Empty);
        var fluentCount = components.Count(name => name != nameof(Fluent.FluentProvider) && !pending.Contains(name));
        var materialCount = MaterialWidgetExamples.All.Count(example => example.IsWidget && !pending.Contains(example.Page));
        UiSelectOption[] options = [
            new(nameof(GalleryTheme.All), GalleryText.Get("All themes"))
            {
                Description = GalleryText.Format("{0} widgets across three themes", fluentCount + materialCount + glassCount)
            },
            new(nameof(GalleryTheme.Common), GalleryText.Get("Shared controls")),
            new(nameof(GalleryTheme.Fluent), "Fluent 2") { Description = GalleryText.Format("{0} widgets", fluentCount) },
            new(nameof(GalleryTheme.Material), "Material 3") { Description = GalleryText.Format("{0} widgets", materialCount) },
            new(nameof(GalleryTheme.Glass), "Liquid Glass") { Description = GalleryText.Format("{0} widgets · {1} effect", glassCount, glassEffects) }
        ];
        var themePicker = Fluent.Dropdown(GalleryText.Get("Widget theme"),
            new UiBinding<string?>(() => options[(int)Theme].Value, value =>
            {
                if (value is not null)
                    ApplyTheme((GalleryTheme)Array.FindIndex(options, option => option.Value == value), selectPage: true);
            }), options, new(Width: PaneWidth - 16, Size: UiDropdownSize.Large, Appearance: UiInputAppearance.FilledLighter,
                MaximumPopupHeight: 344, ExpandLabel: GalleryText.Get("Choose a widget theme")));
        UiWidget header = themePicker;
        if (OperatingSystem.IsBrowser())
        {
            _logoStore = new();
            var logo = new UiSvg(_logoStore.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "duxel-mark.svg")))
            {
                Size = new(32, 32),
                AccessibleName = GalleryText.Get("Duxel logo")
            };
            var brand = Dux.Row(new(Spacing: 10, CrossAxisAlignment: UiCrossAxisAlignment.Center), logo,
                Dux.Expanded(Dux.Wrap(new(Spacing: 8, RunSpacing: 2, CrossAlignment: UiWrapCrossAlignment.Center),
                    Fluent.Subtitle2(GalleryText.Get("Duxel Gallery")),
                    Fluent.Caption1(GalleryText.Format("Version {0}", DisplayVersion)))));
            header = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                brand, themePicker);
        }
        _root = Dux.SizedBox(Dux.Column(new(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            Dux.Padding(header, new(8, 6, 8, 0)), Dux.Padding(searchBox, new(8, 0)), Dux.Expanded(_search)));
    }

    internal GalleryDestinationKind KindForPage(string page) => _pageKinds[page];
    internal string? ResolvePage(string? key) => key is null ? null : _routes[key].Page;
    internal string KeyForPage(string page) => _pageKeys[page];
    internal string LabelForPage(string page) => _routes[KeyForPage(page)].Label;
    internal string SelectedLabel => _routes[_selection.Value ?? throw new InvalidOperationException("No gallery route is selected.")].Label;

    internal UiWidget Content => _root;
    internal void CopySearchFrom(GalleryNavigation previous)
    {
        ApplyTheme(previous.Theme, selectPage: false);
        _search.SetQuery(previous._search.Query);
    }

    internal void MatchTheme(string? key, bool direct = false)
    {
        if (key is null) return;
        var category = _themes[key];
        if (Theme != category && (Theme != GalleryTheme.All || direct && category != GalleryTheme.Common))
            ApplyTheme(category, selectPage: false);
        if (direct && category != GalleryTheme.Common)
            _navigation.RevealDestination(key);
    }

    private void ApplyTheme(GalleryTheme theme, bool selectPage)
    {
        if (theme == Theme) return;
        Theme = theme;
        _navigation.SetGroupFilter(theme == GalleryTheme.All ? null : group => _groupThemes[group.Value] == theme);
        _search.SetTheme(theme);
        _scroll.Offset = default;
        if (!selectPage || theme == GalleryTheme.All || _selection.Value is { } current && _themes[current] == theme)
            return;
        _showLanding(theme switch
        {
            GalleryTheme.Common => "개요",
            GalleryTheme.Fluent => "Fluent",
            GalleryTheme.Material => "Material 3",
            GalleryTheme.Glass => GlassGallery.All[0].Page,
            _ => throw new ArgumentOutOfRangeException(nameof(theme))
        });
    }

    internal void PrepareOverlay()
    {
        ClearSearchAfterSelection();
        _root.Options = default;
    }
    internal void Render(UiImmediateContext ui, UiVector2 size)
    {
        ClearSearchAfterSelection();
        _root.Options = new(size.X, size.Y);
        _root.Render(ui);
    }

    private void OpenSearchResult(string key)
    {
        _navigation.RevealDestination(key);
        _clearSearchAfterSelection = true;
        _openSearchResult(key);
    }

    private void ClearSearchAfterSelection()
    {
        if (!_clearSearchAfterSelection)
            return;
        _clearSearchAfterSelection = false;
        _search.SetQuery(string.Empty);
    }

    internal void RenderPanel(UiImmediateContext ui, string page, Action<UiImmediateContext> render, bool navigationVisible = true)
    {
        var key = _selection.Value ?? throw new InvalidOperationException("No gallery route is selected.");
        if (_routes[key].Page != page)
            throw new InvalidOperationException("Gallery content does not match the selected route.");
        _navigation.RenderPage(ui, key, render, navigationVisible : navigationVisible && _search.NavigationVisible);
    }

    public void Dispose()
    {
        _root.Dispose();
        _logoStore?.Dispose();
    }
}
