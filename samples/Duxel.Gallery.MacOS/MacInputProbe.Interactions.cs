#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    private IEnumerable<int> Interact(string[] groups)
    {
        foreach (var group in groups.Length == 0 ? new[] { "basic", "text", "secure", "particle", "mesh", "gallery", "glass", "dialogs", "drawer", "desktop", "fields", "appearance", "shared", "settings", "editor", "history", "gestures" } : groups)
        {
            Console.WriteLine($"GROUP {group} host active={_ui.IsHostWindowActive}");
            var steps = group switch
            {
                "basic" => Basic(checkSliderKey: true),
                "pointer" => Basic(checkSliderKey: false),
                "repaints" => Repaints(),
                "responses" => Responses(),
                "rapid" => RapidClicks(),
                "idle" => AfterIdle(),
                "workflows" => Workflows(),
                "outcomes" => Outcomes(),
                "text" => Typing(),
                "secure" => SecureInput(),
                "particle" => Particles(),
                "mesh" => Mesh(),
                "gallery" => Gallery(),
                "sidebar" => Sidebar(),
                "dialogs" => Dialogs(),
                "drawer" => Drawer(),
                "desktop" => DesktopControls(),
                "fields" => DesktopEditors(),
                "captions" => Captions(),
                "typography" => Typography(),
                "appearance" => Appearance(),
                "shared" => SharedWidgets(),
                "settings" => GallerySettings(),
                "renderers" => ControlRenderers(),
                "editor" => Editor(),
                "history" => History(),
                "gestures" => Gestures(),
                "preview" => Preview(),
                "theme-preview" => EditCommonSwitch(record: true),
                "sidebar-preview" => SidebarPreview(),
                "glass" => ToggleSwitch("Liquid Glass / Switch", "알림"),
                _ => throw new ArgumentException($"Unknown macOS test group '{group}'.")
            };
            foreach (var step in steps)
                foreach (int wait in step) yield return wait;
        }
        Console.WriteLine($"PASS {_checks} native checks.");
    }

    private IEnumerable<IEnumerable<int>> Basic(bool checkSliderKey)
    {
        yield return Page("Button");
        for (int i = 1; i <= 12; i++)
        {
            yield return Click("카운터 증가");
            yield return Expect($"counter {i}", () => Label($"클릭 횟수 : {i}"));
        }
        yield return Shot("counter");
        for (int i = 13; i <= 100; i++)
            yield return Click("카운터 증가");
        yield return Expect("100 consecutive clicks", () => Label("클릭 횟수 : 100"));
        yield return Shot("hundred-clicks");
        yield return Click("페이지 전체 C# 복사");
        yield return Expect("copy full example", () => _clipboard.Contains("Fluent.Button", StringComparison.Ordinal));
        yield return Page("Checkbox");
        var state = Node("혼합 상태에서 시작", Checkbox).ToggleState;
        yield return Click("혼합 상태에서 시작", Checkbox);
        yield return Expect("checkbox", () => Node("혼합 상태에서 시작", Checkbox).ToggleState != state);
        yield return Page("RadioGroup");
        yield return Click("품질 우선", RadioButton);
        yield return Expect("radio", () => Node("품질 우선", RadioButton).Selected == true);
        foreach (var step in ToggleSwitch("Switch", "기능 사용")) yield return step;
        foreach (var step in ToggleSwitch("Material 3 / Switch", "알림")) yield return step;
        yield return Page("Slider");
        var bounds = Node("값 조절", Slider).Bounds;
        yield return Press(Point(bounds,.35f), Point(bounds,.83f));
        yield return Expect("slider drag", () => Node("값 조절", Slider).Range?.Value > .8);
        if (checkSliderKey)
        {
            double value = Node("값 조절", Slider).Range!.Value.Value;
            yield return Key(123, "\uf702");
            yield return Expect("left arrow", () => Node("값 조절", Slider).Range?.Value < value);
        }
        yield return Shot("slider");
        yield return Page("Menu");
        yield return Click("메뉴 열기");
        yield return Expect("open menu", () => Controls().Any(n => n.Role == MenuItem));
        yield return Key(53, "\u001b");
        yield return Expect("close menu", () => !Controls().Any(n => n.Role == MenuItem));
    }

    private IEnumerable<IEnumerable<int>> ToggleSwitch(string page, string name)
    {
        yield return Page(page);
        bool? previous = Node(name, Switch).Checked;
        yield return Click(name, Switch);
        yield return Expect("switch toggle", () => Node(name, Switch).Checked == !previous);
        yield return Click(name, Switch);
        yield return Expect("switch restore", () => Node(name, Switch).Checked == previous);
    }

    private IEnumerable<IEnumerable<int>> Typing()
    {
        yield return Page("Input");
        yield return Click("한 줄 입력", Edit);
        yield return Expect("focus edit", () => Node("한 줄 입력", Edit).Focused);
        yield return Key(0, "a", 1);
        yield return Key(-1, "Duxel ");
        yield return Expect("select all and replace", () => Node("한 줄 입력", Edit).Value == "Duxel ");
        yield return Key(-2, "한");
        yield return Shot("composition");
        yield return Key(-1, "한글");
        yield return Expect("Korean commit", () => Node("한 줄 입력", Edit).Value == "Duxel 한글");
        yield return Key(-1, "🚀");
        yield return Expect("supplementary character", () => Node("한 줄 입력", Edit).Value == "Duxel 한글🚀");
        yield return Key(51, "\u007f");
        yield return Expect("delete a grapheme", () => Node("한 줄 입력", Edit).Value == "Duxel 한글");
        yield return Shot("typing");
        yield return Key(0, "a", 1);
        yield return Key(8, "c", 1);
        yield return Expect("Command+C", () => _clipboard == "Duxel 한글");
        yield return Key(7, "x", 1);
        yield return Expect("Command+X", () => _clipboard == "Duxel 한글" && string.IsNullOrEmpty(Node("한 줄 입력", Edit).Value));
        yield return Key(9, "v", 1);
        yield return Expect("Command+V", () => Node("한 줄 입력", Edit).Value == "Duxel 한글");
        yield return Page("TextField");
        yield return Click("이름 지우기");
        yield return Expect("clear", () => string.IsNullOrEmpty(Node("이름", Edit).Value));
        yield return Click("이름 복원");
        yield return Expect("restore", () => Node("이름", Edit).Value == "디모이");
        yield return Click("이름 읽기 전용 전환");
        yield return Expect("read only", () => Node("이름", Edit).ReadOnly);
    }

    private IEnumerable<IEnumerable<int>> Particles()
    {
        yield return Page("GPU particle simulation");
        yield return Expect("initial state", () => Label("입자 64/512 · 갱신 요청 0회"));
        yield return Click("한 단계 진행");
        yield return Expect("step once", () => Label("갱신 요청 1회"));
        yield return Click("입자 64개 추가");
        yield return Expect("append", () => Label("입자 128/512"));
        yield return Click("입자 가득 채우기");
        yield return Expect("fill", () => Label("입자 512/512") && _ui.GetRendererFrameMetrics().GpuParticleCount == 512);
        yield return Click("입자 속도 높이기", Switch);
        yield return Expect("faster", () => Node("입자 속도 높이기", Switch).Checked == true);
        yield return Click("연속 재생", Switch);
        yield return Expect("continuous dispatch", () => Node("연속 재생", Switch).Checked == true
            && _ui.GetRendererFrameMetrics().GpuParticleDispatches > 0);
        var area = Node("GPU 입자 시뮬레이션 미리 보기", Pane).Bounds;
        yield return Press(Point(area,.85f), Point(area,.54f));
        yield return Expect("boundary drag", () => Label("영역 너비 54%"));
        yield return Settle(230);
        yield return Shot("particles");
        yield return Click("연속 재생", Switch);
        yield return Expect("pause", () => Node("연속 재생", Switch).Checked == false);
        yield return Click("시뮬레이션 초기화");
        yield return Expect("reset", () => Label("입자 64/512 · 갱신 요청 0회") && Label("영역 너비 85%"));
    }

    private IEnumerable<IEnumerable<int>> Mesh()
    {
        yield return Page("Windpost 3D");
        yield return Expect("3D content", () => _ui.GetRendererFrameMetrics().MeshInstances > 0);
        foreach (var name in new[] { "섬 더 표시", "그림자 표시", "점광원", "후처리", "법선 표시", "풍차 돌리기", "3D 자동 조절", "30 FPS로 줄이기" })
        {
            var old = Node(name, Switch).Checked;
            yield return Click(name, Switch);
            yield return Expect(name, () => Node(name, Switch).Checked == !old);
            yield return Click(name, Switch);
            yield return Expect(name+" restore", () => Node(name, Switch).Checked == old);
        }
        long full = _ui.GetRendererFrameMetrics().MeshColorPixels;
        yield return Click("3D 50%");
        yield return Expect("half resolution", () => _ui.GetRendererFrameMetrics().MeshColorPixels < full*.4);
        yield return Click("3D 75%");
        yield return Expect("75% resolution", () => _ui.GetRendererFrameMetrics().MeshColorPixels > full*.5);
        yield return Click("3D 100%");
        yield return Expect("full resolution", () => _ui.GetRendererFrameMetrics().MeshColorPixels == full);
        var area = Node("윈드포스트 3D 미리 보기", Pane).Bounds;
        yield return Press(Point(area,.4f), Point(area,.7f));
        yield return Shot("windpost");
        yield return Click("카메라 초기화");
    }

    private IEnumerable<IEnumerable<int>> Drawer()
    {
        yield return Page("Material 3 / DismissibleDrawerSheet");
        for (int i = 0; i < 3; i++)
        {
            yield return Click("옵션 더 보기");
            yield return Expect("open inline drawer", () => Controls().Any(n => n.Role == Button && n.Name == "닫기"));
            yield return Settle(450);
            if (i == 0) yield return Shot("drawer");
            yield return Click("닫기");
            yield return Expect("close inline drawer", () => !Controls().Any(n => n.Role == Button && n.Name == "닫기"));
            yield return Settle(350);
        }
    }

    private IEnumerable<IEnumerable<int>> Dialogs()
    {
        yield return Page("파일 대화 상자");
        string[] names = ["파일 열기", "다른 이름으로 저장", "폴더 선택"];
        for (int i = 0; i < names.Length; i++)
        {
            dx_test_cancel_panel(i);
            yield return Click(names[i]);
            yield return Expect(names[i], () => dx_test_cancel_panel(-1) == 1 && Label("선택을 취소했습니다."));
        }
    }

    private IEnumerable<IEnumerable<int>> Gestures()
    {
        UiRect Scene() => Controls().First(n => n.Role == Pane && InPage(n) &&
            n.Name.EndsWith("미리 보기", StringComparison.Ordinal)).Bounds;
        yield return Page("Camera and picking");
        var camera = (CameraPickingPage)_observer.RenderLabForPage("Camera and picking");
        var area = Scene();
        var initial = camera.CameraCenter;
        yield return Press(Point(area, .28f), Point(area, .43f));
        yield return Expect("pan camera", () => camera.CameraCenter != initial);
        string before = camera.Observation;
        yield return Wheel(Point(area, .38f), 0, 2);
        yield return Expect("zoom around pointer", () => camera.Observation != before);
        var center = camera.CameraCenter;
        yield return Press(Point(camera.MinimapBounds, .2f), Point(camera.MinimapBounds, .7f));
        yield return Expect("navigate minimap", () => camera.CameraCenter != center);
        yield return Click("카메라 초기화");
        yield return Expect("reset camera", () => camera.CameraCenter == default);

        yield return Page(BezierPage.PageTitle);
        var curve = _observer.RenderLabForPage(BezierPage.PageTitle);
        area = Scene();
        string original = curve.Observation;
        yield return Press(Point(area, .38f, .14f), Point(area, .12f, .48f));
        yield return Expect("move curve handle", () => curve.Observation != original);
        yield return Click("곡선 초기화");
        yield return Expect("restore curve", () => curve.Observation == original);

        yield return Page("Material 3 / CarouselParallaxScrollEffect");
        foreach (bool horizontal in new[] { true, false })
        {
            var pane = Controls().First(n => n.Role == Pane && InPage(n) &&
                n.Name != GalleryText.Get("Gallery page")
                && n.Scroll is { } scroll && (horizontal ? scroll.HorizontallyScrollable : scroll.VerticallyScrollable));
            yield return Wheel(Point(pane.Bounds), horizontal ? -1 : 0, horizontal ? 0 : -1);
            yield return Expect(horizontal ? "horizontal carousel" : "vertical carousel",
                () => Controls().Any(n => n.Id == pane.Id && n.Scroll?.Offset != pane.Scroll?.Offset));
        }
        yield return Shot("carousel");
    }

    private IEnumerable<IEnumerable<int>> Sidebar()
    {
        var shell = _observer.GalleryTheme;
        var widgets = _observer.WidgetTheme;
        var savedTheme = _ui.GetStyle(includeRequested: true);
        try
        {
            _observer.WidgetTheme = Widget.GetTheme("Liquid Glass");
            foreach (var theme in new[] { "Fluent 2", "Material 3", "Liquid Glass" })
            {
                _observer.GalleryTheme = Widget.GetTheme(theme);
                yield return Page("Widget.TextField");
                yield return Wheel(1000);
                var menu = _observer.NavigationScroll;
                var title = GalleryText.Get("Gallery navigation");
                yield return Expect(theme + " menu top", () => menu.Offset.Y == 0 && menu.VerticalScrollRange > 1000);
                var pane = Node(title, Pane);
                var point = Point(pane.Bounds);
                yield return Wheel(point, 0, -1);
                yield return Expect(theme + " menu wheel", () => menu.Offset.Y > 0);
                float one = menu.Offset.Y;
                yield return Wheel(1000);
                yield return Expect(theme + " return to top", () => menu.Offset.Y == 0);
                foreach (bool precise in new[] { false, true })
                {
                    // 36 points on this host represent one detent. Send
                    // the return travel through the precision path.
                    _wheelPasses = 0;
                    dx_test_wheel(point.X, point.Y, 0, (precise ? 36f : -1f) / 16, 16, precise ? 1 : 0);
                    yield return Expect(theme + (precise ? " precision return" : " fractional wheel"),
                        () => Math.Abs(menu.Offset.Y - (precise ? 0 : one)) < .01f &&
                            Node(title, Pane).Scroll?.Offset.Y == menu.Offset.Y);
                    Console.WriteLine($"WHEEL {theme} precise={precise} packets=16 passes={_wheelPasses} offset={menu.Offset.Y}");
                    if (_wheelPasses is < 1 or > 2)
                        throw new InvalidOperationException($"The {theme} sidebar handled each wheel packet separately.");
                }
                yield return CheckReversal();
                IEnumerable<int> CheckReversal()
                {
                    Begin(theme + " wheel reversal");
                    _wheelPasses = 0;
                    dx_test_wheel(point.X, point.Y, 0, 1, 128, 1);
                    dx_test_wheel(point.X, point.Y, 0, -36, 1, 1);
                    do { yield return 1; } while (menu.Offset.Y == 0);
                    double first = _clock.Elapsed.TotalMilliseconds;
                    var shown = menu.Offset.Y;
                    if (Math.Abs(shown - one) > .01f)
                        throw new InvalidOperationException($"{theme} reversed by {shown} instead of {one}.");
                    for (int i = 0; i < 3; i++)
                    {
                        // Tick runs inside Render. The tree publishes the current
                        // viewport after Render returns, before the next Tick.
                        yield return 1;
                        var published = Node(title, Pane).Scroll?.Offset.Y;
                        if (published != shown || menu.Offset.Y != shown)
                            throw new InvalidOperationException(
                                $"{theme} reversal frame {i} showed {shown}, published {published}, now at {menu.Offset.Y}.");
                    }
                    Console.WriteLine(FormattableString.Invariant(
                        $"REVERSAL {theme} packets=129 passes={_wheelPasses} offset={menu.Offset.Y:F3} ui_ms={first:F3}"));
                    if (_wheelPasses is < 2 or > 3)
                        throw new InvalidOperationException($"The {theme} sidebar took {_wheelPasses} passes for a wheel reversal.");
                    Passed(_action);
                }
                yield return Wheel(1000);
                yield return Expect(theme + " drag origin", () => menu.Offset.Y == 0);
                var x = pane.Bounds.X + (pane.Bounds.Width + pane.Scroll!.Value.Viewport.X) * .5f;
                yield return Press(new(x, pane.Bounds.Y + 7), new(x, point.Y));
                yield return Expect(theme + " thumb", () => menu.Offset.Y > menu.VerticalScrollRange * .4f &&
                    menu.Offset.Y < menu.VerticalScrollRange * .6f && Node(title, Pane).Scroll?.Offset.Y == menu.Offset.Y);
                Console.WriteLine($"SIDEBAR {theme} step={one} drag={menu.Offset.Y} range={menu.VerticalScrollRange}");
                yield return Wheel(1000);
                yield return Expect(theme + " release", () => menu.Offset.Y == 0 && _observer.SelectedPage == "Widget.TextField");
            }
            foreach (bool light in new[] { false, true })
            foreach (var key in new[] { "Widget.TextField", "Widget.Text", SharedWidgetsPage.PageTitle })
            {
                string sample = light ? "light-" + key : key;
                IEnumerable<int> FieldShot(string state)
                {
                    // Readback and the composited window can clip an outer focus
                    // ring differently. Keep the two captures on the same input.
                    foreach (int wait in Shot($"{sample}-{state}")) yield return wait;
                    foreach (int wait in WindowShot($"{sample}-window-{state}")) yield return wait;
                    if (!_ui.IsHostWindowActive)
                        throw new InvalidOperationException($"The Gallery window lost focus during {sample} ({state}).");
                }

                _ui.RequestTheme((light ? UiCompiledDesign.Windows11 : UiCompiledDesign.Windows11Dark).Theme);
                yield return Page(key);
                var input = Node("표시 이름", Edit);
                Console.WriteLine($"FIELD {sample} {input.Bounds} scale={_ui.ContentScale}");
                yield return FieldShot("idle");
                yield return Click("표시 이름", Edit);
                yield return Expect(sample + " focus", () => Node("표시 이름", Edit).Focused);
                yield return FieldShot("focus");
                yield return Key(0, "a", 1);
                yield return Key(-1, "서울");
                yield return Expect(sample + " edit", () => Node("표시 이름", Edit).Value == "서울" &&
                    Node("표시 이름", Edit).Bounds == input.Bounds);
                yield return FieldShot("type");
                yield return Click("갤러리 메뉴 검색", SearchBox);
                yield return Expect(sample + " blur", () => !Node("표시 이름", Edit).Focused);
                yield return FieldShot("blur");
                if (!light)
                {
                    // Both appearances must start with the same text and insertion point.
                    yield return Click("표시 이름", Edit);
                    yield return Key(0, "a", 1);
                    yield return Key(-1, "Duxel");
                    yield return Click("갤러리 메뉴 검색", SearchBox);
                }
            }

            yield return Resize(1050,720);
            yield return WindowShot("sidebar-narrow");
            yield return Resize(1440,900);
            yield return WindowShot("sidebar-restored");
        }
        finally
        {
            _ui.RequestTheme(savedTheme);
            _observer.GalleryTheme = shell;
            _observer.WidgetTheme = widgets;
        }
    }

    private IEnumerable<IEnumerable<int>> Gallery()
    {
        yield return Page("Button");
        foreach (var name in new[] { "V-Sync", "이벤트 대기 모드", "갱신 영역 강조", "테마 전환" })
        {
            var old = Node(name, Switch).Checked;
            yield return Click(name, Switch);
            yield return Expect(name, () => Node(name, Switch).Checked == !old);
            if (name == "갱신 영역 강조") yield return Shot("repaint");
            yield return Click(name, Switch);
            yield return Expect(name+" restore", () => Node(name, Switch).Checked == old);
        }
        yield return Wheel(-5);
        yield return Expect("menu scroll", () => _observer.NavigationScroll.Offset.Y > 0);
        yield return Wheel(100);
        yield return Expect("menu top", () => _observer.NavigationScroll.Offset.Y == 0);
        yield return Click("갤러리 메뉴 검색", SearchBox);
        yield return Key(-1, "Slider");
        yield return Expect("menu search", () => Node("갤러리 메뉴 검색", SearchBox).Value == "Slider");
        yield return Click("Slider · Fluent 컨트롤");
        yield return Expect("select filtered page", () => _observer.SelectedPage == "Slider");
        yield return Resize(1050, 730);
        yield return Shot("resized");
        yield return Resize(1440, 900);
    }
}
#endif
