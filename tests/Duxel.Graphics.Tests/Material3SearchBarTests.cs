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
        CheckSoftwareKeyboardBack(check);
        CheckExpandedSearchInsetsAndTouchFocus(check);
        CheckComposeRetargetTiming(check);
        CheckExpandedSearchPixelLayout(check);
        Material3SearchCaptureTests.Run(check);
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

        (float Opening, float Closing, float Reduced) SearchMotion(Material3MotionScheme? scheme)
        {
            var transition = new Material3SearchBarState();
            var input = new UiState<string>(string.Empty);
            using var surface = Material.MaterialTheme(Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchBar(transition, Material.SearchInputField(transition, EditorLabel, input.Binding)),
                Material.ExpandedFullScreenSearchBar(ResultsLabel, Material.SearchInputField(transition, "Expanded search", input.Binding),
                    transition, Material.Text("Files"))), new() { SpringScheme = scheme });
            active = surface;
            Frame();
            transition.Expand();
            Frame();
            Advance(.08);
            var opening = transition.Progress;
            Advance(3, reducedMotion: true);
            transition.Collapse();
            Frame();
            Advance(.08);
            var closing = transition.Progress;
            Frame(reducedMotion: true);
            return (opening, closing, transition.Progress);
        }

        var standardMotion = SearchMotion(null);
        var customMotion = SearchMotion(new(DefaultSpatial: new(.9, 64), SlowSpatial: new(.9, 36)));
        check(customMotion.Opening > 0 && customMotion.Opening < standardMotion.Opening
            && customMotion.Closing < 1 && customMotion.Closing > standardMotion.Closing && customMotion.Reduced == 0,
            $"Full-screen search uses scoped slow spatial on open and default spatial on close with reduced motion preserved ({standardMotion}/{customMotion})");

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
        check(Find(ResultsLabel, UiAccessibilityRole.Dialog) is null && query.Value == "report",
            "Custom docked search initially exposes the input without rendering closed results");

        Invoke(opener);
        Frame();
        Advance(.015);
        var opening = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
        Advance(.5);
        var settled = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
        var detail = Require(Description, UiAccessibilityRole.Label).Node.Bounds;
        var expandedEditor = Require(EditorLabel, UiAccessibilityRole.SearchBox);
        check(opening.Height < settled.Height && settled.Width == 240 && settled.Y == search.Node.Bounds.Y &&
            detail.Y >= search.Node.Bounds.Y + search.Node.Bounds.Height + 8 &&
            detail.Height > 20 && detail.Width <= 240 && settled.Height <= 160 && expandedEditor.Node.Id == search.Node.Id &&
            Require(BelowLabel, UiAccessibilityRole.Label).Node.Bounds == below,
            $"Bound docked search expands at the anchor width, moves the same editor and leaves siblings in place ({opening}; {settled}; {detail})");
        fixture.WriteCapturePng(Path.Combine(output, "search-bar-custom-input.png"), fixture.Capture(Draw));

        Invoke(Require(ResultLabel, UiAccessibilityRole.Button));
        Frame();
        Advance(.9);
        Frame();
        check(!expanded.Value && chosen == 1 && query.Value == "report" && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
            "A result action closes custom docked search without discarding the search query or leaving an accessible result");

        rtl = true;
        Advance(.5);
        Invoke(Require(EditorLabel, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
        expanded.Value = true;
        Frame(reducedMotion: true);
        var mirrored = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
        var rtlOpen = Require(OpenLabel, UiAccessibilityRole.Button).Node.Bounds;
        var rtlEdit = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
        check(mirrored.Width == 240 && rtlOpen.X > rtlEdit.X &&
            mirrored.X <= rtlEdit.X && mirrored.X + mirrored.Width >= rtlOpen.X + rtlOpen.Width,
            $"Custom docked search matches the mirrored anchor immediately when reduced motion is enabled ({mirrored}; {rtlOpen}; {rtlEdit})");
        Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default)] }, reducedMotion: true);
        Frame(reducedMotion: true);
        check(!expanded.Value && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
            "Escape closes custom docked results while keyboard focus stays at the search input");
        rtl = false;

        expanded.Value = true;
        Frame(reducedMotion: true);
        var outside = Idle with { MousePosition = new(565, 280), LeftMousePressed = true, LeftMouseDown = true };
        Frame(outside, reducedMotion: true);
        Frame(Idle with { MousePosition = outside.MousePosition, LeftMouseReleased = true }, reducedMotion: true);
        Frame(reducedMotion: true);
        check(!expanded.Value && Find(ResultLabel, UiAccessibilityRole.Button) is null,
            "An outside click dismisses bound docked search and retires its results");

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
        CheckSearchBarScrollBehavior(reverseLayout: false);
        CheckSearchBarScrollBehavior(reverseLayout: true);
        CheckSearchAppBarAppearance();
        CheckSearchAppBarClosingInput(contained: false);
        CheckSearchAppBarClosingInput(contained: true);
        CheckFullScreenSearchTransition();
        CheckContainedSearchTransition();
        CheckFullScreenSearchGeometry(contained: false);
        CheckFullScreenSearchGeometry(contained: true);
        CheckSearchWindowBack(contained: false);
        CheckSearchWindowBack(contained: true);
        CheckSearchWindowStyleAndDismiss(contained: false);
        CheckSearchWindowStyleAndDismiss(contained: true);
        CheckDockedSearchTransition(gapped: false, nearBottom: false);
        CheckDockedSearchTransition(gapped: false, nearBottom: true);
        CheckDockedSearchTransition(gapped: true, nearBottom: false);
        CheckDockedSearchTransition(gapped: true, nearBottom: true);
        CheckDockedCustomInputSize(gapped: false);
        CheckDockedCustomInputSize(gapped: true);
        CheckGappedScrimHitArea();
        CheckDockedSearchInsetsAndShape(gapped: false);
        CheckDockedSearchInsetsAndShape(gapped: true);
        CheckThemeDockedShape();
        CheckInlineDockedDefaultHeight();
        CheckInlineDockedBackOrder();
        CheckDockedPopupInteraction(gapped: false);
        CheckDockedPopupInteraction(gapped: true);
        CheckDockedPopupWindowEdge(gapped: false);
        CheckDockedPopupWindowEdge(gapped: true);
        foreach (var presentation in Enum.GetValues<MaterialSearchPresentation>())
        {
            CheckBoundExpandedSearch(presentation);
            CheckSearchSnap(presentation);
            CheckCustomSearchMotion(presentation);
            CheckSearchDismissesInputSession(presentation);
            CheckSearchClearDuringComposition(presentation, multiline: false);
            CheckSearchClearDuringComposition(presentation, multiline: true);
        }
        CheckCollapsedSearchSurface(dark: false);
        CheckCollapsedSearchSurface(dark: true);
        CheckSearchSurfaceStyles();
        CheckSearchAppBarScroll(custom: true);
        CheckSearchAppBarContainerMotion();
        CheckStyledSearchEditor();
        CheckSearchContainerMotion(multiline: false);
        CheckSearchContainerMotion(multiline: true);
        CheckSearchEditorScrollState(multiline: false);
        CheckSearchEditorScrollState(multiline: true);
        CheckSearchAdornmentsAndTransformations();
        CheckSearchDecorationWidgets();
        CheckMultilineSearch();
        CheckSearchEditorTextStyle();
        CheckSearchTypography(multiline: false);
        CheckSearchTypography(multiline: true);
        CheckSearchShape(multiline: false, polygon: false);
        CheckSearchShape(multiline: true, polygon: false);
        CheckSearchShape(multiline: false, polygon: true);
        CheckSearchShape(multiline: true, polygon: true);
        CheckHostedSearchOutline(appBar: false);
        CheckHostedSearchOutline(appBar: true);
        CheckStatefulInputNavigation(multiline: false);
        CheckStatefulInputNavigation(multiline: true);
        foreach (var presentation in Enum.GetValues<MaterialSearchPresentation>())
        {
            CheckDownDuringSearchExpansion(presentation);
            CheckDownSearchGeometry(presentation);
        }
        CheckStatefulSearchSelection(multiline: false, rightToLeft: false);
        CheckStatefulSearchSelection(multiline: false, rightToLeft: true);
        CheckStatefulSearchSelection(multiline: true, rightToLeft: false);
        CheckSearchImeNavigation(multiline: false);
        CheckSearchImeNavigation(multiline: true);
        CheckSearchKeyboardOptions(multiline: false);
        CheckSearchKeyboardOptions(multiline: true);

        void CheckCustomSearchMotion(MaterialSearchPresentation presentation)
        {
            const string label = "Custom motion search";
            const string editorLabel = "Custom motion editor";
            var resultFill = new UiColor(171, 221, 192);
            var motion = new Material3SearchMotionOptions(
                Expand: new(DurationSeconds: .4), Collapse: new(DurationSeconds: .24),
                ContentFadeIn: new(DurationSeconds: .6, DelaySeconds: .12), ContentFadeOut: new(DurationSeconds: .3));
            var state = new Material3SearchBarState(Material3SearchBarValue.Collapsed,
                motion with { Expand = new(Spring: new(.9, 12)) });
            var query = new UiState<string>("report");
            var input = Material.SearchInputField(state, editorLabel, query.Binding);
            var results = Dux.SizedBox(Material.Text("Custom motion results"), height: 170);
            var window = new Material3SearchWindowOptions { Motion = new(Expand: motion.Expand) };
            var popup = new Material3SearchPopupOptions { Motion = new(Expand: motion.Expand) };
            var surface = presentation switch
            {
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(label, input, state, results, window),
                MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(label, input, state, results, window),
                MaterialSearchPresentation.DockedWithGap => Material.ExpandedDockedSearchBarWithGap(label, input, state, popup, results,
                    new(ResultsContainerColor: resultFill)),
                _ => Material.ExpandedDockedSearchBar(label, input, state, popup, results)
            };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchBar(state, Material.SearchInputField(state, "Custom motion anchor", query.Binding)), surface);
            active = page;
            Frame();
            state.Expand();
            Frame();
            Advance(.08);
            var independentFade = presentation is MaterialSearchPresentation.Contained or MaterialSearchPresentation.DockedWithGap;
            check(state.Progress is > .16f and < .32f && (!independentFade || state.ContentOpacity == 0),
                $"The surface's expansion overrides the state spring and preserves the content delay ({presentation}, {state.Progress}, {state.ContentOpacity})");
            if (presentation == MaterialSearchPresentation.DockedWithGap)
            {
                var editor = Require(editorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
                var pixel = SearchPixel(fixture.Capture(Draw, Idle), editor.X + editor.Width / 2, editor.Y + editor.Height + 10);
                check(state.ContentOpacity == 0 && pixel == resultFill.Rgba &&
                    Find("Custom motion results", UiAccessibilityRole.Label) is null,
                    $"The gapped search paints the result panel at its authored color before the content fades in ({pixel:X8}; {state.ContentOpacity})");
            }
            Advance(.39);
            check(state.Progress == 1 && !state.IsAnimating &&
                (!independentFade || state.ContentOpacity is > .45f and < .85f && state.IsPresentationAnimating),
                $"The custom layout motion can finish while the content fade is still running ({presentation}, {state.ContentOpacity})");
            Advance(.42);
            state.Collapse();
            Frame();
            Advance(.1);
            check(state.Progress is > .39f and < .66f &&
                (!independentFade || state.ContentOpacity is > .55f and < .77f),
                $"The state supplies the collapse and fade that the surface leaves unspecified ({presentation}, {state.Progress}, {state.ContentOpacity})");
            Advance(.15);
            check(state.Progress == 0 && Find(label, UiAccessibilityRole.Dialog) is null &&
                (!independentFade || state.ContentOpacity is > 0 and < .2f),
                $"A completed collapse releases the search surface while the content fade can still finish ({presentation})");
            Frame(reducedMotion: true);
            check(state.Progress == 0 && !state.IsAnimating && Find(label, UiAccessibilityRole.Dialog) is null,
                $"Reduced motion skips custom search animation immediately ({presentation})");
        }

        void CheckSearchSnap(MaterialSearchPresentation presentation)
        {
            const string label = "Snapped search";
            const string editorLabel = "Snapped editor";
            var state = new Material3SearchBarState();
            var value = new UiState<string>("report");
            var input = Material.SearchInputField(state, editorLabel, value.Binding);
            var results = Dux.SizedBox(Material.Text("Snapped results"), height: 180);
            var surface = presentation switch
            {
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(label, input, state, results),
                MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(label, input, state, results),
                MaterialSearchPresentation.DockedWithGap => Material.ExpandedDockedSearchBarWithGap(label, input, state, results),
                _ => Material.ExpandedDockedSearchBar(label, input, state, results)
            };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4), Dux.SizedBox(Material.Text("Header"), height: 48),
                Material.SearchBar(state, Material.SearchInputField(state, "Snapped anchor", value.Binding)), surface);
            active = page;
            Frame();
            state.SnapTo(.01f);
            Frame();
            check(state.Progress == .01f && state.CurrentValue == Material3SearchBarValue.Collapsed &&
                state.TargetValue == Material3SearchBarValue.Collapsed && Find(label, UiAccessibilityRole.Dialog) is null,
                $"The search stays collapsed at one percent ({presentation})");

            state.SnapTo(.5f);
            Frame();
            var halfway = Require(label, UiAccessibilityRole.Dialog).Node.Bounds;
            Advance(.8);
            var held = Require(label, UiAccessibilityRole.Dialog).Node.Bounds;
            check(state.Progress == .5f && !state.IsAnimating && halfway == held &&
                state.CurrentValue == Material3SearchBarValue.Expanded && state.TargetValue == Material3SearchBarValue.Collapsed &&
                Require(editorLabel, UiAccessibilityRole.SearchBox).Node.Focusable,
                $"Snapping holds layout and preserves input ({presentation})");

            var opening = state.ExpandAsync();
            Frame();
            Advance(.05);
            check(!opening.IsCompleted && state.Progress is > .5f and < 1 && state.IsAnimating,
                $"Search resumes from the snapped position ({presentation})");
            Advance(.8);
            check(opening.IsCompletedSuccessfully, $"Search settles ({presentation})");
            var openOpacity = state.ContentOpacity;
            state.SnapTo(.65f);
            Frame();
            Advance(.4);
            check(state.Progress == .65f && !state.IsAnimating && state.ContentOpacity == openOpacity &&
                Require(editorLabel, UiAccessibilityRole.SearchBox).Node.Focused && value.Value == "report",
                $"Snapping preserves input and fade ({presentation})");

            var restored = new Material3SearchBarSnapshot(.65f, .3f);
            state.Restore(restored);
            Frame();
            Advance(.4);
            check(state.CaptureSnapshot() == restored && !state.IsAnimating,
                $"Restored opacity stays fixed ({presentation})");

            Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] });
            Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, false, default)] });
            Advance(.8);
            check(state.Progress == 0 && Find(label, UiAccessibilityRole.Dialog) is null,
                $"Back collapses a manually positioned search ({presentation})");

            state.SnapTo(1);
            Frame();
            check(state.Progress == 1 && !state.IsAnimating && state.TargetValue == Material3SearchBarValue.Expanded &&
                Find(label, UiAccessibilityRole.Dialog) is not null, $"Snapping to one opens the search immediately ({presentation})");
            state.SnapTo(0);
            Frame();
            check(state.Progress == 0 && !state.IsAnimating && Find(label, UiAccessibilityRole.Dialog) is null &&
                Find("Snapped anchor", UiAccessibilityRole.SearchBox) is not null, $"Snapping to zero closes the search immediately ({presentation})");
        }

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

        void CheckHostedSearchOutline(bool appBar)
        {
            const string label = "Search filters";
            var query = new UiState<string>("report");
            var fill = new UiColor(226, 240, 242);
            var editor = Material.SearchInputField(label, query.Binding);
            using var bar = appBar
                ? Material.AppBarWithSearch(new Material3AppBarWithSearchOptions(
                    Colors: new(SearchBarContainer: fill), ContentPadding: new(4), CornerRadius: 14), editor)
                : Material.SearchBar(editor, new Material3SurfaceOptions(ContainerColor: fill,
                    Corners: new(TopStart: new(Radius: 16), TopEnd: new(Radius: 8),
                        BottomEnd: new(Radius: 16), BottomStart: new(Radius: 8))));
            active = bar;
            var primary = Material3Theme.LightColors.Primary;
            Frame();
            var node = Require(label, UiAccessibilityRole.SearchBox);
            var bounds = node.Node.Bounds;
            Invoke(node, UiAccessibilityAction.Focus);
            var pixels = fixture.Capture(Draw, Idle);
            var y = appBar ? 4 : 3;
            var x = appBar ? 5 : 6;
            var leftCurve = new UiRect(bounds.X + x, bounds.Y + y, 3, 3);
            var rightCurve = new UiRect(bounds.X + bounds.Width - x - 3, bounds.Y + bounds.Height - y - 3, 3, 3);
            fixture.WriteCapturePng(Path.Combine(output, appBar ? "search-app-bar-focus.png" : "search-bar-focus.png"), pixels);
            check(HasSearchColor(pixels, leftCurve, primary, tolerance: 25) &&
                HasSearchColor(pixels, rightCurve, primary, tolerance: 25) &&
                SearchPixel(pixels, bounds.X + 1, bounds.Y + 1) != fill.Rgba &&
                SearchPixel(pixels, bounds.X + 12, bounds.Y + 8) == fill.Rgba,
                $"Hosted search follows the surface at both corners and leaves no fill outside the curve (app bar={appBar}, {bounds})");
        }

        void CheckSearchKeyboardOptions(bool multiline)
        {
            const string label = "Search keyboard options";
            var query = new UiState<string>("abc");
            var submitted = new List<string>();
            var called = 0;
            Action? delayed = null;
            var keyboard = new UiTextKeyboardOptions(multiline ? UiTextImeAction.Go : UiTextImeAction.Done)
                { KeyboardType = UiTextKeyboardType.Uri, ShowKeyboardOnFocus = multiline };
            if (multiline)
            {
                keyboard = keyboard with
                {
                    HandleAction = perform =>
                    {
                        called++;
                        delayed = perform;
                        perform();
                        perform();
                    }
                };
            }
            var ime = new SingleLineImeTests.Handler();
            fixture.Context.SetImeHandler(ime);
            try
            {
                using var input = Material.SearchInputField(label, query.Binding, () => submitted.Add(query.Value),
                    options: new Material3SearchInputOptions { LineLimits = multiline ? new(1, 3) : null, KeyboardOptions = keyboard });
                active = input;
                Frame();
                Invoke(Require(label, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
                check(ime.KeyboardType == UiTextKeyboardType.Uri && ime.KeyboardAction == UiTextImeAction.Search
                    && ime.KeyboardShows == (multiline ? 1 : 0),
                    $"Search overrides the action while sharing the configured layout and focus behavior (multiline={multiline})");
                var enter = new UiKeyEvent(UiKey.Enter, true, KeyModifiers.None);
                Frame(Idle with { KeyEvents = [enter] });
                Frame(Idle with { KeyEvents = [enter with { IsDown = false }] });
                check(multiline ? query.Value.EndsWith('\n') && submitted.Count == 0 : submitted.SequenceEqual([query.Value]),
                    $"Physical Enter keeps its search submit or multiline newline behavior (multiline={multiline})");

                submitted.Clear();
                ime.Pending = "한";
                Frame(Idle with { KeyEvents = [enter with { IsImeAction = true }, enter with { IsImeAction = true, IsRepeat = true }] });
                delayed?.Invoke();
                Frame();
                check(submitted.SequenceEqual([query.Value]) && query.Value.Contains('한') && called == (multiline ? 1 : 0) &&
                    ime.Dismissals == 0 && Require(label, UiAccessibilityRole.SearchBox).Node.Focused,
                    $"An IME search action reads committed text once and preserves the focused editor (multiline={multiline})");

                if (multiline)
                {
                    submitted.Clear();
                    Frame(Idle with
                    {
                        Modifiers = KeyModifiers.Ctrl,
                        KeyEvents = [enter with { Modifiers = KeyModifiers.Ctrl }, enter with { IsImeAction = true }]
                    });
                    check(submitted.SequenceEqual([query.Value]) && called == 2,
                        "Control+Enter and an IME action in one input batch submit a multiline search once");
                }
            }
            finally { fixture.Context.SetImeHandler(new SingleLineImeTests.Handler()); }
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

        void CheckDownDuringSearchExpansion(MaterialSearchPresentation presentation)
        {
            const string editorLabel = "Search opening editor";
            const string resultLabel = "Search opening result";
            const string closeLabel = "Close opening search";
            var state = new Material3SearchBarState();
            var query = new UiState<string>("report");
            var editor = Material.SearchInputField(state, editorLabel, query.Binding);
            var result = Material.TextButton(resultLabel, () => { });
            var surface = presentation switch
            {
                MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, state, result),
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, result),
                MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, result),
                _ => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, state,
                    new Material3SearchPopupOptions(ShowCloseButton: true), result, closeLabel: closeLabel)
            };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchBar(state, Material.SearchInputField(state, "Search opening anchor", query.Binding)), surface);
            active = page;
            Frame();
            state.Expand();
            SlowFrame(Idle);
            check(Find(editorLabel, UiAccessibilityRole.SearchBox) is null, "Opening defers editor focus until visible");
            WaitForEditor();
            SlowFrame(Idle with { KeyEvents = [new(UiKey.DownArrow, true, default)] });
            SlowFrame(Idle with { KeyEvents = [new(UiKey.DownArrow, false, default)] });
            check(state.IsAnimating, $"Down is accepted while the search opens ({presentation})");
            Advance(.9);
            Frame();
            check(Find(resultLabel, UiAccessibilityRole.Button)?.Node.Focused == true && query.Value == "report",
                $"Down during opening focuses the first result when it appears ({presentation})");

            if (presentation == MaterialSearchPresentation.DockedWithGap)
            {
                state.Collapse();
                Advance(.9);
                state.Expand();
                WaitForEditor();
                SlowFrame(Idle with { KeyEvents = [new(UiKey.DownArrow, true, default)] });
                SlowFrame(Idle with { KeyEvents = [new(UiKey.DownArrow, false, default)] });
                var close = Require(closeLabel, UiAccessibilityRole.Button);
                Invoke(close, UiAccessibilityAction.Focus);
                Advance(.9);
                Frame();
                check(Require(closeLabel, UiAccessibilityRole.Button).Node.Focused &&
                    Find(resultLabel, UiAccessibilityRole.Button)?.Node.Focused != true,
                    "Changing focus during opening cancels the pending move to the first result");
            }

            void WaitForEditor()
            {
                for (var i = 0; i < 60 && !state.PresentsEditor; i++)
                    SlowFrame(Idle);
                SlowFrame(Idle);
            }

            void SlowFrame(UiInputState input) => fixture.Capture(Draw, input, deltaTime: .001f);
        }

        void CheckDownSearchGeometry(MaterialSearchPresentation presentation)
        {
            const string nearLabel = "Near result";
            const string farLabel = "Far result";
            var state = new Material3SearchBarState();
            var query = new UiState<string>("report");
            var nearInvoked = false;
            var editor = Material.SearchInputField(state, EditorLabel, query.Binding);
            var results = Dux.SizedBox(Dux.Stack(new UiStackOptions(),
                Dux.Positioned(Material.TextButton(farLabel, () => { }), new(Left: 80, Top: 124)),
                Dux.Positioned(Material.TextButton(nearLabel, () => nearInvoked = true), new(Left: 80, Top: 12))), height: 220);
            var surface = presentation switch
            {
                MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, state, results, reducedMotion: true),
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, results, reducedMotion: true),
                MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, results, reducedMotion: true),
                _ => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, state, results, reducedMotion: true)
            };
            using var page = Dux.Column(new UiFlexOptions(),
                Material.SearchBar(state, Material.SearchInputField(state, OpenLabel, query.Binding)), surface);
            active = page;
            Frame();
            state.Expand();
            Frame();
            Frame();
            Frame(Idle with { KeyEvents = [new(UiKey.DownArrow, true, default)] });
            Frame(Idle with { KeyEvents = [new(UiKey.DownArrow, false, default)] });
            var near = Require(nearLabel, UiAccessibilityRole.Button).Node;
            var far = Require(farLabel, UiAccessibilityRole.Button).Node;
            Frame(Idle with { KeyEvents = [new(UiKey.Enter, true, default)] });
            Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, default)] });
            check(near.Focused && !far.Focused && near.Bounds.Y < far.Bounds.Y && nearInvoked && query.Value == "report",
                $"Down focuses the closest result below the search editor regardless of declaration order ({presentation})");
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
            check(state.TargetValue == Material3SearchBarValue.Collapsed && Search(collapsedLabel) is { Focused: true, ItemStatus: null },
                $"Tab focuses collapsed search (multiline={multiline})");
            query.Value = "new";
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Collapsed,
                $"Changing a bound value outside the editor keeps search collapsed (multiline={multiline})");
            Frame(Idle with { CharEvents = [new('X')] });
            Frame();
            check(state.TargetValue == Material3SearchBarValue.Expanded &&
                Search(expandedLabel) is { Focused: true, ItemStatus: "Suggestions available" } &&
                query.Value.Length == 4 && query.Value.Contains('X'),
                $"Typing opens search and exposes its status (multiline={multiline})");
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
                var joinedDefault = DrawSurface(MaterialSearchPresentation.Docked);
                var gappedDefault = DrawSurface(MaterialSearchPresentation.DockedWithGap);
                var high = (colors.SurfaceContainerHigh ?? colors.SurfaceContainer).Rgba;
                var low = (colors.SurfaceContainerLow ?? colors.SurfaceContainer).Rgba;
                check(Pixel(regular.Pixels, 26, 230) == high && Pixel(contained.Pixels, 26, 230) == low,
                    $"The regular and contained full-screen searches use their distinct Material container roles (dark={dark})");
                check(EditorPixel(contained) == high,
                    $"The contained full-screen input uses SurfaceContainerHigh over the SurfaceContainerLow window (dark={dark})");
                check(DividerPixel(regular) == colors.Outline.Rgba &&
                    DividerPixel(contained) == low,
                    $"The full-screen result divider uses Outline while the contained column has no divider (dark={dark})");
                check(EditorPixel(joinedDefault) == high && ResultPixel(joinedDefault) == high &&
                    DividerPixel(joinedDefault) == colors.Outline.Rgba,
                    $"The joined docked search shares the high container and Outline divider (dark={dark})");
                check(EditorPixel(gappedDefault) == high && ResultPixel(gappedDefault) == high &&
                    gappedDefault.Scroll.Y - (gappedDefault.Editor.Y + gappedDefault.Editor.Height) == 2 &&
                    DividerPixel(gappedDefault) != colors.Outline.Rgba &&
                    HasSearchColor(gappedDefault.Pixels, new(580, 300, 1, 1), new(153, 158, 162), tolerance: 1),
                    $"The separated docked search uses two high containers, a 2 DIP gap and a 32 percent scrim (dark={dark})");
                var gappedRaised = DrawSurface(MaterialSearchPresentation.DockedWithGap,
                    new(ContainerColor: colors.Surface, TonalElevation: 6));
                var editorFill = EditorPixel(gappedRaised);
                var resultFill = ResultPixel(gappedRaised);
                check(editorFill == colors.Surface.Rgba && resultFill == colors.Surface.Rgba,
                    $"Separated docked search paints both panels with the authored Surface color at nonzero tonal elevation " +
                    $"(dark={dark}, editor={editorFill:X8}, result={resultFill:X8}, expected={colors.Surface.Rgba:X8})");
                var nestedSurface = Dux.SizedBox(Material.Surface(Material.Text("Surface"),
                    new Material3SurfaceOptions(ContainerColor: colors.Surface)), height: 24);
                var gappedNested = DrawSurface(MaterialSearchPresentation.DockedWithGap,
                    new(ContainerColor: colors.Surface, TonalElevation: 6), resultContent: nestedSurface);
                var nestedFill = Pixel(gappedNested.Pixels, gappedNested.Scroll.X + gappedNested.Scroll.Width * .65f,
                    gappedNested.Scroll.Y + 20);
                var elevated = dark ? new UiColor(40, 36, 49) : new UiColor(238, 229, 245);
                check(nestedFill == elevated.Rgba,
                    $"A nested Material surface still inherits the separated search's tonal elevation " +
                    $"(dark={dark}, actual={nestedFill:X8}, expected={elevated.Rgba:X8})");
            }
            fixture.Context.SetDesign(Material3Theme.Light);
            var light = Material3Theme.LightColors;
            var line = new UiColor(85, 193, 187);
            var resultsColor = new UiColor(36, 72, 86);
            var ink = new UiColor(240, 250, 255);
            var inputTone = new Material3TextFieldStateColors(Container: resultsColor);
            var customInput = new Material3SearchInputOptions(new(Focused: inputTone, Unfocused: inputTone, Disabled: inputTone));
            check(EditorPixel(DrawSurface(MaterialSearchPresentation.Contained, inputOptions: customInput)) == resultsColor.Rgba,
                "An explicit input container color paints over the default contained search background");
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

            (byte[] Pixels, UiRect Scroll, UiRect Editor) DrawSurface(MaterialSearchPresentation presentation,
                Material3SearchSurfaceOptions? options = null, Material3SearchInputOptions? inputOptions = null,
                UiWidget? resultContent = null)
            {
                var state = new Material3SearchBarState(Material3SearchBarValue.Expanded);
                var editor = Material.SearchInputField(state, EditorLabel, new UiState<string>("").Binding, options: inputOptions);
                var results = Dux.SizedBox(Dux.Padding(resultContent ?? Material.Text("전체 보고서"), new UiEdgeInsets(12)), height: 440);
                var expanded = presentation switch
                {
                    MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, state, results),
                    MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, results),
                    MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, options ?? new(), results),
                    _ => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, state, options ?? new(), results)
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
                return (pixels, body, Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds);
            }

            static uint DividerPixel((byte[] Pixels, UiRect Scroll, UiRect Editor) draw) =>
                Pixel(draw.Pixels, draw.Scroll.X + draw.Scroll.Width * .5f, draw.Scroll.Y - .5f);
            static uint EditorPixel((byte[] Pixels, UiRect Scroll, UiRect Editor) draw) =>
                Pixel(draw.Pixels, draw.Editor.X + draw.Editor.Width * .65f, draw.Editor.Y + draw.Editor.Height * .25f);
            static uint ResultPixel((byte[] Pixels, UiRect Scroll, UiRect Editor) draw) =>
                Pixel(draw.Pixels, draw.Scroll.X + draw.Scroll.Width * .65f, draw.Scroll.Y + 30);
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
                    state, Material.Text(containedResult), new Material3SearchWindowOptions { ShowCloseButton = true },
                    maximumContentWidth: 360));
            active = page;
            Frame();
            var anchor = Require(OpenLabel, UiAccessibilityRole.Button).Node.Bounds;
            Invoke(Require(OpenLabel, UiAccessibilityRole.Button));
            Frame();
            var first = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            var window = new UiRect(0, 0, 600, 320);
            check(Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds == window &&
                first.Y <= anchor.Y + 4 && Find(containedResult, UiAccessibilityRole.Label) is null,
                $"Contained search opens near the anchor before results fade in ({first})");
            Advance(.08);
            var middle = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            Advance(.09);
            var pixels = fixture.Capture(Draw);
            fixture.WriteCapturePng(Path.Combine(output, "search-contained-transition.png"), pixels);
            Advance(.6);
            var end = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            var result = Require(containedResult, UiAccessibilityRole.Label).Node.Bounds;
            check(state.Progress == 1 && !state.IsAnimating && end.Y < middle.Y && middle.Y < first.Y &&
                end.X + end.Width == 472 && result.X == 120 && result.Width <= 360,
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
            var leftInput = Editor();
            var leftResults = Scroll();
            var leftColumn = leftPeek.X + 24 + (contained ? (leftPeek.Width - 24 - 30 - 360) / 2 : 0);
            check(Near(leftPeek.X, 43.316f) && Near(leftPeek.Width, 550.020f) && Near(leftPeek.Y, contained ? 33.570f : 36.902f) &&
                Near(leftInput.Y, contained ? 40.250f : 44.250f),
                $"Back preview follows the reference easing, edge offset and padded vertical movement (contained={contained}; {leftPeek}; {leftInput})");
            check(Near(leftInput.X, leftColumn + (contained ? 8 : 0)) && Near(leftResults.X, leftColumn) &&
                Near(leftResults.Y + leftResults.Height, 206),
                $"The moving search column keeps its side padding and stays above the live keyboard inset (contained={contained}; {leftResults})");
            if (contained)
                fixture.WriteCapturePng(Path.Combine(output, "search-predictive-insets.png"),
                    fixture.Capture(Draw, Contact(72, 172, down: true)));
            Frame(Contact(72, 172, down: false, release: true));
            Advance(.55);
            check(Dialog() == full && Editor() == editor && state.TargetValue == Material3SearchBarValue.Expanded &&
                Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Focused,
                $"A short Back gesture restores the search layout and keeps editor focus (contained={contained})");

            Frame(Contact(596, 160, down: true, press: true, touch: true));
            Frame(Contact(528, 172, down: true, touch: true));
            var rightPeek = Dialog();
            check(MathF.Abs(rightPeek.Width - leftPeek.Width) < .01f && rightPeek.X < leftPeek.X,
                $"The same right-edge gesture previews toward the opposite side (contained={contained}; {leftPeek}; {rightPeek})");
            check(Near(rightPeek.X, 6.664f) && Near(rightPeek.Y, leftPeek.Y),
                $"The right-edge preview uses the reference inset without changing its vertical path (contained={contained}; {rightPeek})");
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
            static bool Near(float actual, float expected) => MathF.Abs(actual - expected) < .04f;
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
            var popup = new Material3SearchPopupOptions(ClippingEnabled: nearBottom, ShowCloseButton: true);
            var search = gapped
                ? Material.ExpandedDockedSearchBarWithGap(ResultsLabel, input, state, popup, resultList, gap: 8, closeLabel: closeLabel)
                : Material.ExpandedDockedSearchBar(ResultsLabel, input, state, popup, resultList, closeLabel: closeLabel);
            UiWidget[] children =
            [
                Dux.SizedBox(Material.Text("Search files"), height: nearBottom ? 240 : 20),
                Dux.SizedBox(Material.SearchBar(state, Material.TextButton(OpenLabel, state.Expand),
                    !gapped && !nearBottom ? new Material3SurfaceOptions(CornerRadius: 12, ShadowElevation: 4) : null), width: 250),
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
            check(Find(ResultsLabel, UiAccessibilityRole.Dialog) is null, "Docked search starts with its anchor visible");
            Frame();
            var start = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            var editorAtStart = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            check(start.X == anchor.Node.Bounds.X && start.Y == anchor.Node.Bounds.Y && start.Width == 250 &&
                start.Height >= anchor.Node.Bounds.Height, $"Docked search opens at the anchor ({start})");
            Advance(.08);
            var opening = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            if (gapped)
            {
                var delayedSlide = state.ResultSlideOffset;
                Advance(.045);
                var animatedEditor = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
                var animatedPanel = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
                check(MathF.Abs(state.ResultSlideOffset) > 0 && MathF.Abs(state.ResultSlideOffset) < MathF.Abs(delayedSlide) &&
                    animatedEditor.X == editorAtStart.X && animatedEditor.Y == animatedPanel.Y &&
                    animatedEditor.Width == editorAtStart.Width,
                    $"The separated result slide starts after the surface moves and keeps the editor at its top (nearBottom={nearBottom})");
            }
            Advance(.7);
            var end = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            var editorAtEnd = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            var scroll = tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == "Scroll view" && element.Node.Scroll is { VerticalMaximum: > 0 }).Node;
            check(state.Progress == 1 && !state.IsAnimating && opening.Height > start.Height && end.Height >= opening.Height &&
                end.Width == start.Width && editorAtEnd.Height == 56 && editorAtEnd.Y == end.Y &&
                (nearBottom ? editorAtEnd.Y < editorAtStart.Y && end.Y + end.Height == 320 : editorAtEnd.Y == editorAtStart.Y) &&
                (nearBottom || Require(BelowLabel, UiAccessibilityRole.Label).Node.Bounds == sibling) &&
                scroll.Bounds.Y - (editorAtEnd.Y + editorAtEnd.Height) == (gapped ? 8 : 1) &&
                scroll.Scroll is { VerticalMaximum: > 0 } &&
                end.Height <= (gapped ? 160 : 214),
                $"Docked search fits the whole popup and keeps results below the editor (gap={gapped}, nearBottom={nearBottom}; {opening}; {end}; {scroll.Bounds})");
            if (gapped && !nearBottom)
                fixture.WriteCapturePng(Path.Combine(output, "search-docked-gap.png"), fixture.Capture(Draw));
            if (gapped && !nearBottom)
            {
                Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default)] });
                Frame();
                Advance(.035);
                check(state.TargetValue == Material3SearchBarValue.Collapsed && state.ResultSlideOffset < 0 && state.ShowsSlidingResults &&
                    state.ContentOpacity is > 0 and < 1,
                    "Escape slides the results back toward the anchored input while their opacity falls");
            }
            else
                Invoke(Require(closeLabel, UiAccessibilityRole.Button));
            Frame();
            Advance(.9);
            check(state.Progress == 0 && value.Value == "report" && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
                $"Docked search closes and retains the query (gap={gapped}, nearBottom={nearBottom})");
            rtl = false;
        }

        void CheckDockedCustomInputSize(bool gapped)
        {
            foreach (var (inputWidth, inputHeight, expectedWidth) in new[] { (180, 74, 180), (370, 32, 280) })
            {
                var state = new Material3SearchBarState();
                var query = new UiState<string>("");
                var input = Dux.SizedBox(Material.SearchInputField(state, EditorLabel, query.Binding), width: inputWidth, height: inputHeight);
                var result = Dux.SizedBox(Material.Text(Description), width: 430, height: 34);
                var divider = new UiColor(93, 101, 157);
                var panel = new UiColor(31, 112, 98);
                var surface = new Material3SearchSurfaceOptions(DividerColor: divider, ResultsContainerColor: panel);
                var popup = gapped
                    ? Material.ExpandedDockedSearchBarWithGap(ResultsLabel, input, state, surface, result, reducedMotion: true)
                    : Material.ExpandedDockedSearchBar(ResultsLabel, input, state, surface, result, reducedMotion: true);
                using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                    Dux.SizedBox(Material.Text(BelowLabel), height: 40),
                    Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, OpenLabel, query.Binding)), width: 280), popup);
                active = page;
                Frame(reducedMotion: true);
                var anchor = Require(OpenLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
                state.Expand();
                var pixels = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
                var editor = Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
                var dialog = Require(ResultsLabel, UiAccessibilityRole.Dialog).Node.Bounds;
                var end = editor.Y + editor.Height;
                var x = dialog.X + dialog.Width / 2;
                var resultStartsAfterInput = gapped
                    ? SearchPixel(pixels, x, end + 1) != panel.Rgba && SearchPixel(pixels, x, end + 3) == panel.Rgba
                    : SearchPixel(pixels, x, end + .5f) == divider.Rgba;
                check(editor == new UiRect(anchor.X, anchor.Y, expectedWidth, inputHeight) && dialog.Width == expectedWidth &&
                    resultStartsAfterInput,
                    $"Docked results share the measured input width and follow its actual height (gap={gapped}; anchor {anchor}; input {editor}; popup {dialog})");
                var resultParent = Require(Description, UiAccessibilityRole.Label).Node.ParentId;
                var scroll = tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Id == resultParent).Node.Bounds;
                check(gapped ? dialog.Height == 160 && scroll.Height == 34 : dialog.Height >= 213,
                    $"Short gapped content keeps its height inside the minimum popup extent (gap={gapped}; popup {dialog}; scroll {scroll})");
            }
        }

        void CheckGappedScrimHitArea()
        {
            (UiColor? Color, bool Dismisses)[] scrims = [(null, true), (new UiColor(0), false), (new UiColor(128, 44, 54, 0), true)];
            foreach (var (color, scrim) in scrims)
            {
                var state = new Material3SearchBarState();
                var query = new UiState<string>("");
                var invoked = 0;
                var results = Dux.Column(new UiFlexOptions(Spacing: 0),
                    Dux.SizedBox(Material.Text("Passive search result"), height: 32),
                    Dux.SizedBox(Material.TextButton("Open search result", () => invoked++), height: 48));
                var style = new Material3SearchSurfaceOptions(ScrimColor: color);
                using var page = Dux.Column(new UiFlexOptions(Spacing: 0),
                    Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, "Search anchor", query.Binding)), width: 280),
                    Material.ExpandedDockedSearchBarWithGap("Search overlay",
                        Material.SearchInputField(state, "Search editor", query.Binding), state, style, results, reducedMotion: true));
                active = page;
                Frame(reducedMotion: true);
                state.Expand();
                Frame(reducedMotion: true);
                Frame(reducedMotion: true);
                var overlay = Require("Search overlay", UiAccessibilityRole.Dialog).Node.Bounds;
                var editor = Require("Search editor", UiAccessibilityRole.SearchBox).Node.Bounds;
                var button = Require("Open search result", UiAccessibilityRole.Button).Node.Bounds;
                var result = Require("Passive search result", UiAccessibilityRole.Label).Node.Bounds;
                var center = overlay.X + overlay.Width / 2;
                void Click(UiVector2 point)
                {
                    var pointer = Idle with { MousePosition = point, IsTouchContact = true };
                    Frame(pointer with { LeftMouseDown = true, LeftMousePressed = true }, reducedMotion: true);
                    Frame(pointer with { LeftMouseReleased = true }, reducedMotion: true);
                    Frame(reducedMotion: true);
                }
                void CheckPress(UiVector2 point, string area)
                {
                    Click(point);
                    check((state.TargetValue == Material3SearchBarValue.Collapsed) == scrim && invoked == 1,
                        $"Tapping {area} uses the gapped search scrim (color={color?.Rgba:X8}, enabled={scrim})");
                    state.Expand();
                    Frame(reducedMotion: true);
                    Frame(reducedMotion: true);
                }
                Click(new(button.X + button.Width / 2, button.Y + button.Height / 2));
                check(invoked == 1 && state.TargetValue == Material3SearchBarValue.Expanded,
                    $"A result button handles its own tap ahead of the gapped search scrim (color={color?.Rgba:X8}, enabled={scrim})");
                CheckPress(new(center, editor.Y + editor.Height + 1), "the gap");
                CheckPress(new(center, result.Y + result.Height / 2), "passive content");
                CheckPress(new(center, overlay.Y + overlay.Height - 10), "the unpainted part of the popup");
                var drag = Idle with { IsTouchContact = true, MousePosition = new(center, result.Y + result.Height / 2) };
                Frame(drag with { LeftMouseDown = true, LeftMousePressed = true }, reducedMotion: true);
                Frame(drag with { LeftMouseDown = true, MousePosition = drag.MousePosition with { X = center + 24 } }, reducedMotion: true);
                Frame(drag with { LeftMouseReleased = true, MousePosition = drag.MousePosition with { X = center + 24 } }, reducedMotion: true);
                check(state.TargetValue == Material3SearchBarValue.Expanded,
                    $"A drag over passive content does not dismiss gapped search (color={color?.Rgba:X8}, enabled={scrim})");
            }
        }

        void CheckFullScreenSearchGeometry(bool contained)
        {
            const string trigger = "Search geometry anchor";
            const string editor = "Search geometry input";
            const string panel = "Search geometry dialog";
            const string result = "Search geometry result";
            var state = new Material3SearchBarState();
            var query = new UiState<string>("report");
            var input = Material.SearchInputField(state, editor, query.Binding);
            var rows = Dux.SizedBox(Material.Text(result), height: 390);
            using var page = Dux.Column(new UiFlexOptions(Spacing: 8),
                Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, trigger, query.Binding)), width: 220),
                contained ? Material.ExpandedFullScreenContainedSearchBar(panel, input, state, rows)
                    : Material.ExpandedFullScreenSearchBar(panel, input, state, rows));
            active = page;
            Frame();
            var anchor = Require(trigger, UiAccessibilityRole.SearchBox).Node.Bounds;
            state.Expand();
            Frame();
            Advance(.045);
            var surface = Require(panel, UiAccessibilityRole.Dialog).Node.Bounds;
            var field = Require(editor, UiAccessibilityRole.SearchBox).Node.Bounds;
            var progress = state.Progress;
            var targetWidth = surface.Width - (contained ? 16 : 0);
            var width = anchor.Width + (targetWidth - anchor.Width) * progress;
            var anchorCenter = anchor.X + anchor.Width * .5f;
            var surfaceCenter = surface.X + surface.Width * .5f;
            var center = anchorCenter + (surfaceCenter - anchorCenter) * progress;
            check(progress is > .05f and < .95f && MathF.Abs(field.Width - width) < 1 &&
                MathF.Abs(field.X + field.Width * .5f - center) < 1,
                $"The full-screen editor interpolates within the current surface (contained={contained}; field {field}; expected {width} centered at {center})");

            try
            {
                fixture.WindowInsets = new(new(12, 0, 28, 0), default);
                Advance(.9);
                var settled = Require(editor, UiAccessibilityRole.SearchBox).Node.Bounds;
                var scroll = tree.CaptureSnapshot().Elements.Single(e => e.Node.Scroll is { VerticallyScrollable: true }).Node.Bounds;
                check(settled.X == (contained ? 20 : 12) && settled.Width == (contained ? 544 : 560) &&
                    scroll.X == 12 && scroll.Width == 560,
                    $"The full-screen editor and results share asymmetric safe insets (contained={contained}; {settled}; {scroll})");

                fixture.WindowInsets = new(new(12, 0, 28, 0), new(0, 0, 0, 274));
                Frame(reducedMotion: true);
                var obstructed = Require(editor, UiAccessibilityRole.SearchBox).Node.Bounds;
                check(obstructed == settled && Find(result, UiAccessibilityRole.Label) is null,
                    $"A keyboard covering the results does not resize the search editor (contained={contained}; {settled}; {obstructed})");
            }
            finally { fixture.WindowInsets = default; }
        }

        void CheckSearchWindowStyleAndDismiss(bool contained)
        {
            const string trigger = "Window outline anchor";
            const string editor = "Window outline query";
            const string panel = "Window outline dialog";
            const string result = "Window outline result";
            const int backdropX = 580, backdropY = 300;
            var state = new Material3SearchBarState();
            var query = new UiState<string>("report");
            var tone = new UiColor(197, 173, 219);
            var options = new Material3SearchWindowOptions(DismissOnBack: false, AllowMouseBackGesture: true)
            {
                DismissOnOutsidePress = false,
                CollapsedShape = new(CornerRadius: 36),
                Surface = new(ContainerColor: tone)
            };
            UiWidget CreatePage(Material3SearchWindowOptions window)
            {
                var input = Material.SearchInputField(state, editor, query.Binding);
                var rows = Dux.SizedBox(Material.Text(result), height: 390);
                return Dux.Column(new UiFlexOptions(Spacing: 8), Dux.SizedBox(Material.Text("Header"), height: 74),
                    Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, trigger, query.Binding)), width: 220),
                    contained ? Material.ExpandedFullScreenContainedSearchBar(panel, input, state, rows, window)
                        : Material.ExpandedFullScreenSearchBar(panel, input, state, rows, window));
            }
            using var locked = CreatePage(options);
            active = locked;
            var background = SearchPixel(CaptureWithBackground(), backdropX, backdropY);
            var anchor = Require(trigger, UiAccessibilityRole.SearchBox).Node.Bounds;
            state.Expand();
            Frame();
            fixture.Context.State.AdvanceTime(.015f);
            var start = CaptureWithBackground();
            var partial = Require(panel, UiAccessibilityRole.Dialog).Node.Bounds;
            var x = MathF.Ceiling(partial.X) + 2;
            var y = MathF.Ceiling(partial.Y) + 2;
            var interior = SearchPixel(start, x + 41, y + 5);
            check(state.Progress is > 0 and < .5f && SearchPixel(start, x, y) != interior,
                $"A custom full-screen outline is visible during the first half of expansion (contained={contained}; {partial}; progress={state.Progress})");
            if (!contained)
            {
                var behind = SearchPixel(start, backdropX, backdropY);
                check(behind == background,
                    $"Full-screen search leaves the owner undimmed during its opening transition by default ({background:X8} to {behind:X8})");
                TapOutside();
                check(state.TargetValue == Material3SearchBarValue.Expanded,
                    "Full-screen search retains its opening surface when outside dismissal is disabled");
            }
            Advance(.9);
            var opened = fixture.Capture(Draw, Idle);
            var port = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Scroll view" &&
                e.Node.Scroll is { VerticallyScrollable: true }).Node.Bounds;
            var field = Require(editor, UiAccessibilityRole.SearchBox).Node.Bounds;
            check(SearchPixel(opened, 2, 2) == tone.Rgba && field.Height == anchor.Height &&
                field.X == (contained ? 8 : 0) && field.Width == (contained ? 584 : 600) &&
                port.X == 0 && port.Width == 600 && Find("Close", UiAccessibilityRole.Button) is null,
                $"The expanded surface is rectangular and uses the official editor and content width (contained={contained}; {field}; {port})");
            Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default), new(UiKey.BrowserBack, true, default)] });
            Frame(Idle with { KeyEvents = [new(UiKey.Escape, false, default), new(UiKey.BrowserBack, false, default)] });
            check(state.TargetValue == Material3SearchBarValue.Expanded,
                $"The window Back option also prevents Escape dismissal (contained={contained})");
            state.Collapse();
            Frame(reducedMotion: true);
            if (!contained)
            {
                using var dismissible = CreatePage(options with
                {
                    DismissOnOutsidePress = true,
                    Surface = new(ContainerColor: tone, ScrimColor: new UiColor(0, 0, 0, 192))
                });
                active = dismissible;
                background = SearchPixel(CaptureWithBackground(), backdropX, backdropY);
                state.Expand();
                Frame();
                fixture.Context.State.AdvanceTime(.045f);
                var dimmed = CaptureWithBackground();
                var behind = SearchPixel(dimmed, backdropX, backdropY);
                check(behind != background,
                    $"An explicit full-screen search scrim dims the owner during its opening transition ({background:X8} to {behind:X8})");
                TapOutside();
                check(state.TargetValue == Material3SearchBarValue.Collapsed,
                    "Clicking outside the opening surface dismisses full-screen search when enabled");
                Frame(reducedMotion: true);
            }

            byte[] CaptureWithBackground() => fixture.Capture(ui =>
            {
                new UiControlContext(ui).Frame(new(0, 0, 600, 320), new(240, 240, 240), default, 0, 0);
                Draw(ui);
            }, Idle);

            void TapOutside()
            {
                var point = new UiVector2(595, 311);
                Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
                Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
            }
        }

        void CheckDockedSearchInsetsAndShape(bool gapped)
        {
            const string trigger = "Inset search trigger";
            const string editor = "Inset search input";
            const string result = "Inset search results";
            var state = new Material3SearchBarState();
            var query = new UiState<string>("");
            var headerColor = new UiColor(215, 199, 230);
            var panelColor = new UiColor(24, 103, 83);
            var colors = new Material3SearchSurfaceOptions(ContainerColor: headerColor, ResultsContainerColor: panelColor,
                ShadowElevation: 3)
            {
                Shape = new(CornerRadius: 0),
                ResultsShape = new(CornerRadius: 22) { CutCorners = true }
            };
            var input = Material.SearchInputField(state, editor, query.Binding);
            var rows = Dux.Column(new UiFlexOptions(Spacing: 0), Enumerable.Range(1, 20)
                .Select(index => Dux.SizedBox(Material.Text($"Inset result {index}"), height: 27)).ToArray());
            var popup = new Material3SearchPopupOptions(ClippingEnabled: true);
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4), Dux.SizedBox(Material.Text("Inset search"), height: 84),
                Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, trigger, query.Binding)), width: 250),
                gapped ? Material.ExpandedDockedSearchBarWithGap(result, input, state, popup, rows, colors, gap: 8, reducedMotion: true)
                    : Material.ExpandedDockedSearchBar(result, input, state, popup, rows, colors, reducedMotion: true));
            active = page;
            Frame(reducedMotion: true);
            var anchor = Require(trigger, UiAccessibilityRole.SearchBox).Node.Bounds;
            state.Expand();
            Frame(reducedMotion: true);
            var normal = Require(result, UiAccessibilityRole.Dialog).Node.Bounds;
            var pixels = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
            check(normal.Y == anchor.Y && normal.Height > anchor.Height &&
                SearchPixel(pixels, (int)anchor.X + 2, (int)anchor.Y + 2) == headerColor.Rgba,
                $"Docked search uses its caller-specified square surface and opens below the field (gapped={gapped}; {normal})");
            if (gapped)
            {
                var panelY = (int)(anchor.Y + anchor.Height + 8);
                check(SearchPixel(pixels, (int)anchor.X + 8, panelY + 8) != panelColor.Rgba &&
                    SearchPixel(pixels, (int)anchor.X + 26, panelY + 2) == panelColor.Rgba,
                    "Straight result corners");
            }

            fixture.WindowInsets = new(new(20, 0, 0, 0), new(0, 0, 0, 96));
            Frame(reducedMotion: true);
            var obstructed = Require(result, UiAccessibilityRole.Dialog).Node.Bounds;
            var field = Require(editor, UiAccessibilityRole.SearchBox).Node.Bounds;
            var port = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Scroll view" && e.Node.Scroll.HasValue).Node.Bounds;
            check(obstructed.X == 20 && obstructed.Y < anchor.Y && obstructed.Y + obstructed.Height <= 224 &&
                field.Y == obstructed.Y && port.Y == field.Y + field.Height + (gapped ? 8 : 1),
                $"Docked popup moves its editor and results together to avoid live keyboard and system insets (gapped={gapped}; {obstructed}; {port})");
            fixture.WindowInsets = default;
            state.Collapse();
            Frame(reducedMotion: true);
            check(Find(result, UiAccessibilityRole.Dialog) is null,
                $"Docked search removes its expanded surface when collapsed (gapped={gapped})");
        }

        void CheckThemeDockedShape()
        {
            var fill = new UiColor(115, 91, 171);
            var theme = new Material3ThemeOptions(Shapes: new(ExtraLarge: new(Corners: new(
                TopStart: new(20), TopEnd: new(5), BottomEnd: new(16), BottomStart: new(7)), CutCorners: true)));
            const string field = "Themed docked search";
            const string overlay = "Themed docked results";
            foreach (var expandedPopup in new[] { false, true })
            foreach (var explicitOutline in new[] { false, true })
            {
                var options = new Material3SearchSurfaceOptions(ContainerColor: fill, ShadowElevation: 0)
                {
                    Shape = explicitOutline ? new(CornerRadius: 0) : null
                };
                var state = new Material3SearchBarState();
                var query = new UiState<string>("");
                var results = Dux.SizedBox(Material.Text("Theme result"), height: 40);
                UiWidget content = expandedPopup
                    ? Dux.Column(new UiFlexOptions(Spacing: 4),
                        Dux.SizedBox(height: 84),
                        Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, field, query.Binding)), width: 220),
                        Material.ExpandedDockedSearchBar(overlay, Material.SearchInputField(state, "Expanded theme search", query.Binding),
                            state, new Material3SearchPopupOptions(ClippingEnabled: true), results, options,
                            reducedMotion: true))
                    : Material.DockedSearchBar(field, Dux.SizedBox(height: 56), new UiState<bool>(true).Binding,
                        options, results, reducedMotion: true);
                using var page = Material.MaterialTheme(content, theme);
                active = page;
                Frame(reducedMotion: true);
                if (expandedPopup)
                    state.Expand();
                foreach (var mirrored in new[] { false, true })
                {
                    rtl = mirrored;
                    var pixels = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
                    var bounds = expandedPopup ? Require(overlay, UiAccessibilityRole.Dialog).Node.Bounds : new(8, 8, 360, 56);
                    var x = (int)bounds.X;
                    var y = (int)bounds.Y + 6;
                    var right = (int)(bounds.X + bounds.Width) - 7;
                    var start = SearchPixel(pixels, x + 6, y);
                    var end = SearchPixel(pixels, right, y);
                    check((start == fill.Rgba) == (explicitOutline || mirrored) &&
                        (end == fill.Rgba) == (explicitOutline || !mirrored),
                        $"Docked search uses ExtraLarge's logical corners and honors a supplied outline (popup={expandedPopup}, explicit={explicitOutline}, RTL={mirrored}, {bounds}, {start:X8}/{end:X8})");
                }
                rtl = false;
            }
        }

        void CheckInlineDockedDefaultHeight()
        {
            using var tall = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(620, 570));
            using var tallerTree = new UiAccessibilityTree();
            tall.Context.SetDesign(Material3Theme.Light);
            tall.Context.SetAccessibilityTree(tallerTree);
            var opened = new UiState<bool>(true);
            var query = new UiState<string>("");
            const string label = "Tall inline docked query";
            foreach (var customInput in new[] { false, true })
            {
                var list = Dux.Column(new UiFlexOptions(),
                    Enumerable.Range(1, 30).Select(i => Dux.SizedBox(Material.Text($"Tall result {i}"), height: 34)).ToArray());
                using var search = customInput
                    ? Material.DockedSearchBar(label, Material.SearchInputField(label, query.Binding), opened.Binding, list)
                    : Material.DockedSearchBar(label, query.Binding, opened.Binding, list);
                tall.Capture(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 8);
                    search.Render(ui);
                }, Idle, prefersReducedMotion: true);
                var nodes = tallerTree.CaptureSnapshot().Elements.Select(e => e.Node).ToArray();
                var editor = nodes.Single(node => node.Role == UiAccessibilityRole.SearchBox && node.Name == label);
                var port = nodes.SingleOrDefault(node => node.Name == "Scroll view");
                check(editor.Bounds.Width == 360 && port.Scroll is { VerticalMaximum: > 0 } &&
                    MathF.Abs(port.Bounds.Height - 379) < 1 &&
                    port.Bounds.Y == editor.Bounds.Y + editor.Bounds.Height + 1,
                    $"Inline docked convenience search fits an overflowing list to two thirds of a tall window (custom input={customInput}; {editor.Bounds}; {port.Bounds})");
            }
            using var shortInput = Material.DockedSearchBar("Inline custom field",
                Material.TextButton("Compact inline input", () => { }), opened.Binding, Material.Text("Compact inline results"),
                resultsHeight: 120, reducedMotion: true);
            tall.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                shortInput.Render(ui);
            }, Idle, prefersReducedMotion: true);
            var compact = tallerTree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Scroll view").Node.Bounds;
            check(compact.Width == 360, "An inline docked search gives a compact custom input the standard 360 DIP surface");
        }

        void CheckDockedPopupInteraction(bool gapped)
        {
            const string owner = "Popup owner query";
            const string trigger = "Popup trigger";
            const string editor = "Popup query";
            const string result = "Popup result";
            const string dialog = "Docked popup options";
            const string outside = "Outside popup action";
            var picked = 0;
            var outsideInvoked = 0;
            var query = new UiState<string>("");
            var state = new Material3SearchBarState();
            var options = new Material3SearchPopupOptions(Focusable: false, DismissOnOutsidePress: false);
            var noScrim = new Material3SearchSurfaceOptions(ScrimColor: new UiColor(0));
            UiWidget CreatePopup(Material3SearchPopupOptions popup, Material3SearchSurfaceOptions? style)
            {
                var field = Material.SearchInputField(state, editor, query.Binding);
                var results = Material.TextButton(result, () => picked++);
                return gapped
                    ? Material.ExpandedDockedSearchBarWithGap(dialog, field, state, popup, results, style, reducedMotion: true)
                    : Material.ExpandedDockedSearchBar(dialog, field, state, popup, results, style, reducedMotion: true);
            }
            UiWidget CreatePage(Material3SearchPopupOptions popup, Material3SearchSurfaceOptions? style)
                => Dux.Column(new UiFlexOptions(Spacing: 4), Material.TextButton(outside, () => outsideInvoked++),
                    Material.SearchBar(owner, new UiState<string>("").Binding),
                    Dux.SizedBox(Material.SearchBar(state, Material.TextButton(trigger, state.Expand)), width: 250),
                    CreatePopup(popup, style));
            using var passThrough = CreatePage(options, noScrim);
            active = passThrough;
            Frame();
            Invoke(Require(owner, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
            state.Expand();
            Frame();
            var panel = Require(dialog, UiAccessibilityRole.Dialog).Node;
            var field = Require(editor, UiAccessibilityRole.SearchBox).Node;
            check(Require(owner, UiAccessibilityRole.SearchBox).Node.Focused && !field.Focusable && field.Bounds.Width == panel.Bounds.Width,
                $"Docked pointer-only search leaves focus with the owner and gives the caller's input the full width (gapped={gapped}; {field.Bounds})");
            ClickAt(Require(result, UiAccessibilityRole.Button).Node.Bounds);
            Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] });
            Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, false, default)] });
            ClickAt(new(575, 300, 10, 10));
            check(picked == 1 && state.TargetValue == Material3SearchBarValue.Expanded,
                $"A pointer-only docked result can be clicked, with Back and outside dismissal disabled (gapped={gapped}; picked={picked})");
            state.Collapse();
            Frame();

            foreach (var focusable in new[] { true, false })
            {
                using var dismissible = CreatePage(new(Focusable: focusable), noScrim);
                active = dismissible;
                Frame();
                var outsideButton = Require(outside, UiAccessibilityRole.Button).Node.Bounds;
                var point = Center(outsideButton);
                state.Expand();
                Frame();
                var invokedBefore = outsideInvoked;
                PointerDown(point);
                check(state.TargetValue == Material3SearchBarValue.Collapsed,
                    $"Pressing outside a docked popup without a scrim starts dismissal before release (gapped={gapped}, focusable={focusable})");
                PointerUp(point);
                check(outsideInvoked - invokedBefore == (focusable ? 0 : 1),
                    $"The outside press reaches the host action only through a nonfocusable docked popup (gapped={gapped}, focusable={focusable})");
            }

            using var modal = CreatePage(new(DismissOnBack: false, DismissOnOutsidePress: false), null);
            active = modal;
            Frame();
            state.Expand();
            Frame();
            check(Require(editor, UiAccessibilityRole.SearchBox).Node.Focused,
                $"A focusable docked popup focuses the supplied input on its first opening (gapped={gapped})");
            Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default), new(UiKey.BrowserBack, true, default)] });
            Frame(Idle with { KeyEvents = [new(UiKey.Escape, false, default), new(UiKey.BrowserBack, false, default)] });
            check(state.TargetValue == Material3SearchBarValue.Expanded,
                $"A docked popup can turn off Escape and Back dismissal (gapped={gapped})");
            var backdrop = new UiVector2(580, 305);
            PointerDown(backdrop);
            check(state.TargetValue == Material3SearchBarValue.Expanded,
                $"Pressing the backdrop leaves the docked popup open until release (gapped={gapped})");
            PointerUp(backdrop);
            check(state.TargetValue == (gapped ? Material3SearchBarValue.Collapsed : Material3SearchBarValue.Expanded),
                $"A scrim tap closes the gapped popup while the outside-dismiss option controls the joined popup (gapped={gapped})");
            state.Collapse();
            Frame();

            void ClickAt(UiRect bounds)
            {
                var mouse = Center(bounds);
                PointerDown(mouse);
                PointerUp(mouse);
            }
            static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            void PointerDown(UiVector2 point) => Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            void PointerUp(UiVector2 point) => Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        }

        void CheckInlineDockedBackOrder()
        {
            const string owner = "Outside inline search";
            var first = new UiState<bool>(true);
            var second = new UiState<bool>(true);
            var modal = new UiState<bool>(true);
            var query = new UiState<string>("original query");
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4), Material.TextButton(owner, () => { }),
                Material.DockedSearchBar("First inline query", Material.SearchInputField("First inline field", query.Binding),
                    first.Binding, Material.Text("First inline results"), resultsHeight: 60, reducedMotion: true),
                Material.DockedSearchBar("Second inline query", Material.SearchInputField("Second inline field", query.Binding),
                    second.Binding, Material.Text("Second inline results"), resultsHeight: 60, reducedMotion: true),
                Material.ModalBottomSheet("Back priority sheet", modal.Binding, Material.Text("Sheet message"), height: 140));
            active = page;
            Frame(reducedMotion: true);
            Frame(reducedMotion: true);
            Back();
            check(!modal.Value && first.Value && second.Value,
                "Back dismisses a higher modal sheet before either inline search");
            Invoke(Require(owner, UiAccessibilityRole.Button), UiAccessibilityAction.Focus);
            Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default)] }, reducedMotion: true);
            Frame(Idle with { KeyEvents = [new(UiKey.Escape, false, default)] }, reducedMotion: true);
            check(first.Value && second.Value && Require(owner, UiAccessibilityRole.Button).Node.Focused,
                "Escape from outside inline search does not dismiss the results or move focus");
            Back();
            check(first.Value && !second.Value && Require(owner, UiAccessibilityRole.Button).Node.Focused,
                "Back from outside search dismisses only the latest inline handler");
            Back();
            check(!first.Value && !second.Value && query.Value == "original query" &&
                Require(owner, UiAccessibilityRole.Button).Node.Focused,
                "The next Back dismisses the remaining inline search and preserves outside focus and query");

            void Back()
            {
                Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] }, reducedMotion: true);
                Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, false, default)] }, reducedMotion: true);
            }
        }

        void CheckDockedPopupWindowEdge(bool gapped)
        {
            const string anchorLabel = "Window edge anchor";
            const string popupLabel = "Window edge search";
            const string editorLabel = "Window edge query";
            var state = new Material3SearchBarState();
            var query = new UiState<string>("");
            var color = new UiColor(72, 153, 115);
            var style = new Material3SearchSurfaceOptions(ContainerColor: color, ResultsContainerColor: color, ScrimColor: new UiColor(0))
            {
                Shape = new(CornerRadius: 0),
                ResultsShape = new(CornerRadius: 0)
            };
            try
            {
                foreach (var fit in new[] { false, true })
                {
                    var editor = Material.SearchInputField(state, editorLabel, query.Binding);
                    var rows = Dux.Column(new UiFlexOptions(Spacing: 0), Enumerable.Range(1, 22)
                        .Select(i => Dux.SizedBox(Material.Text($"Edge result {i}"), height: 28)).ToArray());
                    var popup = new Material3SearchPopupOptions(ClippingEnabled: fit);
                    using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                        Dux.SizedBox(Material.Text("Window edge"), height: 155),
                        Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, anchorLabel, query.Binding)), width: 250),
                        gapped ? Material.ExpandedDockedSearchBarWithGap(popupLabel, editor, state, popup, rows, style, reducedMotion: true)
                            : Material.ExpandedDockedSearchBar(popupLabel, editor, state, popup, rows, style, reducedMotion: true));
                    active = page;
                    Frame();
                    var anchor = Require(anchorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
                    state.Expand();
                    Frame();
                    var before = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Scroll view" &&
                        e.Node.Scroll is { VerticalMaximum: > 0 }).Node;
                    fixture.WindowInsets = new(new(20, 0, 0, 0), new(0, 0, 0, 48));
                    var pixels = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
                    var panel = Require(popupLabel, UiAccessibilityRole.Dialog).Node.Bounds;
                    var field = Require(editorLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
                    var after = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Scroll view" &&
                        e.Node.Scroll is { VerticalMaximum: > 0 }).Node;
                    check(panel.X == 20 && panel.Y + panel.Height <= 272 && field.Y == panel.Y &&
                        (fit ? panel.Y < anchor.Y && after.Bounds.Y >= field.Y + field.Height : panel.Y == anchor.Y &&
                            after.Bounds.Y >= anchor.Y + anchor.Height && after.Bounds.Height < before.Bounds.Height &&
                            after.Scroll!.Value.Viewport.Y == after.Bounds.Height &&
                            after.Scroll.Value.VerticalMaximum > before.Scroll!.Value.VerticalMaximum),
                        $"Docked popup either moves as one surface or clips its anchored results (gapped={gapped}, fit={fit}; {panel}; {before.Bounds}; {after.Bounds})");
                    check(SearchPixel(pixels, 105, field.Y + 3) == color.Rgba &&
                        SearchPixel(pixels, 18, field.Y + 3) != color.Rgba &&
                        SearchPixel(pixels, 105, 275) != color.Rgba,
                        $"Docked popup paint stops at the host's visible edge (gapped={gapped}, fit={fit})");
                    if (!fit)
                    {
                        var pointer = new UiVector2(after.Bounds.X + after.Bounds.Width * .5f,
                            after.Bounds.Y + after.Bounds.Height * .5f);
                        Frame(Idle with { MousePosition = pointer, MouseWheel = -250 }, reducedMotion: true);
                        Frame(reducedMotion: true);
                        check(Find("Edge result 22", UiAccessibilityRole.Label) is { Node.Offscreen: false } last &&
                            last.Node.Bounds.Y >= after.Bounds.Y && last.Node.Bounds.Y + last.Node.Bounds.Height <= 272,
                            $"Scrolling to the end reveals the last result above the keyboard (gapped={gapped})");
                    }
                    fixture.WindowInsets = default;
                    state.Collapse();
                    Frame();
                }
            }
            finally { fixture.WindowInsets = default; }
        }

        void CheckBoundExpandedSearch(MaterialSearchPresentation presentation)
        {
            var open = new UiState<bool>(false);
            var text = new UiState<string>("report");
            const string query = "Bound search query";
            const string dialog = "Bound custom search";
            var input = Material.SearchInputField(query, text.Binding, width: 305);
            var result = Material.TextButton("Bound result", () => { });
            var widget = presentation switch
            {
                MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(dialog, input, open.Binding, result, reducedMotion: true),
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(dialog, input, open.Binding, result, reducedMotion: true),
                MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(dialog, input, open.Binding, result, reducedMotion: true),
                _ => Material.ExpandedDockedSearchBarWithGap(dialog, input, open.Binding, result, reducedMotion: true)
            };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4), Material.Text("Top label"), widget, Material.Text("Bottom label"));
            active = page;
            Frame(reducedMotion: true);
            var anchor = Find(query, UiAccessibilityRole.SearchBox);
            var below = Require("Bottom label", UiAccessibilityRole.Label).Node.Bounds;
            open.Value = true;
            Frame(reducedMotion: true);
            Frame(reducedMotion: true);
            var editor = Require(query, UiAccessibilityRole.SearchBox);
            var panel = Require(dialog, UiAccessibilityRole.Dialog).Node.Bounds;
            var docked = presentation is MaterialSearchPresentation.Docked or MaterialSearchPresentation.DockedWithGap;
            check(editor.Node.Focused && (docked ? anchor is { } before && before.Node.Id == editor.Node.Id &&
                    before.Node.Bounds.Y == panel.Y && before.Node.Bounds.Width == panel.Width
                : anchor is null && panel is { X: 0, Y: 0, Width: 600, Height: 320 }) &&
                Require("Bottom label", UiAccessibilityRole.Label).Node.Bounds == below,
                $"A boolean binding opens its shared search presentation without moving surrounding layout ({presentation}; {panel})");
            Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] }, reducedMotion: true);
            Frame(Idle with { KeyEvents = [new(UiKey.BrowserBack, false, default)] }, reducedMotion: true);
            Frame(reducedMotion: true);
            var returned = Find(query, UiAccessibilityRole.SearchBox);
            check(!open.Value && text.Value == "report" && Find(dialog, UiAccessibilityRole.Dialog) is null &&
                (docked ? returned?.Node.Id == editor.Node.Id : returned is null),
                $"Window Back writes the boolean binding and preserves the query ({presentation})");
        }

        void CheckSearchDismissesInputSession(MaterialSearchPresentation presentation)
        {
            var state = new Material3SearchBarState();
            var query = new UiState<string>("report");
            var ime = new SingleLineImeTests.Handler { SuppliesCommittedText = false };
            var editor = Material.SearchInputField(state, EditorLabel, query.Binding);
            var rows = Material.TextButton("Search session result", () => { });
            var overlay = presentation switch
            {
                MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, state, rows),
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, rows),
                MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, rows),
                _ => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, state, rows)
            };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchBar(state, Material.SearchInputField(state, OpenLabel, query.Binding)), overlay);
            active = page;
            fixture.Context.SetImeHandler(ime);
            try
            {
                Frame();
                var anchor = Require(OpenLabel, UiAccessibilityRole.SearchBox);
                Invoke(anchor, UiAccessibilityAction.Focus);
                ime.Preedit = "입";
                state.Expand();
                Frame();
                Advance(.08);
                check(Require(OpenLabel, UiAccessibilityRole.SearchBox).Node.Focused && ime.Owner == anchor.Node.Id,
                    "The collapsed editor keeps active composition while expansion advances");
                ime.Preedit = null;
                Advance(.8);
                Frame();
                var activeEditor = Require(EditorLabel, UiAccessibilityRole.SearchBox);
                ime.Preedit = "입";
                Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default)] });
                Frame(Idle with { KeyEvents = [new(UiKey.Escape, false, default)] });
                check(ime.Owner == activeEditor.Node.Id && state.TargetValue == Material3SearchBarValue.Expanded &&
                    ime.EndedSessions == 0 && query.Value == "report",
                    $"Escape leaves an active candidate session with the expanded editor ({presentation})");
                state.Collapse();
                Frame(Idle with { CharEvents = [new((uint)'!')] });
                Frame(Idle with { CharEvents = [new((uint)'?')] });
                check(ime.EndedSessions == 1 && ime.EndedInput == activeEditor.Node.Id && ime.Owner is null &&
                    state.IsAnimating && query.Value == "report",
                    $"Closing ends the outgoing editor session once before the animation settles and ignores later input ({presentation})");
                Advance(.8);
                Frame();
                check(ime.EndedSessions == 1 && Require(OpenLabel, UiAccessibilityRole.SearchBox).Node.Focused &&
                    query.Value == "report" && Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
                    $"The collapsed search regains keyboard focus without inheriting the previous composition ({presentation})");

                state.Expand();
                Frame();
                Advance(.8);
                Frame();
                Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, default)], CharEvents = [new((uint)'!')] });
                var closingDialog = Find(ResultsLabel, UiAccessibilityRole.Dialog);
                check(state.TargetValue == Material3SearchBarValue.Collapsed && state.IsAnimating &&
                    closingDialog is not null && ime.EndedSessions == 2 &&
                    ime.EndedInput == activeEditor.Node.Id && query.Value == "report",
                    $"Escape keeps the closing surface visible and suppresses typing in the same input frame " +
                    $"({presentation}; target={state.TargetValue}, progress={state.Progress}, moving={state.IsAnimating}, " +
                    $"dialog={closingDialog.HasValue}, ended={ime.EndedSessions}, correctOwner={ime.EndedInput == activeEditor.Node.Id}, query={query.Value})");
                Frame(Idle with { KeyEvents = [new(UiKey.Escape, false, default)] });
                Advance(.8);
                Frame();

                if (presentation is MaterialSearchPresentation.Docked or MaterialSearchPresentation.DockedWithGap)
                {
                    state.Expand();
                    Frame();
                    Advance(.8);
                    Frame();
                    var sessionsBeforeDismiss = ime.EndedSessions;
                    var outside = new UiVector2(575, 305);
                    var press = Idle with { MousePosition = outside, LeftMouseDown = true, LeftMousePressed = true };
                    var release = Idle with { MousePosition = outside, LeftMouseReleased = true };
                    if (presentation == MaterialSearchPresentation.DockedWithGap)
                    {
                        Frame(press);
                        Frame(release with { CharEvents = [new((uint)'!')] });
                    }
                    else
                    {
                        Frame(press with { CharEvents = [new((uint)'!')] });
                        Frame(release);
                    }
                    closingDialog = Find(ResultsLabel, UiAccessibilityRole.Dialog);
                    check(state.TargetValue == Material3SearchBarValue.Collapsed && state.IsAnimating &&
                        closingDialog is not null && ime.EndedSessions == sessionsBeforeDismiss + 1 &&
                        query.Value == "report",
                        $"Outside dismissal blocks text immediately and keeps the exit animation visible " +
                        $"({presentation}; target={state.TargetValue}, moving={state.IsAnimating}, dialog={closingDialog.HasValue}, " +
                        $"ended={ime.EndedSessions - sessionsBeforeDismiss}, query={query.Value})");
                    Advance(.8);
                    Frame();
                }

                state.Expand();
                Frame();
                Advance(.8);
                Frame();
                Invoke(Require("Search session result", UiAccessibilityRole.Button), UiAccessibilityAction.Focus);
                check(Require("Search session result", UiAccessibilityRole.Button).Node.Focused,
                    $"Moving focus to a result does not pull it back into the editor ({presentation})");
                var sessionsBeforeClose = ime.EndedSessions;
                state.Collapse();
                Frame();
                check(ime.EndedSessions == sessionsBeforeClose + 1 && ime.EndedInput == activeEditor.Node.Id && state.IsAnimating,
                    $"Closing from a focused result ends the previous editor session before the exit settles ({presentation})");
                Advance(.8);
                Frame();

                state.Expand();
                Frame();
                Advance(.8);
                Frame();
                Invoke(Require("Search session result", UiAccessibilityRole.Button), UiAccessibilityAction.Focus);
                using var replacement = Material.Text("Search was removed");
                active = replacement;
                Frame();
                Frame();
                check(ime.EndedSessions == sessionsBeforeClose + 2 && ime.EndedInput == activeEditor.Node.Id &&
                    Find(ResultsLabel, UiAccessibilityRole.Dialog) is null,
                    $"Removing the search while a result has focus ends its former editor session once ({presentation})");
            }
            finally { fixture.Context.SetImeHandler(null); }
        }

        void CheckSearchClearDuringComposition(MaterialSearchPresentation presentation, bool multiline)
        {
            const string clearLabel = "Clear composing query";
            var state = new Material3SearchBarState();
            var query = new UiState<string>(multiline ? "report\nfiles" : "report");
            var submittedQuery = new UiState<string>("");
            var submissions = new List<string>();
            var options = new Material3SearchInputOptions
            {
                LineLimits = multiline ? new(1, 3) : null,
                KeyboardOptions = new() { SubmittedQuery = submittedQuery.Binding }
            };
            var editor = Material.SearchInputField(state, EditorLabel, query.Binding,
                () => submissions.Add(submittedQuery.Value), clearLabel: clearLabel, options: options);
            var rows = Material.TextButton("Clear test result", () => { });
            var overlay = presentation switch
            {
                MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, state, rows),
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, rows),
                MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, rows),
                _ => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, state, rows)
            };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.SearchBar(state, Material.SearchInputField(state, OpenLabel, query.Binding, options: options)), overlay);
            var ime = new SingleLineImeTests.Handler();
            fixture.Context.SetImeHandler(ime);
            active = page;
            try
            {
                Frame(reducedMotion: true);
                Invoke(Require(OpenLabel, UiAccessibilityRole.SearchBox), UiAccessibilityAction.Focus);
                state.Expand();
                Frame(reducedMotion: true);
                Frame(Idle with { KeyEvents = [new(UiKey.Home, true, KeyModifiers.Ctrl)], Modifiers = KeyModifiers.Ctrl }, reducedMotion: true);
                Frame(Idle with { KeyEvents = [new(UiKey.Home, false, KeyModifiers.None)] }, reducedMotion: true);
                var expanded = Require(EditorLabel, UiAccessibilityRole.SearchBox);
                var initial = query.Value;
                ime.Preedit = "한";
                Frame(reducedMotion: true);
                var enter = new UiKeyEvent(UiKey.Enter, true, KeyModifiers.None);
                Frame(Idle with { KeyEvents = [enter] }, reducedMotion: true);
                Frame(Idle with { KeyEvents = [enter with { IsDown = false }] }, reducedMotion: true);
                check(submissions.Count == 0 && query.Value == initial,
                    $"Physical Enter remains with the input method during preedit ({presentation}, multiline={multiline})");
                var searchAction = new UiKeyEvent(UiKey.None, true, KeyModifiers.None) { RequestedImeAction = UiTextImeAction.Search };
                Frame(Idle with { KeyEvents = [searchAction with { RequestedImeAction = UiTextImeAction.Done }] }, reducedMotion: true);
                check(submissions.Count == 0 && ime.Dismissals == 0 && ime.Preedit == "한",
                    $"An unrelated IME command leaves the search composition unchanged ({presentation}, multiline={multiline})");
                var endSearchAction = searchAction with { IsDown = false };
                Frame(Idle with { KeyEvents = [searchAction, searchAction with { IsRepeat = true }, endSearchAction] }, reducedMotion: true);
                check(submissions.SequenceEqual(["한" + initial]) && query.Value == initial && ime.Preedit == "한" &&
                    Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Focused,
                    $"Explicit IME Search submits the draft once at its caret and continues composing ({presentation}, multiline={multiline})");
                var clearButton = Require(clearLabel, UiAccessibilityRole.Button);
                if (tree.RequestAction(clearButton.Node.Id, clearButton.RuntimeId, UiAccessibilityAction.Invoke, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Could not clear the search while submitting.");
                Frame(Idle with { KeyEvents = [searchAction, endSearchAction] }, reducedMotion: true);
                check(ime.DiscardedCompositionFor == expanded.Node.Id && ime.Preedit is null &&
                    query.Value.Length == 0 && submissions.Count == 1 && Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Focused,
                    $"Expanded clear discards the IME composition and prevents a stale submission ({presentation}, multiline={multiline})");

                ime.Preedit = "다";
                ime.DiscardedCompositionFor = null;
                Frame(reducedMotion: true);
                var bounds = Require(clearLabel, UiAccessibilityRole.Button).Node.Bounds;
                var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
                Frame(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true }, reducedMotion: true);
                Frame(Idle with { MousePosition = point, LeftMouseReleased = true }, reducedMotion: true);
                check(ime.DiscardedCompositionFor == expanded.Node.Id && ime.Preedit is null &&
                    Require(EditorLabel, UiAccessibilityRole.SearchBox).Node.Focused,
                    $"Pointer clear also discards preedit with an empty query ({presentation}, multiline={multiline})");

                ime.Pending = "새";
                Frame(reducedMotion: true);
                check(query.Value == "새" && ime.Pending is null && state.TargetValue == Material3SearchBarValue.Expanded,
                    $"The same expanded editor accepts a fresh commit after clear ({presentation}, multiline={multiline})");
            }
            finally { fixture.Context.SetImeHandler(null); }
        }

        void CheckCollapsedSearchSurface(bool dark)
        {
            using var surfaceFixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(600, 320));
            using var surfaceTree = new UiAccessibilityTree();
            surfaceFixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            surfaceFixture.Context.SetAccessibilityTree(surfaceTree);
            var palette = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            var expected = palette.SurfaceContainerHigh ?? palette.SurfaceContainer;
            var backdrop = new UiColor(155, 126, 103);
            var state = new Material3SearchBarState();
            var query = new UiState<string>("");
            var prefix = $"Collapsed search surface (dark={dark})";
            var (standard, bounds) = Capture(Material.SearchBar(EditorLabel, query.Binding));
            var (defaultToken, styledBounds) = Capture(Styled(new(ShadowElevation: 4)));
            var x = (int)bounds.X;
            var y = (int)bounds.Y;
            check(bounds == styledBounds && bounds.Width == 360 && bounds.Height == 56 &&
                SearchPixel(standard, x + 168, y + 28) == expected.Rgba && SearchPixel(defaultToken, x + 168, y + 28) == expected.Rgba,
                $"{prefix} keeps the input dimensions and uses SurfaceContainerHigh when only elevation is set ({bounds}; {styledBounds})");
            check(SearchPixel(standard, x + 2, y + 2) == backdrop.Rgba &&
                SearchPixel(defaultToken, x + 2, y + 2) != expected.Rgba &&
                SearchPixel(defaultToken, x + 168, y + 58) != SearchPixel(standard, x + 168, y + 58),
                $"{prefix} keeps the pill shape and paints its shadow beyond the stateful search anchor");

            var (square, _) = Capture(Styled(new(Corners: new())));
            var (hexagon, _) = Capture(Styled(new(Polygon: new(sides: 6))));
            check(SearchPixel(square, x + 2, y + 2) == expected.Rgba &&
                SearchPixel(hexagon, x + 2, y + 2) == backdrop.Rgba && SearchPixel(hexagon, x + 168, y + 28) == expected.Rgba,
                $"{prefix} accepts both square corners and a polygon outline");

            var (flat, _) = Capture(Styled(new(ContainerColor: palette.Surface)));
            var (raised, _) = Capture(Styled(new(ContainerColor: palette.Surface, TonalElevation: 6)));
            check(SearchPixel(flat, x + 168, y + 28) == palette.Surface.Rgba &&
                SearchPixel(raised, x + 168, y + 28) != palette.Surface.Rgba,
                $"{prefix} applies tonal elevation when the configured container uses the Surface role");
            surfaceFixture.WriteCapturePng(Path.Combine(output, dark ? "search-bar-collapsed-dark.png" : "search-bar-collapsed-light.png"), defaultToken);

            UiWidget Styled(Material3SurfaceOptions options) => Material.SearchBar(state,
                Material.SearchInputField(state, EditorLabel, query.Binding), options);

            (byte[] Pixels, UiRect Bounds) Capture(UiWidget bar)
            {
                using (bar)
                {
                    var pixels = surfaceFixture.Capture(ui =>
                    {
                        new UiControlContext(ui).Frame(new(0, 0, 600, 320), backdrop, default, 0, 0);
                        ui.EnableRootViewportContentLayout(contentPadding: 8);
                        bar.Render(ui);
                    });
                    var element = surfaceTree.CaptureSnapshot().Elements.Single(e =>
                        e.Node.Name == EditorLabel && e.Node.Role == UiAccessibilityRole.SearchBox);
                    return (pixels, element.Node.Bounds);
                }
            }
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

        void CheckSearchBarScrollBehavior(bool reverseLayout)
        {
            var query = new UiState<string>("report");
            var canScroll = new UiState<bool>(true);
            var listPosition = new UiState<float>(0);
            var behavior = new Material3SearchBarScrollBehavior(new(ContentPosition: listPosition.Binding, CanScroll: canScroll.Binding), reverseLayout,
                animation: new(Fling: new() { CreateTimeline = speed => new(.1, time => Math.Sign(speed) * 240 * time) },
                    Snap: new(Material3AppBarSnap.Tween, DurationSeconds: 0)));
            var position = behavior.ScrollState;
            var connection = behavior.Connection;
            var barColors = new Material3AppBarWithSearchColors(AppBarContainer: new(224, 211, 198), ScrolledAppBarContainer: new(201, 222, 232));
            using var page = Dux.Column(new UiFlexOptions(Spacing: 0),
                Material.ConnectSearchAppBar(Material.AppBarWithSearch(barColors, Material.SearchInputField(EditorLabel, query.Binding)), behavior),
                Material.SearchAppBarScrollView(Dux.Column(new UiFlexOptions(Spacing: 0), Enumerable.Range(1, 15)
                    .Select(index => Dux.SizedBox(Material.Text($"Search result {index}"), height: 25)).ToArray()),
                    behavior, height: 160));
            active = page;
            Frame();
            check(position.HeightOffsetLimit == -64 && position.HeightOffset == 0,
                $"The connected search bar reports its measured collapse limit (reverse={reverseLayout})");

            var pre = connection.OnPreScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Wheel, 28);
            check(pre == (reverseLayout ? 0 : 28) && position.HeightOffset == -28 && position.ContentOffset == 0,
                $"Search pre-scroll moves the bar and yields the same event to a reversed list (reverse={reverseLayout})");

            if (reverseLayout)
            {
                var upward = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Wheel, 10, 6);
                check(upward == 0 && position.HeightOffset == -28 && position.ContentOffset == 0,
                    "An upward residual and consumed list movement leave reversed search state alone");
                var downward = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Wheel, -14, -8);
                check(downward == -8 && position.HeightOffset == -20 && position.ContentOffset == 8 && behavior.OverlappedFraction == 0,
                    "Reversed search consumes only the remaining downward pull and preserves a signed content offset");
                listPosition.Value = 48;
                var pixels = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
                check(SearchPixel(pixels, 9, 16) == barColors.AppBarContainer!.Value.Rgba,
                    "A reversed search bar keeps its resting color when its reported overlap is zero");
            }
            else
            {
                var returned = connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Wheel, 6, -12);
                check(returned == 0 && position.HeightOffset == -34 && position.ContentOffset == -6 &&
                    MathF.Abs(behavior.OverlappedFraction - 6f / 64f) < .0001f,
                    "Normal search post-scroll tracks consumed list motion and computes signed overlap");
                var horizontal = connection.OnPreScroll(UiScrollAxis.Horizontal, UiNestedScrollSource.Wheel, 20);
                check(horizontal == 0 && position.HeightOffset == -34,
                    "Horizontal scrolling leaves the vertical search bar where it was");
                var pixels = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
                check(SearchPixel(pixels, 9, 16) == barColors.ScrolledAppBarContainer!.Value.Rgba,
                    "A search bar paints the scrolled color when its nested scroll behavior reports overlap");
            }

            canScroll.Value = false;
            var stopped = position.HeightOffset;
            var content = position.ContentOffset;
            check(connection.OnPreScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 71) == 0 &&
                connection.OnPostScroll(UiScrollAxis.Vertical, UiNestedScrollSource.Drag, 10, -15) == 0 &&
                connection.OnPostFling(UiScrollAxis.Vertical, 20, -60) == 0,
                $"Search can-scroll state blocks pre-scroll, post-scroll and residual fling (reverse={reverseLayout})");
            Advance(.3);
            check(position.HeightOffset == stopped && position.ContentOffset == content,
                $"Disabled search scroll stays at the same offset after release (reverse={reverseLayout})");

            canScroll.Value = true;
            position.HeightOffset = -43;
            Frame();
            connection.OnPostFling(UiScrollAxis.Vertical, 0, -50);
            Frame();
            Advance(.065);
            var moving = position.HeightOffset;
            Advance(.14);
            check(moving is > -32 and < 0 && position.HeightOffset == -64 && position.ContentOffset == content,
                $"Search snaps according to its release fraction even if decay crosses the midpoint (reverse={reverseLayout}, decay={moving}, snapped={position.HeightOffset})");
        }

        void CheckSearchAppBarAppearance()
        {
            const string label = "Configured search app bar";
            using var wide = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(960, 320));
            using var searchTree = new UiAccessibilityTree();
            wide.Context.SetDesign(Material3Theme.Light);
            wide.Context.SetAccessibilityTree(searchTree);
            var surface = Material3Theme.LightColors.Surface;
            var backdrop = new UiColor(244, 219, 202);
            var standard = new Material3AppBarWithSearchOptions(WindowInsets: new(5, 12, 7, 0),
                ContentPadding: new(10, 6, 20, 8), CornerRadius: 10);
            var opaque = new Material3AppBarWithSearchColors(SearchBarContainer: surface, AppBarContainer: surface);
            var transparent = opaque with { AppBarContainer = new(0, 0, 0, 0) };
            var (opaqueBase, field) = Capture(standard with { Colors = opaque });
            var (opaqueRaised, _) = Capture(standard with { Colors = opaque, TonalElevation = 6, ShadowElevation = 6 });
            var (transparentBase, _) = Capture(standard with { Colors = transparent });
            var (transparentRaised, _) = Capture(standard with { Colors = transparent, TonalElevation = 6, ShadowElevation = 6 });
            var fieldX = (int)field.X;
            var fieldY = (int)field.Y;
            check(field.Width == 720 && field.Height == 56 && fieldY == 30 && fieldX == 114,
                $"Search width caps at 720 DIP between asymmetric window insets and content padding ({field})");
            check(Pixel(transparentBase, fieldX, fieldY) != surface.Rgba && Pixel(transparentBase, fieldX + 16, fieldY + 1) == surface.Rgba,
                "The configured corner radius clips the search surface at its corners");
            check(Pixel(opaqueBase, 16, 16) == surface.Rgba && Pixel(opaqueRaised, 16, 16) != surface.Rgba &&
                Pixel(transparentBase, 16, 16) == Pixel(transparentRaised, 16, 16) &&
                Pixel(transparentRaised, fieldX + 160, fieldY + 10) != Pixel(transparentBase, fieldX + 160, fieldY + 10),
                "Tonal elevation paints the outer opaque surface or the inner search surface of a transparent app bar");
            check(Pixel(transparentRaised, fieldX - 3, fieldY + 28) != Pixel(transparentBase, fieldX - 3, fieldY + 28) &&
                Pixel(opaqueRaised, 30, fieldY + 70) != Pixel(opaqueBase, 30, fieldY + 70),
                "Search shadow follows the inner transparent configuration or the outer opaque surface");
            wide.WriteCapturePng(Path.Combine(output, "search-app-bar-transparent-elevation.png"), transparentRaised);

            var leftToRight = CaptureWithActions(rightToLeft: false);
            var rightToLeft = CaptureWithActions(rightToLeft: true);
            check(leftToRight.Navigation.X < leftToRight.Field.X && leftToRight.Actions.X > leftToRight.Field.X &&
                rightToLeft.Navigation.X > rightToLeft.Field.X && rightToLeft.Actions.X < rightToLeft.Field.X,
                "The search app bar mirrors navigation and actions around its centered input in RTL");

            (byte[] Pixels, UiRect Bounds) Capture(Material3AppBarWithSearchOptions options)
            {
                using var bar = Material.AppBarWithSearch(options, Material.SearchInputField(label, new UiState<string>("").Binding));
                var image = wide.Capture(ui =>
                {
                    new UiControlContext(ui).Frame(new(0, 0, 960, 320), backdrop, default, 0, 0);
                    ui.EnableRootViewportContentLayout(contentPadding: 8);
                    bar.Render(ui);
                });
                var bounds = searchTree.CaptureSnapshot().Elements.Single(e => e.Node.Name == label && e.Node.Role == UiAccessibilityRole.SearchBox).Node.Bounds;
                return (image, bounds);
            }

            static uint Pixel(byte[] image, int x, int y) => BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan((y * 960 + x) * 4, 4));

            (UiRect Field, UiRect Navigation, UiRect Actions) CaptureWithActions(bool rightToLeft)
            {
                using var bar = Material.AppBarWithSearch(standard,
                    Material.SearchInputField(label, new UiState<string>("").Binding),
                    Material.IconButton("Search navigation slot", Material3Symbol.ArrowBack, () => { }),
                    Material.IconButton("Search action slot", Material3Symbol.More, () => { }));
                wide.Capture(ui =>
                {
                    ui.EnableRootViewportContentLayout(contentPadding: 8);
                    using var direction = ui.BeginFluentProvider(null, direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                    bar.Render(ui);
                });
                var nodes = searchTree.CaptureSnapshot().Elements;
                UiRect FindBounds(string name) => nodes.Single(e => e.Node.Name == name).Node.Bounds;
                return (FindBounds(label), FindBounds("Search navigation slot"), FindBounds("Search action slot"));
            }
        }

        void CheckSearchAppBarClosingInput(bool contained)
        {
            const string collapsed = "Search app bar anchor";
            const string expanded = "Search app bar overlay input";
            var state = new Material3SearchBarState();
            var query = new UiState<string>("report");
            var overlayInput = Material.SearchInputField(state, expanded, query.Binding);
            var results = Material.Text("Search app bar results");
            var overlay = contained
                ? Material.ExpandedFullScreenContainedSearchBar("Search app bar overlay", overlayInput, state, results)
                : Material.ExpandedFullScreenSearchBar("Search app bar overlay", overlayInput, state, results);
            using var page = Dux.Column(new UiFlexOptions(Spacing: 0),
                Material.AppBarWithSearch(new Material3AppBarWithSearchOptions(),
                    Material.SearchInputField(state, collapsed, query.Binding), state: state),
                overlay);
            active = page;
            Frame();
            var bounds = Require(collapsed, UiAccessibilityRole.SearchBox).Node.Bounds;
            state.Expand();
            Frame();
            Advance(.6);
            check(state.Progress == 1 && Find(expanded, UiAccessibilityRole.SearchBox) is { Node.Offscreen: false },
                $"A stateful search app bar opens the shared full-screen input (contained={contained})");
            state.Collapse();
            Frame();
            Advance(.03);
            check(state.Progress is > .02f and < 1 && Find(collapsed, UiAccessibilityRole.SearchBox) is not { Node.Offscreen: false },
                $"The app bar hides its duplicate editor while the full-screen search closes (contained={contained})");
            Advance(.6);
            check(Require(collapsed, UiAccessibilityRole.SearchBox).Node is { Bounds: var restored, Value: "report" } && restored == bounds &&
                Find(expanded, UiAccessibilityRole.SearchBox) is null,
                $"The app bar restores its editor at the anchor on the closing frame and retains the query (contained={contained})");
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
                    state, Material.Text("최근 내려받은 보고서"), new Material3SearchWindowOptions { ShowCloseButton = true }, closeLabel));
            active = page;
            Frame();
            var anchor = Require(triggerLabel, UiAccessibilityRole.Button);
            check(state.CurrentValue == Material3SearchBarValue.Collapsed &&
                state.TargetValue == Material3SearchBarValue.Collapsed && state.Progress == 0 &&
                Find(dialogLabel, UiAccessibilityRole.Dialog) is null,
                "The full-screen search state begins collapsed with the real search trigger visible");

            Invoke(anchor);
            var first = anchor.Node.Bounds;
            check(Find(dialogLabel, UiAccessibilityRole.Dialog) is null && state.TargetValue == Material3SearchBarValue.Expanded,
                "Full-screen search begins its transition with the anchor visible");
            Advance(.06);
            var opening = Require(dialogLabel, UiAccessibilityRole.Dialog).Node.Bounds;
            var progress = state.Progress;
            check(opening.Width > first.Width && opening.Width < 600 && opening.Y < first.Y &&
                progress is > .02f and < 1 && state.IsAnimating && Require(queryLabel, UiAccessibilityRole.SearchBox).Node.Focused,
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

        void CheckSearchAppBarContainerMotion()
        {
            const string scrollSearchLabel = "Search app bar color motion";
            var restBar = new UiColor(48, 71, 90);
            var scrollBar = new UiColor(175, 98, 62);
            var restEditor = new UiColor(230, 239, 243);
            var scrollEditor = new UiColor(214, 224, 183);
            var position = new UiState<float>(0);
            var searchAppBarColors = new Material3AppBarWithSearchColors(restEditor, scrollEditor, restBar, scrollBar);
            using var pinnedSearchPage = Material.ScrollableAppBars(
                Material.AppBarWithSearch(searchAppBarColors,
                    Material.SearchInputField(scrollSearchLabel, new UiState<string>("").Binding)),
                Dux.SizedBox(Material.Text("Search app bar results"), height: 720), Material3AppBarScrollMode.Pinned,
                new Material3AppBarScrollOptions(ContentPosition: position.Binding), height: 244,
                motion: Material3AppBarMotion.None);
            active = pinnedSearchPage;
            Frame();
            var searchEditor = Require(scrollSearchLabel, UiAccessibilityRole.SearchBox).Node.Bounds;
            position.Value = 100;
            Frame();
            Advance(.025);
            var underway = fixture.Capture(Draw, Idle);
            var barPixel = SearchPixel(underway, 10, 16);
            var editorPixel = SearchPixel(underway, searchEditor.X + 140, searchEditor.Y + 10);
            check(barPixel != restBar.Rgba && barPixel != scrollBar.Rgba && editorPixel == scrollEditor.Rgba,
                $"The search app bar animates its outer scrolled fill while the inner surface switches immediately ({barPixel:X8}; {editorPixel:X8})");
            Advance(.55);
            var settledSearchBar = fixture.Capture(Draw, Idle);
            check(SearchPixel(settledSearchBar, 10, 16) == scrollBar.Rgba,
                "The scrolled search app bar settles on its configured outer color");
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
            var focused = fixture.Capture(Draw, Idle, prefersReducedMotion: true);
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

        void CheckSearchContainerMotion(bool multiline)
        {
            const string motionLabel = "Search container motion";
            const string nextLabel = "Next search control";
            var restingFill = new UiColor(236, 210, 182);
            var focusedFill = new UiColor(57, 95, 177);
            var editorInteractions = new UiInteractionSource();
            var motionPalette = new Material3TextFieldColors(Focused: new(Container: focusedFill),
                Unfocused: new(Container: restingFill));
            using var motionPanel = Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.SearchInputField(motionLabel, new UiState<string>("").Binding,
                    options: new(motionPalette) { LineLimits = multiline ? new(2, 3) : null, InteractionSource = editorInteractions }),
                Material.TextButton(nextLabel, () => { }));
            active = motionPanel;
            Frame();
            var editor = Require(motionLabel, UiAccessibilityRole.SearchBox);
            var field = editor.Node.Bounds;
            uint Fill(byte[] pixels) => SearchPixel(pixels, field.X + 140, field.Y + 8);

            Invoke(editor, UiAccessibilityAction.Focus);
            Advance(.013);
            var intermediate = Fill(fixture.Capture(Draw, Idle));
            check(intermediate != restingFill.Rgba && intermediate != focusedFill.Rgba,
                $"Search input animates its focus container with FastEffects (multiline={multiline}, color={intermediate:X8})");
            Advance(.5);
            check(Fill(fixture.Capture(Draw, Idle)) == focusedFill.Rgba,
                $"The search input container settles onto the focused color (multiline={multiline})");

            Invoke(Require(nextLabel, UiAccessibilityRole.Button), UiAccessibilityAction.Focus);
            var reduced = Fill(fixture.Capture(Draw, Idle, prefersReducedMotion: true));
            check(reduced == restingFill.Rgba,
                $"The search input container responds immediately to reduced motion (multiline={multiline})");

            var point = new UiVector2(field.X + 140, field.Y + field.Height / 2);
            Frame(Idle with { MousePosition = point });
            var hovering = editorInteractions.Active;
            Frame(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            var pressing = editorInteractions.Active;
            Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
            var released = editorInteractions.Active;
            check(hovering == UiInteraction.Hover && (pressing & (UiInteraction.Press | UiInteraction.Focus)) ==
                (UiInteraction.Press | UiInteraction.Focus) && (released & UiInteraction.Press) == 0 &&
                (released & UiInteraction.Focus) != 0,
                $"The search editor publishes its hover, press and focus to the supplied source (multiline={multiline}, {hovering}; {pressing}; {released})");
            using var otherFocus = editorInteractions.Begin(UiInteraction.Focus);
            motionPanel.Dispose();
            check(editorInteractions.Active == UiInteraction.Focus,
                $"Disposing the search input clears its own interactions and preserves another producer's focus (multiline={multiline})");
        }

        void CheckSearchEditorScrollState(bool multiline)
        {
            const string scrollLabel = "Search editor scroll state";
            using var scrollFixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(600, 320));
            using var scrollTree = new UiAccessibilityTree();
            scrollFixture.Context.SetDesign(Material3Theme.Light);
            scrollFixture.Context.SetAccessibilityTree(scrollTree);
            UiWidget scrollScreen = null!;

            void ScrollFrame(UiInputState? scrollInput = null) => scrollFixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                scrollScreen.Render(ui);
            }, scrollInput ?? Idle);

            UiAccessibilityElement ScrollEditor() => scrollTree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == scrollLabel && element.Node.Role == UiAccessibilityRole.SearchBox);

            void MoveCaret(UiKey key)
            {
                ScrollFrame(Idle with { KeyEvents = [new(key, true, KeyModifiers.Ctrl)], Modifiers = KeyModifiers.Ctrl });
                ScrollFrame(Idle with { KeyEvents = [new(key, false, KeyModifiers.None)] });
            }

            var sourceText = multiline
                ? string.Join('\n', Enumerable.Range(1, 18).Select(index => $"Search result {index:00}"))
                : string.Concat(Enumerable.Repeat("Project document ", 18));
            var scrollQuery = new UiState<string>(sourceText);
            var scrollState = new UiTextScrollState();
            var notifications = 0;
            scrollState.Changed += () => notifications++;
            var editorOptions = new Material3SearchInputOptions { ScrollState = scrollState, LineLimits = multiline ? new(2, 2) : null };
            scrollState.ScrollTo(48);
            using (var scrollEditor = Material.SearchInputField(scrollLabel, scrollQuery.Binding, width: 220, options: editorOptions))
            {
                scrollScreen = scrollEditor;
                ScrollFrame();
                var offsetText = ScrollEditor().Node.TextLayout!.GetCharacterExtents(5);
                var initialOffset = scrollState.Offset;
                var firstViewport = scrollState.ViewportSize;
                scrollState.ScrollTo(0);
                ScrollFrame();
                var restoredText = ScrollEditor().Node.TextLayout!.GetCharacterExtents(5);
                var renderedShift = multiline ? restoredText.Y - offsetText.Y : restoredText.X - offsetText.X;
                check(initialOffset == 48 && MathF.Abs(renderedShift - 48) < .01f && firstViewport > 0 &&
                    scrollState.MaximumOffset > 48 && notifications >= 2 && scrollQuery.Value == sourceText,
                    $"The caller's search scroll state moves text geometry and reports its measured range (multiline={multiline}, offset={initialOffset}, shift={renderedShift})");

                var editor = ScrollEditor();
                if (scrollTree.RequestAction(editor.Node.Id, editor.RuntimeId, UiAccessibilityAction.Focus, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("Could not focus the scroll test editor.");
                ScrollFrame();
                MoveCaret(UiKey.Home);
                scrollState.ScrollTo(42);
                ScrollFrame();
                ScrollFrame();
                var start = ScrollEditor().Node;
                check(start.Focused && start.TextInfo!.CaretUtf16 == 0 && scrollState.Offset == 42,
                    $"An idle focused search preserves the requested viewport (multiline={multiline}, focused={start.Focused}, caret={start.TextInfo?.CaretUtf16}, offset={scrollState.Offset})");
                MoveCaret(UiKey.End);
                var end = ScrollEditor().Node;
                check(end.TextInfo!.CaretUtf16 == sourceText.Length && scrollState.Offset > 42 &&
                    scrollState.Offset <= scrollState.MaximumOffset && scrollQuery.Value == sourceText,
                    $"Keyboard navigation publishes the resulting search viewport (multiline={multiline}, focused={end.Focused}, caret={end.TextInfo?.CaretUtf16}, offset={scrollState.Offset})");
                scrollState.ScrollTo(float.MaxValue);
                ScrollFrame();
                check(scrollState.Offset == scrollState.MaximumOffset,
                    $"Programmatic search scrolling clamps to the measured end (multiline={multiline}, offset={scrollState.Offset}, max={scrollState.MaximumOffset})");
                scrollQuery.Value = "Short";
                ScrollFrame();
                check(scrollState.Offset == 0 && scrollState.MaximumOffset == 0,
                    $"Shorter search text clears the unavailable scroll range (multiline={multiline})");
            }

            scrollQuery.Value = sourceText;
            scrollState.ScrollTo(20);
            using var replacementEditor = Material.SearchInputField(scrollLabel, scrollQuery.Binding, width: 220, options: editorOptions);
            scrollScreen = replacementEditor;
            ScrollFrame();
            check(scrollState.Offset == 20,
                $"A replacement search field applies the request queued after detaching its predecessor (multiline={multiline})");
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

        void CheckSearchEditorTextStyle()
        {
            const string label = "Styled query";
            foreach (var presentation in Enum.GetValues<MaterialSearchPresentation>())
            {
                var state = new Material3SearchBarState();
                var multiline = presentation is MaterialSearchPresentation.Docked or MaterialSearchPresentation.Contained;
                var source = multiline ? "AB\nCD" : "AB";
                var query = new UiState<string>(source);
                var options = new Material3SearchInputOptions
                {
                    LineLimits = multiline ? new(1, 2) : null,
                    EditorTextStyle = new(FontSize: 22, LineHeight: 30)
                    {
                        LocaleList = "en-GB",
                        ParagraphStyle = new(UiParagraphAlignment.Right),
                        LineBreak = new(Material3LineBreakPreset.Paragraph),
                        Hyphens = Material3Hyphens.Auto,
                    },
                };
                var editor = Material.SearchInputField(state, label, query.Binding, options: options);
                var results = Material.Text("Result");
                var surface = presentation switch
                {
                    MaterialSearchPresentation.FullScreen => Material.ExpandedFullScreenSearchBar("Search", editor, state, results),
                    MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar("Search", editor, state, results),
                    MaterialSearchPresentation.DockedWithGap => Material.ExpandedDockedSearchBarWithGap("Search", editor, state, results),
                    _ => Material.ExpandedDockedSearchBar("Search", editor, state, results),
                };
                using var page = Dux.Column(new UiFlexOptions(),
                    Material.SearchBar(state, Material.SearchInputField(state, "Search anchor", query.Binding)), surface);
                active = page;
                Frame(reducedMotion: true);
                state.Expand();
                Advance(2, reducedMotion: true);
                var node = Require(label, UiAccessibilityRole.SearchBox).Node;
                var layout = node.TextLayout!;
                var first = layout.GetCharacterExtents(0);
                check(layout.LineCount == (multiline ? 2 : 1) && first.X > node.Bounds.X + node.Bounds.Width / 2 &&
                    first.Height >= 24 && query.Value == source && node.Value == source,
                    $"Expanded {presentation} search applies the editor font and alignment without editing the query ({first})");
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
            check(viewport.Scroll?.Offset.Y == 0 && viewport.Bounds.Y - 8 == 64 && editor.Width > 360 &&
                MathF.Abs(editor.X + editor.Width - (clearControl.X + clearControl.Width) - 16) < 1 &&
                SearchPixel(initial, fieldPixel.X, fieldPixel.Y) == (custom ? option.SearchBarContainer : palette.SurfaceContainerHigh)?.Rgba,
                $"The scrolling search app bar starts at 64 DIP with its resting input surface (custom={custom})");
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

    private static void CheckExpandedSearchInsetsAndTouchFocus(Action<bool, string> check)
    {
        foreach (var variant in Enum.GetValues<MaterialSearchPresentation>())
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            ControlFontFixture.Configure(context);
            context.SetDesign(Material3Theme.Light);
            context.SetAccessibilityTree(tree);
            var state = new Material3SearchBarState();
            var query = new UiState<string>("Report");
            var editor = Material.SearchInputField(state, EditorLabel, query.Binding);
            var nestedInsets = new UiEdgeInsets(28, 53, 34, 210);
            Material3ScaffoldPadding? measuredPadding = null;
            var results = Material.Scaffold(padding =>
            {
                measuredPadding = padding;
                return padding.Apply(Dux.SizedBox(Material.Text(ResultLabel), height: 350));
            }, new Material3ScaffoldOptions(ContentWindowInsets: nestedInsets));
            var expanded = variant switch
            {
                MaterialSearchPresentation.Contained => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, state, results),
                MaterialSearchPresentation.Docked => Material.ExpandedDockedSearchBar(ResultsLabel, editor, state, results),
                MaterialSearchPresentation.DockedWithGap => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, state, results),
                _ => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, state, results)
            };
            const string anchorLabel = "Expanded search touch anchor";
            using var page = Dux.Column(new UiFlexOptions(),
                Material.SearchBar(state, Material.SearchInputField(state, anchorLabel, query.Binding)), expanded);
            var screen = new SearchScreen(page);
            var window = new UiRect(0, 0, 620, 640);
            var system = new UiEdgeInsets(12, 22, 18, 16);
            void Frame(float keyboard = 120, UiInputState? input = null)
            {
                context.NewFrame(new(.016f, new(window.Width, window.Height), new(1, 1))
                {
                    PrefersReducedMotion = true,
                    WindowInsets = new(system, new(0, 0, 0, keyboard))
                }, input ?? Idle, window, UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
            UiAccessibilityNode Search(string name) => tree.CaptureSnapshot().Elements.Single(entry =>
                entry.Node.Role == UiAccessibilityRole.SearchBox && entry.Node.Name == name).Node;
            Frame();
            var anchor = Search(anchorLabel).Bounds;
            var point = new UiVector2(anchor.X + anchor.Width / 2, anchor.Y + anchor.Height / 2);
            Frame(input: Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true, IsTouchContact = true });
            Frame(input: Idle with { MousePosition = point, LeftMouseReleased = true, IsTouchContact = true });
            Frame();
            check(Search(EditorLabel).Focused && measuredPadding?.Insets == new UiEdgeInsets(16, 31, 16, 90),
                $"Expanded {variant} focuses the editor and passes only unconsumed insets to nested results ({measuredPadding?.Insets})");
            Frame(180);
            check(measuredPadding?.Insets == new UiEdgeInsets(16, 31, 16, 30) && Search(EditorLabel).Focused,
                $"Live keyboard occlusion updates nested {variant} insets without stealing editor focus ({measuredPadding?.Insets})");
            Frame(0, Idle with { KeyEvents = [new(UiKey.Escape, true, default)] });
            Frame(0, Idle with { KeyEvents = [new(UiKey.Escape, false, default)] });
            Frame(0);
            check(state.TargetValue == Material3SearchBarValue.Collapsed && !Search(anchorLabel).Focused && query.Value == "Report",
                $"Escape after touch activation releases the collapsed {variant} editor without changing the query");
        }
    }

    private static void CheckSoftwareKeyboardBack(Action<bool, string> check)
    {
        foreach (var variant in new[] { "full", "contained", "docked", "gap" })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            ControlFontFixture.Configure(context);
            context.SetDesign(Material3Theme.Light);
            context.SetAccessibilityTree(tree);
            var keyboard = new SearchKeyboard();
            context.SetImeHandler(keyboard);
            var search = new Material3SearchBarState();
            var query = new UiState<string>("Report");
            var editor = Material.SearchInputField(search, EditorLabel, query.Binding);
            var results = Material.Text(ResultsLabel);
            var expansion = variant switch
            {
                "contained" => Material.ExpandedFullScreenContainedSearchBar(ResultsLabel, editor, search, results, reducedMotion: true),
                "docked" => Material.ExpandedDockedSearchBar(ResultsLabel, editor, search, results, reducedMotion: true),
                "gap" => Material.ExpandedDockedSearchBarWithGap(ResultsLabel, editor, search, results, reducedMotion: true),
                _ => Material.ExpandedFullScreenSearchBar(ResultsLabel, editor, search, results, reducedMotion: true)
            };
            using var page = Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.SearchBar(search, Material.SearchInputField(search, "Anchor", query.Binding)), expansion);
            var screen = new SearchScreen(page);
            var window = new UiRect(0, 0, 620, 460);
            void Frame(bool keyboardVisible, bool back = false, UiInputState? pointer = null)
            {
                context.NewFrame(new UiFrameInfo(1f / 60, new(window.Width, window.Height), new(1, 1))
                {
                    PrefersReducedMotion = true,
                    WindowInsets = new(default, keyboardVisible ? new(0, 0, 0, 170) : default)
                }, back ? Idle with { KeyEvents = [new(UiKey.BrowserBack, true, default)] } : pointer ?? Idle,
                    window, UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
            UiAccessibilityNode Node() => tree.CaptureSnapshot().Elements.Single(entry =>
                entry.Node.Name == EditorLabel && entry.Node.Role == UiAccessibilityRole.SearchBox).Node;

            Frame(false);
            search.Expand();
            Frame(true);
            Frame(true);
            var before = Node();
            Frame(true, back: true);
            if (variant is "docked" or "gap")
            {
                check(before.Focused && search.TargetValue == Material3SearchBarValue.Collapsed && keyboard.Requests == 0,
                    $"First Back dismisses {variant} search even with the software keyboard visible");
                continue;
            }
            check(search.TargetValue == Material3SearchBarValue.Expanded && keyboard.Requests == 1 &&
                before.Focused && Node().Focused && keyboard.Owner == before.Id && query.Value == "Report",
                $"First Back dismisses only the software keyboard and keeps {variant} search editor focus");
            Frame(false);
            Frame(false, back: true);
            check(search.TargetValue == Material3SearchBarValue.Collapsed && keyboard.Requests == 1 && query.Value == "Report",
                $"Second Back collapses {variant} search after the keyboard stops occluding the window");

            search.Expand();
            Frame(true);
            Frame(true);
            Frame(true, back: true);
            Frame(true);
            Frame(true, back: true);
            check(search.TargetValue == Material3SearchBarValue.Collapsed && keyboard.Requests == 2,
                $"Second Back collapses {variant} search when the host leaves the software keyboard visible");

            search.Expand();
            keyboard.CanDismiss = false;
            Frame(true);
            Frame(true);
            Frame(true, back: true);
            check(search.TargetValue == Material3SearchBarValue.Collapsed && keyboard.Requests == 2,
                $"{variant} search Back remains available when the host cannot dismiss its software keyboard");

            search.Expand();
            keyboard.CanDismiss = true;
            Frame(true);
            Frame(true);
            EdgeBack(keyboardOnRelease: true);
            check(search.TargetValue == Material3SearchBarValue.Expanded && keyboard.Requests == 3 &&
                query.Value == "Report" && Node().Focused && keyboard.Owner == Node().Id,
                $"An edge Back gesture dismisses the software keyboard before closing {variant} search");
            Frame(false);
            Frame(false, back: true);
            check(search.TargetValue == Material3SearchBarValue.Collapsed,
                $"{variant} search closes on Back after the edge gesture asked the keyboard to hide");

            search.Expand();
            Frame(true);
            Frame(true);
            EdgeBack(keyboardOnRelease: false);
            check(search.TargetValue == Material3SearchBarValue.Expanded && keyboard.Requests == 3 &&
                query.Value == "Report" && Node().Focused,
                $"When the keyboard disappears during edge Back, {variant} search stays expanded");
            Frame(false, back: true);
            check(search.TargetValue == Material3SearchBarValue.Collapsed,
                $"A new Back closes {variant} search after the keyboard disappeared during the gesture");

            void EdgeBack(bool keyboardOnRelease)
            {
                var contact = Idle with { IsTouchContact = true, MousePosition = new(4, 210) };
                Frame(true, pointer: contact with { LeftMousePressed = true, LeftMouseDown = true });
                contact = contact with { MousePosition = new(210, 210) };
                Frame(true, pointer: contact with { LeftMouseDown = true });
                Frame(keyboardOnRelease, pointer: contact with { LeftMouseReleased = true });
            }
        }
    }

    private static void CheckExpandedSearchPixelLayout(Action<bool, string> check)
    {
        foreach (var kind in new[] { "docked", "gap", "full", "contained" })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            ControlFontFixture.Configure(context);
            context.SetDesign(Material3Theme.Light);
            context.SetAccessibilityTree(tree);
            var state = new Material3SearchBarState();
            var query = new UiState<string>(string.Empty);
            var editor = new MeasuredSearchEditor(Material.SearchInputField(state, EditorLabel, query.Binding));
            var results = Dux.SizedBox(Material.Text(ResultsLabel), height: 650);
            var expanded = kind switch
            {
                "docked" => Material.ExpandedDockedSearchBar("Measured search", editor, state, results),
                "gap" => Material.ExpandedDockedSearchBarWithGap("Measured search", editor, state, results),
                "contained" => Material.ExpandedFullScreenContainedSearchBar("Measured search", editor, state, results),
                _ => Material.ExpandedFullScreenSearchBar("Measured search", editor, state, results)
            };
            using var page = Dux.Column(new UiFlexOptions(),
                Dux.SizedBox(Material.SearchBar(state, Material.SearchInputField(state, "Anchor", query.Binding)), width: 320), expanded);
            var screen = new SearchMotionScreen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                ui.SetCursorScreenPos(new(64, 108));
                page.Render(ui);
            });
            var window = new UiRect(0, 0, 480, 860);
            void Frame(float elapsed, bool reduced = false)
            {
                context.NewFrame(new(elapsed, new(window.Width, window.Height), new(1, 1))
                {
                    WindowInsets = new(new(0, 50, 0, 24), default), PrefersReducedMotion = reduced
                }, Idle, window, UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
            UiRect Bounds(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
                .Single(entry => entry.Node.Name == name && entry.Node.Role == role).Node.Bounds;

            Frame(0);
            state.Expand();
            Frame(0);
            Frame(.096f);
            var moving = Bounds("Measured search", UiAccessibilityRole.Dialog);
            var input = Bounds(EditorLabel, UiAccessibilityRole.SearchBox);
            check(state.IsAnimating && IsPixelAligned(moving) && IsPixelAligned(input),
                $"Expanded {kind} uses device pixels while moving at 96 ms ({moving}; {input})");
            Frame(1, reduced: true);
            var settled = Bounds("Measured search", UiAccessibilityRole.Dialog);
            var expected = kind switch
            {
                "docked" => new UiRect(64, 108, 320, 573),
                "gap" => new UiRect(64, 108, 320, 430),
                _ => window
            };
            check(settled == expected, $"Expanded {kind} reaches the captured Android surface bounds ({settled})");
            if (kind is "docked" or "gap")
            {
                state.Collapse();
                Frame(0, reduced: true);
                context.SetDesign(Material3Theme.ExpressiveLight);
                state.Expand();
                Frame(0);
                // The first peak is pi divided by the damped angular frequency at damping ratio .8.
                var stiffness = kind == "docked" ? 200f : 380f;
                Frame(MathF.PI / (.6f * MathF.Sqrt(stiffness)));
                var peak = Bounds("Measured search", UiAccessibilityRole.Dialog);
                var expectedHeight = kind == "docked" ? 581 : 436;
                check(state.Progress == 1 && state.IsAnimating && peak == (expected with { Height = expectedHeight }),
                    $"Reopened expressive {kind} follows the Android spring overshoot with bounded public progress ({peak}; {state.Progress})");
                Frame(1);
                check(Bounds("Measured search", UiAccessibilityRole.Dialog) == expected && !state.IsAnimating,
                    $"Reopened expressive {kind} settles at the reference height after the overshoot");
            }
            else
            {
                var settledInput = Bounds(EditorLabel, UiAccessibilityRole.SearchBox);
                state.Collapse();
                Frame(0, reduced: true);
                context.SetDesign(Material3Theme.ExpressiveLight);
                state.Expand();
                Frame(0);
                Frame(kind == "contained" ? .133f : .376f);
                var overshoot = editor.Allocation;
                var expectedInput = kind == "contained" ? new UiRect(3, 54, 477, 56) : new(-1, 58, 482, 56);
                var surface = Bounds("Measured search", UiAccessibilityRole.Dialog);
                check(state.Progress == 1 && state.IsAnimating && surface == window && overshoot == expectedInput,
                    $"Expressive {kind} keeps the overlay in the viewport as its editor follows the spring ({overshoot})");
                check(Bounds(EditorLabel, UiAccessibilityRole.SearchBox) == UiImmediateContext.IntersectRect(window, expectedInput),
                    $"Expressive {kind} exposes only the visible part of the oversized editor");
                Frame(1);
                check(Bounds(EditorLabel, UiAccessibilityRole.SearchBox) == settledInput && !state.IsAnimating,
                    $"Expressive {kind} returns its editor to the settled bounds");
            }
        }

        static bool IsPixelAligned(UiRect bounds) => bounds.X == MathF.Round(bounds.X) && bounds.Y == MathF.Round(bounds.Y)
            && bounds.Width == MathF.Round(bounds.Width) && bounds.Height == MathF.Round(bounds.Height);
    }

    private sealed class MeasuredSearchEditor(UiWidget editor) : UiArrangedChildrenWidget([editor])
    {
        internal UiRect Allocation { get; private set; }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var size = context.MeasureConstrained(editor, context.LayoutConstraints);
            bounds[0] = new(0, 0, size.X, size.Y);
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            Allocation = root;
            base.RenderArrangedChildren(ui, layout, root);
        }
    }

    private static void CheckComposeRetargetTiming(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetDesign(Material3Theme.ExpressiveLight);
        var state = new Material3SearchBarState();
        var presentation = MaterialSearchPresentation.FullScreen;
        var screen = new SearchMotionScreen(ui =>
        {
            using (ui.BeginFluentProvider(UiFluentProviderTheme.Light))
                state.HideClosingAppBarInput(ui);
            state.Advance(ui, reducedMotion: false, presentation);
            if (presentation == MaterialSearchPresentation.DockedWithGap)
                state.PlaceSlidingResults(ui, 192);
        });
        void Frame(float elapsed = 0)
        {
            context.NewFrame(new(elapsed, new(640, 480), new(1, 1)), Idle, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }

        // AndroidX float spring samples.
        Frame();
        state.Expand();
        Frame();
        Frame(.096f);
        check(MathF.Abs(state.Progress - .441027761f) < .000002f && state.IsAnimating,
            "Expressive search opening matches Compose at 96 milliseconds");
        state.Collapse();
        Frame();
        Frame(.017f);
        check(MathF.Abs(state.Progress - .495733202f) < .000002f && state.IsAnimating,
            "Search reversal keeps the opening spring velocity when closing starts");
        Frame(.0167f);
        Frame(.0623f);
        check(MathF.Abs(state.Progress - .261149943f) < .000002f, "A separately themed app bar preserves the Compose closing trajectory");
        Frame(.064f);
        check(MathF.Abs(state.Progress - .074538663f) < .000002f, "Search close matches the Compose retarget trajectory at 160 milliseconds");
        Frame(.146f);
        check(!state.IsAnimating && state.Progress == 0, "Search settles after the Compose retarget duration");

        state = new Material3SearchBarState();
        presentation = MaterialSearchPresentation.DockedWithGap;
        Frame();
        state.Expand();
        Frame();
        Frame(.1f);
        check(state.ResultSlideOffset == -96 && state.ShowsSlidingResults,
            "Gapped search starts 192-pixel results at a negative 96-pixel offset");
        Frame(.16005f);
        check(state.ResultSlideOffset == -8, "Gapped result translation matches the Compose IntOffset sample at 160 milliseconds");
        Frame(.4f);
        check(!state.IsAnimating && state.IsPresentationAnimating,
            "Gapped results can slide after layout settles");
        Frame(.061f);
        check(!state.IsPresentationAnimating && state.ResultSlideOffset == 0,
            "Gapped results finish sliding");
    }

    private sealed class SearchMotionScreen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }

    private sealed class SearchScreen(UiWidget page) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            page.Render(ui);
        }
    }

    private sealed class SearchKeyboard : IUiImeHandler
    {
        public string? Owner { get; private set; }
        public int Requests { get; private set; }
        public bool CanDismiss { get; set; } = true;
        public void SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth) { }
        public string? GetCompositionText() => null;
        public void SetCompositionOwner(string? inputId) => Owner = inputId;
        public void ReleaseInput(string inputId)
        {
            if (Owner == inputId)
                Owner = null;
        }
        public bool TryDismissSoftwareKeyboard(string inputId)
        {
            if (!CanDismiss || Owner != inputId)
                return false;
            Requests++;
            return true;
        }
        public string? ConsumeCommittedText(string inputId) => null;
        public string? ConsumeRecentCommittedText() => null;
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
