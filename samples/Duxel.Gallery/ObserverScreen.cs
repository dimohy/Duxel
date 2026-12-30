using Duxel.Core;
using Duxel.LiquidGlass;
using Duxel.Fluent2;
using Duxel.Material3;

namespace Duxel.Gallery;

internal sealed partial class ObserverScreen : UiScreen, IDisposable
{
    internal const float TitleBarHeight = 48;
    private const float ContentInset = 8;
    private const float ToolbarSpacing = 14;
    partial void BeginNavigationProfile();
    partial void BeginToolbarProfile();
    partial void BeginPageProfile();
    partial void EndRenderProfile();
    private static readonly UiTooltipOptions ToolbarTooltipOptions = new()
    {
        ShowDelaySeconds = .75,
        UseShowDelayOnHandover = true
    };

    private readonly struct ToolbarHintBehavior : IUiTooltipBehavior
    {
        public static bool Requested(UiTooltipInteraction interaction) =>
            UiHoverFocusTooltipBehavior.Requested(interaction with { SurfaceHovered = false });
    }

    private readonly IObserverPage[] _pages;
    private readonly MaterialLabPage _materials = new();
    private readonly PortableTexturePage _portable = new();
    private readonly FontAtlasPage _atlas = new();
    private readonly ImmediateControlsPage _immediateControls = new();
    internal void ReleaseLabTextures(UiImmediateContext ui, string? active = null)
    {
        if (active != MaterialLabPage.PageTitle) _materials.Release(ui);
        if (active != PortableTexturePage.PageTitle) _portable.Release(ui);
        if (active != FontAtlasPage.PageTitle) _atlas.Release(ui);
        if (active != _immediateControls.Title) _immediateControls.Screen.ReleaseImage(ui);
    }
    private readonly GalleryPageFrame?[] _pageFrames;
    private readonly UiState<string?> _selection = new("개요");
    private readonly GalleryNavigation _navigation;
    private readonly UiFluentDrawer _navigationDrawer;
    private readonly UiWidget _compactHeader;
    private bool _compactNavigation;
    internal bool CompactNavigationOpen => _navigationDrawer.IsOpen;
    internal UiScrollView NavigationScroll => _navigation.MenuScroll;
    internal IEnumerable<string> PageTitles => _pages.Select(static page => page.Title);
    internal string? SelectedPage
    {
        get => _navigation.ResolvePage(_selection.Value);
        set
        {
            var key = value is null ? null : _navigation.KeyForPage(value);
            _navigation.MatchFilter(key, reveal: true);
            _selection.Value = key;
        }
    }
    internal UiVector2 PageOrigin { get; private set; }
    internal UiWidgetThemeInfo GalleryTheme { get; set; } = Widget.DefaultTheme;
    internal GlassControlRenderer GlassRenderer { get; set; }
    // Until a preview is explicitly selected, common pages inherit the
    // Gallery design, including one restored from settings at startup.
    private UiWidgetThemeInfo? _previewTheme;
    internal UiWidgetThemeInfo WidgetTheme
    {
        get => _previewTheme ?? GalleryTheme;
        set => _previewTheme = value;
    }
    internal (UiWidgetThemeInfo Design, bool Selectable) ThemeForPage(string page)
    {
        var fixedTheme = _navigation.FixedThemeForPage(page);
        return (fixedTheme ?? WidgetTheme, fixedTheme is null);
    }

    private readonly UiBinding<string?> _widgetTheme;

    internal void ApplyStartThemes()
    {
        if (Environment.GetEnvironmentVariable("DUXEL_GALLERY_START_THEME")?.Trim() is { Length: > 0 } theme)
            WidgetTheme = Widget.GetTheme(theme);
        if (Environment.GetEnvironmentVariable("DUXEL_GALLERY_SHELL_THEME")?.Trim() is { Length: > 0 } shell)
            GalleryTheme = Widget.GetTheme(shell);
#if DUXEL_GALLERY_VERIFICATION
        if (OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("DUXEL_VERIFY_APPKIT") == "1")
            GlassRenderer = GlassControlRenderer.AppKit;
#endif
    }

    internal string SelectedNavigationLabel => _navigation.SelectedLabel;
    internal (int Measure, int Paint, int Parse) CodeDiagnostics
    {
        get
        {
            for (var index = 0; index < _pages.Length; index++)
                if (_pages[index].Title == SelectedPage) return _pageFrames[index]?.CodeDiagnostics ?? default;
            return default;
        }
    }
    internal GalleryDestinationKind NavigationKindForPage(string page) => _navigation.KindForPage(page);
    internal string[] ApisForPage(string page) => _navigation.ApisForPage(page);
    internal string SourceKindForPage(string title)
    {
        var page = _pages.Single(item => item.Title == title);
        if (!GalleryPageFrame.HasSource(title)) return "none";
        return page is IGallerySourcePage { HasInlineSamples: true } ? "inline"
            : page is ComponentExamplePage ? "factory" : "full-page";
    }
    internal int SourceCountForPage(string title, bool displayedOnly = false)
    {
        var page = _pages.Single(item => item.Title == title);
        if (page is IGallerySourcePage { HasInlineSamples: true } source)
            return displayedOnly ? source.DisplayedSourceCount : source.Samples.Count;
        return GalleryPageFrame.HasSource(title) ? 1 : 0;
    }
    internal RenderLabPage RenderLabForPage(string page) => _pages.OfType<RenderLabPage>().Single(item => item.Title == page);
    internal string DescriptionForPage(string page) => _pages.Single(item => item.Title == page).Description;
    internal string FullImplementationForPage(string page) => GalleryPageSource.FullImplementation(_pages.Single(item => item.Title == page));
    internal TemporalPickerPage TemporalPickerForPage(string title) =>
        _pages.OfType<TemporalPickerPage>().Single(page => page.Title == title);
    internal string NavigationLabelForPage(string page) => _navigation.LabelForPage(page);
    private readonly ControlsPage _controls = new();
    internal VirtualPage VirtualPage { get; } = new();
    internal ImmediatePage ImmediatePage { get; } = new();
    internal MoonlakePage MoonlakePage { get; } = new();
    internal GalleryYamlPage YamlPage { get; }
    internal RenderingPage RenderingPage { get; } = new();
    internal SvgPage SvgPage
    {
        get;
    }
    internal WidgetLayoutPage WidgetLayoutPage { get; } = new();
    internal AvatarPage AvatarPage
    {
        get;
    }
    internal PopoverPage PopoverPage { get; } = new();
    internal DialogPage DialogPage { get; } = new();
    internal InfoLabelPage InfoLabelPage { get; } = new();
    internal SpinButtonPage SpinButtonPage { get; } = new();
    internal ListPage ListPage { get; } = new();
    internal MarkdownPage MarkdownPage { get; } = new();
    internal PopupInputPage PopupInputPage { get; } = new();
    internal ToolbarPage ToolbarPage { get; } = new();
    internal SearchBoxPage SearchBoxPage { get; } = new();
    internal PersonaPage PersonaPage
    {
        get;
    }
    internal DropdownPage DropdownPage
    {
        get;
    }
    internal AvatarGroupPage AvatarGroupPage
    {
        get;
    }
    internal CardPage CardPage { get; } = new();
    internal BreadcrumbPage BreadcrumbPage { get; } = new();
    internal NavigationPage NavigationPage { get; } = new();
    internal DrawerPage DrawerPage { get; } = new();
    internal MeasurementPage MeasurementPage { get; } = new();
    internal MessageBarPage MessageBarPage { get; } = new();
    internal HolidayProviderPage HolidayProviderPage { get; } = new();
    internal TypographyPage TypographyPage { get; } = new();
    internal RepaintPage RepaintPage
    {
        get;
    }
    private readonly UiState<bool> _repaintHighlights = new(false);
    private readonly UiWidget _options;
    private readonly GlassThemeScope _glassScope = new();
    private readonly List<GalleryChoice> _themedControls = [];
    private readonly UiWidget? _toolbarSwitches;
    private readonly UiConstrainedBox? _toolbar;
    private readonly UiScrollView? _toolbarScroll;
    private readonly UiPadding? _headerActions;
    private readonly UiWidget? _pageStatus;
    private readonly UiWidget? _windowTitle;
    private readonly UiFluentDialog? _settings;
    private UiImmediateContext? _currentUi;
    private string _rendererStatus = "";
    private string _rateStatus = "";
    private string _briefStatus = "";
    private string? _toolbarSummary;
    internal int ClickCount => _controls.ClickCount;
    internal float ControlsValue
    {
        get => _controls.Value; set => _controls.Value = value;
    }
    internal bool FreezeDiagnosticText
    {
        get; set;
    }
    internal void FreezeDiagnosticsForMeasurement()
    {
        FreezeDiagnosticText = true;
        _briefStatus = "250 FPS";
        _rateStatus = "250.0 FPS · 4.00ms";
        _rendererStatus = "250.0 FPS · 4.00ms | P 100 · D 1 · U 4.0KB · C 0";
    }
    private UiFpsCounter? _fps;
    private long _firstFrameStart;
    private string _performance = "FPS 측정 중";
    private long _displaySampleTime;
    private ulong _displaySample;
    private bool _updateOnlyOnChange = Environment.GetEnvironmentVariable("DUXEL_GALLERY_CONTINUOUS") != "1";
    internal bool UpdateOnlyOnChange => _updateOnlyOnChange;
    internal string PerformanceText => _performance;

    internal ObserverScreen(ObserverServices services, Duxel.App.DuxelAppSession? fileDialogSession = null,
        GalleryLanguage language = GalleryLanguage.Korean, Action<GalleryLanguage>? requestLanguage = null,
        bool controlsInTitleBar = false, Action<UiWidgetThemeInfo>? requestGalleryTheme = null,
        Action<GlassControlRenderer>? requestGlassRenderer = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        SvgPage = new(services);
        AvatarPage = new(services);
        PersonaPage = new(services);
        DropdownPage = new(services);
        AvatarGroupPage = new(services);
        RepaintPage = new();
        CatalogPage.Validate();
        var themeLabel = GalleryText.Get("Toggle theme");
        UiWidget Adaptive(UiWidget normal, UiWidget material, UiWidget liquid)
        {
            var choice = new GalleryChoice([normal, material, liquid]);
            _themedControls.Add(choice);
            return choice;
        }
        var scheme = new UiBinding<bool>(
            () => _currentUi!.GetStyle(includeRequested : true).FluentColorScheme == UiFluentColorScheme.Light, light =>
            {
                var theme = (light ? UiCompiledDesign.Windows11 : UiCompiledDesign.Windows11Dark).Theme;
                if (_currentUi!.GetStyle(includeRequested : true).ForcedColors is { } system) theme = system.Apply(theme);
                var start = _currentUi.GetItemRectMin();
                var end = _currentUi.GetItemRectMax();
                var origin = new UiVector2((start.X + end.X) / 2, (start.Y + end.Y) / 2);
                _currentUi.RequestTheme(theme, new UiThemeTransition(origin));
            });
        UiWidget ThemeSwitch(bool showLabel = true, bool compact = false)
        {
            var material = Material.Switch(showLabel ? themeLabel : string.Empty, scheme);
            if (!showLabel) material.AccessibleName = themeLabel;
            return Adaptive(Fluent.IconSwitch(themeLabel,scheme, UiSwitchIcon.Create<GalleryDarkThemeIcon>(new(14, 51, 95), new(190, 222, 255)),
                UiSwitchIcon.Create<GalleryLightThemeIcon>(new(128, 69, 0), new(255, 232, 169))),
                material,
                Glass.Switch(showLabel ? GalleryText.Get("Light mode") : string.Empty, scheme,
                    new(Size: compact ? GlassSize.Small : GlassSize.Medium, AccessibleName: themeLabel)));
        }
        var statusHint = OperatingSystem.IsMacOS()
            ? GalleryText.Get("UI FPS excludes idle time. Metal FPS counts presentations per second. With V-Sync off, this can exceed the display refresh rate.")
                + "\n" + GalleryText.Get("P frames submitted / D draw calls / U bytes uploaded / C cache hits")
            : OperatingSystem.IsBrowser()
            ? GalleryText.Get("FPS counts frames submitted per active second. The display has its own refresh rate. Turn off V-Sync and Event-driven mode to measure throughput.")
                + "\n" + GalleryText.Get("P frames submitted / D draw calls / U bytes uploaded / C cache hits")
            : GalleryText.Get("P : presentations / D : draw calls / U : uploaded bytes / C : cache hits");
        var status = Fluent.Tooltip(Fluent.Caption1(() => _toolbarSummary ?? _rendererStatus),
            statusHint, ToolbarTooltipOptions);
        UiWidget Toggle(string text,UiBinding<bool> value) =>
            Widget.Switch(text, value);
        UiWidget VSync() => Toggle("V-Sync", new UiBinding<bool>(() => _currentUi!.GetVSync(), value => _currentUi!.SetVSync(value)));
        UiWidget EventMode() => Toggle(GalleryText.Get("Event-driven mode"), new UiBinding<bool>(() => _updateOnlyOnChange, value => _updateOnlyOnChange = value));
        UiWidget Repaint() => Toggle(GalleryText.Get("Highlight repaints"), _repaintHighlights.Binding);
        _performance = GalleryText.Get("Measuring FPS");
        UiWidget headerActions = new UiTooltip<ToolbarHintBehavior, UiFluentTooltipPresentation>(
            ThemeSwitch(), themeLabel, ToolbarTooltipOptions);
        Action? openSettings = null;
        if (requestLanguage is not null)
        {
            var current = GalleryText.Tag(language);
            var error = new UiState<string>(string.Empty);
            var selected = new UiState<string?>(current);
            var shellSelection = new UiState<string?>(GalleryTheme.Name);
            var renderer = new UiState<string?>(GlassRenderer.ToString());
            var galleryThemeLabel = GalleryText.Get("Gallery theme");
            var galleryThemes = Widget.Themes.Select(theme => new UiSelectOption(theme.Name, theme.Name)).ToArray();
            var languageLabel = GalleryText.Get("Gallery language");
            var choices = GalleryText.LanguageOptions
                .Select(option => new UiRadioOption(option.Value, option.Text)).ToArray();
            var apply = Widget.Button(GalleryText.Get("Apply"), () =>
            {
                try
                {
                    if (shellSelection.Value is { } name && name != GalleryTheme.Name)
                    {
                        var theme = Widget.GetTheme(name);
                        requestGalleryTheme?.Invoke(theme);
                        GalleryTheme = theme;
                    }
                    if (OperatingSystem.IsMacOS() && Enum.TryParse<GlassControlRenderer>(renderer.Value, out var painter) &&
                        painter != GlassRenderer)
                    {
                        requestGlassRenderer?.Invoke(painter);
                        GlassRenderer = painter;
                    }
                    if (selected.Value is { } tag && tag != current)
                        requestLanguage(GalleryText.FromTag(tag));
                    _settings!.Close();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    error.Value = GalleryText.Get("Could not save the gallery settings.");
                }
            }, UiButtonRole.Primary);
            List<UiWidget> fields =
            [
                Widget.RadioGroup(languageLabel, selected.Binding, choices, width: 350),
                Widget.Text(galleryThemeLabel),
                Widget.Select(galleryThemeLabel, shellSelection.Binding, galleryThemes, width: 350)
            ];
            if (OperatingSystem.IsMacOS())
            {
                var label = GalleryText.Get("Liquid Glass controls");
                fields.Add(Widget.Text(label));
                fields.Add(Widget.SegmentedControl(label, renderer.Binding, [new("Duxel", "Duxel"), new("AppKit", "AppKit")], 350));
            }
            // Keep space for save errors below the last setting so the actions
            // stay in place, including on platforms with a renderer selection.
            fields.Add(Fluent.Caption1(() => error.Value));
            UiWidget settingsBody = Dux.Column(new(Spacing : 8, MainAxisSize : UiMainAxisSize.Min), [.. fields]);
            if (OperatingSystem.IsBrowser())
                settingsBody = Dux.Column(new(Spacing : 8, MainAxisSize : UiMainAxisSize.Min),
                    Fluent.Caption1(() => _performance), VSync(), EventMode(), Repaint(), Fluent.Divider(), settingsBody);
            _settings = Fluent.Dialog(GalleryText.Get("Settings"), settingsBody,
                [apply, Widget.Button(GalleryText.Get("Cancel"), () => _settings!.Close())],
                new(Width : 410, CloseLabel : GalleryText.Get("Close")));
            var settingsLabel = GalleryText.Get("Settings");
            openSettings = () =>
            {
                selected.Value = current;
                shellSelection.Value = GalleryTheme.Name;
                renderer.Value = GlassRenderer.ToString();
                error.Value = string.Empty;
                _settings.Show();
            };
            var settingsButton = new UiButton<UiReleaseButtonBehavior,
                UiFluentIconButtonPresentation<UiFluentMediumButtonIconSize, UiFluentSubtleButtonAppearance,
                    SettingsTabIcon, UiButtonIconBefore>>(string.Empty, openSettings)
            {
                AccessibleName = settingsLabel
            };
            headerActions = Dux.Row(new(Spacing : 12, MainAxisSize : UiMainAxisSize.Min, CrossAxisAlignment : UiCrossAxisAlignment.Center),
                headerActions, Fluent.Tooltip(settingsButton, settingsLabel, ToolbarTooltipOptions));
        }
        if (controlsInTitleBar)
        {
            _windowTitle = Widget.Text(GalleryNavigation.LocalizedTitle);
            _options = Dux.Wrap(new(Spacing: ToolbarSpacing, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
                VSync(), EventMode(), Repaint(), headerActions);
            _pageStatus = status;
        }
        else
        {
            _headerActions = Dux.Padding(headerActions, default);
            _toolbarSwitches = Dux.Row(new(Spacing: ToolbarSpacing, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                VSync(), EventMode(), Repaint());
            _toolbar = Dux.ConstrainedBox(Dux.Row(new(Spacing: 16, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Dux.Expanded(status), _toolbarSwitches), new(0, float.PositiveInfinity, 0, float.PositiveInfinity));
            _toolbarScroll = Dux.ScrollView(_toolbar, new(UiScrollAxis.Horizontal));
            _toolbarScroll.AccessibleName = GalleryText.Get("Gallery status and options");
            _options = Dux.Row(new(Spacing: ToolbarSpacing, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Dux.Expanded(_toolbarScroll), _headerActions);
        }
        var catalog = new CatalogPage();
        _widgetTheme = new(() => WidgetTheme.Name, value =>
        {
            if (value is not null) WidgetTheme = Widget.GetTheme(value);
        });
        YamlPage = new(_widgetTheme);
        var layoutExamples = GalleryComponentExamples.CreateLayoutExamples();
        _pages =
        [
            new WidgetPage("개요", string.Empty, CreateOverview()),
            new SharedWidgetsPage(_widgetTheme),
            .. SharedControlPage.Create(),
            YamlPage,
            new ProjectBoardPage(),
            new DocumentLibraryPage(),
            new SupportInboxPage(),
            new OrderDeskPage(),
            ImmediatePage,
            _immediateControls,
            new FluentProviderPage(services.TypographyFonts),
            new Material3Page(),
            .. MaterialWidgetExamples.All.Select(static example => new MaterialWidgetPage(example)),
            .. GlassGallery.All.Select(static example => new GlassWidgetPage(example)),
            .. DeskGallery.All.Select(static example => new DeskWidgetPage(example)),
            new ShimmerPage(),
            new ProgressIndicatorPage(),
            new ActivityIndicatorPage(),
            new HeadsUpDisplayPage(),
            new SegmentedControlPage(),
            new ToastPage(),
            new SelectPage(),
            new TreePage(),
            new TextFieldPage(),
            new CardNudgePage(),
            new CarouselPage(),
            new ColorSelectionPage(palette: true),
            new ColorSelectionPage(palette: false),
            new GuidancePage(tour: false),
            new GuidancePage(tour: true),
            new CalendarPage(false, services.TypographyFonts),
            new CalendarPage(true, services.TypographyFonts),
            new TemporalPickerPage(TemporalPickerKind.Date, services.TypographyFonts),
            new TemporalPickerPage(TemporalPickerKind.Time, services.TypographyFonts),
            new TemporalPickerPage(TemporalPickerKind.DateTime, services.TypographyFonts),
            HolidayProviderPage,
            new WidgetPage("Fluent", "Try the live controls and check that values survive switching tabs.", _controls),
            new WidgetPage("평가", "Adjust ratings in half-star steps or display them from the right. Narrow the parent to see how the stars wrap.", new RatingPage()),
            new WidgetPage("타이포그래피", "Compare Fluent text sizes, weights, and paragraph directions.", TypographyPage),
            new WidgetPage("입력·IME", "Try Korean input, selection, validation, line wrapping, and undo.", new EditingPage()),
            new WidgetPage("Tooltip", "Compare tooltips that open automatically with tooltips controlled by code.", new TooltipPage()),
            new WidgetPage("컨테이너", "Compare widget placement across containers. Change layouts or interact with the widgets inside them.", new LayoutPage()),
            new WidgetPage(YamlComponentsPage.Title, YamlComponentsPage.Description, YamlComponentsPage.Create()),
            new WidgetPage("배치 통합", "Combine tabs, menus, and overflow layouts, and check that state survives navigation.", new LayoutIntegrationPage()),
            new WidgetPage("접기·펼치기", "Open one or several accordion sections. Check that input values persist and try operating the sections with a keyboard or accessibility features.", new AccordionPage()),
            VirtualPage,
            new VirtualGridPage(),
            new DataGridPage(),
            new FileDialogsPage(fileDialogSession),
            RenderingPage,
            MoonlakePage,
            new SpriteTimingPage(),
            new LayerCompositionPage(),
            new CameraPickingPage(),
            new MotionCurvesPage(),
            new BezierPage(),
            new WindpostPage(),
            new LightGridPage(),
            _materials,
            _portable,
            _atlas,
            new ParticleSimulationPage(),
            SvgPage,
            WidgetLayoutPage,
            AvatarPage,
            AvatarGroupPage,
            PersonaPage,
            SearchBoxPage,
            ToolbarPage,
            PopupInputPage,
            PopoverPage,
            DialogPage,
            new WidgetPage("스켈레톤", "Build loading placeholders. Compare wave and pulse animations, pause them, and try reduced motion.", new SkeletonPage()),
            MessageBarPage,
            InfoLabelPage,
            SpinButtonPage,
            ListPage,
            DropdownPage,
            CardPage,
            BreadcrumbPage,
            NavigationPage,
            new NavigationBarPage(),
            DrawerPage,
            new WidgetPage("관찰 범위", "Review available factories, example destinations, and areas awaiting verification.", catalog),
            new WidgetPage("측정 재사용", "Reuse layout measurements that did not change while continuing to handle values and input.", MeasurementPage),
            RepaintPage,
            MarkdownPage,
            new LocalizationPage(),
            .. GalleryComponentExamples.Create(services.ImageDecoder),
            .. layoutExamples,
            .. Fluent.MissingComponentNames.ToArray().Where(static component => component != "Toast").Select(static component => (IObserverPage)new WidgetPage(component,
                "Fluent 구성요소 구현 예정",
                Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                    Fluent.Subtitle1(GalleryText.Get("Planned component")),
                    Fluent.Body1(GalleryText.Get("The API and interactive examples for this component are planned.")),
                    Fluent.Body1(GalleryText.Get("The official component catalog guides this roadmap. Design and accessibility checks continue for the available examples.")))))
        ];
        _navigation = new(PageTitles, Fluent.MissingComponentNames.ToArray(), new UiBinding<string?>(() => _selection.Value, SelectRoute),
            layoutComponents : layoutExamples.Select(static page => page.Title),
            openSearchResult: OpenSearchResult, showLanding: key => _selection.Value = key);
        catalog.Connect(_navigation.Destinations, SelectRoute);
        _navigationDrawer = Fluent.Drawer(GalleryText.Get("Gallery navigation"), _navigation.Content,
            options : new(Extent : GalleryNavigation.PaneWidth, CloseLabel : GalleryText.Get("Close navigation"), ScrollBody : false));
        var title = Widget.Text(() => OperatingSystem.IsBrowser() ? GalleryText.Get("Duxel Gallery")
            : SelectedPage is null ? GalleryText.Get("Select a page") : _navigation.SelectedLabel);
        var navigationLabel = GalleryText.Get("Open navigation");
        _compactHeader = OperatingSystem.IsBrowser() && openSettings is not null
            ? Dux.Row(new(Spacing : 4, CrossAxisAlignment : UiCrossAxisAlignment.Center),
                HeaderButton<GalleryNavigationIcon>(navigationLabel, OpenNavigation), title,
                Dux.Expanded(new HeaderThemeSwitch(ThemeSwitch(compact: true), ThemeSwitch(showLabel: false, compact: true))),
                HeaderButton<SettingsTabIcon>(GalleryText.Get("Settings"), openSettings))
            : Dux.Row(new(Spacing : 12, CrossAxisAlignment : UiCrossAxisAlignment.Center),
                Widget.Button(navigationLabel, OpenNavigation), Dux.Expanded(title));
        _pageFrames = new GalleryPageFrame?[_pages.Length];
    }

    private UiWidget CreateOverview()
    {
        UiWidget Category(string title, string description, string route, string action)
        {
            var name = GalleryText.Get(title);
            return Fluent.Card(name,
                Dux.ConstrainedBox(Dux.Column(new(Spacing : 8, MainAxisSize : UiMainAxisSize.Min),
                    Widget.Text(name, UiTextRole.Subtitle),
                    Widget.Text(GalleryText.Get(description), UiTextRole.Description),
                    Widget.Button(GalleryText.Get(action), () => SelectRoute(route))),
                    new(MinHeight : 118, MaxWidth : float.PositiveInfinity, MaxHeight : float.PositiveInfinity, MinWidth : 0)),
                new(Appearance : UiCardAppearance.Outline, Width : 280));
        }

        var intro = GalleryText.Get("Build UI with Duxel");
        var browse = Widget.Button(GalleryText.Get("Feature index"), () => SelectRoute("관찰 범위"), UiButtonRole.Primary);
        var hero = Fluent.Card(intro,
            Dux.Padding(Dux.Column(new(Spacing : 12, MainAxisSize : UiMainAxisSize.Min, CrossAxisAlignment : UiCrossAxisAlignment.Stretch),
                Widget.Text(intro, UiTextRole.Title),
                Widget.Text(GalleryText.Get("Try Duxel controls, graphics, and document features, and inspect the C# examples."), UiTextRole.Description),
                Dux.Wrap(new(Spacing: 10, RunSpacing: 8), browse,
                    Widget.Button(GalleryText.Get("YAML playground"), () => SelectRoute(GalleryYamlPage.PageTitle)))), new(12)),
            new(Appearance : UiCardAppearance.FilledAlternative));

        return Dux.Padding(Dux.Column(new(Spacing : 24, MainAxisSize : UiMainAxisSize.Min,
            CrossAxisAlignment : UiCrossAxisAlignment.Stretch),
            hero,
            Dux.Column(new(Spacing : 12, MainAxisSize : UiMainAxisSize.Min),
                Widget.Text(GalleryText.Get("Where to start"), UiTextRole.Title),
                Dux.Wrap(new(Spacing : 16, RunSpacing : 16),
                    Category("Actions and navigation", "Build navigation with buttons, links, and menus.", "Button", "Explore Button"),
                    Category("Input and selection", "Try entering text, making selections, and adjusting values.", "Input", "Explore Input"),
                    Category("Content and lists", "Organize content with cards and lists.", "Card", "Explore Card"),
                    Category("Alerts and help", "Try dialogs and auxiliary panels.", "Dialog", "Explore Dialog"),
                    Category("Vector graphics", "Zoom and rotate SVGs and explore graphics examples.", "SVG", "Explore SVG"),
                    Category("Documents and editing", "Read and edit Markdown documents in real time.", "Markdown", "Explore Markdown"))),
            Widget.Text(GalleryText.Get("Choose a component from the navigation. Read or copy the C# source just below its example."), UiTextRole.Description)),
            new(0, 12, 8, 16));
    }

    internal void CopyPreferencesFrom(ObserverScreen previous)
    {
        _updateOnlyOnChange = previous._updateOnlyOnChange;
        _repaintHighlights.Value = previous._repaintHighlights.Value;
        GalleryTheme = previous.GalleryTheme;
        GlassRenderer = previous.GlassRenderer;
        _previewTheme = previous._previewTheme;
        _navigation.CopySearchFrom(previous._navigation);
    }

    // The localized title and the two navigation buttons take their natural
    // widths first. Drop just the visible switch caption if it won't fit.
    private sealed class HeaderThemeSwitch(UiWidget labeled, UiWidget compact)
        : UiArrangedChildrenWidget([labeled, compact])
    {
        // Measure the indicator without its label when space is tight. Keep
        // rendering the same control so resize preserves focus and capture.
        protected override bool PreserveChildOverflow => true;
        protected override bool ShouldRenderChild(int index) => index == 0;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            bounds.Clear();
            var space = context.LayoutConstraints;
            var size = context.MeasureConstrained(Children[0], new UiBoxConstraints());
            if (size.X > space.MaxWidth)
                size = context.MeasureConstrained(Children[1], new(0, space.MaxWidth, 0, space.MaxHeight));
            var box = space.Constrain(size);
            bounds[0] = new(context.RightToLeft ? 0 : box.X - size.X, (box.Y - size.Y) / 2, size.X, size.Y);
            return box;
        }
    }

    private static UiWidget HeaderButton<TIcon>(string label, Action action) where TIcon : IUiButtonIcon =>
        new UiButton<UiReleaseButtonBehavior, UiFluentIconButtonPresentation<UiFluentLargeButtonIconSize,
            UiFluentSubtleButtonAppearance, TIcon, UiButtonIconBefore>>(string.Empty, action)
            { AccessibleName = label, Size = new(44, 44) };

    private void OpenNavigation() => _navigationDrawer.Show();
    private void OpenSearchResult(string key)
    {
        SelectRoute(key);
        if (_compactNavigation && _navigationDrawer.IsOpen)
            _navigationDrawer.Close();
    }

    private void SelectRoute(string? value)
    {
        _navigation.MatchFilter(value);
        var changed = _selection.Value != value;
        _selection.Value = value;
        if (changed && _compactNavigation && _navigationDrawer.IsOpen) _navigationDrawer.Close();
    }

    private static readonly UiCompiledDesign MaterialLight = Material3Theme.Light;
    private static readonly UiCompiledDesign MaterialDark = Material3Theme.Dark;
    private static readonly UiCompiledDesign FluentLight = Fluent2Theme.Light;
    private static readonly UiCompiledDesign FluentDark = Fluent2Theme.Dark;

    private static readonly GlassTheme AppKitDark = GlassTheme.Dark with { ControlRenderer = GlassControlRenderer.AppKit };
    private static readonly GlassTheme AppKitLight = GlassTheme.Light with { ControlRenderer = GlassControlRenderer.AppKit };

    private UiControlThemeScope BeginTheme(UiImmediateContext ui, UiWidgetThemeInfo theme, bool dark)
    {
        if (theme == GlassTheme.Widgets)
        {
            bool native = GlassRenderer == GlassControlRenderer.AppKit;
            return _glassScope.Begin(ui, dark ? native ? AppKitDark : GlassTheme.Dark : native ? AppKitLight : GlassTheme.Light);
        }
        if (theme == Material3Theme.Widgets) return ui.UseWidgetTheme(dark ? MaterialDark : MaterialLight);
        if (theme == Fluent2Theme.Widgets) return ui.UseWidgetTheme(dark ? FluentDark : FluentLight);
        return ui.UseWidgetTheme(theme.Compile(dark ? UiSystemColorScheme.Dark : UiSystemColorScheme.Light, ui.SystemAppearance));
    }

    public override void Render(UiImmediateContext ui)
    {
        var galleryTheme = GalleryTheme;
        var glass = galleryTheme == GlassTheme.Widgets;
        var dark = ui.GetStyle().FluentColorScheme == UiFluentColorScheme.Dark;
        using var shell = BeginTheme(ui, galleryTheme, dark);
        int presentation = glass ? 2 : galleryTheme == Material3Theme.Widgets ? 1 : 0;
        _navigation.ApplyShell(presentation);
        foreach (var choice in _themedControls) choice.Select(presentation);
        ui.EnableRootViewportContentLayout(contentPadding: ContentInset);
        _currentUi = ui;
        bool rateChanged = false;
        if (ui.IsPresentationPass)
        {
            if (_firstFrameStart == 0)
                _firstFrameStart = System.Diagnostics.Stopwatch.GetTimestamp();
            else if (_fps is null)
            {
                // Font loading and initial GPU resource creation belong to the first
                // frame, not the running cadence. Show the cost until a sample is ready.
                double elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(_firstFrameStart).TotalSeconds;
                double first = Math.Max(0, elapsed - ui.HostIdleWaitSeconds);
                var milliseconds = (first * 1000).ToString("F0");
                _performance = GalleryText.Format("First frame {0} ms", milliseconds);
                _briefStatus = milliseconds + " ms";
                _fps = new();
                rateChanged = true;
            }
            else if (_fps.TickExcludingIdle(ui.HostIdleWaitSeconds) is { Updated: true } fps)
            {
                _performance = $"{fps.Fps:F1} FPS · {fps.ElapsedSeconds * 1000d / fps.Frames:F2}ms";
                _briefStatus = $"{fps.Fps:F0} FPS";
                rateChanged = true;
            }
        }
        var metrics = ui.GetRendererFrameMetrics();
        if (_rendererStatus.Length == 0 || (rateChanged && !_repaintHighlights.Value && !FreezeDiagnosticText))
        {
            var rate = _performance;
            if (metrics.DisplayedSequence is { } displayed)
            {
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                var actual = _displaySampleTime == 0 || displayed == 0 || displayed < _displaySample
                    ? "—" : ((displayed - _displaySample) / System.Diagnostics.Stopwatch.GetElapsedTime(_displaySampleTime, now).TotalSeconds).ToString("F0");
                rate = $"UI {rate} · " + GalleryText.Format("Metal {0} FPS", actual);
                _displaySample = displayed;
                _displaySampleTime = now;
            }
            _rateStatus = rate;
            _rendererStatus = $"{rate} | P {metrics.PresentationSequence} · D {metrics.DrawCalls} · U {(metrics.DynamicUploadBytes + metrics.StagingUploadBytes) / 1024d:F1}KB · C {metrics.ResidentHits}";
        }
        var controlsInTitleBar = RenderTitleBar(ui, out var statusInTitleBar);
        var origin = ui.GetCursorScreenPos();
        var available = ui.GetContentRegionAvail();
        if (galleryTheme != Fluent2Theme.Widgets && ui.IsPresentationPass)
        {
            var region = new UiRect(origin.X-8,origin.Y-8,available.X+16,available.Y+16);
            ui.GetWindowDrawList().AddRectFilled(region,ui.GetStyle().WindowBg,ui.WhiteTextureId,region);
        }
        _compactNavigation = available.X + 16 <= 640
            || OperatingSystem.IsBrowser() && available.Y <= 480 && available.X < 1000;
        var compactBrowser = OperatingSystem.IsBrowser() && _compactNavigation && _settings is not null;
        BeginNavigationProfile();
        if (_compactNavigation)
        {
            _compactHeader.Render(ui);
            origin = ui.GetCursorScreenPos();
            _navigation.PrepareOverlay();
            _navigationDrawer.Render(ui);
            ui.SetCursorScreenPos(origin);
        }
        else
        {
            if (_navigationDrawer.IsOpen) _navigationDrawer.Close();
            var navigationWidth = MathF.Min(OperatingSystem.IsMacOS() ? 274 : GalleryNavigation.PaneWidth, MathF.Max(112, available.X * .27f));
            if (glass) _glassScope.PaintSidebar(ui,new(origin.X-8,origin.Y-8,navigationWidth+14,available.Y+16));
            _navigation.Render(ui, new(navigationWidth, MathF.Max(0, available.Y)));
            var contentX = origin.X + navigationWidth + 28;
            if (!glass)
                ui.GetWindowDrawList().AddRectFilled(new(contentX - 14, origin.Y, 1, MathF.Max(0, available.Y)),
                    ui.GetColorU32(UiStyleColor.Separator), ui.WhiteTextureId);
            ui.SetCursorScreenPos(new(contentX, origin.Y));
        }
        BeginToolbarProfile();
        if (!compactBrowser && _toolbar is { } toolbar && _toolbarScroll is { } scroll && _headerActions is { } header)
        {
            var loose = new UiBoxConstraints(0, float.PositiveInfinity, 0, float.PositiveInfinity);
            var themeSize = header.Child!.MeasureConstrained(ui, loose);
            var viewportWidth = MathF.Max(1, ui.GetContentRegionAvail().X - themeSize.X - ToolbarSpacing);
            // Switches vary by language, theme and text scale. Shorten the
            // counters first and keep a stable width as the numbers change.
            var switchWidth = _toolbarSwitches!.MeasureConstrained(ui, loose).X + 16;
            var showMetal = metrics.DisplayedSequence.HasValue;
            var toolbarWidth = MathF.Max(viewportWidth, switchWidth + (showMetal ? 240 : 64) * ui.TextScale);
            var counterWidth = (toolbarWidth - switchWidth) / ui.TextScale;
            _toolbarSummary = counterWidth < 148 && !showMetal ? _briefStatus
                : counterWidth < (showMetal ? 460 : 320) ? _rateStatus : null;
            // Center both groups on the controls, excluding the space reserved
            // below the scrolling group for a horizontal scrollbar.
            toolbar.Options = new(toolbarWidth, toolbarWidth, themeSize.Y, float.PositiveInfinity);
            var toolbarSize = toolbar.MeasureConstrained(ui, loose);
            var gutter = viewportWidth < toolbarWidth ? ui.ScrollViewScrollbarThickness : 0;
            header.Options = new(0, 0, 0, gutter);
            scroll.Options = new(UiScrollAxis.Horizontal, Width: viewportWidth, Height: toolbarSize.Y + gutter);

            // The native caption already owns its separator and bottom inset.
            // Give the in-page toolbar the same geometry without adding a layout
            // row for the rule. A larger text size or a scrollbar can extend it.
            var start = ui.GetCursorScreenPos();
            var top = _compactNavigation ? start.Y : start.Y - ContentInset;
            var height = MathF.Max(TitleBarHeight, toolbarSize.Y);
            var bottom = top + height + gutter;
            var width = ui.GetContentRegionAvail().X;
            // The rule belongs to the background, just as in the native title
            // bar. A glass thumb can then sample it without repainting it.
            if (ui.IsPresentationPass)
                ui.GetWindowDrawList().AddRectFilled(new(start.X, bottom - 1, width, 1),
                    ui.GetColorU32(UiStyleColor.Border), ui.WhiteTextureId);
            ui.SetCursorScreenPos(new(start.X, top + (height - toolbarSize.Y) * .5f));
            _options.Render(ui);
            ui.SetCursorScreenPos(new(start.X, bottom + ContentInset));
        }
        else if (!controlsInTitleBar && !compactBrowser)
            _options.Render(ui);
        if (!statusInTitleBar)
            _pageStatus?.Render(ui);
        ui.SetRepaintHighlights(_repaintHighlights.Value);
        if (ui.IsPresentationPass) ReleaseLabTextures(ui, SelectedPage);
        BeginPageProfile();
        for (var index = 0; index < _pages.Length; index++)
        {
            if (SelectedPage == _pages[index].Title)
            {
                var page = _pages[index];
                var (design, selectable) = ThemeForPage(page.Title);
                using var content = design == galleryTheme ? default : BeginTheme(ui, design, dark);
                ui.SetTargetFrameRate(page is WindpostPage windpost ? windpost.TargetFrameRate : 0);
                var frame = _pageFrames[index] ??= new GalleryPageFrame(page, _navigation.LabelForPage(page.Title),
                    _navigation.ApisForPage(page.Title), selectable ? _widgetTheme : null);
                frame.SetHeaderSpacing(design == GlassTheme.Widgets ? 14 : 28);
                if (!_navigationDrawer.IsOpen && _settings?.IsOpen != true)
                    frame.Navigate(ui);
                PageOrigin = ui.GetCursorScreenPos();
                _navigation.RenderPanel(ui, page.Title, frame.RenderPanel, navigationVisible : !_compactNavigation);
                break;
            }
        }
        _settings?.Render(ui);
        EndRenderProfile();
    }

    private bool RenderTitleBar(UiImmediateContext ui, out bool statusInTitleBar)
    {
        statusInTitleBar = false;
        if (_windowTitle is not { } title || !ui.TryGetCaptionButtonBounds(out var caption))
            return false;

        const float iconX = 14, iconSize = 22, titleX = 46, rightGap = 12;
        var viewport = ui.GetMainViewport();
        var bar = new UiRect(0, 0, viewport.Size.X, TitleBarHeight);
        // Native caption coordinates can reflect a new window size one frame before the UI layout does.
        var layoutRight = ui.GetCursorScreenPos().X + ui.GetContentRegionAvail().X;
        var captionLeft = Math.Clamp(caption.X, 0, MathF.Max(0, MathF.Min(viewport.Size.X, layoutRight) - caption.Width));
        var titleClip = new UiRect(0, 0, captionLeft, TitleBarHeight);
        var draw = ui.GetBackgroundDrawList();
        draw.AddRectFilled(bar, ui.GetColorU32(UiStyleColor.TitleBgActive), ui.WhiteTextureId, bar);
        draw.AddRectFilled(new(0, TitleBarHeight - 1, bar.Width, 1), ui.GetColorU32(UiStyleColor.Border), ui.WhiteTextureId, bar);
        if (ui.TryGetWindowIcon(out var icon))
        {
            icon.Prepare(ui, UiImageEffects.Default);
            var iconY = (TitleBarHeight - iconSize) * .5f;
            draw.AddImage(icon.TextureId, new(iconX, iconY), new(iconX + iconSize, iconY + iconSize),
                new(0, 0), new(1, 1), new(0xffffffff), titleClip);
        }
        var titleSize = title.MeasureConstrained(ui, new(0, MathF.Max(0, captionLeft - titleX), 0, TitleBarHeight));
        ui.SetCursorScreenPos(new(titleX, (TitleBarHeight - titleSize.Y) * .5f));
        ui.PushClipRect(titleClip, true);
        try { title.Render(ui); }
        finally { ui.PopClipRect(); }

        var controlsRight = captionLeft - rightGap;
        var available = MathF.Max(0, controlsRight - titleX - titleSize.X - 32);
        var controlsSize = _options.MeasureConstrained(ui, new(0, float.PositiveInfinity, 0, float.PositiveInfinity));
        // A Material switch reserves the full 48-point hit area even though
        // the painted track is smaller. Keep that area intact in the caption.
        var fits = controlsSize.X <= available && controlsSize.Y <= TitleBarHeight;
        var controlsLeft = fits ? controlsRight - controlsSize.X : captionLeft;
        if (fits)
        {
            ui.SetCursorScreenPos(new(controlsLeft, (TitleBarHeight - controlsSize.Y) * .5f));
            _options.Render(ui);
        }
        if (_pageStatus is { } status)
        {
            var statusLeft = titleX + titleSize.X + ToolbarSpacing;
            var statusSize = status.MeasureConstrained(ui, new(0, float.PositiveInfinity, 0, float.PositiveInfinity));
            // Reserve width for changing counters so the status does not jump between rows during rendering.
            statusInTitleBar = statusLeft + MathF.Max(statusSize.X, 320) + ToolbarSpacing <= controlsLeft
                && statusSize.Y <= TitleBarHeight - 4;
            if (statusInTitleBar)
            {
                ui.SetCursorScreenPos(new(statusLeft, (TitleBarHeight - statusSize.Y) * .5f));
                status.Render(ui);
            }
        }
        ui.SetTitleBarDragRegions([new(0, 0, controlsLeft, TitleBarHeight)]);
        ui.SetViewportTopInset(TitleBarHeight);
        ui.EnableRootViewportContentLayout(contentPadding: ContentInset);
        return fits;
    }

    public void Dispose()
    {
        _glassScope.Dispose();
        _navigationDrawer.Dispose();
        _compactHeader.Dispose();
        _navigation.Dispose();
        _options.Dispose();
        _pageStatus?.Dispose();
        _windowTitle?.Dispose();
        _settings?.Dispose();
        foreach (var frame in _pageFrames) frame?.Dispose();
        foreach (var page in _pages)
            page.Dispose();
    }
}
