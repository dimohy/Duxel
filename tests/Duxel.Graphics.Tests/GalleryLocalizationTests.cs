using System.Globalization;
using Duxel.App;
using Duxel.Core;
using Duxel.Gallery;

internal static class GalleryLocalizationTests
{
    internal static void Run(Action<bool, string> check)
    {
        var catalog = new UiLocalization([("fr", "Amount: {0:N2}", "Montant : {0:N2}"), ("ja", "Settings", "設定")]);
        var region = CultureInfo.GetCultureInfo("fr-CA");
        check(catalog.TryGetText("Amount: {0:N2}", region, out var template) && template == "Montant : {0:N2}",
            "Duxel localization resolves the parent culture");
        check(catalog.Format("Amount: {0:N2}", region, 1234.5) == string.Format(region, template!, 1234.5),
            "Duxel localization formats arguments in the requested culture");
        check(catalog.GetText("Settings", region) == "Settings", "Duxel localization uses the source when no translation exists");

        foreach (var (language, fluent, material) in new[]
        {
            (GalleryLanguage.English, "56 Fluent 2 widgets", "120 Material 3 widgets"),
            (GalleryLanguage.Korean, "Fluent 2 위젯 56개", "Material 3 위젯 120개"),
            (GalleryLanguage.Japanese, "Fluent 2 ウィジェット 56 件", "Material 3 ウィジェット 120 件"),
            (GalleryLanguage.SimplifiedChinese, "56 个 Fluent 2 小部件", "120 个 Material 3 小部件")
        })
        {
            using var locale = GalleryText.Use(language);
            check(GalleryText.Format("{0} Fluent 2 widgets", 56) == fluent &&
                GalleryText.Format("{0} Material 3 widgets", 120) == material,
                "Gallery labels each widget catalog in " + language);
        }

        foreach (var (language, dialog, messageBar, avatarGroup) in new[]
        {
            (GalleryLanguage.English, "Dialogs", "Message bars", "Avatar groups"),
            (GalleryLanguage.Japanese, "ダイアログ", "メッセージバー", "アバターグループ"),
            (GalleryLanguage.SimplifiedChinese, "对话框", "消息栏", "头像组")
        })
        {
            using var locale = GalleryText.Use(language);
            var titles = CatalogPage.Groups.Select(group => GalleryText.PageTitle(group.Page)).ToArray();
            check(titles.All(title => !title.Any(character => character is >= '\uAC00' and <= '\uD7A3'))
                && titles.Contains(dialog) && titles.Contains(messageBar) && titles.Contains(avatarGroup),
                "Feature index localizes every factory group heading in " + language);
        }

        foreach (var (language, field, multiline, country, container) in new[]
        {
            (GalleryLanguage.English, "Enter at least two characters.", "First line\nSecond line", "United States", "Maximum container width: {0:F0} px"),
            (GalleryLanguage.Korean, "두 글자 이상 입력하세요.", "첫 줄\n둘째 줄", "미국", "부모 최대 폭 {0:F0}px"),
            (GalleryLanguage.Japanese, "2 文字以上入力してください。", "1 行目\n2 行目", "米国", "親コンテナーの最大幅：{0:F0} px"),
            (GalleryLanguage.SimplifiedChinese, "请输入至少两个字符。", "第一行\n第二行", "美国", "父容器最大宽度：{0:F0} px")
        })
        {
            using var locale = GalleryText.Use(language);
            foreach (var example in GalleryComponentExamples.Create(ObserverServices.CreateWindows().ImageDecoder))
            {
                using var page = example;
                var description = GalleryText.Get(page.Description);
                var samples = ((IGallerySourcePage)page).Samples.Select(sample => sample.Source).ToArray();
                check(!string.IsNullOrWhiteSpace(description) && !ContainsHangul(page.Description)
                    && (language == GalleryLanguage.Korean || !ContainsHangul(description))
                    && (language != GalleryLanguage.English || description == page.Description),
                    $"{page.Title} has a localized description in {language}");
                check(samples.All(source => !source.Contains("GalleryText.Get", StringComparison.Ordinal)
                    && (language == GalleryLanguage.Korean || !ContainsHangul(source))),
                    $"{page.Title} exposes self-contained localized C# in {language}");

                var expectedSourceText = page.Title switch
                {
                    "Field" => field,
                    "Textarea" => multiline,
                    "Dropdown" => country,
                    "RadioGroup" => container,
                    _ => null
                };
                if (page.Title == "Menu")
                {
                    string[] labels = language switch
                    {
                        GalleryLanguage.English => ["Export", "Export as PDF", "Export as PNG"],
                        GalleryLanguage.Korean => ["내보내기", "PDF로 내보내기", "PNG로 내보내기"],
                        GalleryLanguage.Japanese => ["エクスポート", "PDF としてエクスポート", "PNG としてエクスポート"],
                        GalleryLanguage.SimplifiedChinese => ["导出", "导出为 PDF", "导出为 PNG"],
                        _ => throw new ArgumentOutOfRangeException(nameof(language))
                    };
                    check(samples.Any(source => source.Contains("Fluent.MenuButton(", StringComparison.Ordinal)
                        && labels.All(label => source.Contains(GallerySample.String(label), StringComparison.Ordinal))),
                        $"Menu includes its export button and both localized commands in the copied C# in {language}");
                }

                if (expectedSourceText is not null)
                    check(samples.Any(source => source.Contains(GallerySample.String(expectedSourceText), StringComparison.Ordinal)),
                        $"{page.Title} includes the expected localized label or value in {language}");
            }
        }

        using (GalleryText.Use(GalleryLanguage.English))
            check(GalleryText.Get("Example language") == "Example language", "English is the source and fallback language");
        using (GalleryText.Use(GalleryLanguage.Korean))
            check(GalleryText.Get("Example language") == "예제 언어", "Gallery translates an English source phrase to Korean");

        VerifyNavigationAndSelection(check);
        VerifyMenuSearch(check);

        VerifyInputExampleSources(check);

        VerifyOverlayExampleSources(check);

        using (GalleryText.Use(GalleryLanguage.Korean))
        {
            var yaml = GallerySample.LocalizeYaml(GalleryPageSource.ReadAsset("CustomCarouselViewport.duxel"));
            check(yaml.Contains("DemoScroll.HorizontalViewport:", StringComparison.Ordinal) &&
                  yaml.Contains("outerOffset: { bind: FreeScrollOffset }", StringComparison.Ordinal) &&
                  yaml.Contains("label: \"자유 스크롤\"", StringComparison.Ordinal) &&
                  yaml.Contains("title: \"" + GalleryText.Get("Forest") + "\"", StringComparison.Ordinal),
                "The custom viewport displays Korean YAML without rewriting the widget or binding identifiers");
            using var sample = MaterialWidgetExamples.All.Single(example => example.Name == "Carousel in a custom viewport").CreateSample();
            check(sample.Source.Contains("new DemoHorizontalScroll", StringComparison.Ordinal) &&
                  sample.Source.Contains("Section(\"자유 스크롤\"", StringComparison.Ordinal) &&
                  sample.CodeView.Labels.AccessibleName == "예제 소스",
                "The scroll viewport exposes its shared implementation and localized source controls");

            var verticalYaml = GallerySample.LocalizeYaml(GalleryPageSource.ReadAsset("CustomVerticalViewport.duxel"));
            check(verticalYaml.Contains("DemoScroll.VerticalViewport:", StringComparison.Ordinal) &&
                  verticalYaml.Contains("outerOffset: { bind: OuterOffset }", StringComparison.Ordinal) &&
                  verticalYaml.Contains("label: \"사용자 정의 세로 영역\"", StringComparison.Ordinal),
                "The vertical viewport preserves the YAML factory and binding while translating its visible text");
            using var verticalSample = MaterialWidgetExamples.All.Single(example => example.Name == "App bar in a custom vertical viewport").CreateSample();
            check(verticalSample.Source.Contains("UiVerticalScrollViewport", StringComparison.Ordinal) &&
                  verticalSample.Source.Contains("사용자 정의 세로 영역", StringComparison.Ordinal),
                "The vertical viewport provides the shared C# declaration and the localized label");
        }

        var systemLanguage = CultureInfo.CurrentUICulture;
        var path = Path.GetTempFileName();
        try
        {
            File.Delete(path);
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            check(!context.State.NavCursorVisible, "Focus outlines start hidden until keyboard navigation");
            ControlFontFixture.Configure(context);
            var fonts = GalleryText.ConfigureFonts(new());
            context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
            context.SetTypographyFonts(fonts.Typography);
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            var services = ObserverServices.CreateWindows();
            var input = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
            void Render(UiScreen active)
            {
                context.NewFrame(new(1f / 60, new(1280, 900), new(1, 1)), input, new(0, 0, 1280, 900), UiTextSettings.Default);
                context.Render(active);
                using var draw = context.GetDrawData();
            }
            UiAccessibilityNode? Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
                .Where(element => element.Node.Name == name && element.Node.Role == role)
                .Select(element => (UiAccessibilityNode?)element.Node).FirstOrDefault();

            foreach (var (culture, heading) in new[]
            {
                ("ko-KR", "개요"),
                ("en-GB", "Overview"),
                ("ja-JP", "概要"),
                ("zh-CN", "概览"),
                ("zh-TW", "Overview"),
                ("fr-FR", "Overview"),
                ("", "Overview")
            })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                using var firstLaunch = new GalleryLocalizedScreen(services, new DuxelAppSession(), path);
                Render(firstLaunch);
                check(Find(heading, UiAccessibilityRole.Pane) is not null && !File.Exists(path),
                    "Gallery first launch uses the expected language for " + (culture.Length == 0 ? "the invariant culture" : culture));
            }

            VerifyDedicatedExamples(Render, tree, services, check);
            VerifyLoadingExamples(Render, tree, services, check);
            VerifyNoticeExamples(Render, tree, services, check);
            VerifyTemporalExamples(Render, tree, services, check);
            VerifyVirtualAndFileExamples(Render, tree, services, check);
            VerifyFileChooserLanguages(Render, tree, check);
            VerifyPeopleExamples(Render, tree, services, check);
            VerifyMarkdownExamples(Render, tree, services, check);
            VerifyTypographyExamples(check);

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ja-JP");
            File.WriteAllText(path, "en");
            using var screen = new GalleryLocalizedScreen(services, new DuxelAppSession(), path);
            Render(screen);
            var gear = Find("Settings", UiAccessibilityRole.Button)!.Value.Bounds;
            var center = new UiVector2(gear.X + gear.Width / 2, gear.Y + gear.Height / 2);
            bool TooltipVisible() => Find("Settings", UiAccessibilityRole.Tooltip) is not null;
            void Hover(UiVector2 position, float seconds)
            {
                input = input with { MousePosition = position };
                context.State.AdvanceTime(seconds);
                Render(screen);
            }

            Hover(center, 0);
            Hover(center, .2f);
            check(!TooltipVisible(), "A brief hover does not open the Settings tooltip");
            var outside = new UiVector2(-100, -100);
            Hover(outside, 0);
            Hover(outside, .8f);
            Hover(center, 0);
            Hover(center, .65f);
            check(!TooltipVisible(), "Returning to the Settings icon starts the full delay again");
            Hover(center, .1f);
            check(TooltipVisible(), "Sustained hover opens the Settings tooltip after its delay");
            Hover(outside, 0);
            Hover(outside, .3f);
            check(!TooltipVisible(), "Leaving the Settings icon hides its tooltip");

            void Click(UiRect bounds)
            {
                var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                input = input with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true };
                Render(screen);
                input = input with { LeftMouseDown = false, LeftMousePressed = false, LeftMouseReleased = true };
                Render(screen);
                input = input with { LeftMouseReleased = false };
                context.State.AdvanceTime(.25f);
                Render(screen);
            }

            Click(gear);
            check(Find("English", UiAccessibilityRole.RadioButton) is { Focused : true, Selected : true }
                && !context.State.NavCursorVisible, "Opening Settings by mouse selects and focuses the current language without a focus outline");
            input = input with { MousePosition = outside, KeyEvents = [new(UiKey.Tab, true, KeyModifiers.None)] };
            Render(screen);
            input = input with { KeyEvents = [] };
            Render(screen);
            check(context.State.NavCursorVisible, "Tab in Settings draws the keyboard focus outline");
            Click(Find("日本語", UiAccessibilityRole.RadioButton)!.Value.Bounds);
            check(Find("日本語", UiAccessibilityRole.RadioButton) is { Selected : true }
                && !context.State.NavCursorVisible, "Mouse selection changes the radio marker and clears the keyboard focus outline");
            Click(Find("Cancel", UiAccessibilityRole.Button)!.Value.Bounds);
            check(Find("Settings", UiAccessibilityRole.Dialog) is null && !context.State.NavCursorVisible,
                "Closing Settings by mouse returns focus without showing a focus outline");
            input = input with { MousePosition = outside };

            void Frame()
            {
                Render(screen);
                context.State.AdvanceTime(.25f);
                Render(screen);
            }
            void Invoke(string name, UiAccessibilityRole role = UiAccessibilityRole.Button,
                UiAccessibilityAction action = UiAccessibilityAction.Invoke, string? parentName = null)
            {
                UiAccessibilityNode? FindCommand()
                {
                    var snapshot = tree.CaptureSnapshot();
                    return snapshot.Elements.Select(element => element.Node)
                        .Where(node => node.Name == name && node.Role == role && (parentName is null
                            || snapshot.ElementsById.TryGetValue(node.ParentId, out var parent) && parent.Node.Name == parentName))
                        .OrderByDescending(node => node.Enabled).ThenBy(node => node.Offscreen)
                        .Select(node => (UiAccessibilityNode?)node).FirstOrDefault();
                }
                var node = FindCommand() ?? throw new InvalidOperationException("Gallery command is missing: " + name);
                if (node.Offscreen && tree.TryGet(node.Id, out var hidden)
                    && tree.RequestAction(node.Id, hidden.RuntimeId, UiAccessibilityAction.ScrollIntoView, wait: false) == UiAccessibilityResult.Success)
                {
                    Frame();
                    node = FindCommand() ?? throw new InvalidOperationException("Gallery command disappeared after scrolling: " + name);
                }
                var result = tree.TryGet(node.Id, out var entry)
                    ? tree.RequestAction(node.Id, entry.RuntimeId, action, wait: false) : UiAccessibilityResult.Unavailable;
                if (result != UiAccessibilityResult.Success)
                    throw new InvalidOperationException($"Gallery command was not accepted: {name} ({result}, {node.Id})");
                Frame();
            }

            Frame();
            check(Find("Overview", UiAccessibilityRole.Pane) is not null, "Gallery prefers saved English to the Japanese system language");
            var settingsButton = Find("Settings", UiAccessibilityRole.Button)
                ?? throw new InvalidOperationException("The settings gear was not published.");
            check(settingsButton.Bounds.Width <= settingsButton.Bounds.Height + 1f,
                "Gallery settings uses a square icon button with a localized accessible name");
            var themePath = Path.ChangeExtension(path, "theme.txt");
            void ChooseGalleryTheme(string name, bool save)
            {
                Invoke("Settings");
                var picker = Find("Gallery theme", UiAccessibilityRole.ComboBox)
                    ?? throw new InvalidOperationException("The Gallery theme control is missing from Settings.");
                Click(picker.Bounds);
                Frame();
                var option = tree.CaptureSnapshot().Elements.Select(e => e.Node)
                    .Single(n => n.Name == name && n.Role == UiAccessibilityRole.Option && !n.Offscreen);
                Click(option.Bounds);
                Frame();
                check(Find("Gallery theme", UiAccessibilityRole.ComboBox)?.Value == name, "Draft gallery theme " + name);
                Invoke(save ? "Apply" : "Cancel");
                Frame();
            }
            var originalFilter = Find("Example filter", UiAccessibilityRole.ComboBox)?.Value;
            ChooseGalleryTheme("Liquid Glass", false);
            check(!File.Exists(themePath), "Cancel leaves the gallery theme unchanged");
            foreach (var name in new[] { "Material 3", "Liquid Glass", "Fluent 2" })
            {
                ChooseGalleryTheme(name, true);
                check(File.ReadAllText(themePath) == name && File.ReadAllText(path) == "en" &&
                    Find("Overview", UiAccessibilityRole.Pane) is not null && originalFilter is not null &&
                    Find("Example filter", UiAccessibilityRole.ComboBox)?.Value == originalFilter,
                    $"Applying {name} saves the gallery appearance without changing the example filter or language");
                using var again = new GalleryLocalizedScreen(services, new DuxelAppSession(), path);
                Render(again);
                Render(again);
                check(again.GalleryTheme.Name == name, $"New Gallery instances restore {name}");
                Frame();
            }
            Invoke("Feature index", UiAccessibilityRole.Link);
            Invoke("DataGrid");
            check(Find("DataGrid", UiAccessibilityRole.Pane) is not null, "Feature index opens the live DataGrid route");

            Invoke("Settings");
            Invoke("日本語", UiAccessibilityRole.RadioButton, UiAccessibilityAction.Select);
            Invoke("Cancel");
            check(File.ReadAllText(path) == "en", "Cancel leaves the saved Gallery language unchanged");
            Invoke("Button", UiAccessibilityRole.Link, parentName: "Actions and navigation");
            var currentLanguage = "English";
            foreach (var (settings, choice, next, language, description, increment, count, codeView) in new[]
            {
                ("Settings", "日本語", "設定", "ja", "ボタンを押してクリック数を増やせます。", "カウントを増やす", "クリック数：", "C# サンプルソース"),
                ("設定", "简体中文", "设置", "zh-Hans", "按下按钮增加点击次数。", "增加计数", "点击次数：", "C# 示例代码"),
                ("设置", "한국어", "설정", "ko", "버튼을 눌러 클릭 횟수를 늘려 보세요.", "카운터 증가", "클릭 횟수 : ", "C# 예제 소스"),
                ("설정", "English", "Settings", "en", "Press the button to increase the click count.", "Increase count", "Click count: ", "C# example source")
            })
            {
                Invoke(settings);
                var dialog = tree.CaptureSnapshot().Elements.Single(element => element.Node is { Role: UiAccessibilityRole.Dialog });
                var pendingNodes = new Queue<string>();
                void AddChild(string? child)
                {
                    if (child is not null)
                        pendingNodes.Enqueue(child);
                }
                AddChild(dialog.FirstChild);
                var scrollable = false;
                while (pendingNodes.TryDequeue(out var id) && tree.TryGet(id, out var element))
                {
                    scrollable |= element.Node.Scroll is { VerticallyScrollable: true } or { HorizontallyScrollable: true };
                    AddChild(element.FirstChild);
                    AddChild(element.Next);
                }
                check(!scrollable, "Settings fits its controls without a scroll range before switching to " + language);
                var radios = tree.CaptureSnapshot().Elements.Select(element => element.Node)
                    .Where(node => node.Role == UiAccessibilityRole.RadioButton && !node.Offscreen).ToArray();
                check(radios.Length == 4 && radios.Count(node => node.Selected == true) == 1
                    && radios.Any(node => node.Name == currentLanguage && node.Selected == true && node.Focused),
                    "Settings announces and focuses the applied language before switching to " + language);
                Invoke(choice, UiAccessibilityRole.RadioButton, UiAccessibilityAction.Select);
                check(Find(choice, UiAccessibilityRole.RadioButton)?.Selected == true && File.ReadAllText(path) != language,
                    "Language selection is a draft until Apply for " + language);
                Invoke(settings switch
                {
                    "設定" => "適用",
                    "设置" => "应用",
                    "설정" => "적용",
                    _ => "Apply"
                });
                currentLanguage = choice;
                check(Find(next, UiAccessibilityRole.Button) is not null && File.ReadAllText(path) == language,
                    "Gallery settings apply and save " + language);
                check(Find("Button", UiAccessibilityRole.Pane) is not null,
                    "Gallery retains the selected page after switching to " + language);
                check(tree.CaptureSnapshot().Elements.Any(element => element.Node.Name == description),
                    "Gallery localizes the Button description in " + language);
                Invoke(increment);
                var source = Find(codeView, UiAccessibilityRole.Edit)?.Value;
                check(source is not null
                    && source.Contains("var clicks = new UiState<int>(1);", StringComparison.Ordinal)
                    && source.Contains("Fluent.Button(" + GallerySample.String(increment), StringComparison.Ordinal)
                    && source.Contains(GallerySample.String(count), StringComparison.Ordinal)
                    && !source.Contains("GalleryText.Get", StringComparison.Ordinal),
                    "Gallery source and working example use the same localized strings in " + language);
            }

            Invoke("Settings");
            Invoke("日本語", UiAccessibilityRole.RadioButton, UiAccessibilityAction.Select);
            Invoke("Apply");
            using var restarted = new GalleryLocalizedScreen(services, new DuxelAppSession(), path);
            Render(restarted);
            check(Find("設定", UiAccessibilityRole.Button) is not null && Find("概要", UiAccessibilityRole.Pane) is not null,
                "Gallery restores Japanese in a new session");
        }
        finally
        {
            CultureInfo.CurrentUICulture = systemLanguage;
            File.Delete(path);
            File.Delete(Path.ChangeExtension(path, "theme.txt"));
        }
    }

    private static void VerifyDedicatedExamples(Action<UiScreen> render, UiAccessibilityTree tree, ObserverServices services,
        Action<bool,string> check)
    {
        foreach (var (language, widthButton, breadcrumb, archive, grid, column, file) in new[]
        {
            (GalleryLanguage.English, "Change path width", "Project path", "Document archive", "Design review files", "File name", "Design review 0001.pdf"),
            (GalleryLanguage.Korean, "경로 폭 변경", "프로젝트 경로", "문서 보관함", "디자인 검토 파일", "파일 이름", "디자인 검토 0001.pdf"),
            (GalleryLanguage.Japanese, "パスの幅を変更", "プロジェクトのパス", "ドキュメント保管庫", "デザインレビューのファイル", "ファイル名", "デザインレビュー 0001.pdf"),
            (GalleryLanguage.SimplifiedChinese, "更改路径宽度", "项目路径", "文档归档", "设计评审文件", "文件名", "设计评审 0001.pdf")
        })
        {
            using var locale = GalleryText.Use(language);
            using var screen = new ObserverScreen(services, language : language);
            screen.SelectedPage = "경로";
            render(screen);
            var nodes = tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
            check(nodes.Any(node => node.Name == widthButton && node.Role == UiAccessibilityRole.Button)
                && nodes.Any(node => node.Name == breadcrumb && node.Role == UiAccessibilityRole.Navigation),
                "Breadcrumb localizes its controls and navigation landmark in " + language);
            VerifySource(nodes, language, archive, "Breadcrumb");
            screen.SelectedPage = "DataGrid";
            render(screen);
            nodes = tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
            check(nodes.Any(node => node.Name == grid && node.Role == UiAccessibilityRole.Grid)
                && nodes.Any(node => node.Name == column && node.Role == UiAccessibilityRole.Button)
                && nodes.Any(node => node.Value == file || node.Name == file),
                "DataGrid localizes its name, header and sample file in " + language);
            VerifySource(nodes, language, column, "DataGrid");
        }

        void VerifySource(UiAccessibilityNode[] nodes, GalleryLanguage language, string expected, string page)
        {
            var editorName = GalleryText.Get("C# example source");
            check(nodes.Any(node => node.Name == editorName && node.Role == UiAccessibilityRole.Edit && node.Value is { } code
                && code.Contains(GallerySample.String(expected), StringComparison.Ordinal)
                && !code.Contains("GalleryText.Get", StringComparison.Ordinal)
                && (language == GalleryLanguage.Korean || !ContainsHangul(code))),
                page + " localizes its copied C# in " + language);
        }
    }

    private static void VerifyMenuSearch(Action<bool, string> check)
    {
        using var language = GalleryText.Use(GalleryLanguage.Korean);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        using var screen = new ObserverScreen(ObserverServices.CreateWindows());
        ControlFontFixture.Configure(context);
        context.SetAccessibilityTree(tree);
        var viewport = new UiVector2(1280, 900);
        void Frame(params UiKeyEvent[] keys)
        {
            context.NewFrame(new(1f / 60, viewport, new(1, 1)), new(new(-100, -100), false, false, false, false, false, false,
                0, 0, keys, [], default, default), new(0, 0, viewport.X, viewport.Y), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(item => item.Node.Name == name && item.Node.Role == role);
        void Action(UiAccessibilityElement entry, UiAccessibilityAction action, string? value = null)
        {
            if (tree.RequestAction(entry.Node.Id, entry.RuntimeId, action, value, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"{entry.Node.Name}: {action} is unavailable.");
            Frame();
        }
        UiAccessibilityElement SearchBox() => Find("갤러리 메뉴 검색", UiAccessibilityRole.SearchBox);
        void Search(string query)
        {
            Action(SearchBox(), UiAccessibilityAction.SetValue, query);
            Frame();
        }

        Frame();
        Search("Material 3 uiMenuOption.Embedded");
        var result = tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == UiAccessibilityRole.Button &&
            element.Node.Name.StartsWith("DropdownMenuGroup ·", StringComparison.Ordinal));
        check(screen.SelectedPage == "개요" && !tree.CaptureSnapshot().Elements.Any(element => element.Node.Role == UiAccessibilityRole.Link &&
            element.Node.Name == "DropdownMenuGroup"), "Gallery search finds an API alias inside its section without changing the open page");
        Action(result, UiAccessibilityAction.Invoke);
        Frame();
        Frame();
        check(screen.SelectedPage == "Material 3 / DropdownMenuGroup" && SearchBox().Node.Value == string.Empty,
            "A Gallery search result opens its exact page and returns to the navigation menu");
        var selected = Find("DropdownMenuGroup", UiAccessibilityRole.Link).Node;
        check(selected.IsCurrent && !selected.Offscreen, "The selected Gallery destination is revealed in the navigation menu");

        Search("material.dropdownmenupopup");
        Action(SearchBox(), UiAccessibilityAction.Focus);
        Frame(new UiKeyEvent(UiKey.Enter, true, KeyModifiers.None));
        check(screen.SelectedPage == "Material 3 / DropdownMenuPopup", "The exact qualified API ranks before Gallery examples that also use it");
        Frame(new UiKeyEvent(UiKey.Enter, false, KeyModifiers.None));
        Search("공휴일");
        var searchBox = SearchBox();
        Action(searchBox, UiAccessibilityAction.Focus);
        Frame(new UiKeyEvent(UiKey.Enter, true, KeyModifiers.None));
        check(screen.SelectedPage == "공휴일 제공자", "Enter opens the first matching Gallery page by its Korean name");
        Frame(new UiKeyEvent(UiKey.Enter, false, KeyModifiers.None));
        Search("no-such-gallery-menu-entry");
        check(tree.CaptureSnapshot().Elements.Any(element => element.Node.Name == "일치하는 메뉴가 없습니다"),
            "Gallery search announces an empty result in the current language");
        Action(SearchBox(), UiAccessibilityAction.Focus);
        Frame(new UiKeyEvent(UiKey.Escape, true, KeyModifiers.None));
        Frame();
        check(SearchBox().Node.Value == string.Empty && screen.SelectedPage == "공휴일 제공자",
            "Escape clears Gallery search and keeps the selected page");

        viewport = new(600, 900);
        Frame();
        Action(Find(GalleryText.Get("Open navigation"), UiAccessibilityRole.Button), UiAccessibilityAction.Invoke);
        Frame();
        Search("dropdownmenugroup");
        result = tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == UiAccessibilityRole.Button &&
            element.Node.Name.StartsWith("DropdownMenuGroup ·", StringComparison.Ordinal));
        Action(result, UiAccessibilityAction.Invoke);
        Frame();
        check(screen.SelectedPage == "Material 3 / DropdownMenuGroup" && !tree.CaptureSnapshot().Elements.Any(element =>
            element.Node.Role == UiAccessibilityRole.SearchBox && element.Node.Name == "갤러리 메뉴 검색"),
            "Compact Gallery search opens its result and dismisses the drawer");
    }

    private static void VerifyNavigationAndSelection(Action<bool, string> check)
    {
        foreach (var (language, title, week, unread, region, germany) in new[]
        {
            (GalleryLanguage.English, "Meeting notes", "Weekly", "Unread", "Region", "Germany"),
            (GalleryLanguage.Korean, "회의록", "주간", "읽지 않음", "지역", "독일"),
            (GalleryLanguage.Japanese, "議事録", "週別", "未読", "地域", "ドイツ"),
            (GalleryLanguage.SimplifiedChinese, "会议纪要", "按周", "未读", "地区", "德国")
        })
        {
            using var locale = GalleryText.Use(language);
            using var navigation = new NavigationBarPage();
            var doc = (GallerySample<UiFluentNavigationBar>)navigation.Samples[0];
            check(doc.Preview.Title == title && navigation.PeriodSelector.Items[1].Label == week,
                "NavigationBar localizes its title and hosted selection in " + language);
            CheckSources(navigation.Samples, title, week, language, "NavigationBar");

            using var segments = new SegmentedControlPage();
            check(segments.Preview(0).Options.UnreadLabel == unread && segments.Preview(4).Items.Length == 10,
                "SegmentedControl localizes its unread label and retains its horizontal samples in " + language);
            CheckSources(segments.Samples, unread, unread, language, "SegmentedControl");

            using var select = new SelectPage();
            var preview = ((GallerySample<UiFluentSelect>)select.Samples[0]).Preview;
            check(preview.Label == region && preview.Items[3] is { Enabled: false } disabled && disabled.Text == germany,
                "Select localizes its accessible label and retains the disabled country in " + language);
            CheckSources(select.Samples, region, germany, language, "Select");
        }

        void CheckSources(IEnumerable<IGallerySample> samples, string first, string second, GalleryLanguage language, string page)
        {
            var source = string.Join("\n", samples.Select(sample => sample.Source));
            check(source.Contains(GallerySample.String(first), StringComparison.Ordinal)
                && source.Contains(GallerySample.String(second), StringComparison.Ordinal)
                && !source.Contains("GalleryText.", StringComparison.Ordinal)
                && (language == GalleryLanguage.Korean || !ContainsHangul(source)),
                page + " exposes the localized example data in its C# source in " + language);
        }
    }

    private static void VerifyInputExampleSources(Action<bool, string> check)
    {
        foreach (var (language, query, clear, quantity, weight, email, hint) in new[]
        {
            (GalleryLanguage.English, "Search query", "Clear search query", "Increase quantity", "Weight (kg)", "Email", "Example: name@example.com"),
            (GalleryLanguage.Korean, "검색어", "검색어 지우기", "수량 늘리기", "무게 (kg)", "이메일", "예: name@example.com"),
            (GalleryLanguage.Japanese, "検索語", "検索語を消去", "数量を増やす", "重量 (kg)", "メールアドレス", "例：name@example.com"),
            (GalleryLanguage.SimplifiedChinese, "搜索词", "清除搜索词", "增加数量", "重量（kg）", "电子邮箱", "例如：name@example.com")
        })
        {
            using var locale = GalleryText.Use(language);
            using var search = new SearchBoxPage();
            using var number = new SpinButtonPage();
            using var field = new TextFieldPage();
            Check(search.Samples, query, clear, "SearchBox");
            Check(number.Samples, quantity, weight, "SpinButton");
            Check(field.Samples, email, hint, "TextField");

            void Check(IEnumerable<IGallerySample> samples, string name, string label, string page)
            {
                var source = string.Join("\n", samples.Select(sample => sample.Source));
                check(source.Contains(GallerySample.String(name), StringComparison.Ordinal)
                    && source.Contains(GallerySample.String(label), StringComparison.Ordinal)
                    && !source.Contains("GalleryText.", StringComparison.Ordinal)
                    && (language == GalleryLanguage.Korean || !ContainsHangul(source)),
                    page + " copies localized input and accessibility labels in " + language);
            }
        }
    }

    private static void VerifyOverlayExampleSources(Action<bool, string> check)
    {
        foreach (var (language, profile, close, details, tooltip, user, info, popup, command) in new[]
        {
            (GalleryLanguage.English, "Open profile editor", "Close decorative popover", "Details", "Tooltip target",
                "User name", "Show more information", "Open input pop-up", "Run command inside pop-up"),
            (GalleryLanguage.Korean, "프로필 편집 열기", "장식 팝업 닫기", "세부 정보", "설명 대상",
                "사용자 이름", "추가 정보 보기", "입력 팝업 열기", "팝업 안 명령"),
            (GalleryLanguage.Japanese, "プロフィール編集を開く", "装飾付きポップオーバーを閉じる", "詳細", "説明の対象",
                "ユーザー名", "詳細情報を表示", "入力ポップアップを開く", "ポップアップ内のコマンドを実行"),
            (GalleryLanguage.SimplifiedChinese, "打开个人资料编辑", "关闭装饰弹出层", "详细信息", "提示目标",
                "用户名", "显示更多信息", "打开输入弹出窗口", "执行弹出窗口内的命令")
        })
        {
            using var locale = GalleryText.Use(language);
            using var popover = new PopoverPage();
            using var tooltips = new TooltipPage();
            using var infoLabel = new InfoLabelPage();
            using var popupInput = new PopupInputPage();
            Check(popover.Samples, profile, close, "Popover");
            Check(tooltips.Samples, details, tooltip, "Tooltip");
            Check(infoLabel.Samples, user, info, "InfoLabel");
            Check(popupInput.Samples, popup, command, "Pop-up input");

            var declaration = GalleryPageSource.Declaration(nameof(GalleryPopoverDecoration));
            check(!declaration.Contains('\r') && popover.Samples[1].Source.EndsWith(declaration, StringComparison.Ordinal),
                "Popover copies the embedded presentation declaration with consistent line endings in " + language);

            void Check(IEnumerable<IGallerySample> samples, string first, string second, string page)
            {
                var source = string.Join("\n", samples.Select(sample => sample.Source));
                check(source.Contains(GallerySample.String(first), StringComparison.Ordinal)
                    && source.Contains(GallerySample.String(second), StringComparison.Ordinal)
                    && !source.Contains("GalleryText.", StringComparison.Ordinal)
                    && (language == GalleryLanguage.Korean || !ContainsHangul(source)),
                    page + " copies localized overlay strings in " + language);
            }
        }
    }

    private static void VerifyLoadingExamples(Action<UiScreen> render, UiAccessibilityTree tree, ObserverServices services,
        Action<bool, string> check)
    {
        foreach (var (language, shimmerToggle, profile, upload, increase, startStop, document, skeletonToggle) in new[]
        {
            (GalleryLanguage.English, "Toggle loading state", "Open profile", "File upload", "Increase progress for File upload",
                "Start or stop activity", "Loading document", "Loading"),
            (GalleryLanguage.Korean, "불러오기 상태 전환", "프로필 열기", "파일 업로드", "파일 업로드 진행률 증가",
                "활동 시작·중지", "문서를 불러오는 중", "로딩 중"),
            (GalleryLanguage.Japanese, "読み込み状態を切り替える", "プロフィールを開く", "ファイルのアップロード", "ファイルのアップロードの進捗を増やす",
                "アクティビティを開始または停止", "ドキュメントを読み込み中", "読み込み中"),
            (GalleryLanguage.SimplifiedChinese, "切换加载状态", "打开个人资料", "文件上传", "增加文件上传的进度",
                "启动或停止活动指示器", "正在加载文档", "加载中")
        })
        {
            using var locale = GalleryText.Use(language);
            using var screen = new ObserverScreen(services, language : language);
            RenderPage("Shimmer");
            Invoke(GalleryText.Get("Toggle reduced motion"), UiAccessibilityAction.Invoke);
            Invoke(shimmerToggle, UiAccessibilityAction.Invoke);
            check(Nodes().Any(node => node.Name == profile && node.Role == UiAccessibilityRole.Button && node.Enabled)
                && HasSource(GallerySample.String(profile), "example.IsDataLoaded = true"),
                "Shimmer reveals localized content and updates copied loading state in " + language);

            RenderPage("ProgressIndicator");
            Invoke(increase, UiAccessibilityAction.Invoke);
            check(HasSource(GallerySample.String(upload), "PercentComplete : 0.5f"),
                "ProgressIndicator retains the localized task name when progress changes in " + language);

            RenderPage("ActivityIndicator");
            Invoke(startStop, UiAccessibilityAction.Invoke);
            check(HasSource(GallerySample.String(document), "IsAnimating : false"),
                "ActivityIndicator retains the localized accessible name when stopped in " + language);

            RenderPage("스켈레톤");
            Invoke(skeletonToggle, UiAccessibilityAction.Toggle);
            check(HasSource(GallerySample.String(GalleryText.Get("Loading profile")), "var loading = false;"),
                "Skeleton keeps localized strings when its loading state changes in " + language);

            UiAccessibilityNode[] Nodes() => tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
            void RenderPage(string page)
            {
                screen.SelectedPage = page;
                render(screen);
                render(screen);
            }

            void Invoke(string name, UiAccessibilityAction action)
            {
                var target = tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name && !element.Node.Offscreen
                    && (element.Node.Role is UiAccessibilityRole.Button or UiAccessibilityRole.Switch));
                if (tree.RequestAction(target.Node.Id, target.RuntimeId, action, wait : false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Loading example action was rejected: " + name);
                render(screen);
                render(screen);
            }

            bool HasSource(string expectedLabel, string expectedState) => Nodes().Any(node => node.Role == UiAccessibilityRole.Edit
                && node.Name == GalleryText.Get("C# example source") && node.Value is { } code
                && code.Contains(expectedLabel, StringComparison.Ordinal) && code.Contains(expectedState, StringComparison.Ordinal)
                && !code.Contains("GalleryText.", StringComparison.Ordinal)
                && (language == GalleryLanguage.Korean || !ContainsHangul(code)));
        }
    }

    private static void VerifyNoticeExamples(Action<UiScreen> render, UiAccessibilityTree tree, ObserverServices services,
        Action<bool, string> check)
    {
        foreach (var (language, showToast, toastTitle, dismiss, showHud, hudTitle, addMessage, error) in new[]
        {
            (GalleryLanguage.English, "Show toast with an action", "Confirmation required", "Dismiss toast",
                "Show success", "Save complete", "Add message", "Error"),
            (GalleryLanguage.Korean, "동작 있는 알림 표시", "확인할 알림이 있습니다", "알림 닫기",
                "성공 표시", "저장 완료", "메시지 추가", "오류"),
            (GalleryLanguage.Japanese, "操作付きの通知を表示", "確認が必要です", "通知を閉じる",
                "成功を表示", "保存完了", "メッセージを追加", "エラー"),
            (GalleryLanguage.SimplifiedChinese, "显示带操作的通知", "需要确认", "关闭通知",
                "显示成功", "保存完成", "添加消息", "错误")
        })
        {
            using var locale = GalleryText.Use(language);
            using var screen = new ObserverScreen(services, language : language);
            RenderPage("Toast");
            Invoke(GalleryText.Get("Toggle reduced motion for toasts"));
            Invoke(showToast);
            var notice = Nodes().Single(node => node.Role == UiAccessibilityRole.Group && node.Name == toastTitle);
            check(HasSource(GallerySample.String(toastTitle), "Fluent.Toaster")
                && HasSource(GallerySample.String(dismiss), "CloseLabel"),
                "Toast copies the localized live title and dismiss button in " + language);
            Invoke(dismiss, notice.Id);
            check(!Nodes().Any(node => node.Role == UiAccessibilityRole.Group && node.Name == toastTitle),
                "The localized toast dismiss button closes the actual toast in " + language);

            RenderPage("HeadsUpDisplay");
            Invoke(showHud);
            check(Nodes().Any(node => node.Name == hudTitle) && HasSource(GallerySample.String(hudTitle), "UiHeadsUpDisplayKind.Success"),
                "HeadsUpDisplay shows the localized success status and copies the same label in " + language);

            RenderPage("메시지 표시");
            Invoke(addMessage);
            check(HasSource(GallerySample.String(error), "UiMessageBarIntent.Error")
                && HasSource(GallerySample.String("message-1"), GallerySample.String(addMessage)),
                "MessageBar copies localized intent titles and the inserted stable key in " + language);

            UiAccessibilityNode[] Nodes() => tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
            void RenderPage(string page)
            {
                screen.SelectedPage = page;
                render(screen);
                render(screen);
            }

            void Invoke(string name, string? parent = null)
            {
                UiAccessibilityElement Find() => tree.CaptureSnapshot().Elements.Single(element =>
                    element.Node.Name == name && element.Node.Role == UiAccessibilityRole.Button
                    && (parent is null || HasAncestor(element.Node, parent)));
                bool HasAncestor(UiAccessibilityNode node, string ancestor)
                {
                    while (node.ParentId.Length != 0 && tree.TryGet(node.ParentId, out var owner))
                    {
                        if (owner.Node.Id == ancestor) return true;
                        node = owner.Node;
                    }
                    return false;
                }

                var target = Find();
                if (target.Node.Offscreen)
                {
                    if (tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.ScrollIntoView, wait : false) != UiAccessibilityResult.Success)
                        throw new InvalidOperationException("Notice example cannot be revealed: " + name);
                    render(screen);
                    render(screen);
                    target = Find();
                }
                if (tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.Invoke, wait : false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Notice example action was rejected: " + name);
                render(screen);
                render(screen);
            }

            bool HasSource(string expectedLabel, string expectedState) => Nodes().Any(node => node.Role == UiAccessibilityRole.Edit
                && node.Name == GalleryText.Get("C# example source") && node.Value is { } code
                && code.Contains(expectedLabel, StringComparison.Ordinal) && code.Contains(expectedState, StringComparison.Ordinal)
                && !code.Contains("GalleryText.", StringComparison.Ordinal)
                && (language == GalleryLanguage.Korean || !ContainsHangul(code)));
        }
    }

    private static void VerifyTemporalExamples(Action<UiScreen> render, UiAccessibilityTree tree, ObserverServices services,
        Action<bool, string> check)
    {
        foreach (var (language, culture, month, date, time, minute, holiday) in new[]
        {
            (GalleryLanguage.English, "en-US", "Next month", "Choose date", "Choose time", "Minute", "New Year's Day"),
            (GalleryLanguage.Korean, "ko-KR", "다음 달", "날짜 선택", "시각 선택", "분", "신정"),
            (GalleryLanguage.Japanese, "ja-JP", "次の月", "日付を選択", "時刻を選択", "分", "元日"),
            (GalleryLanguage.SimplifiedChinese, "zh-CN", "下个月", "选择日期", "选择时间", "分", "元旦")
        })
        {
            using var locale = GalleryText.Use(language);
            using var screen = new ObserverScreen(services, language : language) { FreezeDiagnosticText = true };
            foreach (var page in new[] { "Calendar", "RangeCalendar", "DatePicker", "TimePicker", "DateTimePicker", "공휴일 제공자" })
            {
                screen.SelectedPage = page;
                render(screen);
                render(screen);
                var nodes = tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
                var expected = page switch
                {
                    "DatePicker" or "DateTimePicker" => date,
                    "TimePicker" => time,
                    "공휴일 제공자" => holiday,
                    _ => month
                };
                check(nodes.Any(node => page == "공휴일 제공자"
                        ? node.Role == UiAccessibilityRole.GridCell && node.Name.Contains(expected, StringComparison.Ordinal)
                        : node.Role == UiAccessibilityRole.Button && node.Name == expected),
                    $"{page} publishes the expected localized controls or holiday in {language}");
                var source = nodes.Single(node => node.Role == UiAccessibilityRole.Edit && node.Name == GalleryText.Get("C# example source")).Value!;
                check(source.Contains(GallerySample.String(expected), StringComparison.Ordinal)
                    && source.Contains(GallerySample.String(culture), StringComparison.Ordinal)
                    && !source.Contains("GalleryText.", StringComparison.Ordinal)
                    && (language == GalleryLanguage.Korean || !ContainsHangul(source)),
                    $"{page} exposes the selected region and labels in standalone C# in {language}");
            }

            foreach (var page in new[] { "DatePicker", "TimePicker", "DateTimePicker" })
            {
                screen.SelectedPage = page;
                var example = screen.TemporalPickerForPage(page);
                var picker = example.Preview;
                var calendar = picker as UiDatePickerWidget ?? (picker as UiDateTimePickerWidget)?.DatePicker;
                var clock = picker as UiTimePickerWidget ?? (picker as UiDateTimePickerWidget)?.TimePicker;
                if (calendar is not null)
                {
                    calendar.ShowCalendar();
                    render(screen);
                    var displayedDate = new DateOnly(2024, 3, 15).ToString("D", CultureInfo.GetCultureInfo(culture));
                    check(tree.CaptureSnapshot().Elements.Any(element => element.Node.Role == UiAccessibilityRole.GridCell
                        && element.Node.Name == displayedDate), $"{page} opens with dates formatted for {language}");
                    calendar.Close();
                }

                if (clock is not null)
                {
                    clock.ShowTime();
                    render(screen);
                    check(tree.CaptureSnapshot().Elements.Any(element => element.Node.Role == UiAccessibilityRole.ListBox
                        && element.Node.Name == minute), $"{page} opens with a localized minute wheel in {language}");
                    clock.Close();
                }

                var probe = new ObserverTemporalPickerControlProbe(example);
                for (var frame = 0; frame < 32 && !probe.Ready; frame++)
                {
                    render(screen);
                    probe.Advance(tree);
                }
                render(screen);
                var changedSource = example.Samples.Single().Source;
                check(probe.Ready && changedSource.Contains(GallerySample.String("ko-KR"), StringComparison.Ordinal)
                    && (calendar is null || changedSource.Contains("2024, 4, 16", StringComparison.Ordinal))
                    && (clock is null || changedSource.Contains("15, 5, 5", StringComparison.Ordinal)),
                    $"{page} updates the copied region and value after calendar or wheel actions in {language}");
            }
        }
    }

    private static void VerifyVirtualAndFileExamples(Action<UiScreen> render, UiAccessibilityTree tree, ObserverServices services,
        Action<bool, string> check)
    {
        foreach (var (language, listEnd, listStart, rowValue, gridEnd, gridStart, lastCell, firstCell, open, save, folder) in new[]
        {
            (GalleryLanguage.English, "Go to end", "Go to start", "Row value: {0}", "Last row and column", "First row and column",
                "Row 1,000,000,000, column 1,000,000,000", "Row 1, column 1", "Open files", "Save as", "Select folder"),
            (GalleryLanguage.Korean, "끝", "처음", "행 값 : {0}", "마지막 행·열", "첫 행·첫 열",
                "1,000,000,000행 1,000,000,000열", "1행 1열", "파일 열기", "다른 이름으로 저장", "폴더 선택"),
            (GalleryLanguage.Japanese, "末尾へ", "先頭へ", "行の値：{0}", "最後の行と列", "最初の行と列",
                "1,000,000,000 行 1,000,000,000 列", "1 行 1 列", "ファイルを開く", "名前を付けて保存", "フォルダーを選択"),
            (GalleryLanguage.SimplifiedChinese, "转到末尾", "转到开头", "行值：{0}", "最后一行和一列", "第一行和第一列",
                "第 1,000,000,000 行第 1,000,000,000 列", "第 1 行第 1 列", "打开文件", "另存为", "选择文件夹")
        })
        {
            using var locale = GalleryText.Use(language);
            using var screen = new ObserverScreen(services, language : language) { FreezeDiagnosticText = true };

            Navigate("가상 목록");
            var firstRow = string.Format(rowValue, 0);
            SetValue(firstRow);
            Invoke(listEnd);
            check(Find(string.Format(rowValue, 999_999_999), UiAccessibilityRole.Edit).Node.Name.Length > 0,
                $"VirtualList localizes the newly scrolled rows in {language}");
            Invoke(listStart);
            check(Find(firstRow, UiAccessibilityRole.Edit).Node.Value == "local edit"
                && HasSource(listEnd, "_source.SetValue(0, \"local edit\");"),
                $"VirtualList restores a keyed edit and exposes its localized C# in {language}");

            Navigate("가상 그리드");
            SetValue(firstCell);
            Invoke(gridEnd);
            check(Find(lastCell, UiAccessibilityRole.Edit).Node.Name.Length > 0
                && Find(lastCell, UiAccessibilityRole.GridCell).Node.Name.Length > 0,
                $"VirtualGrid localizes realized and accessible cells after two-axis navigation in {language}");
            Invoke(gridStart);
            check(Find(firstCell, UiAccessibilityRole.Edit).Node.Value == "local edit"
                && HasSource(gridEnd, "IUiVirtualGridSource"),
                $"VirtualGrid restores an edit and exposes its localized C# in {language}");

            Navigate("파일 대화 상자");
            var culture = language switch
            {
                GalleryLanguage.English => "en-US",
                GalleryLanguage.Korean => "ko-KR",
                GalleryLanguage.Japanese => "ja-JP",
                GalleryLanguage.SimplifiedChinese => "zh-CN",
                _ => throw new ArgumentOutOfRangeException(nameof(language))
            };
            check(new[] { open, save, folder }.All(label => Find(label, UiAccessibilityRole.Button).Node.Enabled && HasSource(label, "GetCultureInfo(" + GallerySample.String(culture) + ")")),
                $"File dialogs expose localized actions and matching C# in {language}");

            void Navigate(string page)
            {
                screen.SelectedPage = page;
                Frame();
            }

            void Frame()
            {
                render(screen);
                render(screen);
            }

            UiAccessibilityElement Find(string name, UiAccessibilityRole role) =>
                tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name && element.Node.Role == role);

            void Invoke(string name)
            {
                var button = Find(name, UiAccessibilityRole.Button);
                if (tree.RequestAction(button.Node.Id, button.RuntimeId, UiAccessibilityAction.Invoke, wait : false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Gallery action was rejected: " + name);
                Frame();
            }

            void SetValue(string name)
            {
                var edit = Find(name, UiAccessibilityRole.Edit);
                if (tree.RequestAction(edit.Node.Id, edit.RuntimeId, UiAccessibilityAction.SetValue, "local edit", wait : false)
                    != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Gallery edit was rejected: " + name);
                Frame();
            }

            bool HasSource(string label, string fragment) => tree.CaptureSnapshot().Elements.Any(element =>
                element.Node.Role == UiAccessibilityRole.Edit && element.Node.Name == GalleryText.Get("C# example source")
                && element.Node.Value is { } code && code.Contains(GallerySample.String(label), StringComparison.Ordinal)
                && code.Contains(fragment, StringComparison.Ordinal) && !code.Contains("GalleryText.", StringComparison.Ordinal)
                && (language == GalleryLanguage.Korean || !ContainsHangul(code)));
        }
    }

    private static void VerifyFileChooserLanguages(Action<UiScreen> render, UiAccessibilityTree tree, Action<bool, string> check)
    {
        foreach (var (system, requested, folder, save, cancel, showOptions) in new (string, string?, string, string, string, string)[]
        {
            ("ko-KR", "en-US", "Current folder", "Save", "Cancel", "Show options"),
            ("fr-FR", "ko-KR", "현재 폴더", "저장", "취소", "옵션 표시"),
            ("ko-KR", "ja-JP", "現在のフォルダー", "保存", "キャンセル", "オプションを表示"),
            ("ko-KR", "zh-CN", "当前文件夹", "保存", "取消", "显示选项"),
            ("ko-KR", null, "현재 폴더", "저장", "취소", "옵션 표시"),
            ("fr-FR", null, "Current folder", "Save", "Cancel", "Show options")
        })
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(system);
            var request = new UiFileDialogRequest(UiFileDialogKind.SaveFile, "Locale probe", Path.GetTempPath(), filters : [new("Text", "*.txt")])
            {
                Culture = requested is null ? null : CultureInfo.GetCultureInfo(requested)
            };
            IReadOnlyList<string>? completed = null;
            using var chooser = new DuxelFileChooser(request, result => completed = result, static () => { });
            var screen = new FileChooserScreen(chooser);
            render(screen);
            render(screen);

            var nodes = tree.CaptureSnapshot().Elements;
            check(nodes.Any(element => element.Node.Role == UiAccessibilityRole.Edit && element.Node.Name == folder)
                && nodes.Any(element => element.Node.Role == UiAccessibilityRole.Button && element.Node.Name == save)
                && nodes.Any(element => element.Node.Role == UiAccessibilityRole.Button && element.Node.Name == showOptions),
                $"The built-in picker resolves display language for {requested ?? system}");

            var button = nodes.Single(element => element.Node.Role == UiAccessibilityRole.Button && element.Node.Name == cancel);
            var invoked = tree.RequestAction(button.Node.Id, button.RuntimeId, UiAccessibilityAction.Invoke, wait : false);
            render(screen);
            render(screen);
            check(invoked == UiAccessibilityResult.Success && completed is { Count : 0 },
                $"The localized Cancel action completes with no paths for {requested ?? system}");
        }
    }

    private sealed class FileChooserScreen(DuxelFileChooser chooser) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding : 0);
            chooser.Render(ui);
        }
    }

    private static void VerifyPeopleExamples(Action<UiScreen> render, UiAccessibilityTree tree, ObserverServices services,
        Action<bool, string> check)
    {
        foreach (var (language, statusButton, active, away, groupCount, hidden, minsoo, personaName, personaLines) in new[]
        {
            (GalleryLanguage.English, "Change presence badge status", "Active", "Away", "Change the visible member count", "Hidden members", "Minsoo Kim", "Persona name", "Change the number of information lines"),
            (GalleryLanguage.Korean, "상태 배지 변경", "활동 중", "자리 비움", "그룹 표시 수 변경", "숨긴 구성원", "김민수", "인물 이름", "인물 정보 줄 수"),
            (GalleryLanguage.Japanese, "状態バッジの状態を変更", "アクティブ", "退席中", "表示するメンバー数を変更", "非表示のメンバー", "キム・ミンス", "人物名", "情報の行数を変更"),
            (GalleryLanguage.SimplifiedChinese, "更改状态徽章的状态", "活跃", "离开", "更改显示的成员数", "隐藏成员", "金民秀", "人员姓名", "更改信息行数")
        })
        {
            using var locale = GalleryText.Use(language);
            using var screen = new ObserverScreen(services, language : language);
            Navigate("아바타");
            check(HasSource(active, "avatar.ActivityText"), $"Avatar exposes its localized activity label in C# in {language}");
            Activate(statusButton);
            check(screen.AvatarPage.Presence?.AccessibleName == away
                && HasSource(away, "UiPresenceStatus.Away"), $"Avatar badge changes its accessible label and C# in {language}");

            Navigate("아바타 그룹");
            Activate(groupCount);
            Activate(hidden + " (5)");
            Activate(minsoo, UiAccessibilityRole.MenuItem);
            check(screen.AvatarGroupPage.Preview is { IsOverflowOpen : false }
                && HasSource(minsoo, "var selection = " + GallerySample.String(minsoo)),
                $"AvatarGroup selects a localized hidden member and updates the C# in {language}");

            Navigate("인물 정보");
            Request(personaName, UiAccessibilityRole.Edit, UiAccessibilityAction.SetValue, "Sample person");
            Activate(personaLines);
            check(screen.PersonaPage.Preview?.Content is { Name : "Sample person", SecondaryText : null }
                && HasSource("Sample person", "SecondaryText : null"),
                $"Persona updates the localized example after editing and changing its line count in {language}");

            void Frame() { render(screen); render(screen); }
            void Navigate(string page) { screen.SelectedPage = page; Frame(); }
            UiAccessibilityElement Find(string label, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
                .Single(element => element.Node.Name == label && element.Node.Role == role);
            void Activate(string label, UiAccessibilityRole role = UiAccessibilityRole.Button) =>
                Request(label, role, UiAccessibilityAction.Invoke);
            void Request(string label, UiAccessibilityRole role, UiAccessibilityAction action, string? value = null)
            {
                var target = Find(label, role);
                if (target.Node.Offscreen)
                {
                    if (tree.RequestAction(target.Node.Id, target.RuntimeId, UiAccessibilityAction.ScrollIntoView, wait : false)
                        != UiAccessibilityResult.Success)
                        throw new InvalidOperationException("Gallery control cannot be revealed: " + label);
                    Frame();
                    target = Find(label, role);
                }
                if (tree.RequestAction(target.Node.Id, target.RuntimeId, action, value, wait : false)
                    != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Gallery action was rejected: " + label);
                Frame();
            }
            bool HasSource(string label, string fragment) => tree.CaptureSnapshot().Elements.Any(element =>
                element.Node.Role == UiAccessibilityRole.Edit && element.Node.Name == GalleryText.Get("C# example source")
                && element.Node.Value is { } code && code.Contains(GallerySample.String(label), StringComparison.Ordinal)
                && code.Contains(fragment, StringComparison.Ordinal) && !code.Contains("GalleryText.", StringComparison.Ordinal)
                && (language == GalleryLanguage.Korean || !ContainsHangul(code)));
        }
    }

    private static void VerifyMarkdownExamples(Action<UiScreen> render, UiAccessibilityTree tree, ObserverServices services,
        Action<bool, string> check)
    {
        foreach (var (language, initialHeading, tableAction, tableHeading) in new[]
        {
            (GalleryLanguage.English, "# Markdown editing", "Table cell example", "# Native table cells"),
            (GalleryLanguage.Korean, "# 한글 Markdown", "표 셀 예제", "# 네이티브 표 셀"),
            (GalleryLanguage.Japanese, "# Markdown 編集", "表セルの例", "# ネイティブの表セル"),
            (GalleryLanguage.SimplifiedChinese, "# Markdown 编辑", "表格单元格示例", "# 原生表格单元格")
        })
        {
            using var locale = GalleryText.Use(language);
            using var screen = new ObserverScreen(services, language : language) { SelectedPage = "Markdown" };
            render(screen);
            render(screen);
            var page = screen.MarkdownPage;
            check(page.Editor.Document.Source.StartsWith(initialHeading + "\n", StringComparison.Ordinal)
                && page.Samples[0].Source.Contains(initialHeading, StringComparison.Ordinal),
                $"Markdown editor and C# use the same localized initial document in {language}");

            var action = tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == UiAccessibilityRole.Button
                && element.Node.Name == tableAction);
            if (tree.RequestAction(action.Node.Id, action.RuntimeId, UiAccessibilityAction.Invoke, wait : false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Gallery table example action was rejected: " + tableAction);
            render(screen);
            render(screen);
            check(page.TableExampleReady
                && page.View.Document.Source.StartsWith(tableHeading + "\n", StringComparison.Ordinal)
                && page.View.Document.Source.Contains("| :--- | :---: | ---: |", StringComparison.Ordinal)
                && page.Samples[0].Source.Contains(tableHeading, StringComparison.Ordinal),
                $"Markdown preview and C# preserve translated table structure in {language}");
        }
    }

    private static void VerifyTypographyExamples(Action<bool, string> check)
    {
        foreach (var (language, direction, rotatedTitle, bidiSuffix) in new[]
        {
            (GalleryLanguage.English, "Right-to-left paragraph", "Rotated title", "Explicit directional context"),
            (GalleryLanguage.Korean, "오른쪽에서 왼쪽 문단", "회전 제목", "명시적 방향 문맥"),
            (GalleryLanguage.Japanese, "右から左に並ぶ段落", "回転したタイトル", "明示的な方向指定"),
            (GalleryLanguage.SimplifiedChinese, "从右到左的段落", "旋转后的标题", "显式方向上下文")
        })
        {
            using var locale = GalleryText.Use(language);
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            ControlFontFixture.Configure(context);
            var fonts = GalleryText.ConfigureFonts(new());
            context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
            context.SetTypographyFonts(fonts.Typography);
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            using var page = new TypographyPage();
            using var frame = new GalleryPageFrame(new WidgetPage("타이포그래피", string.Empty, page));
            var screen = new TypographyTestScreen(frame);
            var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
            void Render()
            {
                context.NewFrame(new(.016f, new(1280, 6000), new(1, 1)), idle, new(0, 0, 1280, 6000), UiTextSettings.Default);
                context.Render(screen);
                using var drawing = context.GetDrawData();
            }
            Render();
            Render();
            var toggle = tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == UiAccessibilityRole.Switch
                && element.Node.Name == direction);
            if (tree.RequestAction(toggle.Node.Id, toggle.RuntimeId, UiAccessibilityAction.Toggle, wait : false)
                != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Gallery paragraph direction action was rejected: " + direction);
            Render();
            Render();
            check(page.DirectionReady(true)
                && page.Samples.Count(sample => sample.Source.Contains("RightToLeft = true", StringComparison.Ordinal)) == 2
                && page.Samples.Any(sample => sample.Source.Contains(rotatedTitle, StringComparison.Ordinal))
                && page.Samples.Any(sample => sample.Source.Contains(bidiSuffix, StringComparison.Ordinal)),
                $"Typography changes both live paragraphs and includes the current direction and translated captions in C# in {language}");
        }
    }

    private sealed class TypographyTestScreen(GalleryPageFrame frame) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding : 0);
            frame.Render(ui);
        }
    }

    private static bool ContainsHangul(string text) => text.Any(character => character is >= '\uAC00' and <= '\uD7A3');

    internal static void AuditPages(string output)
    {
        Directory.CreateDirectory(output);
        using var report = File.CreateText(Path.Combine(output, "pages.jsonl"));
        var json = new GraphicsJson(new System.Text.Json.JsonSerializerOptions());
        var services = ObserverServices.CreateWindows();
        var input = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var failures = new List<string>();
        foreach (var language in Enum.GetValues<GalleryLanguage>())
        {
            using var locale = GalleryText.Use(language);
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            ControlFontFixture.Configure(context);
            var fonts = GalleryText.ConfigureFonts(new());
            context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
            context.SetTypographyFonts(fonts.Typography);
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            using var screen = new ObserverScreen(services, language : language) { FreezeDiagnosticText = true };
            foreach (var page in screen.PageTitles)
            {
                screen.SelectedPage = page;
                context.NewFrame(new(1f / 60, new(1280, 900), new(1, 1)), input, new(0, 0, 1280, 900), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
                if (page == "Moonlake")
                {
                    // The scene is the initial source. Select the file that declares the controls.
                    var hostSource = tree.CaptureSnapshot().Elements.Single(element =>
                        element.Node.Role == UiAccessibilityRole.Button && element.Node.Name == "MoonlakePage.cs");
                    if (tree.RequestAction(hostSource.Node.Id, hostSource.RuntimeId, UiAccessibilityAction.Invoke, wait: false) != UiAccessibilityResult.Success)
                        throw new InvalidOperationException("Could not select the Moonlake controls source.");
                    for (int pass = 0; pass < 2; pass++)
                    {
                        context.NewFrame(new(1f / 60, new(1280, 900), new(1, 1)), input, new(0, 0, 1280, 900), UiTextSettings.Default);
                        context.Render(screen);
                        using var sourceDraw = context.GetDrawData();
                    }
                }
                var snapshot = tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
                var pane = snapshot.SingleOrDefault(node => node.Role == UiAccessibilityRole.Pane
                    && node.Name == screen.SelectedNavigationLabel && !node.Offscreen);
                var nodesById = snapshot.ToDictionary(node => node.Id, StringComparer.Ordinal);
                bool IsInPage(UiAccessibilityNode node)
                {
                    if (string.IsNullOrEmpty(pane.Id)) return false;
                    while (!string.IsNullOrEmpty(node.ParentId) && nodesById.TryGetValue(node.ParentId, out node))
                        if (node.Id == pane.Id) return true;
                    return false;
                }

                var nodes = snapshot.Where(IsInPage).ToArray();
                var visibleStrings = FindHangul(nodes.Where(node => !node.Offscreen));
                var offscreenStrings = FindHangul(nodes.Where(node => node.Offscreen))
                    .Except(visibleStrings, StringComparer.Ordinal).ToArray();

                static string?[] FindHangul(IEnumerable<UiAccessibilityNode> candidates) =>
                    candidates.SelectMany(node => new[] { node.Name, node.GetHelpText(),
                            node.Role == UiAccessibilityRole.Edit ? null : node.Value })
                        .Where(text => !string.IsNullOrEmpty(text) && ContainsHangul(text))
                        .Distinct(StringComparer.Ordinal).ToArray();
                bool SourceField(UiAccessibilityNode node) => node.Role == UiAccessibilityRole.Edit && page switch
                {
                    GalleryYamlPage.PageTitle => node.Name == GalleryText.Get("Duxel YAML editor"),
                    YamlComponentsPage.Title => node.Name is "StatusCard.duxel" or "GalleryYamlComponents.duxel",
                    "Material 3 / App bar in a custom vertical viewport" or "Material 3 / Carousel in a custom viewport" =>
                        node.Name == GalleryText.Get("Example source"),
                    _ => node.Name == GalleryText.Get("C# example source")
                };
                var snippets = nodes.Where(SourceField)
                    .Select(node => node.Value).Where(text => !string.IsNullOrEmpty(text)).ToArray();
                var sourceCandidates = snippets.SelectMany(text => text!.Split('\n'))
                    .Where(ContainsHangul).Select(line => line.Trim()).Distinct(StringComparer.Ordinal).ToArray();
                var result = new GalleryLocalizationAuditPage(GalleryText.Tag(language), page, screen.SelectedNavigationLabel,
                    !string.IsNullOrEmpty(pane.Id), screen.SourceCountForPage(page, displayedOnly: true), snippets.Length, visibleStrings, sourceCandidates, offscreenStrings);
                report.WriteLine(System.Text.Json.JsonSerializer.Serialize(result, json.GalleryLocalizationAuditPage));

                if (!result.PaneFound || result.ObservedSources != result.ExpectedSources)
                    failures.Add($"{result.Language} / {page}: expected the selected pane and {result.ExpectedSources} source blocks, found {result.ObservedSources}.");
                if (page == "Localization")
                {
                    var original = GalleryPageSource.OmitCommonImport(GalleryPageSource.ReadRaw(nameof(LocalizationPage)));
                    if (snippets.Length != 1 || snippets[0] != original)
                        failures.Add($"{result.Language} / {page}: the multilingual table must remain in the original source.");
                }
                var exampleLabel = page switch
                {
                    "Sprite throughput" => "Run comparison",
                    "Layers and caching" => "Change artwork",
                    "Camera and picking" => "Pan left",
                    "GPU particle simulation" => "Single step",
                    WindpostPage.PageTitle => "Show normals",
                    LightGridPage.PageTitle => "Add lantern",
                    MaterialLabPage.PageTitle => "Measure GPU",
                    PortableTexturePage.PageTitle => "Quarter size",
                    FontAtlasPage.PageTitle => "Next glyph",
                    "Motion and easing" => "Reverse direction",
                    "Moonlake" => "2D regatta",
                    _ => null
                };
                if (exampleLabel is not null)
                {
                    var label = GalleryText.Get(exampleLabel);
                    var role = page == WindpostPage.PageTitle ? UiAccessibilityRole.Switch : UiAccessibilityRole.Button;
                    if (!nodes.Any(node => node.Role == role && node.Name == label)
                        || !snippets.Any(snippet => snippet!.Contains(GallerySample.String(label), StringComparison.Ordinal)))
                        failures.Add($"{result.Language} / {page}: the visible action and C# must both use {label}.");
                }
                if (page == "Camera and picking" && !snippets.Any(snippet => snippet!.Contains(
                        "string Title => " + GallerySample.String(screen.SelectedNavigationLabel), StringComparison.Ordinal)))
                    failures.Add($"{result.Language} / {page}: the C# title must match the visible heading.");
                if (language == GalleryLanguage.Korean) continue;

                if (page == "Localization")
                {
                    // The example lists Korean by its native name and includes a Korean translation.
                    visibleStrings = visibleStrings.Where(text => text != "한국어").ToArray();
                    offscreenStrings = offscreenStrings.Where(text => text != "한국어").ToArray();
                    sourceCandidates = sourceCandidates.Where(line =>
                        line != "(\"ko\", message, \"선택한 파일: {0:N0}개\"),").ToArray();
                }
                if (page == "Material 3 / Text")
                {
                    // Phrase wrapping explicitly exercises Korean text with Locale = "ko" in every UI language.
                    const string phrase = "대한민국의 역사와 문화";
                    visibleStrings = visibleStrings.Where(text => text != phrase).ToArray();
                    offscreenStrings = offscreenStrings.Where(text => text != phrase).ToArray();
                    var sampleLines = new[] { "Normal wrapping", "Wrap by phrase" }
                        .Select(label => $"CjkLineBreakColumn({GallerySample.String(GalleryText.Get(label))}, \"{phrase}\", 109,");
                    sourceCandidates = sourceCandidates.Except(sampleLines, StringComparer.Ordinal).ToArray();
                }
                var unexpected = visibleStrings.Concat(offscreenStrings).Concat(sourceCandidates).ToArray();
                if (unexpected.Length > 0)
                    failures.Add($"{result.Language} / {page}: unexpected Hangul: {string.Join(" | ", unexpected)}");
            }
            report.Flush();
        }

        if (failures.Count > 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
    }

    internal static void CaptureOverview(string output, Action<bool, string> check)
    {
        using var locale = GalleryText.Use(GalleryLanguage.English);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(1280, 900));
        using var tree = new UiAccessibilityTree();
        using var screen = new ObserverScreen(ObserverServices.CreateWindows(), language : GalleryLanguage.English,
            requestLanguage : _ => { }) { FreezeDiagnosticText = true };
        var font = GalleryText.ConfigureFonts(new());
        var incrementalAtlas = DuxelApp.BuildFontAtlas(font, [0x41, 0xD7A3], useStartupSettings: false);
        check(incrementalAtlas.Glyphs.ContainsKey(0xD7A3)
            && font.DirectTextSecondaryFontPath == font.Typography.SecondaryRegular
            && font.DirectTextSecondaryFontPath != font.SecondaryFontPath,
            "Gallery builds its incremental TrueType atlas while direct text uses the bundled CJK face");
        fixture.Context.SetDirectTextSecondaryFontPath(font.DirectTextSecondaryFontPath);
        fixture.Context.SetTypographyFonts(font.Typography);
        fixture.Context.SetAccessibilityTree(tree);
        foreach (var (name, theme) in new[]
        {
            ("dark", UiCompiledDesign.Windows11Dark.Theme), ("light", UiCompiledDesign.Windows11.Theme)
        })
        {
            fixture.Context.SetTheme(theme);
            var pixels = fixture.Capture(ui =>
            {
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, 1280, 900), theme.WindowBg, ui.WhiteTextureId);
                screen.Render(ui);
            });
            BrowserPng.Write(Path.Combine(output, "gallery-overview-" + name + ".png"), 1280, 900, pixels);
            var nodes = tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
            check(nodes.Any(node => node.Name == "Feature index" && node.Role == UiAccessibilityRole.Button && !node.Offscreen)
                && nodes.Any(node => node.Name == "Explore Button" && !node.Offscreen)
                && nodes.Any(node => node.Name == "Explore Markdown" && !node.Offscreen),
                "Gallery overview presents the feature index and example cards in " + name);
        }

        using var japanese = GalleryText.Use(GalleryLanguage.Japanese);
        using var japaneseScreen = new ObserverScreen(ObserverServices.CreateWindows(), language : GalleryLanguage.Japanese,
            requestLanguage : _ => { }) { FreezeDiagnosticText = true };
        var dark = UiCompiledDesign.Windows11Dark.Theme;
        fixture.Context.SetTheme(dark);
        byte[] CaptureJapanese() => fixture.Capture(ui =>
        {
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 1280, 900), dark.WindowBg, ui.WhiteTextureId);
            japaneseScreen.Render(ui);
        });
        CaptureJapanese();
        var settings = tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Name == "設定" && element.Node.Role == UiAccessibilityRole.Button);
        if (tree.RequestAction(settings.Node.Id, settings.RuntimeId, UiAccessibilityAction.Invoke, wait: false) != UiAccessibilityResult.Success)
            throw new InvalidOperationException("The Japanese settings action was not accepted.");
        CaptureJapanese();
        BrowserPng.Write(Path.Combine(output, "settings-japanese.png"), 1280, 900, CaptureJapanese());
    }
}

internal sealed record GalleryLocalizationAuditPage(string Language, string Page, string Label, bool PaneFound,
    int ExpectedSources, int ObservedSources, string?[] VisibleHangul, string[] SourceHangul, string?[] OffscreenHangul);
