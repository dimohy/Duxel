using Duxel.Core;
using Duxel.Fluent2;
using Duxel.LiquidGlass;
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

internal enum GalleryDestinationKind { Overview, Fluent, Duxel, Integration, Diagnostics }

internal enum GalleryFilter { All, Common, Fluent, Material, Glass }

internal sealed record GalleryDestination(string Key, string Label, string Page, string Section, string Category,
    bool Planned, GalleryFilter Filter, string GroupKey);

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
    private readonly Dictionary<string, GalleryDestination> _routes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _pageKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _apis = new(StringComparer.Ordinal);
    internal string[] ApisForPage(string page) => _apis[page];
    private readonly UiNav<UiWidgetNavPresentation> _navigation;
    private readonly GalleryMenuSearch _search;
    private readonly UiScrollView _scroll;
    internal UiScrollView MenuScroll => _scroll;
    private readonly Dictionary<string, GalleryFilter> _groupFilters = new(StringComparer.Ordinal);
    private readonly Action<string> _showLanding;
    private GalleryFilter _filter;
    private readonly GalleryChoice _menuSearch;
    private readonly GalleryChoice _filterPicker;
    private const string SharedGroup = "group-widgets";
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
        var filter = GalleryFilter.Common;
        void AddHeader(string key, string text, GalleryFilter scope = GalleryFilter.Common)
        {
            section = GalleryText.Get(text);
            filter = scope;
            _groupFilters.Add(key, filter);
            sections.Add(UiNavGroup.SectionHeader(key, section));
        }
        void AddSection(string label, string description, UiMenuIcon icon, IEnumerable<Route> routes, bool preferredPage = false, GalleryDestinationKind kind = GalleryDestinationKind.Fluent, bool labelsLocalized = false)
        {
            var entries = routes.Select(route => route with { Label = labelsLocalized || kind == GalleryDestinationKind.Fluent ? route.Label : GalleryText.Get(route.Label) }).ToArray();
            var badge = new UiNavBadge(GalleryText.Get("Planned"), new(UiBadgeSize.Small, Appearance: UiBadgeAppearance.Tint, Color: UiBadgeColor.Severe));
            var newBadge = new UiNavBadge(GalleryText.Get("NEW"), new(UiBadgeSize.Small, Appearance : UiBadgeAppearance.Tint, Color : UiBadgeColor.Success));
            var key = entries.Length == 1 && entries[0].Key == SharedWidgetsPage.PageTitle
                ? SharedGroup : "group-" + sections.Count;
            _groupFilters.Add(key, filter);
            sections.Add(new(key, GalleryText.Get(label), entries.Select(route => new UiNavItem(route.Key, route.Label,
                Badge: pending.Contains(route.Page) ? badge : IsNewMenu(route.RegisteredAt, now) ? newBadge : null)).ToArray(), icon, GalleryText.Get(description), Collapsible: key != SharedGroup));
            foreach (var route in entries)
            {
                if (!available.Contains(route.Page))
                    throw new InvalidOperationException("Gallery component route has no example page : " + route.Page);
                if (route.RegisteredAt is not null && pending.Contains(route.Page))
                    throw new InvalidOperationException("A planned route cannot have a menu registration time.");
                var destination = new GalleryDestination(route.Key, route.Label, route.Page, section,
                    GalleryText.Get(label), pending.Contains(route.Page), filter, key);
                _routes.Add(route.Key, destination);
                _destinations.Add(destination);
                _pageKinds.Add(route.Page, kind);
                if (preferredPage)
                    _pageKeys[route.Page] = route.Key;
                else
                    _pageKeys.TryAdd(route.Page, route.Key);
            }
        }
        AddSection("Duxel widgets", "Compare three designs with one set of controls", settings,
            [new(SharedWidgetsPage.PageTitle, SharedWidgetsPage.PageTitle, SharedWidgetsPage.PageTitle)],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddSection("Common controls", "Buttons, input, selection and progress", input,
            registered.Where(p => p.StartsWith(SharedControlPage.Prefix, StringComparison.Ordinal))
                .Select(p => new Route(p, p, p)), preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
        AddSection("Layout widgets", "Layout, transforms, virtualization, and input", content,
            layoutComponents.Select(static name => new Route(name, name, name)),
            preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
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
        AddHeader("section-fluent", "Fluent controls", GalleryFilter.Fluent);
        foreach (var group in groups)
            AddSection(group.Label, group.Description, group.Icon, group.Components.Order(StringComparer.Ordinal).Select(component =>
                new Route(component, component, available.Contains(component) ? component
                    : component is "TabList" or "Menu" ? "컨테이너" : componentPages[component], FluentMenuRegisteredAt(component))));
        AddSection("Fluent control examples", "Compare Fluent controls and selection patterns", content,
            [new("Fluent", "Fluent control sampler", "Fluent"), new("선택 목록", "Selection lists", "선택 목록")],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        AddHeader("section-material", "Material 3", GalleryFilter.Material);
        AddSection("Material 3 examples", "Themes and controls for Android-style apps", content,
            [new("Material 3", "Combined Material 3 example", "Material 3", new(2026, 12, 3, 21, 18, 0, TimeSpan.FromHours(9)))],
            preferredPage: true, kind: GalleryDestinationKind.Duxel);
        foreach (var group in MaterialWidgetExamples.All.GroupBy(static example => example.Group, StringComparer.Ordinal))
            AddSection(group.Key, "Open a Material 3 widget example", content,
                group.OrderBy(static example => example.Name, StringComparer.Ordinal)
                    .Select(example => new Route(example.Page, example.Name, example.Page, MaterialMenuRegisteredAt(example.Name))),
                preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
        // Use one macOS catalog. Keep the page keys stable for links, history and automation.
        var desktop = DeskGallery.All.Select(static item => (item.Group, item.IsWidget, Effect: false,
            Route: new Route(item.Page, item.IsWidget ? item.Name : GalleryText.Get("Appearance settings"),
                item.Page, new(2026, 12, 28, 2, 16, 0, TimeSpan.FromHours(9)))));
        var glass = GlassGallery.All.Select(item => (item.Group, item.IsWidget, Effect: !item.IsWidget,
            Route: new Route(item.Page, item.Name,
                item.Page, new(2026, 12, 16, 8, 30, 0, TimeSpan.FromHours(9)))));
        var mac = desktop.Concat(glass).ToArray();
        var macCount = mac.Count(item => item.IsWidget && !pending.Contains(item.Route.Page));
        var macEffects = mac.Count(item => item.Effect && !pending.Contains(item.Route.Page));
        var glassSummary = GalleryText.Format("macOS 27 · {0} widgets · {1} effect", macCount, macEffects);
        AddHeader("section-glass", "Liquid Glass", GalleryFilter.Glass);
        foreach (var group in mac.GroupBy(static item => item.Group, StringComparer.Ordinal))
        {
            var (icon, hint) = group.Key switch
            {
                DeskGallery.Settings => (home, "Light, dark and automatic appearance"),
                DeskGallery.Surfaces => (content, "Structure a desktop window"),
                GlassGallery.Actions => (navigation, "Press, slide or switch views"),
                GlassGallery.Content => (content, "Frosted surfaces and expandable panels"),
                GlassGallery.Fields => (input, "Type, search or spin a reel"),
                GlassGallery.Feedback => (feedback, "Pop-ups, dialogs and notifications"),
                GlassGallery.Effects => (media, "Waves from a button or a screen edge"),
                _ => throw new InvalidOperationException("Unregistered macOS category: " + group.Key)
            };
            AddSection(group.Key, hint, icon, group.Select(static item => item.Route),
                preferredPage: true, kind: GalleryDestinationKind.Duxel, labelsLocalized: true);
        }
        AddHeader("section-duxel", "Duxel widgets");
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
        _navigation = new(GalleryText.Get("Gallery navigation"), selection, sections.ToArray(), new(Width: PaneWidth));
        var scroll = _scroll = Dux.ScrollView(_navigation, new() { OwnsWheelInput = true });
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
        var query = new UiBinding<string>(() => _search.Query,_search.SetQuery);
        var clearLabel = GalleryText.Get("Clear search");
        void Clear() => _search.SetQuery(string.Empty);
        var search = Fluent.SearchBox(searchLabel, query,
            options: new(Width: PaneWidth - 16, Appearance: UiInputAppearance.FilledDarker, Placeholder: searchLabel, ClearLabel: clearLabel));
        search.Submitted = _search.OpenFirst;
        search.EscapePressed = Clear;
        _menuSearch = new([
            search,
            Material.SearchBar(searchLabel, query, () => _search.OpenFirst(_search.Query), searchLabel, PaneWidth - 16, clearLabel),
            Glass.SearchBox(searchLabel, query, width: PaneWidth - 16, clearLabel: clearLabel,
                submitted: _search.OpenFirst, escapePressed: Clear)
        ]);
        var fluentCount = components.Count(name => name != nameof(Fluent.FluentProvider) && !pending.Contains(name));
        var materialCount = MaterialWidgetExamples.All.Count(example => example.IsWidget && !pending.Contains(example.Page));
        UiSelectOption[] options =
        [
            new(nameof(GalleryFilter.All), GalleryText.Get("All themes"))
            {
                Description = GalleryText.Format("{0} widgets across three themes", fluentCount + materialCount + macCount)
            },
            new(nameof(GalleryFilter.Common), GalleryText.Get("Shared controls")),
            new(nameof(GalleryFilter.Fluent), "Fluent 2") { Description = GalleryText.Format("{0} widgets", fluentCount) },
            new(nameof(GalleryFilter.Material), "Material 3") { Description = GalleryText.Format("{0} widgets", materialCount) },
            new(nameof(GalleryFilter.Glass), "Liquid Glass") { Description = glassSummary }
        ];
        var filterLabel = GalleryText.Get("Example filter");
        var expandLabel = GalleryText.Get("Filter examples");
        var filterSelection = new UiBinding<string?>(() => _filter.ToString(), value =>
        {
            if (value is not null) ApplyFilter(Enum.Parse<GalleryFilter>(value), selectPage: true);
        });
        _filterPicker = new([
            Fluent.Dropdown(filterLabel, filterSelection, options, new(Width: PaneWidth - 16,
                Size: UiDropdownSize.Large, Appearance: UiInputAppearance.FilledLighter,
                MaximumPopupHeight: 400, ExpandLabel: expandLabel)),
            Material.ExposedDropdownMenuBox(filterLabel, filterSelection,
                Material.ExposedDropdownMenu(options), width: PaneWidth - 16, expandLabel: expandLabel),
            Glass.PopUpButton(filterLabel, filterSelection, options, width: PaneWidth - 16, expandLabel: expandLabel)
        ]);
        UiWidget header = _filterPicker;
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
                brand, _filterPicker);
        }
        _root = Dux.SizedBox(Dux.Column(new(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            Dux.Padding(header, new(8, 6, 8, 0)), Dux.Padding(_menuSearch, new(8, 0)), Dux.Expanded(_search)));
#if DUXEL_GALLERY_VERIFICATION
        // Reproduce a filtered sidebar independently from the shell and preview themes.
        if (Environment.GetEnvironmentVariable("DUXEL_GALLERY_CAPTURE_FILTER")?.Trim() is { Length: > 0 } initial)
        {
            var option = Array.FindIndex(options, item => item.Value == initial || item.Text == initial);
            if (option < 0) throw new ArgumentException($"Unknown Gallery capture filter '{initial}'.");
            ApplyFilter(Enum.Parse<GalleryFilter>(options[option].Value), selectPage: false);
        }
#endif
    }

    // Only a design-specific example owns a theme. The current menu
    // filter affects visibility and must never determine the preview design.
    internal UiWidgetThemeInfo? FixedThemeForPage(string page) => page switch
    {
        ProjectBoardPage.PageTitle or SupportInboxPage.PageTitle => Fluent2Theme.Widgets,
        DocumentLibraryPage.PageTitle or OrderDeskPage.PageTitle => Material3Theme.Widgets,
        _ => _routes[_pageKeys[page]].Filter switch
        {
            GalleryFilter.Fluent => Fluent2Theme.Widgets,
            GalleryFilter.Material => Material3Theme.Widgets,
            GalleryFilter.Glass => GlassTheme.Widgets,
            _ => null
        }
    };

    internal GalleryDestinationKind KindForPage(string page) => _pageKinds[page];
    internal string? ResolvePage(string? key) => key is null ? null : _routes[key].Page;
    internal string KeyForPage(string page) => _pageKeys[page switch
    {
        "macOS / Button" => GlassGallery.Prefix + "Button",
        "macOS / Switch" => GlassGallery.Prefix + "Switch",
        "macOS / Checkbox" => GlassGallery.Prefix + "Checkbox",
        _ => page
    }];
    internal string LabelForPage(string page) => _routes[KeyForPage(page)].Label;
    internal string SelectedLabel => _routes[_selection.Value ?? throw new InvalidOperationException("No gallery route is selected.")].Label;

    internal UiWidget Content => _root;
    internal void CopySearchFrom(GalleryNavigation previous)
    {
        ApplyFilter(previous._filter, selectPage: false);
        _search.SetQuery(previous._search.Query);
    }

    internal void MatchFilter(string? key, bool reveal = false)
    {
        if (key is null) return;
        var scope = _routes[key].Filter;
        if (_filter != GalleryFilter.All && _filter != scope)
        {
            ApplyFilter(scope, selectPage: false);
            reveal = true;
        }
        if (reveal) _navigation.RevealDestination(key);
    }

    private void ApplyFilter(GalleryFilter filter, bool selectPage)
    {
        if (_filter == filter) return;
        _filter = filter;
        _navigation.SetGroupFilter(filter == GalleryFilter.All ? null : group => _groupFilters[group.Value] == filter);
        _search.SetFilter(filter);
        _scroll.Offset = default;
        if (!selectPage) return;
        if (_selection.Value is { } current && (filter == GalleryFilter.All || _routes[current].Filter == filter))
        {
            _navigation.RevealDestination(current);
            return;
        }
        if (filter == GalleryFilter.All) return;
        var landing = filter switch
        {
            GalleryFilter.Common => SharedWidgetsPage.PageTitle,
            GalleryFilter.Fluent => "Fluent",
            GalleryFilter.Material => "Material 3",
            GalleryFilter.Glass => GlassGallery.All[0].Page,
            _ => throw new ArgumentOutOfRangeException(nameof(filter))
        };
        _showLanding(landing);
        _navigation.RevealDestination(landing);
    }

    internal void ApplyShell(int presentation)
    {
        // A new theme changes row heights. Reveal the selected row in the new layout
        // without reopening a group that the user collapsed or clearing a search.
        if (_menuSearch.Active != presentation && _search.Query.Length == 0 &&
            _selection.Value is { } selected && _routes.TryGetValue(selected, out var destination) &&
            (_filter == GalleryFilter.All || _filter == destination.Filter) && _navigation.IsExpanded(destination.GroupKey))
            _navigation.RevealDestination(selected);
        _menuSearch.Select(presentation);
        _filterPicker.Select(presentation);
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
