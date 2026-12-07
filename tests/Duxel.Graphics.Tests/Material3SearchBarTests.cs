using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3SearchBarTests
{
    private const string EditorLabel = "검색할 파일";
    private const string OpenLabel = "검색 결과 열기";
    private const string ResultsLabel = "검색 결과";
    private const string ResultLabel = "결과 선택";
    private const string BelowLabel = "아래쪽 콘텐츠";
    private const string Description = "최근 내려받은 폴더에서 이름이 일치하는 파일을 찾을 수 있습니다.";
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(600, 320));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        UiWidget? active = null;
        var rtl = false;

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            active!.Render(ui);
        }

        UiAccessibilityElement? Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Where(element => element.Node.Name == name && element.Node.Role == role).Cast<UiAccessibilityElement?>().SingleOrDefault();
        UiAccessibilityElement Require(string name, UiAccessibilityRole role) => Find(name, role)
            ?? throw new InvalidOperationException($"Missing {role} {name}.");
        void Frame(UiInputState? input = null, bool reducedMotion = false) =>
            fixture.Capture(Draw, input ?? Idle, prefersReducedMotion: reducedMotion);
        void Advance(double time, bool reducedMotion = false)
        {
            fixture.Context.State.AdvanceTime((float)time);
            Frame(reducedMotion: reducedMotion);
        }
        void Invoke(UiAccessibilityElement element, UiAccessibilityAction action = UiAccessibilityAction.Invoke)
        {
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not invoke {action} on {element.Node.Name}.");
            Frame();
        }

        var query = new UiState<string>("report");
        var expanded = new UiState<bool>(false);
        var chosen = 0;
        var input = Dux.Row(new UiFlexOptions(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Center) { MirrorInRightToLeft = true },
            Material.IconButton(OpenLabel, Material3Symbol.More, () => expanded.Value = !expanded.Value),
            Dux.Expanded(Material.SearchBar(EditorLabel, query.Binding, width: 300)));
        using var docked = Dux.Column(new UiFlexOptions(Spacing: 4),
            Dux.SizedBox(Material.ExpandedDockedSearchBarWithGap(ResultsLabel, input, expanded.Binding,
                Dux.Column(new UiFlexOptions(Spacing: 4), Material.Text(Description, Material3TextStyle.BodyMedium),
                    Material.TextButton(ResultLabel, () => { chosen++; expanded.Value = false; })),
                resultsHeight: 135, gap: 8), width: 240),
            Material.Text(BelowLabel));
        active = docked;
        Frame();
        var below = Require(BelowLabel, UiAccessibilityRole.Label).Node.Bounds;
        var search = Require(EditorLabel, UiAccessibilityRole.SearchBox);
        var opener = Require(OpenLabel, UiAccessibilityRole.Button);
        check(Find(ResultsLabel, UiAccessibilityRole.Group) is null && query.Value == "report",
            "Custom docked search initially exposes the input without rendering closed results");

        Invoke(opener);
        Frame();
        Advance(.015);
        var opening = Require(ResultsLabel, UiAccessibilityRole.Group).Node.Bounds;
        Advance(.5);
        var settled = Require(ResultsLabel, UiAccessibilityRole.Group).Node.Bounds;
        var detail = Require(Description, UiAccessibilityRole.Label).Node.Bounds;
        check(opening.Width < settled.Width && settled.Width == 240 && settled.Y >= search.Node.Bounds.Y + search.Node.Bounds.Height + 8 &&
            detail.Height > 20 && detail.Width <= 224 && settled.Height <= 135 &&
            Require(BelowLabel, UiAccessibilityRole.Label).Node.Bounds == below,
            $"Custom docked search animates and remeasures wrapped results at the anchor width without shifting siblings ({opening}; {settled}; {detail})");
        fixture.WriteCapturePng(Path.Combine(output, "search-bar-custom-input.png"), fixture.Capture(Draw));

        Invoke(Require(ResultLabel, UiAccessibilityRole.Button));
        Frame();
        check(!expanded.Value && chosen == 1 && query.Value == "report" && Find(ResultsLabel, UiAccessibilityRole.Group) is null,
            "A result action closes custom docked search without discarding the search query or leaving an accessible result");

        rtl = true;
        Advance(.5);
        Invoke(Require(EditorLabel, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
        expanded.Value = true;
        Frame(reducedMotion: true);
        var mirrored = Require(ResultsLabel, UiAccessibilityRole.Group).Node.Bounds;
        var rtlOpen = Require(OpenLabel, UiAccessibilityRole.Button).Node.Bounds;
        var rtlEdit = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
        check(mirrored.Width == 240 && rtlOpen.X > rtlEdit.X &&
            mirrored.X <= rtlEdit.X && mirrored.X + mirrored.Width >= rtlOpen.X + rtlOpen.Width,
            $"Custom docked search matches the mirrored anchor immediately when reduced motion is enabled ({mirrored}; {rtlOpen}; {rtlEdit})");
        Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default)] }, reducedMotion: true);
        check(!expanded.Value && Find(ResultsLabel, UiAccessibilityRole.Group) is null,
            "Escape closes custom docked results while keyboard focus stays at the search input");
        rtl = false;

        expanded.Value = true;
        Frame(reducedMotion: true);
        var outside = Idle with { MousePosition = new(565, 280), LeftMousePressed = true, LeftMouseDown = true };
        Frame(outside, reducedMotion: true);
        check(!expanded.Value && Find(ResultLabel, UiAccessibilityRole.Button) is null,
            "An outside press dismisses custom docked search and retires its results immediately");

        var full = new UiState<bool>(false);
        var appBarActions = 0;
        using var bars = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.AppBarWithSearch(Material.SearchBar("Toolbar query", query.Binding),
                navigationIcon: Material.IconButton("Search navigation", Material3Symbol.ArrowBack, () => appBarActions++),
                actions: Material.IconButton("Search actions", Material3Symbol.More, () => appBarActions++)),
            Material.ExpandedFullScreenContainedSearchBar("Expanded search",
                Material.SearchBar("Expanded query", query.Binding), full.Binding,
                Material.Text("Expanded results"), closeLabel: "Close expanded search", reducedMotion: true));
        active = bars;
        Frame(reducedMotion: true);
        var nav = Require("Search navigation", UiAccessibilityRole.Button);
        var toolbarQuery = Require("Toolbar query", UiAccessibilityRole.SearchBox);
        var actions = Require("Search actions", UiAccessibilityRole.Button);
        Invoke(nav);
        Invoke(actions);
        check(nav.Node.Bounds.X < toolbarQuery.Node.Bounds.X && actions.Node.Bounds.X > toolbarQuery.Node.Bounds.X && appBarActions == 2,
            "The search app bar places independently actionable navigation and action slots on either side of the input");
        rtl = true;
        Frame(reducedMotion: true);
        nav = Require("Search navigation", UiAccessibilityRole.Button);
        toolbarQuery = Require("Toolbar query", UiAccessibilityRole.SearchBox);
        actions = Require("Search actions", UiAccessibilityRole.Button);
        check(actions.Node.Bounds.X < toolbarQuery.Node.Bounds.X && nav.Node.Bounds.X > toolbarQuery.Node.Bounds.X,
            "The search app bar mirrors navigation and actions in right-to-left layout");
        rtl = false;
        full.Value = true;
        Frame(reducedMotion: true);
        var close = Require("Close expanded search", UiAccessibilityRole.Button);
        var expandedInput = Require("Expanded query", UiAccessibilityRole.SearchBox);
        var expandedResult = Require("Expanded results", UiAccessibilityRole.Label);
        Invoke(close);
        Frame(reducedMotion: true);
        check(expandedInput.Node.Bounds.Y < expandedResult.Node.Bounds.Y && !full.Value &&
            Find("Expanded query", UiAccessibilityRole.SearchBox) is null && query.Value == "report",
            "The contained full-screen search opens with custom input and closes without losing the query");

        CheckSearchAppBarScroll();
        CheckReverseSearchAppBarScroll();
        CheckFullScreenSearchTransition();
        CheckContainedSearchTransition();
        CheckSearchWindowBack(contained: false);
        CheckSearchWindowBack(contained: true);
        CheckDockedSearchTransition(gapped: false, nearBottom: false);
        CheckDockedSearchTransition(gapped: false, nearBottom: true);
        CheckDockedSearchTransition(gapped: true, nearBottom: false);
        CheckDockedSearchTransition(gapped: true, nearBottom: true);
        CheckSearchSurfaceStyles();
        CheckSearchAppBarScroll(custom: true);
        CheckStyledSearchEditor();
        CheckSearchAdornmentsAndTransformations();
        CheckSearchDecorationWidgets();
        CheckMultilineSearch();
        CheckSearchTypography(multiline: false);
        CheckSearchTypography(multiline: true);
        CheckSearchShape(multiline: false, polygon: false);
        CheckSearchShape(multiline: true, polygon: false);
        CheckSearchShape(multiline: false, polygon: true);
        CheckSearchShape(multiline: true, polygon: true);
        CheckStatefulInputNavigation(multiline: false);
        CheckStatefulInputNavigation(multiline: true);
        CheckStatefulSearchSelection(multiline: false, rightToLeft: false);
        CheckStatefulSearchSelection(multiline: false, rightToLeft: true);
        CheckStatefulSearchSelection(multiline: true, rightToLeft: false);
        CheckSearchImeNavigation(multiline: false);
        CheckSearchImeNavigation(multiline: true);

        void CheckSearchTypography(bool multiline)
        {
            const string standardLabel = "기본 글자 크기";
            const string displayLabel = "큰 글자 크기";
            var query = new UiState<string>("한글 report");
            var options = new Material3SearchInputOptions { LineLimits = multiline ? new(1, 2) : null };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchInputField(standardLabel, query.Binding, width: 420, options: options),
                Material.SearchInputField(displayLabel, query.Binding, width: 420,
                    options: options with { TextStyle = Material3TextStyle.DisplaySmall }));
            active = page;
            Frame();
            var standard = Require(standardLabel, UiAccessibilityRole.SearchBox).Node;
            var display = Require(displayLabel, UiAccessibilityRole.SearchBox).Node;
            var standardText = standard.TextLayout!.GetRangeExtents(0, query.Value.Length);
            var displayText = display.TextLayout!.GetRangeExtents(0, query.Value.Length);
            check(displayText.Width > standardText.Width * 1.5f && displayText.Height > standardText.Height &&
                display.Value == standard.Value && display.Bounds.Height >= standard.Bounds.Height,
                $"Search uses the selected Material type scale to lay out the same editable query (multiline={multiline})");
        }

        void CheckSearchShape(bool multiline, bool polygon)
        {
            const string label = "검색란 모양";
            var query = new UiState<string>("한글 report");
            var fill = new UiColor(45, 83, 122);
            var state = new Material3TextFieldStateColors(Container: fill, Text: new UiColor(255, 255, 255));
            var options = new Material3SearchInputOptions(Colors: new(Focused: state, Unfocused: state))
            {
                Corners = polygon ? null : new(TopStart: new(Radius: 28)),
                Polygon = polygon ? new(vertices: [new(.18f, 0), new(1, 0), new(1, 1), new(0, 1), new(0, .45f)]) : null,
                LineLimits = multiline ? new(1, 2) : null
            };
            using var input = Material.SearchInputField(label, query.Binding, options: options);
            active = input;
            foreach (var rightToLeft in new[] { false, true })
            {
                rtl = rightToLeft;
                var pixels = fixture.Capture(Draw, Idle);
                var editor = Require(label, UiAccessibilityRole.SearchBox);
                var bounds = editor.Node.Bounds;
                var left = SearchPixel(pixels, bounds.X + 4, bounds.Y + 4);
                var right = SearchPixel(pixels, bounds.X + bounds.Width - 5, bounds.Y + 4);
                check((rightToLeft ? right : left) != fill.Rgba && (rightToLeft ? left : right) == fill.Rgba &&
                    SearchPixel(pixels, bounds.X + bounds.Width / 2, bounds.Y + 8) == fill.Rgba,
                    $"The search container mirrors its custom shape without filling the cut-away corner (multiline={multiline}, polygon={polygon}, rtl={rtl})");
                Invoke(editor, UiAccessibilityAction.Focus);
                var focused = fixture.Capture(Draw, Idle);
                var top = new UiRect(bounds.X + bounds.Width / 3, bounds.Y, bounds.Width / 3, 3);
                check(HasSearchColor(focused, top, Material3Theme.LightColors.Primary, tolerance: 12) &&
                    Require(label, UiAccessibilityRole.SearchBox).Node.Value == query.Value,
                    $"The search focus outline follows the custom shape and keeps the accessible query (multiline={multiline}, polygon={polygon}, rtl={rtl})");
            }
            rtl = false;
        }

        void CheckSearchImeNavigation(bool multiline)
        {
            const string collapsed = "조합 검색";
            const string expanded = "펼친 조합 검색";
            const string suggestion = "검색 후보";
            var initial = multiline ? "첫 줄\n끝" : "원본";
            var query = new UiState<string>(initial);
            var state = new Material3SearchBarState();
            var submitted = 0;
            var options = multiline ? new Material3SearchInputOptions { LineLimits = new(1, 3) } : null;
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchBar(state, Material.SearchInputField(state, collapsed, query.Binding, () => submitted++, options: options)),
                Material.ExpandedDockedSearchBar(ResultsLabel,
                    Material.SearchInputField(state, expanded, query.Binding, () => submitted++, options: options),
                    state, Material.TextButton(suggestion, () => { }), reducedMotion: true));
            var ime = new SingleLineImeTests.Handler();
            fixture.Context.SetImeHandler(ime);
            try
            {
                active = page;
                Frame();
                Invoke(Require(collapsed, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
                Key(UiKey.Home, KeyModifiers.Ctrl);
                ime.Preedit = "하";
                Frame();
                foreach (var key in new[] { UiKey.DownArrow, UiKey.RightArrow, UiKey.Backspace, UiKey.Enter, UiKey.Escape })
                    Key(key);
                var source = Require(collapsed, UiAccessibilityRole.SearchBox).Node;
                check(query.Value == initial && source.TextInfo is { CaretUtf16: 0 } && source.Focused &&
                    submitted == 0 && state.TargetValue == Material3SearchBarValue.Collapsed,
                    $"Candidate keys leave composing search and its committed query untouched (multiline={multiline})");

                ime.Preedit = null;
                ime.Pending = "한";
                Key(UiKey.Enter);
                check(query.Value == "한" + initial && submitted == 0 && ime.Pending is null &&
                    state.TargetValue == Material3SearchBarValue.Expanded && Require(expanded, UiAccessibilityRole.SearchBox).Node.Focused,
                    $"Confirming Korean composition opens search once without submitting or inserting a newline (multiline={multiline})");

                ime.Preedit = "그";
                Frame();
                Key(UiKey.DownArrow);
                Key(UiKey.Escape);
                check(state.TargetValue == Material3SearchBarValue.Expanded &&
                    Require(expanded, UiAccessibilityRole.SearchBox).Node.Focused && query.Value == "한" + initial,
                    $"While composing, Down and Escape leave the expanded search editor in place (multiline={multiline})");
                ime.Preedit = null;
                ime.Pending = "글";
                Key(UiKey.DownArrow);
                check(query.Value == "한글" + initial && Require(expanded, UiAccessibilityRole.SearchBox).Node.Focused,
                    $"A Down event delivered with an IME commit keeps focus in the editor (multiline={multiline})");
                Key(UiKey.Enter, multiline ? KeyModifiers.Ctrl : KeyModifiers.None);
                Key(UiKey.DownArrow);
                check(submitted == 1 && Require(suggestion, UiAccessibilityRole.Button).Node.Focused,
                    $"Search submit and result navigation resume after composition (multiline={multiline})");
                Key(UiKey.Escape);
            }
            finally { fixture.Context.SetImeHandler(new SingleLineImeTests.Handler()); }

            void Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
            {
                Frame(Idle with { KeyEvents = [new(key, true, modifiers)], Modifiers = modifiers });
                Frame(Idle with { KeyEvents = [new(key, false, KeyModifiers.None)] });
                Frame();
            }
        }

        void CheckStatefulSearchSelection(bool multiline, bool rightToLeft)
        {
            const string collapsed = "선택할 검색어";
            const string expanded = "편집할 검색어";
            var description = $"multiline={multiline}, RTL={rightToLeft}";
            var original = multiline ? "첫 줄\n다음 줄" : "AB123456";
            var query = new UiState<string>(original);
            var state = new Material3SearchBarState();
            var options = multiline
                ? new Material3SearchInputOptions { LineLimits = new(1, 3) }
                : new Material3SearchInputOptions { DisplayGrouping = new(4, "-") };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchBar(state, Material.SearchInputField(state, collapsed, query.Binding, options: options)),
                Material.ExpandedFullScreenContainedSearchBar(ResultsLabel,
                    Material.SearchInputField(state, expanded, query.Binding, options: options),
                    state, Material.Text("검색 결과"), reducedMotion: true));
            active = page;
            rtl = rightToLeft;
            Frame();
            Invoke(Require(collapsed, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
            Key(UiKey.End, KeyModifiers.Ctrl);
            Key(UiKey.LeftArrow);
            Key(UiKey.LeftArrow, KeyModifiers.Shift);
            var selected = Position(collapsed);
            Key(UiKey.DownArrow);
            check(selected.Caret < selected.Anchor && Position(expanded) == selected,
                $"Opening search preserves a backward selection and its display offsets ({description}; {selected}; {Position(expanded)})");
            Key(UiKey.RightArrow);
            Key(UiKey.RightArrow, KeyModifiers.Shift);
            var moved = Position(expanded);
            Key(UiKey.Escape);
            check(moved != selected && Position(collapsed) == moved && query.Value == original,
                $"Closing search returns the changed selection to the collapsed editor ({description}; {moved}; {Position(collapsed)})");
            Key(UiKey.Home, KeyModifiers.Ctrl);
            Key(UiKey.RightArrow);
            Frame(Idle with { CharEvents = [new('X')] });
            Frame();
            Frame(Idle with { CharEvents = [new('Y')] });
            Frame();
            check(query.Value == original.Insert(1, "XY"),
                $"Typing through the search transition continues from the raw insertion point ({description}; {query.Value})");
            Key(UiKey.Escape);
            rtl = false;

            (int Caret, int Anchor) Position(string name)
            {
                var info = Require(name, UiAccessibilityRole.SearchBox).Node.TextInfo!;
                return (info.CaretUtf16, info.AnchorUtf16);
            }

            void Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
            {
                Frame(Idle with { KeyEvents = [new(key, true, modifiers)], Modifiers = modifiers });
                Frame(Idle with { KeyEvents = [new(key, false, KeyModifiers.None)] });
                Frame();
            }
        }

        void CheckStatefulInputNavigation(bool multiline)
        {
            const string collapsedLabel = "검색어 입력";
            const string expandedLabel = "검색어 편집";
            const string suggestionLabel = "월간 보고서";
            var state = new Material3SearchBarState();
            var query = new UiState<string>("old");
            var picked = 0;
            var options = multiline ? new Material3SearchInputOptions { LineLimits = new(1, 3) } : null;
            var input = Material.SearchInputField(state, collapsedLabel, query.Binding, options: options);
            var editor = Material.SearchInputField(state, expandedLabel, query.Binding, options: options);
            var results = Material.TextButton(suggestionLabel, () => { picked++; state.Collapse(); });
            var surface = multiline
                ? Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, results, reducedMotion: true)
                : Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, results, reducedMotion: true);
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4), Material.SearchBar(state, input), surface);
            active = page;
            Frame();
            Key(UiKey.Tab);
            check(state.TargetValue == Material3SearchBarValue.Collapsed && Search(collapsedLabel).Focused,
                $"Tab focuses collapsed search without opening it (multiline={multiline})");
            query.Value = "new";
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Collapsed,
                $"Changing a bound value outside the editor keeps search collapsed (multiline={multiline})");
            Frame(Idle with { CharEvents = [new('X')] });
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Expanded && Search(expandedLabel).Focused &&
                query.Value.Length == 4 && query.Value.Contains('X'),
                $"Typing into collapsed search opens and focuses the shared editor with the accepted query (multiline={multiline})");
            Key(UiKey.DownArrow);
            check(Require(suggestionLabel, UiAccessibilityRole.Button).Node.Focused,
                $"Down in the expanded editor focuses the first suggestion (multiline={multiline})");
            Key(UiKey.Enter);
            check(picked == 1 && state.TargetValue == Material3SearchBarValue.Collapsed && Search(collapsedLabel).Focused,
                $"Enter picks the focused result and restores keyboard focus to search (multiline={multiline})");
            Key(UiKey.DownArrow);
            check(state.TargetValue == Material3SearchBarValue.Expanded && Search(expandedLabel).Focused,
                $"Down opens collapsed search and leaves focus in its editor on the opening press (multiline={multiline})");
            Key(UiKey.Escape);
            check(state.TargetValue == Material3SearchBarValue.Collapsed && Search(collapsedLabel).Focused && query.Value.Contains('X'),
                $"Escape restores keyboard focus and the shared query (multiline={multiline})");

            var bounds = Search(collapsedLabel).Bounds;
            var point = new UiVector2(bounds.X + bounds.Width * .5f, bounds.Y + bounds.Height * .5f);
            Pointer(point, pressed: true, touch: false);
            check(state.TargetValue == Material3SearchBarValue.Collapsed,
                $"A mouse press holds search closed until a click completes (multiline={multiline})");
            Pointer(point with { X = point.X + 25 }, pressed: false, touch: false);
            check(state.TargetValue == Material3SearchBarValue.Collapsed,
                $"Dragging across the query does not activate collapsed search (multiline={multiline})");
            Pointer(point, pressed: true, touch: false);
            Pointer(point, pressed: false, touch: false);
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Expanded && Search(expandedLabel).Focused,
                $"A mouse click opens the shared search editor (multiline={multiline})");
            Key(UiKey.Escape);
            Pointer(point, pressed: true, touch: true);
            Pointer(point, pressed: false, touch: true);
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Expanded && Search(expandedLabel).Focused,
                $"Tapping a keyboard-focused editor also opens search (multiline={multiline})");
            state.Collapse();
            Frame();
            Frame();
            check(!Search(collapsedLabel).Focused && query.Value.Contains('X'),
                $"Collapsing touch search releases text focus and preserves the query (multiline={multiline})");
            Pointer(point, pressed: true, touch: true);
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Expanded && Search(expandedLabel).Focused,
                $"Touch focus opens search at contact (multiline={multiline})");
            Pointer(point, pressed: false, touch: true);
            state.Collapse();
            Frame();

            UiAccessibilityNode Search(string name) => Require(name, UiAccessibilityRole.SearchBox).Node;
            void Key(UiKey key)
            {
                Frame(Idle with { KeyEvents = [new(key, true, default)] });
                Frame(Idle with { KeyEvents = [new(key, false, default)] });
                Frame();
            }
            void Pointer(UiVector2 at, bool pressed, bool touch) =>
                Frame(Idle with { MousePosition = at, LeftMousePressed = pressed, LeftMouseDown = pressed,
                    LeftMouseReleased = !pressed, IsTouchContact = touch });
        }

        void CheckSearchSurfaceStyles()
        {
            foreach (var dark in new[] { false, true })
            {
                var design = dark ? Material3Theme.Dark : Material3Theme.Light;
                fixture.Context.SetDesign(design);
                var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
                var regular = DrawSurface(MaterialSearchPresentation.FullScreen);
                var contained = DrawSurface(MaterialSearchPresentation.Contained);
                check(Pixel(regular.Pixels, 26, 230) == (colors.SurfaceContainerHigh ?? colors.SurfaceContainer).Rgba &&
                    Pixel(contained.Pixels, 26, 230) == (colors.SurfaceContainerLow ?? colors.SurfaceContainer).Rgba,
                    $"The regular and contained full-screen searches use their distinct Material container roles (dark={dark})");
                check(DividerPixel(regular) == colors.Outline.Rgba &&
                    DividerPixel(contained) == (colors.SurfaceContainerLow ?? colors.SurfaceContainer).Rgba,
                    $"The full-screen result divider uses Outline while the contained column has no divider (dark={dark})");
            }
            fixture.Context.SetDesign(Material3Theme.Light);
            var light = Material3Theme.LightColors;
            var line = new UiColor(85, 193, 187);
            var resultsColor = new UiColor(36, 72, 86);
            var ink = new UiColor(240, 250, 255);
            var style = new Material3SearchSurfaceOptions(ContainerColor: light.Surface,
                DividerColor: line, TonalElevation: 6, ResultsContainerColor: resultsColor,
                ResultsContentColor: ink, ScrimColor: new UiColor(0));
            var joined = DrawSurface(MaterialSearchPresentation.Docked, style);
            var joinedFlat = DrawSurface(MaterialSearchPresentation.Docked, style with { TonalElevation = 0 });
            var withGap = DrawSurface(MaterialSearchPresentation.DockedWithGap, style);
            var withShadow = DrawSurface(MaterialSearchPresentation.DockedWithGap, style with { ShadowElevation = 6 });
            check(DividerPixel(joined) == line.Rgba && Pixel(joinedFlat.Pixels, joinedFlat.Scroll.X + 15, joinedFlat.Scroll.Y + 70) == light.Surface.Rgba &&
                Pixel(joined.Pixels, joined.Scroll.X + 15, joined.Scroll.Y + 70) != light.Surface.Rgba,
                "Joined docked search draws the explicit divider and applies tonal elevation to the Surface role");
            check(Pixel(withGap.Pixels, withGap.Scroll.X + 70, withGap.Scroll.Y + 30) == resultsColor.Rgba &&
                HasColor(withGap.Pixels, withGap.Scroll, ink) && DividerPixel(withGap) != line.Rgba && withGap.Scroll == withShadow.Scroll,
                "Separated search keeps the explicit result panel color and its gap without changing layout for shadow elevation");
            var shadowX = withShadow.Scroll.X - 4;
            var shadowY = withShadow.Scroll.Y + withShadow.Scroll.Height / 2;
            check(Pixel(withGap.Pixels, shadowX, shadowY) != Pixel(withShadow.Pixels, shadowX, shadowY),
                "Separated search paints the result panel shadow outside its own rectangular allocation");
            fixture.WriteCapturePng(Path.Combine(output, "search-surface-style.png"), withShadow.Pixels);

            (byte[] Pixels, UiRect Scroll) DrawSurface(MaterialSearchPresentation presentation, Material3SearchSurfaceOptions? options = null)
            {
                var state = new Material3SearchBarState(Material3SearchBarValue.Expanded);
                var editor = Material.SearchBar(EditorLabel, new UiState<string>("").Binding);
                var results = Dux.SizedBox(Dux.Padding(Material.Text("전체 보고서"), new UiEdgeInsets(12)), height: 440);
                var expanded = presentation switch
                {
                    MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, state, results),
                    MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, results),
                    MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, options!, results),
                    _ => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, state, options!, results, gap: 8)
                };
                using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                    Dux.SizedBox(Material.Text("파일 검색"), height: 60),
                    Dux.Row(new UiFlexOptions(Spacing: 4),
                        Dux.SizedBox(Material.Text("폴더"), width: 80),
                        Dux.SizedBox(Material.SearchBar(state, Material.TextButton(OpenLabel, state.Expand)), width: 225)),
                    expanded);
                active = page;
                var pixels = fixture.Capture(ui =>
                {
                    ui.GetWindowDrawList().AddRectFilled(new(0, 0, 600, 320), new(226, 232, 239), ui.WhiteTextureId);
                    Draw(ui);
                }, Idle, prefersReducedMotion: true);
                var body = tree.CaptureSnapshot().Elements.Single(element =>
                    element.Node.Name == "Scroll view" && element.Node.Scroll is { VerticallyScrollable: true }).Node.Bounds;
                return (pixels, body);
            }

            static uint DividerPixel((byte[] Pixels, UiRect Scroll) draw) =>
                Pixel(draw.Pixels, draw.Scroll.X + draw.Scroll.Width * .5f, draw.Scroll.Y - .5f);
            static uint Pixel(byte[] pixels, float x, float y)
                => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(((int)y * 600 + (int)x) * 4, 4));
            static bool HasColor(byte[] pixels, UiRect bounds, UiColor color)
            {
                for (var y = (int)bounds.Y; y < bounds.Y + bounds.Height; y++)
                    for (var x = (int)bounds.X; x < bounds.X + bounds.Width; x++)
                        if (Pixel(pixels, x, y) == color.Rgba)
                            return true;
                return false;
            }
        }

        void CheckContainedSearchTransition()
        {
            const string containedResult = "최근 내려받은 보고서";
            var state = new Material3SearchBarState();
            var value = new UiState<string>("report");
            using var page = Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.SizedBox(Material.Text("Search files"), height: 88),
                Dux.SizedBox(Material.SearchBar(state, Material.TextButton(OpenLabel, state.Expand)), width: 220),
                Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, Material.SearchBar(EditorLabel, value.Binding),
                    state, Material.Text(containedResult), maximumContentWidth: 360));
            active = page;
            Frame();
            var anchor = Require(OpenLabel, UiAccessibilityRole.Button).Node.Bounds;
            Invoke(Require(OpenLabel, UiAccessibilityRole.Button));
            var first = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            var window = new UiRect(0, 0, 600, 320);
            check(Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds == window &&
                first.X + first.Width == anchor.X + 220 && first.Y >= anchor.Y &&
                Find(containedResult, UiAccessibilityRole.Label) is null,
                $"Contained search starts the editor at the anchor and exposes no results before its fade ({anchor}; {first})");
            Advance(.08);
            var middle = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            Advance(.09);
            var pixels = fixture.Capture(Draw);
            fixture.WriteCapturePng(Path.Combine(output, "search-contained-transition.png"), pixels);
            Advance(.6);
            var end = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            var result = Require(containedResult, UiAccessibilityRole.Label).Node.Bounds;
            check(state.Progress == 1 && !state.IsAnimating && end.Y < middle.Y && middle.Y < first.Y &&
                end.X + end.Width == 480 && result.X == 120 && result.Width <= 360,
                $"Contained search centers its bounded editor and result column inside a full viewport ({first}; {middle}; {end}; {result})");
            Invoke(Require("Close", UiAccessibilityRole.Button));
            Frame();
            Advance(.8);
            check(value.Value == "report" && state.Progress == 0 && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
                "The contained search returns to the anchor and retains the query");
        }

        void CheckSearchWindowBack(bool contained)
        {
            var state = new Material3SearchBarState();
            var value = new UiState<string>("보고서");
            var options = new Material3SearchWindowOptions(AllowMouseBackGesture: true);
            var editorWidget = Material.SearchBar(EditorLabel, value.Binding);
            var resultWidget = Dux.SizedBox(Material.Text("검색 기록"), height: 580);
            var expandedSearch = contained
                ? Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editorWidget, state, resultWidget,
                    options, maximumContentWidth: 360)
                : Material.ExpandedFullScreenSearchBar(ResultsLabel, editorWidget, state, resultWidget, options);
            using var page = Dux.Column(new UiFlexOptions(Spacing: 6),
                Dux.SizedBox(Material.Text("검색"), height: 84),
                Dux.Row(new UiFlexOptions(Spacing: 6),
                    Dux.SizedBox(Material.Text("파일"), width: 128),
                    Dux.SizedBox(Material.SearchBar(state, Material.TextButton(OpenLabel, state.Expand)), width: 220)),
                expandedSearch);
            active = page;
            var systemBars = new UiEdgeInsets(24, 36, 30, 18);
            fixture.WindowInsets = new(systemBars, new(0, 0, 0, 92));
            Frame();
            Invoke(Require(OpenLabel, UiAccessibilityRole.Button));
            Advance(1);
            var full = Dialog();
            var editor = Editor();
            var scroll = Scroll();
            check(full == new UiRect(0, 0, 600, 320) && editor.Y >= 36 &&
                scroll.X >= 24 && scroll.X + scroll.Width <= 570 && scroll.Y + scroll.Height == 228,
                $"Full-screen search keeps its background edge-to-edge and its content within the union of host insets (contained={contained}; {editor}; {scroll})");
            fixture.WindowInsets = new(systemBars, new(0, 0, 0, 114));
            Frame();
            var adjusted = Scroll();
            check(adjusted.Y + adjusted.Height == 206 && Editor() == editor,
                $"Search results resize live above the changed keyboard inset while the editor stays in place (contained={contained}; {adjusted})");

            Frame(Contact(4, 160, down: true, press: true));
            Frame(Contact(72, 172, down: true));
            var leftPeek = Dialog();
            check(leftPeek.Width is > 540 and < 600 && leftPeek.X > 0 && MathF.Abs(Editor().Height - editor.Height) < .01f &&
                state.TargetValue == Material3SearchBarValue.Expanded,
                $"Dragging from the left previews smaller geometry at the same editor height (contained={contained}; {leftPeek}; {Editor()})");
            if (contained)
                fixture.WriteCapturePng(Path.Combine(output, "search-predictive-insets.png"),
                    fixture.Capture(Draw, Contact(72, 172, down: true)));
            Frame(Contact(72, 172, down: false, release: true));
            Advance(.55);
            check(Dialog() == full && Editor() == editor && state.TargetValue == Material3SearchBarValue.Expanded,
                $"A short Back gesture cancels and restores the search layout (contained={contained})");

            Frame(Contact(596, 160, down: true, press: true, touch: true));
            Frame(Contact(528, 172, down: true, touch: true));
            var rightPeek = Dialog();
            check(MathF.Abs(rightPeek.Width - leftPeek.Width) < .01f && rightPeek.X < leftPeek.X,
                $"The same right-edge gesture previews toward the opposite side (contained={contained}; {leftPeek}; {rightPeek})");
            Frame(Contact(392, 190, down: true, touch: true));
            var beforeRelease = Dialog();
            Frame(Contact(392, 190, down: false, release: true, touch: true));
            check(state.TargetValue == Material3SearchBarValue.Collapsed && Dialog() == beforeRelease,
                $"Committing Back starts the return from the last preview geometry (contained={contained})");
            Frame();
            Advance(1);
            check(state.Progress == 0 && value.Value == "보고서" && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
                $"Committed Back closes search and preserves the query (contained={contained})");

            state.Expand();
            Frame(reducedMotion: true);
            Frame(Contact(4, 160, down: true, press: true, touch: true), reducedMotion: true);
            Frame(Contact(208, 174, down: true, touch: true), reducedMotion: true);
            check(Dialog() == full && Editor() == editor,
                $"Reduced motion skips the Back preview resize (contained={contained})");
            Frame(Contact(208, 174, down: false, release: true, touch: true), reducedMotion: true);
            Frame(reducedMotion: true);
            check(state.Progress == 0 && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
                $"Reduced motion still commits the edge Back action (contained={contained})");
            fixture.WindowInsets = default;

            UiRect Dialog() => Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            UiRect Editor() => Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            UiRect Scroll() => tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == "Scroll view" && element.Node.Scroll is { VerticallyScrollable: true }).Node.Bounds;
            static UiInputState Contact(float x, float y, bool down, bool press = false, bool release = false, bool touch = false)
                => Idle with { MousePosition = new(x, y), LeftMouseDown = down, LeftMousePressed = press,
                    LeftMouseReleased = release, IsTouchContact = touch };
        }

        void CheckDockedSearchTransition(bool gapped, bool nearBottom)
        {
            const string closeLabel = "검색 접기";
            var state = new Material3SearchBarState();
            var value = new UiState<string>("report");
            var resultList = Dux.Column(new UiFlexOptions(Spacing: 2),
                Enumerable.Range(1, 18).Select(i => Material.TextButton($"{ResultLabel} {i}", state.Collapse)).ToArray());
            var input = Material.SearchBar(EditorLabel, value.Binding);
            var search = gapped
                ? Material.ExpandedDockedSearchBarWithGap(ResultsLabel, input, state, resultList, gap: 8, closeLabel: closeLabel)
                : Material.ExpandedDockedSearchBar(ResultsLabel, input, state, resultList, closeLabel: closeLabel);
            UiWidget[] children =
            [
                Dux.SizedBox(Material.Text("Search files"), height: nearBottom ? 240 : 20),
                Dux.SizedBox(Material.SearchBar(state, Material.TextButton(OpenLabel, state.Expand)), width: 250),
                search
            ];
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                nearBottom ? children : [.. children, Material.Text(BelowLabel)]);
            active = page;
            rtl = nearBottom;
            Frame();
            var sibling = nearBottom ? default : Require(BelowLabel, UiAccessibilityRole.Label).Node.Bounds;
            var anchor = Require(OpenLabel, UiAccessibilityRole.Button);
            Invoke(anchor);
            var start = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            var editorAtStart = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            check(start.X == anchor.Node.Bounds.X && start.Y == anchor.Node.Bounds.Y && start.Width == 250 &&
                start.Height == anchor.Node.Bounds.Height && Find($"{ResultLabel} 1", UiAccessibilityRole.Button) is null,
                $"Docked search starts at its actual anchor without visible results (gap={gapped}, above={nearBottom}; {start}; {anchor.Node.Bounds})");
            Advance(.08);
            var opening = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            if (gapped)
            {
                var delayedSlide = state.ResultSlide;
                Advance(.045);
                check(delayedSlide == 0 && state.ResultSlide is > 0 and < 1 && state.ResultSlide < state.Progress &&
                    Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds == editorAtStart,
                    $"The separated result slide starts after the surface moves, while the search field stays still (above={nearBottom})");
            }
            Advance(.7);
            var end = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            var editorAtEnd = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            var scroll = tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == "Scroll view" && element.Node.Scroll is { VerticalMaximum: > 0 }).Node;
            var pin = nearBottom ? scroll.Bounds.Y + scroll.Bounds.Height : scroll.Bounds.Y;
            var edge = nearBottom ? start.Y : start.Y + start.Height;
            check(state.Progress == 1 && !state.IsAnimating && opening.Height > start.Height && end.Height >= opening.Height &&
                end.Width == start.Width && editorAtStart == editorAtEnd && (nearBottom || Require(BelowLabel, UiAccessibilityRole.Label).Node.Bounds == sibling) &&
                MathF.Abs(pin - edge) == (gapped ? 8 : 1) && scroll.Scroll is { VerticalMaximum: > 0 } &&
                end.Height <= (gapped ? 160 : 214),
                $"Docked search keeps its editor anchored and scrolls results within the height limit (gap={gapped}, above={nearBottom}; {opening}; {end}; {scroll.Bounds})");
            if (gapped && !nearBottom)
                fixture.WriteCapturePng(Path.Combine(output, "search-docked-gap.png"), fixture.Capture(Draw));
            if (gapped && !nearBottom)
            {
                Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default)] });
                Frame();
                Advance(.035);
                check(state.TargetValue == Material3SearchBarValue.Collapsed && state.ResultSlide is > 0 and < 1 &&
                    state.ContentOpacity is > 0 and < 1,
                    "Escape slides the results back toward the anchored input while their opacity falls");
            }
            else
                Invoke(Require(closeLabel, UiAccessibilityRole.Button));
            Frame();
            Advance(.9);
            check(state.Progress == 0 && value.Value == "report" && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
                $"Docked search closes and retains the query (gap={gapped}, above={nearBottom})");
            rtl = false;
        }

        void CheckReverseSearchAppBarScroll()
        {
            const string first = "이전 검색 1";
            const string last = "이전 검색 30";
            var text = new UiState<string>("report");
            using var page = Material.ScrollableAppBars(Material.AppBarWithSearch(EditorLabel, text.Binding),
                Dux.Column(new UiFlexOptions(Spacing: 0), Enumerable.Range(1, 30)
                    .Select(index => Dux.SizedBox(Material.Text($"이전 검색 {index}"), height: 28)).ToArray()),
                Material3AppBarScrollMode.EnterAlways, reverseLayout: true, height: 280,
                motion: Material3AppBarMotion.None, allowMouseContentDrag: true);
            active = page;
            Frame(reducedMotion: true);
            var initial = Pane();
            check(FromEnd(initial) == 0 && Find(first, UiAccessibilityRole.Label) is not { Node.Offscreen: false } &&
                Find(last, UiAccessibilityRole.Label) is { Node.Offscreen: false },
                "Reverse search app bar opens at the end of the list and shows the most recent row");
            Turn(3);
            var earlier = Pane();
            Turn(-.5f);
            var hidden = Pane();
            check(FromEnd(hidden) < FromEnd(earlier) && FromEnd(hidden) > 0 && hidden.Bounds.Y < earlier.Bounds.Y,
                $"Reverse search app bar yields the same wheel gesture to the list and still hides ({FromEnd(earlier):F2}; {FromEnd(hidden):F2}; {earlier.Bounds.Y}; {hidden.Bounds.Y})");
            Turn(.5f);
            var shown = Pane();
            check(FromEnd(shown) > FromEnd(hidden) && shown.Bounds.Y == initial.Bounds.Y &&
                Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Value == text.Value,
                "Reverse search app bar reveals while the list moves back and preserves the search query");

            Turn(-20);
            Turn(20);
            var top = Pane();
            check(top.Scroll is { VerticalOffset: 0 } && top.Bounds.Y == initial.Bounds.Y &&
                Find(first, UiAccessibilityRole.Label) is { Node.Offscreen: false },
                $"A pull beyond the first row reveals the reverse search bar at the list boundary ({top.Scroll?.VerticalOffset:F2}; {top.Bounds.Y}; {initial.Bounds.Y})");
            var focus = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            var focusedAt = new UiVector2(focus.X + 80, focus.Y + focus.Height / 2);
            Frame(Idle with { MousePosition = focusedAt, LeftMouseDown = true, LeftMousePressed = true }, reducedMotion: true);
            Frame(Idle with { MousePosition = focusedAt, LeftMouseReleased = true }, reducedMotion: true);
            var viewport = top.Bounds;
            var scroll = top.Scroll!.Value;
            var grip = MathF.Max(16, scroll.Viewport.Y * scroll.Viewport.Y / scroll.Content.Y);
            var thumb = new UiVector2(viewport.X + (viewport.Width + scroll.Viewport.X) / 2, viewport.Y + grip / 2);
            Frame(Idle with { MousePosition = thumb, LeftMouseDown = true, LeftMousePressed = true }, reducedMotion: true);
            var dragTo = thumb with { Y = thumb.Y + 48 };
            Frame(Idle with { MousePosition = dragTo, LeftMouseDown = true }, reducedMotion: true);
            Frame(Idle with { MousePosition = dragTo, LeftMouseReleased = true }, reducedMotion: true);
            Frame(reducedMotion: true);
            check(Pane().Scroll is { VerticalOffset: > 0 } && Pane().Bounds == top.Bounds,
                "Dragging the reverse list scrollbar moves the content while leaving the focused search bar in place");
            fixture.WriteCapturePng(Path.Combine(output, "search-app-bar-reverse.png"), fixture.Capture(Draw));

            UiAccessibilityNode Pane() => tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == "Scroll view" && element.Node.Scroll.HasValue).Node;
            static double FromEnd(UiAccessibilityNode pane) => pane.Scroll!.Value.VerticalMaximum - pane.Scroll.Value.VerticalOffset;
            void Turn(float wheel)
            {
                var pane = Pane().Bounds;
                Frame(Idle with { MousePosition = new(pane.X + 64, pane.Y + 40), MouseWheel = wheel }, reducedMotion: true);
                Frame(reducedMotion: true);
            }
        }

        void CheckFullScreenSearchTransition()
        {
            const string triggerLabel = "전체 화면 검색";
            const string dialogLabel = "검색 결과 화면";
            const string queryLabel = "검색어 입력";
            const string closeLabel = "검색 접기";
            var state = new Material3SearchBarState();
            var value = new UiState<string>("report");
            using var page = Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.SizedBox(Material.Text("검색 대상"), height: 54),
                Dux.SizedBox(Material.SearchBar(state, Material.TextButton(triggerLabel, state.Expand)), width: 224),
                Material.ExpandedFullScreenSearchBar(dialogLabel, Material.SearchBar(queryLabel, value.Binding),
                    state, Material.Text("최근 내려받은 보고서"), closeLabel));
            active = page;
            Frame();
            var anchor = Require(triggerLabel, UiAccessibilityRole.Button);
            check(state.CurrentValue == Material3SearchBarValue.Collapsed &&
                state.TargetValue == Material3SearchBarValue.Collapsed && state.Progress == 0 &&
                Find(dialogLabel, UiAccessibilityRole.Dialog) is null,
                "The full-screen search state begins collapsed with the real search trigger visible");

            Invoke(anchor);
            var first = Require(dialogLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            var focused = Require(queryLabel, UiAccessibilityRole.SearchBox).Node;
            check(first.Width == 224 && first.X == anchor.Node.Bounds.X && first.Y == anchor.Node.Bounds.Y &&
                state.TargetValue == Material3SearchBarValue.Expanded && focused.Focused,
                $"Full-screen search starts at the actual anchor and focuses the editor ({first}; {anchor.Node.Bounds}; {focused.Focused})");
            Advance(.06);
            var opening = Require(dialogLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            var progress = state.Progress;
            check(opening.Width > first.Width && opening.Width < 600 && opening.Y < first.Y &&
                progress is > 0 and < 1 && state.IsAnimating && state.CurrentValue == Material3SearchBarValue.Expanded,
                $"Search spatial progress moves the surface toward its full-screen bounds ({opening}; {progress})");
            fixture.WriteCapturePng(Path.Combine(output, "search-fullscreen-transition.png"), fixture.Capture(Draw));

            state.Collapse();
            Frame();
            Advance(.055);
            var duringClose = state.Progress;
            var departing = Require(dialogLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            state.Expand();
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Expanded && duringClose is > 0 and < 1 &&
                MathF.Abs(state.Progress - duringClose) < .25f && departing.Width is > 224 and < 600,
                "Reversing a closing search continues from its current geometry instead of restarting");
            Advance(1);
            var fullBounds = Require(dialogLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            check(fullBounds == new UiRect(0, 0, 600, 320) && state.Progress == 1 && !state.IsAnimating,
                "The search transition settles exactly at the full viewport");
            var text = Require(queryLabel, UiAccessibilityRole.SearchBox);
            if (tree.RequestAction(text.Node.Id, text.RuntimeId, UiAccessibilityAction.SetValue, "revised report", wait: false) !=
                UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not edit the expanded search query.");
            Frame();

            Invoke(Require(closeLabel, UiAccessibilityRole.Button));
            Frame();
            Advance(1);
            check(value.Value == "revised report" && state.TargetValue == Material3SearchBarValue.Collapsed && state.Progress == 0 &&
                !state.IsAnimating && Find(dialogLabel, UiAccessibilityRole.Dialog) is null &&
                Find(triggerLabel, UiAccessibilityRole.Button) is not null,
                $"Closing full-screen search restores the anchor without discarding the edited query ({state.TargetValue}; {state.Progress}; {state.IsAnimating})");
            state.Expand();
            Frame(reducedMotion: true);
            var reducedOpening = Require(dialogLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            state.Collapse();
            Frame(reducedMotion: true);
            check(reducedOpening == fullBounds && state.Progress == 0 && !state.IsAnimating &&
                Find(dialogLabel, UiAccessibilityRole.Dialog) is null,
                "Reduced motion opens and closes the anchored search at its final geometry immediately");
        }

        void CheckStyledSearchEditor()
        {
            const string label = "색을 적용한 검색란";
            const string readOnlyLabel = "읽기 전용 검색란";
            const string disabledLabel = "비활성 검색란";
            const string hint = "찾을 파일 이름";
            var value = new UiState<string>("");
            var plain = new UiColor(229, 244, 247);
            var focus = new UiColor(202, 238, 237);
            var disabled = new UiColor(232, 222, 204);
            var hintColor = new UiColor(82, 11, 114);
            var textColor = new UiColor(42, 15, 104);
            var leadingColor = new UiColor(16, 89, 106);
            var trailingColor = new UiColor(130, 35, 61);
            var prefixColor = new UiColor(117, 50, 24);
            var suffixColor = new UiColor(23, 98, 51);
            var selection = new UiColor(244, 189, 118);
            var cursor = new UiColor(35, 45, 128);
            var colors = new Material3TextFieldColors(
                Focused: new(Container: focus, Text: textColor, TrailingIcon: trailingColor, Prefix: prefixColor, Suffix: suffixColor),
                Unfocused: new(Container: plain, Placeholder: hintColor, LeadingIcon: leadingColor, Prefix: prefixColor, Suffix: suffixColor),
                Disabled: new(Container: disabled, Placeholder: hintColor, LeadingIcon: leadingColor),
                Cursor: cursor, SelectionBackground: selection);
            using var column = Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.SearchInputField(label, value.Binding, placeholder: hint, options: new(colors, Prefix: "이름", Suffix: ".pdf")),
                Material.SearchInputField(readOnlyLabel, value.Binding, placeholder: hint, options: new(colors, ReadOnly: true)),
                Material.SearchInputField(disabledLabel, new UiState<string>("").Binding, placeholder: hint, options: new(colors, Enabled: false)));
            active = column;
            var rest = fixture.Capture(Draw, Idle);
            var editor = Require(label, UiAccessibilityRole.SearchBox);
            var field = editor.Node.Bounds;
            var readOnly = Require(readOnlyLabel, UiAccessibilityRole.SearchBox).Node;
            var disabledField = Require(disabledLabel, UiAccessibilityRole.SearchBox).Node;
            check(SearchPixel(rest, field.X + 100, field.Y + 8) == plain.Rgba &&
                HasSearchColor(rest, field, hintColor) && HasSearchColor(rest, field, leadingColor),
                "The unfocused search field paints its configured container, leading icon and placeholder");
            check(!disabledField.Enabled && readOnly.Enabled && readOnly.ReadOnly &&
                SearchPixel(rest, disabledField.Bounds.X + 100, disabledField.Bounds.Y + 8) == disabled.Rgba &&
                HasSearchColor(rest, disabledField.Bounds, hintColor),
                "The disabled search paints its own palette while the read-only search remains enabled");

            Invoke(editor, UiAccessibilityAction.Focus);
            value.Value = "전체 보고서";
            var focused = fixture.Capture(Draw, Idle);
            check(SearchPixel(focused, field.X + 100, field.Y + 8) == focus.Rgba &&
                HasSearchColor(focused, field, textColor) && HasSearchColor(focused, field, trailingColor) &&
                HasSearchColor(focused, field, cursor),
                "The focused search paints configured text, clear icon and cursor on its focused container");
            check(HasSearchColor(focused, field with { Width = 100 }, prefixColor) &&
                HasSearchColor(focused, field with { X = field.X + 250, Width = 110 }, suffixColor),
                "The search prefix and suffix use their configured colors in separate lanes");
            var selected = fixture.Capture(Draw, Idle with
            { KeyEvents = [new(UiKey.A, true, KeyModifiers.Ctrl)], Modifiers = KeyModifiers.Ctrl });
            check(HasSearchColor(selected, field, selection), "Search selection uses the configured highlight");
            fixture.WriteCapturePng(Path.Combine(output, "search-input-states.png"), selected);

            Invoke(Require(readOnlyLabel, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
            Frame(Idle with { KeyEvents = [new(UiKey.Backspace, true, KeyModifiers.None)] });
            Frame(Idle with { KeyEvents = [new(UiKey.Backspace, false, KeyModifiers.None), new(UiKey.A, false, KeyModifiers.None)] });
            var clear = Find("Clear search", UiAccessibilityRole.Button);
            check(value.Value == "전체 보고서" && (clear is null || clear.Value.Node.Bounds.Y < readOnly.Bounds.Y),
                "A focused read-only search leaves the bound query intact and hides its clear control");

            rtl = true;
            var mirrored = fixture.Capture(Draw, Idle);
            var rtlField = Require(label, UiAccessibilityRole.SearchBox).Node.Bounds;
            check(HasSearchColor(mirrored, rtlField with { Width = 100 }, suffixColor) &&
                HasSearchColor(mirrored, rtlField with { X = rtlField.X + 250, Width = 110 }, prefixColor),
                "The search field mirrors the prefix and suffix when the writing direction changes");
            rtl = false;
        }

        void CheckSearchAdornmentsAndTransformations()
        {
            const string fieldLabel = "참조 코드로 검색";
            const string leadLabel = "예시 코드 입력";
            const string trailLabel = "참조 코드 지우기";
            const string customLabel = "검색어 변환";
            var code = new UiState<string>("AB123456");
            var custom = new UiState<string>("");
            var restores = 0;
            var clears = 0;
            var submitted = "";
            using var page = Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.SearchBar(Material.SearchInputField(fieldLabel, code.Binding, () => submitted = code.Value, options: new()
                {
                    LeadingContent = Material.IconButton(leadLabel, Material3Symbol.Add, () => { restores++; code.Value = "AB123456"; }),
                    TrailingContent = Material.IconButton(trailLabel, Material3Symbol.Close, () => { clears++; code.Value = ""; }),
                    InputRules = new(UiTextInputCharacters.LettersAndDigits, UiTextInputCase.Uppercase),
                    DisplayGrouping = new(4, "-")
                })),
                Material.SearchBar(Material.SearchInputField(customLabel, custom.Binding, options: new()
                {
                    InputTransformation = static (in UiTextInputChange change) =>
                        change.Replacement.Contains('!') ? null : new(change.ProposedText.ToUpperInvariant(), change.ProposedSelection),
                    DisplayTransformation = static text => text.Length > 3 ? [new(3, 0, "·")] : []
                })));
            active = page;
            var pixels = fixture.Capture(Draw, Idle);
            fixture.WriteCapturePng(Path.Combine(output, "search-adornments.png"), pixels);
            var editor = Require(fieldLabel, UiAccessibilityRole.SearchBox);
            var lead = Require(leadLabel, UiAccessibilityRole.Button);
            var trail = Require(trailLabel, UiAccessibilityRole.Button);
            check(editor.Node.Value == "AB12-3456" && editor.Node.TextInfo?.Content.Text == editor.Node.Value &&
                code.Value == "AB123456" && lead.Node.ParentId == editor.Node.Id && trail.Node.ParentId == editor.Node.Id &&
                lead.Node.Bounds.X < trail.Node.Bounds.X,
                "Search publishes the formatted value and owns both independently accessible adornments");
            check(Find("Clear search", UiAccessibilityRole.Button) is null,
                "A custom trailing widget takes the place of the search field's built-in clear control");

            Invoke(editor, UiAccessibilityAction.Focus);
            editor = Require(fieldLabel, UiAccessibilityRole.SearchBox);
            var content = editor.Node.TextInfo!.Content;
            if (tree.RequestTextSelection(editor.Node.Id, editor.RuntimeId, new(content, 5, 0), wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not request the projected search selection.");
            Frame();
            Frame(Idle with { CharEvents = [new('z')] });
            check(code.Value == "Z3456" && Require(fieldLabel, UiAccessibilityRole.SearchBox).Node.Value == "Z345-6",
                "Typing over a formatted selection normalizes raw text and maps around the separator");
            Frame(Idle with { CharEvents = [new('!')] });
            Frame(Idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] });
            Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
            check(submitted == "Z3456" && code.Value == submitted,
                "Search rejects characters outside its rules and sends the raw query on Enter");

            Click(trail.Node.Bounds);
            check(clears == 1 && code.Value == "" && Require(fieldLabel, UiAccessibilityRole.SearchBox).Node.Value == "",
                "A pointer click activates the trailing search action without editing the query a second time");
            rtl = true;
            Frame();
            lead = Require(leadLabel, UiAccessibilityRole.Button);
            trail = Require(trailLabel, UiAccessibilityRole.Button);
            Invoke(lead);
            Frame();
            check(restores == 1 && lead.Node.Bounds.X > trail.Node.Bounds.X &&
                Require(fieldLabel, UiAccessibilityRole.SearchBox).Node.Value == "AB12-3456",
                $"RTL reverses the search actions and the leading action restores the formatted query ({lead.Node.Bounds.X}, {trail.Node.Bounds.X}, {code.Value})");
            rtl = false;

            var second = Require(customLabel, UiAccessibilityRole.SearchBox);
            Invoke(second, UiAccessibilityAction.Focus);
            Frame(Idle with { CharEvents = [new('a'), new('b'), new('c'), new('d')] });
            Frame(Idle with { CharEvents = [new('!')] });
            check(custom.Value == "ABCD" && Require(customLabel, UiAccessibilityRole.SearchBox).Node.Value == "ABC·D",
                "C# search delegates can replace input, reject an edit and format the committed display text");
            Invoke(Require("Clear search", UiAccessibilityRole.Button));
            var cleared = Require(customLabel, UiAccessibilityRole.SearchBox).Node;
            check(custom.Value == "" && cleared.Value == "" && cleared.TextInfo is { CaretUtf16: 0 },
                "Built-in search clear resets the formatted text, selection, and accessible caret");
            Frame(Idle with { KeyEvents = [new(UiKey.Z, true, KeyModifiers.Ctrl)], Modifiers = KeyModifiers.Ctrl });
            Frame(Idle with { KeyEvents = [new(UiKey.Z, false, KeyModifiers.None)] });
            check(custom.Value == "ABCD" && Require(customLabel, UiAccessibilityRole.SearchBox).Node.Value == "ABC·D",
                "Undo restores the source query and regenerates its formatted display after clearing");

            void Click(UiRect rect)
            {
                var center = new UiVector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
                Frame(Idle with { MousePosition = center, LeftMouseDown = true, LeftMousePressed = true });
                Frame(Idle with { MousePosition = center, LeftMouseReleased = true });
                Frame();
            }
        }

        void CheckSearchDecorationWidgets()
        {
            const string label = "검색 장식 확인";
            var query = new UiState<string>("");
            var prefix = new UiColor(126, 47, 20);
            var suffix = new UiColor(20, 105, 62);
            var hint = new UiColor(85, 35, 145);
            var text = new UiColor(29, 35, 101);
            var state = new Material3TextFieldStateColors(Text: text, Placeholder: hint, Prefix: prefix, Suffix: suffix);
            using var normal = Material.SearchBar(Material.SearchInputField(label, query.Binding, placeholder: "Unused fallback",
                options: new Material3SearchInputOptions(Colors: new(Focused: state, Unfocused: state))
                {
                    PrefixContent = Material.Text("코드", Material3TextStyle.LabelMedium),
                    SuffixContent = Material.Text("파일", Material3TextStyle.LabelMedium),
                    PlaceholderContent = Material.Text("검색어 입력", Material3TextStyle.BodyMedium)
                }));
            active = normal;
            var empty = fixture.Capture(Draw, Idle);
            var editor = Require(label, UiAccessibilityRole.SearchBox);
            var field = editor.Node.Bounds;
            check(HasSearchColor(empty, field with { Width = 105 }, prefix, tolerance: 22) &&
                HasSearchColor(empty, field with { X = field.X + 245, Width = 115 }, suffix, tolerance: 22) &&
                HasSearchColor(empty, field, hint, tolerance: 22),
                "The Korean search hint and affix widgets render with distinct colors inside the rounded field");
            fixture.WriteCapturePng(Path.Combine(output, "search-content-widgets.png"), empty);
            Invoke(editor, UiAccessibilityAction.Focus);
            query.Value = "2026";
            var filled = fixture.Capture(Draw, Idle);
            var hasHint = HasSearchColor(filled, field, hint, tolerance: 9);
            var hasText = HasSearchColor(filled, field, text, tolerance: 38);
            var hintNode = Find("검색어 입력", UiAccessibilityRole.Label);
            check(!hasHint && hasText && hintNode is null && Require(label, UiAccessibilityRole.SearchBox).Node.Value == "2026",
                $"The decorative hint clears on input and the search box exposes one editing value ({hasHint}, {hasText}, {hintNode.HasValue})");
            fixture.WriteCapturePng(Path.Combine(output, "search-content-widgets-filled.png"), filled);

            rtl = true;
            var mirrored = fixture.Capture(Draw, Idle);
            var mirroredField = Require(label, UiAccessibilityRole.SearchBox).Node.Bounds;
            check(HasSearchColor(mirrored, mirroredField with { Width = 105 }, suffix, tolerance: 22) &&
                HasSearchColor(mirrored, mirroredField with { X = mirroredField.X + 245, Width = 115 }, prefix, tolerance: 22),
                "The search prefix and suffix widgets exchange their sides in RTL");
            rtl = false;

            using var narrow = Material.SearchBar(Material.SearchInputField(label, query.Binding, width: 152,
                options: new Material3SearchInputOptions(Colors: new(Focused: state, Unfocused: state))
                {
                    PrefixContent = Material.Text("길게 번역된 검색 범위", Material3TextStyle.LabelMedium),
                    SuffixContent = Material.Text("파일", Material3TextStyle.LabelMedium)
                }));
            active = narrow;
            UiTextSettings settings = UiTextSettings.Default with { Scale = 2 };
            fixture.Capture(Draw, Idle, textSettings: settings);
            var narrowInput = Require(label, UiAccessibilityRole.SearchBox);
            if (tree.RequestAction(narrowInput.Node.Id, narrowInput.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Could not focus the narrow localized search.");
            fixture.Capture(Draw, Idle, textSettings: settings);
            var narrowPixels = fixture.Capture(Draw, Idle with { CharEvents = [new('A')] }, textSettings: settings);
            var narrowField = Require(label, UiAccessibilityRole.SearchBox).Node.Bounds;
            check(query.Value.EndsWith('A') && narrowField.Width == 152 && HasSearchColor(narrowPixels, narrowField, text, tolerance: 22) &&
                !HasSearchColor(narrowPixels, narrowField, prefix, tolerance: 12) &&
                !HasSearchColor(narrowPixels, narrowField, suffix, tolerance: 12),
                "A narrow search field keeps its query visible and omits affix widgets that cannot fit at 200% text");
            fixture.WriteCapturePng(Path.Combine(output, "search-content-narrow.png"), narrowPixels);
        }

        void CheckMultilineSearch()
        {
            const string label = "여러 줄 검색";
            var query = new UiState<string>("");
            var submitted = "";
            using var search = Material.SearchBar(Material.SearchInputField(label, query.Binding, () => submitted = query.Value,
                clearLabel: "검색어 전체 지우기", options: new Material3SearchInputOptions
                {
                    LineLimits = new(1, 2),
                    PlaceholderContent = Material.Text("검색할 문장", Material3TextStyle.BodyMedium),
                    PrefixContent = Material.Badge("ID")
                }));
            active = search;
            Frame();
            var editor = Require(label, UiAccessibilityRole.SearchBox);
            var initialHeight = editor.Node.Bounds.Height;
            Invoke(editor, UiAccessibilityAction.Focus);
            Frame(Idle with { CharEvents = [new('A')] });
            Key(UiKey.Enter, KeyModifiers.None);
            Frame(Idle with { CharEvents = [new('B')] });
            var next = Require(label, UiAccessibilityRole.SearchBox).Node;
            check(query.Value == "A\nB" && next.Bounds.Height > initialHeight &&
                next.TextInfo?.Content.Text == query.Value && submitted == "",
                "The multiline search inserts a newline and grows from one to two visible rows");
            Key(UiKey.Enter, KeyModifiers.Ctrl);
            check(submitted == "A\nB" && submitted == query.Value,
                "Ctrl+Enter submits the raw multiline query without inserting a newline");
            Key(UiKey.Enter, KeyModifiers.None);
            Frame(Idle with { CharEvents = [new('C')] });
            Key(UiKey.Enter, KeyModifiers.None);
            Frame(Idle with { CharEvents = [new('D')] });
            var capped = Require(label, UiAccessibilityRole.SearchBox).Node;
            check(capped.Bounds.Height == next.Bounds.Height && capped.Scroll is { VerticalMaximum: > 0, VerticalOffset: > 0 },
                "A multiline search scrolls vertically at its configured row cap");
            fixture.WriteCapturePng(Path.Combine(output, "search-content-multiline.png"), fixture.Capture(Draw, Idle));
            Invoke(Require("검색어 전체 지우기", UiAccessibilityRole.Button));
            Frame();
            check(query.Value == "" && Require(label, UiAccessibilityRole.SearchBox).Node.Bounds.Height == initialHeight,
                "Clearing the multiline search returns it to its minimum height");

            void Key(UiKey key, KeyModifiers modifiers)
            {
                Frame(Idle with { KeyEvents = [new(key, true, modifiers)], Modifiers = modifiers });
                Frame(Idle with { KeyEvents = [new(key, false, KeyModifiers.None)] });
            }
        }

        void CheckSearchAppBarScroll(bool custom = false)
        {
            const string label = "문서 검색";
            var text = new UiState<string>("report");
            var option = new Material3AppBarWithSearchColors(new(233, 248, 241), new(191, 233, 214),
                new(235, 220, 209), new(194, 215, 229), new(68, 32, 148), new(131, 22, 52));
            var top = custom ? Material.AppBarWithSearch(option, Material.SearchInputField(label, text.Binding),
                Material.IconButton("Search previous", Material3Symbol.ArrowBack, () => { }),
                Material.IconButton("Search options", Material3Symbol.More, () => { })) :
                Material.AppBarWithSearch(label, text.Binding);
            using var page = Material.ScrollableAppBars(top,
                Dux.SizedBox(Material.Text("Searchable documents"), height: 1000),
                Material3AppBarScrollMode.EnterAlways, height: 280, motion: Material3AppBarMotion.None,
                reducedMotion: true, allowMouseContentDrag: true);
            active = page;
            var initial = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
            var viewport = Pane();
            var editor = Require(label, UiAccessibilityRole.SearchBox).Node.Bounds;
            var clearControl = Require("Clear search", UiAccessibilityRole.Button).Node.Bounds;
            var palette = Material3Theme.LightColors;
            var fieldPixel = new UiVector2(editor.X + 120, editor.Y + editor.Height / 2);
            check(viewport.Scroll?.Offset.Y == 0 && viewport.Bounds.Y - 8 == 72 && editor.Width > 360 &&
                MathF.Abs(editor.X + editor.Width - (clearControl.X + clearControl.Width) - 16) < 1 &&
                SearchPixel(initial, fieldPixel.X, fieldPixel.Y) == (custom ? option.SearchBarContainer : palette.SurfaceContainerHigh)?.Rgba,
                $"The scrolling search app bar starts at 72 DIP with its resting input surface (custom={custom})");
            if (custom)
            {
                var atRest = SearchPixel(initial, 10, fieldPixel.Y) == option.AppBarContainer?.Rgba;
                var navInk = HasSearchColor(initial, Require("Search previous", UiAccessibilityRole.Button).Node.Bounds,
                    option.NavigationIcon!.Value, tolerance: 32);
                var actionInk = HasSearchColor(initial, Require("Search options", UiAccessibilityRole.Button).Node.Bounds,
                    option.ActionIcon!.Value, tolerance: 32);
                check(atRest && navInk && actionInk,
                    $"The custom search app bar paints its resting container and separate navigation and action ink ({atRest}, {navInk}, {actionInk})");
            }

            Turn(-.5f);
            var partial = Pane();
            var clipped = Require(label, UiAccessibilityRole.SearchBox).Node;
            check(partial.Bounds.Y < viewport.Bounds.Y && partial.Bounds.Y > 8 && partial.Scroll?.Offset.Y == 0 &&
                clipped.Bounds.Y < editor.Y && clipped.Bounds.Y + clipped.Bounds.Height < editor.Y + editor.Height,
                $"The search app bar slides upward behind its clip before scrolling the body ({editor}; {clipped.Bounds}; {partial.Bounds})");

            Turn(-4);
            var hidden = Pane();
            check(hidden.Bounds.Y == 8 && hidden.Scroll?.Offset.Y == 0 &&
                Find(label, UiAccessibilityRole.SearchBox) is not { Node.Offscreen: false },
                "A fully hidden search bar uses no viewport space and exposes no visible editor");
            Turn(-4);
            var body = Pane();
            check(body.Bounds == hidden.Bounds && body.Scroll?.Offset.Y > 0,
                "Further wheel input scrolls results after the search bar reaches its limit");

            Turn(4);
            var restored = Pane();
            var raised = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
            var restoredEditor = Require(label, UiAccessibilityRole.SearchBox).Node;
            check(restored.Bounds == viewport.Bounds && restored.Scroll?.Offset.Y == body.Scroll?.Offset.Y &&
                restoredEditor.Value == text.Value && restoredEditor.Bounds == editor,
                "The search bar returns immediately on wheel reversal and preserves its query and the body's position");
            check(SearchPixel(raised, fieldPixel.X, fieldPixel.Y) ==
                (custom ? option.ScrolledSearchBarContainer : palette.SurfaceContainerHighest)?.Rgba &&
                SearchPixel(raised, 10, fieldPixel.Y) ==
                (custom ? option.ScrolledAppBarContainer : palette.SurfaceContainer)?.Rgba,
                $"The revealed search bar paints its scrolled surfaces while its results remain scrolled (custom={custom})");
            fixture.WriteCapturePng(Path.Combine(output, custom ? "search-app-bar-custom-scrolled.png" : "search-app-bar-scrolled.png"), raised);

            UiAccessibilityNode Pane() => tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == "Scroll view" && element.Node.Scroll.HasValue).Node;
            void Turn(float amount)
            {
                var pane = Pane().Bounds;
                Frame(Idle with { MousePosition = new(pane.X + 64, pane.Y + 40), MouseWheel = amount }, reducedMotion: true);
                Frame(reducedMotion: true);
            }

        }
    }

    private static uint SearchPixel(byte[] pixels, float x, float y)
        => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(((int)y * 600 + (int)x) * 4, 4));

    private static bool HasSearchColor(byte[] pixels, UiRect bounds, UiColor color, int tolerance = 0)
    {
        for (var y = (int)bounds.Y; y < MathF.Min(bounds.Y + bounds.Height, 320); y++)
            for (var x = (int)bounds.X; x < MathF.Min(bounds.X + bounds.Width, 600); x++)
                if (x >= 0 && y >= 0 && Matches(SearchPixel(pixels, x, y), color.Rgba, tolerance))
                    return true;
        return false;

        static bool Matches(uint actual, uint expected, int tolerance)
        {
            for (var shift = 0; shift < 32; shift += 8)
                if (Math.Abs((int)((actual >> shift) & 255) - (int)((expected >> shift) & 255)) > tolerance)
                    return false;
            return true;
        }
    }
}
