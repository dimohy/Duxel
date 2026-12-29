using Duxel.Core;

namespace Duxel.Gallery;

/// <summary>Owns only presentation slots; the persistent example page is borrowed.</summary>
internal sealed class GalleryPageFrame : IDisposable
{
    private readonly UiPadding _header;
    private readonly IObserverPage _page;
    private readonly UiWidget _root;
    internal UiScrollView? ExampleScroll => _root as UiScrollView;
    private readonly ExampleHost? _body;
    private enum View { Example, Reference, Yaml }
    private GalleryApiReference? _reference;
    private GalleryYamlEditor? _yaml;
    private View _current, _forward;
    private readonly string? _source;
    internal string? Source => _samples is null ? _codeView?.Code : string.Join("\n\n", _samples.Select(sample => sample.Source));
    private readonly UiCodeView? _codeView;
    private readonly IReadOnlyList<IGallerySample>? _samples;
    internal (int Measure, int Paint, int Parse) CodeDiagnostics
    {
        get
        {
            if (_samples is not null)
            {
                var measure = 0; var paint = 0; var parse = 0;
                for (var i = 0; i < _samples.Count; i++)
                {
                    var sampleMetrics = _samples[i].Metrics;
                    measure += sampleMetrics.MeasurementBuilds; paint += sampleMetrics.PaintBuilds; parse += sampleMetrics.SyntaxParses;
                }
                return (measure, paint, parse);
            }
            if (_codeView is null) return default;
            var metrics = _codeView.Metrics;
            return (metrics.MeasurementBuilds, metrics.PaintBuilds, metrics.SyntaxParses);
        }
    }
    internal Action<UiImmediateContext> RenderPanel { get; }

    internal GalleryPageFrame(IObserverPage page, string? navigationLabel = null, string[]? apis = null,
        UiBinding<string?>? widgetTheme = null)
    {
        _page = page;
        RenderPanel = Render;
        var label = navigationLabel ?? GalleryText.PageTitle(page.Title);
        var title = Widget.Text(label, UiTextRole.Title);
        var actions = new List<UiWidget>();
        if (widgetTheme is not null && page is not (SharedWidgetsPage or GalleryYamlPage))
            actions.Add(SharedWidgetsPage.ThemePicker(widgetTheme));
        if (apis is { Length: > 0 })
            actions.Add(Widget.Button(GalleryText.Get("API reference"), () =>
            {
                _reference ??= new(apis, page.Description, Example, Back);
                Open(View.Reference);
            }));
        if (apis is not null && GalleryYamlLesson.For(page.Title, apis) is { } lesson)
            actions.Add(Widget.Button(GalleryText.Get("Edit YAML"), () =>
            {
                _yaml ??= new(lesson, Back, widgetTheme);
                Open(View.Yaml);
            }));
        actions.Add(new UiCopyButton(() => GalleryPageSource.FullImplementation(page),
            GalleryText.Get("Copy full page C#"), GalleryText.Get("Copied"),
            showHoverHint : true, position : UiPopupPosition.BelowEnd));
        var heading = Dux.Wrap(new(Spacing: 12, RunSpacing: 8, Alignment: UiMainAxisAlignment.SpaceBetween,
            CrossAlignment: UiWrapCrossAlignment.Center), title,
            Dux.Wrap(new(Spacing: 8, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center), [.. actions]));
        var header = string.IsNullOrWhiteSpace(page.Description)
            ? (UiWidget)heading
            : Dux.Column(new(Spacing : 6, MainAxisSize : UiMainAxisSize.Min, CrossAxisAlignment : UiCrossAxisAlignment.Stretch),
                heading, Widget.Text(GalleryText.Get(page.Description), UiTextRole.Description));
        _header = Dux.Padding(header, new(Bottom: 28));
        if (page is IGallerySourcePage { HasInlineSamples: true } inline)
            _samples = inline.Samples;
        if (page is IObserverDocumentPage)
        {
            // The document viewport scrolls its header and examples together.
            _root = _header;
            return;
        }
        _body = new ExampleHost(this);
        UiWidget body = _body;
        if (_samples is null && HasSource(page.Title))
        {
            _source = GalleryPageSource.For(page);
            _codeView = GallerySample.InlineCode(_source, localize: page is not LocalizationPage);
            body = Dux.Column(new(Spacing : 16, MainAxisSize : UiMainAxisSize.Min,
                CrossAxisAlignment : UiCrossAxisAlignment.Stretch), _body, _codeView);
        }
        var sections = Dux.Column(new(MainAxisSize: UiMainAxisSize.Min,
            CrossAxisAlignment: UiCrossAxisAlignment.Stretch), _header, body);
        var scroll = Dux.ScrollView(sections, new UiScrollOptions { StableScrollbarGutter = true });
        scroll.AccessibleName = GalleryText.Get("Gallery page");
        _root = scroll;
    }
    internal static bool HasSource(string title) => title is not ("개요" or "관찰 범위") && !Fluent.MissingComponentNames.Contains(title);
    private string? Example(string key)
    {
        var code = GalleryApiCalls.For(key) ?? _samples?.Select(s => s.Source)
            .Where(source => source.Contains(key, StringComparison.Ordinal) && !source.Contains("namespace Duxel.Gallery", StringComparison.Ordinal))
            .MinBy(source => source.Length);
        if (code is null) return null;
        var imports = GalleryApiGuide.Imports(key).Split('\n').Where(i => !code.Contains(i, StringComparison.Ordinal));
        var prefix = string.Join("\n", imports);
        return prefix.Length == 0 ? code : prefix + "\n\n" + code;
    }

    // Each page has one example and one active detail. Keep the instantiated views
    // so returning to a search or an edited YAML draft also restores its state.
    private void Open(View detail)
    {
        _current = detail;
        _forward = View.Example;
    }

    private void Back()
    {
        if (_current == View.Example) return;
        _forward = _current;
        _current = View.Example;
    }

    internal void SetHeaderSpacing(float spacing)
    {
        if (_header.Options.Bottom != spacing) _header.Options = new(Bottom: spacing);
    }

    internal void Navigate(UiImmediateContext ui)
    {
        if (!ui.IsHostWindowActive) return;
        var modifiers = ui.GetKeyModifiers();
        if (_current != View.Example)
        {
            if (modifiers == KeyModifiers.None && ui.Shortcut(UiKey.BrowserBack) ||
                modifiers == KeyModifiers.Alt && ui.Shortcut(UiKey.LeftArrow, KeyModifiers.Alt))
                Back();
        }
        else if (_forward != View.Example &&
            (modifiers == KeyModifiers.None && ui.Shortcut(UiKey.BrowserForward) ||
             modifiers == KeyModifiers.Alt && ui.Shortcut(UiKey.RightArrow, KeyModifiers.Alt)))
            Open(_forward);
    }

    internal void Render(UiImmediateContext ui)
    {
        // A standalone page can be hosted without the Gallery shell. Use
        // the referenced platform package when no design was installed.
        using var standalone = ui.GetStyle().WidgetSet is null
            ? ui.UseWidgetTheme(Widget.DefaultTheme.Compile(ui.GetStyle().FluentColorScheme == UiFluentColorScheme.Dark
                ? UiSystemColorScheme.Dark : UiSystemColorScheme.Light, ui.SystemAppearance))
            : default;
        if (_current == View.Yaml)
        {
            _yaml!.Render(ui);
            return;
        }
        if (_current == View.Reference)
        {
            _reference!.Render(ui);
            return;
        }
        if (_page is IObserverNaturalPage prepared) prepared.PrepareContent(ui);
        if (_samples is not null && _page is IGallerySourcePage { SynchronizesOwnSources: false })
            foreach (var sample in _samples) sample.SynchronizeSource();
        if (_page is IObserverDocumentPage document)
        {
            document.RenderDocument(ui, _root);
        }
        else if (_body is { } body)
        {
            body.ViewportHeight = ui.GetContentRegionAvail().Y;
            _root.Render(ui);
        }
        if (_page is IObserverNaturalPage natural) natural.RenderOverlays(ui);
    }
    private void RenderExample(UiImmediateContext ui)
    {
        if (_page is not IObserverNaturalPage natural) { _page.Render(ui); return; }
        var content = natural.MeasureRoot;
        while (content is UiScrollView scroll) content = scroll.Child;
        content.Render(ui);
    }
    private UiWidget? NaturalContent
    {
        get
        {
            var content = (_page as IObserverNaturalPage)?.MeasureRoot;
            while (content is UiScrollView scroll) content = scroll.Child;
            return content;
        }
    }
    private sealed class ExampleHost : UiControlWidget
    {
        private readonly GalleryPageFrame _frame;
        private readonly UiViewHost _host;
        internal float ViewportHeight { get; set; }
        internal ExampleHost(GalleryPageFrame frame)
        {
            _frame = frame;
            _host = new(new UiView(frame.RenderExample));
        }
        protected override UiVector2 MeasureContent(UiControlContext context) => _frame.NaturalContent is { } natural
            ? context.MeasureConstrained(natural, new(0, context.LayoutConstraints.MaxWidth, 0, float.PositiveInfinity))
            : new(context.LayoutConstraints.MaxWidth, ViewportHeight);
        protected override void RenderControl(UiImmediateContext ui) => _host.Render(ui);
        protected override void OnDispose() => _host.Dispose();
    }
    public void Dispose()
    {
        _reference?.Dispose();
        _yaml?.Dispose();
        _root.Dispose();
    }
}

internal static class GalleryPageSource
{
    internal static string OmitCommonImport(string source)
    {
        const string import = "using Duxel.Core;";
        var offset = 0;
        while (offset < source.Length)
        {
            var end = source.IndexOf('\n', offset);
            if (end < 0) end = source.Length;
            var line = source.AsSpan(offset, end - offset).Trim();
            if (line.SequenceEqual(import))
                return source.Remove(offset, Math.Min(end + 1, source.Length) - offset).TrimStart('\r', '\n');
            if (!line.IsEmpty && !line.StartsWith("using ")) break;
            offset = end + 1;
        }
        return source;
    }
    private static readonly Dictionary<string, string> Cache = new(StringComparer.Ordinal);
    private static readonly Lazy<string> MaterialWidgetImplementation = new(() => ReadFiles(
        [nameof(MaterialWidgetPage), nameof(MaterialWidgetExamples), nameof(GalleryMaterialPreview)]));

    internal static string FullImplementation(IObserverPage page)
    {
        if (page is MaterialWidgetPage)
            return MaterialWidgetImplementation.Value;
        var main = ImplementationFile(page);
        string[] files = page.Title switch
        {
            _ when page is DeskWidgetPage => [main, nameof(DeskSettings), "DeskPreviews"],
            _ when page is GlassWidgetPage => [main, nameof(GlassGallery), nameof(GlassPreview), nameof(GalleryChoice),
                nameof(GlassExamples), "GlassActions", "GlassButtonVariants", "GlassGroupVariants",
                "GlassContent", "GlassBadgeVariants", "GlassStaticCards", "GlassCompositionVariants", "GlassFields",
                "GlassFieldVariants", "GlassMenus", "GlassDialogs", "GlassOverlayVariants", "GlassEffects",
                nameof(DeskSettings), "DeskPreviews"],
            _ when page is OrderDeskPage => [main, nameof(CafeArtwork), nameof(GalleryWorkspaceBody), nameof(GalleryMaterialPreview)],
            _ when page is SupportInboxPage => [main, nameof(GalleryWorkspaceBody)],
            _ when page is MoonlakePage => [main, "RegattaRace", "GameInput", "FixedStepClock", "InputTape", "MoonlakeRegatta", "MoonlakeBoat", "MoonlakeCourse", "MoonlakeScene", "MoonlakeLandscape"],
            _ when page is GalleryYamlPage => [main, "GalleryYamlLessons", nameof(GalleryYamlPreview),
                nameof(GalleryYamlRuntime), "GalleryYamlBuiltIns", "GalleryYamlDocument", nameof(GalleryYamlCursor), nameof(GalleryYamlCompletions)],
            _ when page is WindpostPage wind => [main, wind.SceneSource, "SceneEffects", "Camera3D", "MeshBatch", "MeshBuilder", nameof(RenderLabPage)],
            _ when page is RenderLabPage lab => [main, lab.SceneSource, nameof(RenderLabPage)],
            _ when page is ImmediateControlsPage => [main, nameof(SampleScreen), "SampleScreen.Basics", "SampleScreen.Numbers",
                "SampleScreen.Choices", "SampleScreen.Containers", "SampleScreen.Input", nameof(ImGuiExamples), nameof(ImmediateSampleSection)],
            "Animation" => [main, nameof(MotionPreview), nameof(RotationMotionPreview),
                nameof(ScrollbarMotionPreview), nameof(PresenceMotionPreview)],
            "갱신 관찰" => [main, nameof(RepaintExperiment)],
            "SVG" => [main, nameof(SvgBrowserGallery), nameof(SvgBrowserPair), nameof(SvgExampleSource)],
            "Material 3" => [main, nameof(GalleryMaterialPreview)],
            _ => [main]
        };
        return ReadFiles(files);
    }

    private static string ReadFiles(string[] files) => files.Length == 1 ? ReadRaw(files[0]) : string.Join("\n\n",
            files.Select(file => "// " + file + ".cs\n" + ReadRaw(file)));

    internal static string For(IObserverPage page)
    {
        if (page is ComponentExamplePage example) return example.Source;
        if (Fluent.MissingComponentNames.Contains(page.Title)) return "// " + GalleryText.Get("No runnable example is available yet.");
        var file = page.Title == "갱신 관찰" ? nameof(RepaintExperiment) : ImplementationFile(page);
        var source = Read(file);
        if (file is nameof(VirtualGridPage) or nameof(FileDialogsPage))
        {
            source = GallerySample.LocalizeSource(source);
            var title = "public string Title => ";
            source = source.Replace(title + GallerySample.String(page.Title),
                title + GallerySample.String(GalleryText.PageTitle(page.Title)), StringComparison.Ordinal);
        }
        if (file == nameof(FileDialogsPage))
            source = source.Replace(nameof(GalleryText) + "." + nameof(GalleryText.RegionalCultureName),
                GallerySample.String(GalleryText.RegionalCultureName), StringComparison.Ordinal);
        return source;
    }

    private static string ImplementationFile(IObserverPage page) => page.Title switch
        {
            _ when page is ComponentExamplePage => nameof(GalleryComponentExamples),
            _ when page is GlassWidgetPage => nameof(GlassWidgetPage),
            _ when page is DeskWidgetPage => nameof(DeskGallery),
            "개요" => "ObserverScreen",
            "기존 API" => "ObserverPage",
            "Fluent" => "ControlsPage",
            "Material 3" => nameof(Material3Page),
            "평가" or "타이포그래피" => "FluentPages",
            "입력·IME" => "EditingPage",
            "Tooltip" => "TooltipPage",
            "컨테이너" => "LayoutPage",
            "배치 통합" => "LayoutIntegrationPage",
            "접기·펼치기" => "AccordionPage",
            "스켈레톤" => "SkeletonPage",
            "관찰 범위" => "CatalogPage",
            "측정 재사용" => "MeasurementPage",
            "가상 목록" => "VirtualPage",
            "가상 그리드" => "VirtualGridPage",
            "파일 대화 상자" => "FileDialogsPage",
            "렌더링" => "RenderingPage",
            "SVG" => "SvgPage",
            "위젯 배치" => "WidgetLayoutPage",
            "아바타" => "AvatarPage",
            "아바타 그룹" => "AvatarGroupPage",
            "인물 정보" => "PersonaPage",
            "검색 입력" => "SearchBoxPage",
            "도구 모음" => "ToolbarPage",
            "팝업 입력" => "PopupInputPage",
            "Popover" => "PopoverPage",
            "대화 상자" => "DialogPage",
            "메시지 표시" => "MessageBarPage",
            "추가 정보" => "InfoLabelPage",
            "숫자 입력" => "SpinButtonPage",
            "목록" => "ListPage",
            "선택 목록" => "DropdownPage",
            "카드" => "CardPage",
            "경로" => "BreadcrumbPage",
            "탐색 메뉴" => "NavigationPage",
            "보조 패널" => "DrawerPage",
            "갱신 관찰" => nameof(RepaintPage),
            "Markdown" => "MarkdownPage",
            "Localization" => "LocalizationPage",
            _ when page is WidgetPage => nameof(ObserverScreen),
            _ => page.GetType().Name
        };

    internal static string Declaration(string file)
    {
        var source = Read(file).TrimStart();
        const string header = "namespace Duxel.Gallery;";
        if (!source.StartsWith(header, StringComparison.Ordinal))
            throw new InvalidOperationException("Gallery declaration files must contain the common Core import, Gallery namespace and complete declarations : " + file);
        return source[header.Length..].Trim();
    }
    private static string Read(string file)
    {
        if (Cache.TryGetValue(file, out var source)) return source;
        source = OmitCommonImport(ReadRaw(file));
        Cache.Add(file, source);
        return source;
    }

    internal static string ReadRaw(string file) => ReadAsset(file + ".cs");

    internal static string ReadAsset(string file)
    {
        using var stream = GalleryResource.Open("GallerySource." + file)
            ?? throw new InvalidOperationException("Gallery source resource is missing : " + file);
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }
}
