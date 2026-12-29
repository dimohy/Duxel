#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using Duxel.LiquidGlass;
using System.Runtime.InteropServices;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    [LibraryImport("libDuxelMacTests.dylib",
        StringMarshalling = StringMarshalling.Utf8)]
    private static partial int dx_style_window(string path, int catalog);
    internal static bool CaptureWindow(string path) => CaptureWindow(path, catalog: true);
    private static bool CaptureWindow(string path, bool catalog) => dx_style_window(path, catalog ? 1 : 0) switch
    {
        1 => false,
        2 => true,
        _ => throw new InvalidOperationException("Could not capture this process's window.")
    };

    private IEnumerable<IEnumerable<int>> DesktopEditors()
    {
        bool Visible(string name, UiAccessibilityRole role) => Controls().Any(n => n.Name == name && n.Role == role && !n.Offscreen);
        yield return Page("macOS / ComboBox");
        yield return Expect("initial empty folder", () => string.IsNullOrEmpty(Node("폴더", ComboBox).Value));
        yield return Press(Point(Node("폴더", ComboBox).Bounds, .3f));
        yield return Key(-2, "무");
        yield return Shot("folder-composition");
        yield return Key(-1, "문");
        yield return Expect("committed folder filter", () => Node("폴더", ComboBox).Value == "문" &&
            Visible("문서", Option) && !Visible("다운로드", Option));
        yield return Click("문서", Option);
        yield return Expect("chosen folder", () => Node("폴더", ComboBox).Value == "문서" && !Visible("문서", Option));
        yield return Shot("folder-choice");

        yield return Page("macOS / Stepper");
        yield return Press(Point(Node("복사 매수", SpinButton).Bounds, .35f));
        yield return Key(0, "a", 1);
        yield return Key(-1, "41");
        yield return Key(36, "\r");
        yield return Expect("commit edited count", () => Node("복사 매수", SpinButton).Value == "41");
        yield return Click("한 부 추가");
        yield return Expect("increment edited count", () => Node("복사 매수", SpinButton).Value == "42");
        yield return Shot("copies-incremented");

        yield return Page("Liquid Glass / Input");
        yield return Click("이메일", Edit);
        yield return Key(-1, "test@example.invalid");
        yield return Expect("email keeps focus and typed content", () =>
            Node("이메일", Edit).Focused && Node("이메일", Edit).Value == "test@example.invalid");
        yield return Shot("email-edit");
    }

    private IEnumerable<IEnumerable<int>> DesktopControls()
    {
        yield return Page("Liquid Glass / Button");
        foreach (var (name, value) in new[] { ("증가","1"), ("증가","2"), ("초기화","0"), ("감소","-1") })
        {
            yield return Click(name);
            yield return Expect(name, () => Controls().Any(n => n.Role == UiAccessibilityRole.Label && n.Name == value));
        }
        foreach (var step in ToggleSwitch("Liquid Glass / Switch","알림 허용")) yield return step;
        yield return Page("Liquid Glass / Checkbox");
        yield return Click("파일 확장자 보기", Checkbox);
        yield return Expect("checkbox", () => Node("파일 확장자 보기", Checkbox).Checked == false);
        yield return Page("macOS / Slider");
        var rail = Node("색상 강도", Slider).Bounds;
        yield return Press(Point(rail,.58f), Point(rail,.86f));
        yield return Expect("drag", () => Node("색상 강도", Slider).Range?.Value is >= 85 and <= 90);
        yield return Press(Point(rail, .86f), Point(rail, .01f), holdMs : 180);
        yield return Expect("release raised thumb at minimum", () => Node("색상 강도", Slider).Range?.Value == 0);
        yield return Page("macOS / SegmentedControl");
        foreach (var name in new[] { "주", "월", "일" })
        {
            yield return Click(name, RadioButton);
            yield return Expect(name, () => Node(name, RadioButton).Selected == true);
        }
        foreach (var page in new[] { "SearchBox", "Toolbar", "Sidebar" })
        {
            yield return Page("macOS / "+page);
            yield return Click("검색", SearchBox);
            yield return Key(-1,"문서");
            yield return Expect("search", () => Node("검색", SearchBox).Value == "문서");
            yield return Click("검색어 지우기");
            yield return Expect("clear", () => string.IsNullOrEmpty(Node("검색", SearchBox).Value));
        }
        yield return Click("최근 파일 보기", Checkbox);
        yield return Expect("recent files", () => Node("최근 파일 보기", Checkbox).Checked == false);
        foreach (var step in ToggleSwitch("macOS / Group","알림 허용")) yield return step;
        yield return Click("알림음 재생", Checkbox);
        yield return Expect("sound", () => Node("알림음 재생", Checkbox).Checked == true);
        yield return Page("macOS / Text");
        yield return Expect("heading and body", () => Label("화면 모드 설정") && Label("선택한 항목에 표시할 색상"));
        yield return Page("macOS / Sheet");
        yield return Click("시트 열기");
        yield return Expect("show sheet", () => Controls().Any(n => n.Role == Button && n.Name == "완료"));
        yield return Settle(280);
        yield return Shot("desk-sheet");
        yield return Click("완료");
        yield return Expect("close sheet", () => !Controls().Any(n => n.Role == Button && n.Name == "완료"));
    }

    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial int dx_test_switches(int refresh);

    private IEnumerable<IEnumerable<int>> ControlRenderers()
    {
        string path = Path.Combine(_output, "renderer-test.txt");
        string saved = Path.ChangeExtension(path, "renderer.txt");
        File.WriteAllText(path, "ko");
        try
        {
            _localized = new GalleryLocalizedScreen(_services, _session, path);
            yield return Page("Widget.Switch");
            yield return Expect("Duxel is the default", () => _observer.GlassRenderer == GlassControlRenderer.Duxel &&
                Node("위젯 테마", ComboBox).Value == "Liquid Glass" && !File.Exists(saved));
            bool? value = Node("알림 허용", Switch).Checked;
            dx_test_switches(1);
            yield return Expect("no NSSwitch in the default painter", () => dx_test_switches(0) == 0);
            foreach (var (mode, accept) in new[] { (GlassControlRenderer.AppKit,false),
                (GlassControlRenderer.AppKit,true), (GlassControlRenderer.Duxel,true) })
            {
                yield return Click("설정");
                yield return Settle(240);
                yield return Click(mode.ToString(), RadioButton);
                yield return Expect("renderer preview " + mode, () => Node(mode.ToString(), RadioButton).Selected == true);
                if (accept) yield return Shot("renderer-choice-" + mode);
                yield return Click(accept ? "적용" : "취소");
                yield return Settle(370);
                bool system = accept && mode == GlassControlRenderer.AppKit;
                yield return Expect("save or cancel " + mode, () =>
                    _observer.GlassRenderer == (system ? GlassControlRenderer.AppKit : GlassControlRenderer.Duxel) &&
                    (accept ? File.ReadAllText(saved) == mode.ToString() : !File.Exists(saved)));
                yield return Expect("preserve widget state " + mode, () => _observer.SelectedPage == "Widget.Switch" &&
                    Node("알림 허용", Switch).Checked == value && Node("위젯 테마", ComboBox).Value == "Liquid Glass");
                dx_test_switches(1);
                yield return Expect("validate live switches " + mode, () =>
                    system ? dx_test_switches(0) > 0 : dx_test_switches(0) == 0);
                var target = Node("알림 허용", Switch).Bounds;
                yield return Press(new(target.X + 22, target.Y + target.Height / 2));
                value = !value;
                yield return Expect("switch activates once " + mode, () => Node("알림 허용", Switch).Checked == value);
                if (!accept) continue;
                _localized.Dispose();
                _localized = new GalleryLocalizedScreen(_services, _session, path);
                yield return Page("Widget.Switch");
                yield return Expect("restore renderer on reopen " + mode, () => _observer.GlassRenderer == mode);
                value = Node("알림 허용", Switch).Checked;
            }
        }
        finally
        {
            _localized?.Dispose();
            _localized = null;
        }
    }

    private bool CommonTree(bool expanded)
    {
        var nodes = _ui.AccessibilityTree!.CaptureSnapshot().Elements.Select(e => e.Node).ToArray();
        var header = Node("공통 위젯", Button);
        var children = nodes.Where(n => n.Role == Link && n.Name.StartsWith(SharedControlPage.Prefix, StringComparison.Ordinal)).ToArray();
        var expected = _observer.PageTitles.Where(p => p.StartsWith(SharedControlPage.Prefix, StringComparison.Ordinal)).ToHashSet();
        if (header.Expansion != (expanded ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed) ||
            _observer.SelectedPage != "Widget.Switch" || !Controls().Any(n => n.Role == Link && n.Name == "위젯 테마 비교") ||
            !nodes.Any(n => n.Role == Button && n.Name == "레이아웃 위젯" && n.ParentId == header.ParentId)) return false;
        if (!expanded) return children.Length == 0 && !nodes.Any(n => n.Role == Group && n.LabeledBy == header.Id);
        return expected.Count > 0 && expected.Count == children.Length && expected.SetEquals(children.Select(n => n.Name)) &&
            nodes.Any(n => n.Role == Group && n.LabeledBy == header.Id && children.All(c => c.ParentId == n.Id));
    }

    private IEnumerable<IEnumerable<int>> GallerySettings()
    {
        // Use the real settings screen with its own language and theme files.
        string path = Path.Combine(_output, "language.txt");
        string saved = Path.ChangeExtension(path, "theme.txt");
        File.WriteAllText(path, "ko");
        try
        {
            _localized = new GalleryLocalizedScreen(_services, _session, path);
            yield return Page("Widget.Switch");
            string initial = _observer.GalleryTheme.Name;
            string widgets = initial;
            yield return Expect("unselected preview inherits the shell on startup", () =>
                Node("위젯 테마", ComboBox).Value == initial && _observer.WidgetTheme.Name == initial);
            bool? enabled = Node("알림 허용", Switch).Checked;
            yield return Click("알림 허용", Switch);
            yield return Expect("change the shared switch before switching themes", () =>
                enabled.HasValue && Node("알림 허용", Switch).Checked == !enabled);
            foreach (var (theme, save, stem) in new[] {
                ("Fluent 2",false,"cancel"), ("Fluent 2",true,"fluent"),
                ("Material 3",true,"material"), ("Liquid Glass",true,"glass") })
            {
                yield return Click("설정");
                yield return Settle(240);
                yield return Click("갤러리 테마", ComboBox);
                yield return Settle(210);
                if (!save) yield return Shot("settings-options");
                yield return Click(theme, Option);
                yield return Expect("theme draft " + theme, () => Node("갤러리 테마", ComboBox).Value == theme);
                yield return Click(save ? "적용" : "취소");
                yield return Settle(360);
                yield return Expect("gallery theme " + stem, () =>
                    _observer.GalleryTheme.Name == (save ? theme : initial) &&
                    (save ? File.ReadAllText(saved) == theme : !File.Exists(saved)));
                // Before an explicit choice the preview follows the shell.
                // The two settings are independent after using the preview menu.
                if (stem == "fluent") widgets = theme;
                yield return Expect(stem + " preserves page, switch and preview policy", () =>
                    _observer.SelectedPage == "Widget.Switch" && Node("알림 허용", Switch).Checked == !enabled &&
                    _observer.WidgetTheme.Name == widgets && Node("위젯 테마", ComboBox).Value == widgets);
                if (!save) continue;
                yield return Shot("settings-" + stem);
                yield return Expect(stem + " common controls belong to their own group", () => CommonTree(true));
                yield return Click("공통 위젯");
                yield return Settle(220);
                yield return Expect(stem + " collapse only common controls", () => CommonTree(false));
                yield return Shot("tree-folded-" + stem);
                yield return Click("공통 위젯");
                yield return Settle(220);
                yield return Expect(stem + " restore common controls", () => CommonTree(true));
                yield return Page(ProjectBoardPage.PageTitle);
                yield return Shot("sidebar-" + stem);
                foreach (var (filter, page) in new[] {
                    ("Material 3", "Material 3"), ("Liquid Glass", GlassGallery.All[0].Page),
                    ("Fluent 2", "Fluent"), ("공통 항목", SharedWidgetsPage.PageTitle),
                    ("모든 테마", SharedWidgetsPage.PageTitle) })
                {
                    yield return Click("예제 필터", ComboBox);
                    yield return Settle(350);
                    if (filter == "Material 3")
                    {
                        yield return Shot("filter-" + stem);
                        yield return Expect(stem + " filter fits the title and description", () =>
                            Node("Liquid Glass", Option).Bounds.Height <= Node("Material 3", Option).Bounds.Height + 12 &&
                            Node("Liquid Glass", Option).Hint?.Contains("macOS 27", StringComparison.Ordinal) == true);
                    }
                    yield return Click(filter, Option);
                    yield return Settle(310);
                    yield return Expect(stem + " gallery filters " + filter, () =>
                        _observer.SelectedPage == page && Node("예제 필터", ComboBox).Value == filter &&
                        _observer.WidgetTheme.Name == widgets && _observer.GalleryTheme.Name == theme);
                }
                yield return Page("Widget.Switch");
                if (stem == "glass") continue;
                widgets = stem == "fluent" ? "Liquid Glass" : "Fluent 2";
                yield return Click("위젯 테마", ComboBox);
                yield return Settle(240);
                yield return Click(widgets, Option);
                yield return Settle(320);
                yield return Expect(stem + " explicit widget theme is independent of the shell and filter", () =>
                    Node("위젯 테마", ComboBox).Value == widgets && _observer.WidgetTheme.Name == widgets &&
                    _observer.GalleryTheme.Name == theme && Node("예제 필터", ComboBox).Value == "모든 테마" &&
                    Node("알림 허용", Switch).Checked == !enabled);
            }
            _localized.Dispose();
            _localized = new GalleryLocalizedScreen(_services, _session, path);
            yield return Expect("reopen with saved gallery theme", () =>
                _observer.GalleryTheme.Name == "Liquid Glass" && _observer.WidgetTheme.Name == "Liquid Glass" &&
                File.ReadAllText(path) == "ko");
        }
        finally
        {
            _localized?.Dispose();
            _localized = null;
        }
    }

    private IEnumerable<IEnumerable<int>> SharedWidgets()
    {
        yield return Page(SharedWidgetsPage.PageTitle);
        var original = Node("표시 이름", Edit).Id;
        yield return Click("표시 이름", Edit);
        yield return Key(0, "a", 1);
        yield return Key(-1, "서울");
        yield return Expect("edit name", () => Node("표시 이름", Edit).Value == "서울");
        yield return Click("알림 허용", Switch);
        yield return Click("알림음 재생", Checkbox);
        yield return Click("격자", RadioButton);
        yield return Click("주기 선택", ComboBox);
        yield return Settle(200);
        yield return Click("일주일에 한 번", Option);
        var slider = Node("알림 음량", Slider).Bounds;
        yield return Press(Point(slider,.65f), Point(slider,.35f));
        yield return Expect("move volume", () => Node("알림 음량", Slider).Range?.Value is > 20 and < 50);
        var level = Node("알림 음량", Slider).Range?.Value;
        yield return Click("적용");
        foreach (var (name, stem) in new[] { ("Fluent 2","fluent"), ("Material 3","material"), ("Liquid Glass","glass") })
        {
            yield return Click(name, RadioButton);
            yield return Settle(350);
            yield return Expect(name, () => _observer.SelectedPage == SharedWidgetsPage.PageTitle &&
                Node(name, RadioButton).Selected == true && _observer.WidgetTheme.Name == name &&
                Node("예제 필터", ComboBox).Value == "모든 테마");
            yield return Expect("same editor", () => Node("표시 이름", Edit).Id == original && Node("표시 이름", Edit).Value == "서울");
            yield return Expect("same toggles", () => Node("알림 허용", Switch).Checked == false &&
                Node("알림음 재생", Checkbox).Checked == false);
            yield return Expect("same selection", () => Node("격자", RadioButton).Selected == true &&
                Node("주기 선택", ComboBox).Value == "일주일에 한 번");
            yield return Expect("same level and count", () => Node("알림 음량", Slider).Range?.Value == level && Label("적용 횟수 1회"));
            yield return Shot("shared-" + stem);
        }
        yield return Click("초기화");
        yield return Expect("reset state", () => Node("표시 이름", Edit).Value == "Duxel" &&
            Node("알림 허용", Switch).Checked == true && Label("적용 횟수 0회"));
    }

    private IEnumerable<IEnumerable<int>> Appearance()
    {
        yield return Page("macOS / Appearance");
        yield return Expect("system default", () => Node("자동",Checkbox).Checked == true);
        foreach (var name in new[] { "라이트 모드","보라색","다크 모드","파란색","분홍색","빨간색","주황색","노란색","초록색","회색","시스템 색상","자동" })
        {
            yield return Click(name,Checkbox);
            yield return Expect(name, () => Node(name,Checkbox).Checked == true);
            if (name is "보라색" or "다크 모드")
            {
                yield return Settle(260);
                yield return Shot(name == "보라색" ? "mac-light" : "mac-dark");
            }
        }
        var preview = Node("Liquid Glass 농도",Slider).Bounds;
        yield return Press(Point(preview,.6f),Point(preview,.15f));
        yield return Expect("glass clear", () => Node("Liquid Glass 농도",Slider).Range?.Value is >= 7 and <= 19);
        yield return Shot("mac-clear");
        yield return Press(Point(preview,.15f),Point(preview,.95f));
        yield return Expect("glass tinted", () => Node("Liquid Glass 농도",Slider).Range?.Value is >= 93);
        yield return Shot("mac-tinted");
        yield return Press(Point(preview,.95f),Point(preview,.6f));
        yield return Click("투명도 줄이기",Switch);
        yield return Expect("opaque sidebar", () => Node("투명도 줄이기",Switch).Checked == true);
        yield return Click("투명도 줄이기",Switch);
        yield return Click("조절…");
        yield return Expect("open adjustment", () => Controls().Any(n => n.Role == Slider && n.Name == "색상 강도"));
        yield return Settle(280);
        var slider = Node("색상 강도",Slider).Bounds;
        yield return Press(Point(slider,.6f),Point(slider,.25f));
        int amount = (int)Node("색상 강도",Slider).Range!.Value.Value;
        yield return Expect("adjustment drag", () => amount is >= 20 and <= 30);
        yield return Shot("mac-adjust");
        yield return Click("적용");
        yield return Expect("apply", () => Label(amount+"%") && !Controls().Any(n => n.Role == Slider && n.Name == "색상 강도"));
        yield return Click("조절…");
        yield return Settle(280);
        yield return Press(Point(slider,.25f),Point(slider,.9f));
        yield return Click("취소");
        yield return Expect("cancel", () => Label(amount+"%") && !Controls().Any(n => n.Role == Slider && n.Name == "색상 강도"));
        yield return Click("알림",Checkbox);
        yield return Click("알림음 재생",Switch);
        yield return Click("소리",Checkbox);
        yield return Expect("shared notification sound",() => Node("알림음 재생",Switch).Checked == false);
        yield return Click("음소거",Checkbox);
        yield return Expect("mute sound",() => Node("음소거",Checkbox).Checked == true);
        yield return Click("키보드",Checkbox);
        yield return Click("키보드로 이동하기",Switch);
        yield return Expect("keyboard settings",() => Node("키보드로 이동하기",Switch).Checked == false);
        yield return Click("사이드바",Checkbox);
        yield return Expect("sidebar options", () => Label("사이드바 항목 간격"));
        float y = Node("손쉬운 사용",Checkbox).Bounds.Y;
        yield return Click("넓게",RadioButton);
        yield return Expect("wide spacing", () => Node("손쉬운 사용",Checkbox).Bounds.Y > y);
        yield return Click("간결하게",RadioButton);
        yield return Expect("tight spacing", () => Node("손쉬운 사용",Checkbox).Bounds.Y < y);
        yield return Click("사이드바 제목 보기",Checkbox);
        yield return Expect("hide title", () => !Label("Duxel 설정"));
        yield return Click("사이드바 보기",Switch);
        yield return Expect("hide sidebar", () => !Controls().Any(n => n.Role == Checkbox && n.Name == "화면 모드"));
        yield return Click("사이드바 표시 전환");
        yield return Expect("reopen sidebar", () => Node("사이드바 보기",Switch).Checked == true);
        yield return Click("설정 검색",SearchBox);
        yield return Key(-1,"색상 강도");
        yield return Expect("find nested setting", () => Controls().Any(n => n.Role == Button && n.Name == "화면 모드"));
        yield return Click("검색어 지우기");
        yield return Click("설정 검색",SearchBox);
        yield return Key(-1,"대비 증가");
        yield return Expect("settings search", () => Controls().Any(n => n.Role == Button && n.Name == "손쉬운 사용"));
        yield return Click("손쉬운 사용");
        yield return Expect("select search result", () => Node("손쉬운 사용",Checkbox).Checked == true);
        yield return Click("대비 증가",Switch);
        yield return Expect("contrast", () => Node("대비 증가",Switch).Checked == true);
        yield return Shot("mac-contrast");
        yield return Click("화면 모드",Checkbox);
        yield return Resize(820,720);
        yield return Settle(200);
        yield return Click("라이트 모드",Checkbox);
        yield return Expect("narrow controls", () => Node("라이트 모드",Checkbox).Checked == true);
        yield return Shot("mac-narrow");
        yield return Resize(480, 720);
        yield return Settle(200);
        yield return Click("다크 모드", Checkbox);
        yield return Expect("compact controls", () => Node("다크 모드",Checkbox).Checked == true);
        yield return Shot("mac-compact");
        yield return Resize(1440,900);
    }
}
#endif
