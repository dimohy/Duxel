using Duxel.Core;
using Duxel.Gallery;

internal static class CodeViewCacheTests
{
    internal static void Run(Action<bool, string> check)
    {
        CodeHighlightTests.Run(check);
        CodeEditReuseTests.Run(check);
        ParagraphRasterKeyTests.Run(check);
        SharedParagraphTextureTests.Run(check);
        VerifyVisibleWorkingSet(check);
        VerifyParagraphCacheAge(check);
        VerifyClippedAccessibilityGeometry(check);
        VerifyScrollbarDragging(check);
        VerifySharedLineLayouts(check);
        VerifySelectionContextMenu(check);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var code = new UiCodeView("using Duxel.Core;\n" + string.Join("\n", Enumerable.Repeat("var message = \"한글 and English\"; // comment", 30)));
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Frame(Action<UiImmediateContext> draw, float scale = 1)
        {
            context.NewFrame(new(.016f, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default with { Scale = scale });
            context.Render(new Screen(draw));
            using var drawing = context.GetDrawData();
        }
        void Measure(UiImmediateContext ui, float width) => code.MeasureConstrained(ui, new(0, width, 0, float.PositiveInfinity));
        Frame(ui => { Measure(ui, 420); Measure(ui, 404); });
        var initial = code.Metrics;
        check(initial.MeasurementBuilds == 2 && initial.SyntaxParses == 1,
            "code measurement prepares exactly two width variants with one syntax parse");
        for (var frame = 0; frame < 5; frame++) Frame(ui => { Measure(ui, 420); Measure(ui, 404); });
        check(code.Metrics == initial, "alternating scrollbar probe and committed widths reuse both source layouts across frames");
        Frame(ui => { Measure(ui, 500); Measure(ui, 404); });
        check(code.Metrics.MeasurementBuilds == initial.MeasurementBuilds + 1,
            "a third width replaces one bounded layout slot while keeping the other hot width");
        code.Code += "\n// revised";
        var beforeSource = code.Metrics;
        Frame(ui => { Measure(ui, 500); Measure(ui, 404); });
        check(code.Metrics.MeasurementBuilds == beforeSource.MeasurementBuilds + 2 && code.Metrics.SyntaxParses == 2,
            "source edits invalidate both layout variants and parse changed syntax once");
        var prepared = new UiVisualTextLines();
        Frame(ui =>
        {
            prepared.Prepare(ui, code.Code, 400, float.MaxValue, 20, 0, true, styled: code.Document);
            var builds = prepared.Builds;
            var contentHeight = prepared.Height;
            prepared.Prepare(ui, code.Code, 400, 80, 20, 0, true, styled: code.Document);
            check(prepared.Builds == builds && prepared.Height == contentHeight && prepared.EffectiveHeight == 80,
                "code geometry survives a measurement-to-paint height change with the same wrapping width");
            prepared.Prepare(ui, code.Code, 300, 80, 20, 0, true, styled: code.Document);
            check(prepared.Builds == builds + 1, "changed code wrapping width still rebuilds native geometry");
        });
        Frame(ui =>
        {
            var cache = new UiCodeParagraphLayouts();
            var source = "short\n" + new string('W', 120) + "\nlast";
            var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            PlatformTextParagraphStyle[] styles = [new(0, source.Length, Path.Combine(fonts, "consola.ttf"), null, 14)];
            var key = ui.LayoutMeasurementKey;
            var first = cache.Prepare(Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance, source, styles, 300, false, key);
            var builds = cache.NativeBuilds;
            check(builds == 3 && first.Lines.Span[^1].Start + first.Lines.Span[^1].Length == source.Length,
                "code hard-line layout covers the original source with one shape per hard line");
            cache.Prepare(Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance, source, styles, 280, false, key);
            check(cache.NativeBuilds == builds + 1, "resizing code reshapes only the long line that needs wrapping");
            cache.Prepare(Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance, source, styles, 280, false, key);
            check(cache.NativeBuilds == builds + 1, "repeated code width reuses every native hard-line shape");
            var returned = cache.Prepare(Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance, source, styles, 300, false, key);
            check(cache.NativeBuilds == builds + 1 && returned.Carets.Span.SequenceEqual(first.Carets.Span),
                "returning to the first wrapping width reuses native geometry without the shared cache");

            var backend = Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance;
            const int insertion = 6;
            const string inserted = "var value = 10;\n";
            var revised = source.Insert(insertion, inserted);
            var suffix = insertion + inserted.Length;
            PlatformTextParagraphStyle[] revisedStyles =
            [
                styles[0] with { Length = insertion },
                styles[0] with { Start = insertion, Length = inserted.Length },
                styles[0] with { Start = suffix, Length = source.Length - insertion }
            ];
            var reused = cache.Prepare(backend, revised, revisedStyles, 280, false, key);
            check(cache.NativeBuilds == builds + 2,
                "inserting a source line reshapes only that line and retains the shifted wrapped suffix");
            var fresh = new UiCodeParagraphLayouts().Prepare(backend, revised, revisedStyles, 280, false, key);
            check(reused.Width == fresh.Width && reused.Height == fresh.Height
                && reused.Carets.Span.SequenceEqual(fresh.Carets.Span)
                && reused.Runs.Length == fresh.Runs.Length
                && reused.Runs.ToArray().Zip(fresh.Runs.ToArray()).All(pair =>
                    pair.First.StyleIndex == pair.Second.StyleIndex && pair.First.Origin == pair.Second.Origin
                    && pair.First.Glyphs.Span.SequenceEqual(pair.Second.Glyphs.Span)),
                "reused code layouts retain fresh source positions, caret geometry and remapped paint styles");

            cache.Prepare(Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance, source, styles, 280, false, key with { BaseFontSize = 18 });
            check(cache.NativeBuilds == builds + 5, "font resource changes invalidate the native hard-line snapshots");
        });
        var beforeScale = code.Metrics;
        Frame(ui => { Measure(ui, 500); Measure(ui, 404); }, 1.25f);
        check(code.Metrics.MeasurementBuilds == beforeScale.MeasurementBuilds + 2 && code.Metrics.SyntaxParses == 2,
            "font scaling invalidates both width variants without reparsing source syntax");

        var original = new UiAccessibilityTextLayout(new("a"), default, new(20, 30), new(20, 30, 100, 80),
            14, 1, [new(20, 30, 8, 14)], [new(20, 30, 0, 14), new(28, 30, 0, 14)], [new(0, 1, 1)]);
        var scrolled = original.WithViewport(new(20, 12), new(20, 12, 100, 80))
            ?? throw new InvalidOperationException("An untransformed layout must support viewport movement.");
        var originalCharacter = original.GetCharacterExtents(0);
        var scrolledCharacter = scrolled.GetCharacterExtents(0);
        var originalCaret = original.GetRangeExtents(0, 0);
        check(scrolledCharacter == originalCharacter with { Y = originalCharacter.Y - 18 }
            && scrolled.GetRangeExtents(0, 0) == originalCaret with { Y = originalCaret.Y - 18 }
            && scrolled.GetOffsetAtPoint(scrolledCharacter.X + scrolledCharacter.Width / 2,
                scrolledCharacter.Y + scrolledCharacter.Height / 2) == 0
            && scrolled.GetBoundedRanges(scrolledCharacter).Any(range => range.Start == 0)
            && original.GetCharacterExtents(0) == originalCharacter,
            "moving a code view updates accessibility ranges, carets and hit testing while preserving the prior snapshot");
    }

    internal static void VerifySelectionContextMenu(Action<bool, string> check)
    {
        VerifySelectionContextMenu(GalleryLanguage.English, "Text actions", "Copy", "Select All", check);
        VerifySelectionContextMenu(GalleryLanguage.Korean, "텍스트 명령", "복사", "모두 선택", check);
        VerifySelectionContextMenu(GalleryLanguage.Japanese, "テキスト操作", "コピー", "すべて選択", check);
        VerifySelectionContextMenu(GalleryLanguage.SimplifiedChinese, "文本操作", "复制", "全选", check);
    }

    private static void VerifySelectionContextMenu(GalleryLanguage language, string menuName, string copyLabel,
        string selectAllLabel, Action<bool, string> check)
    {
        using var locale = GalleryText.Use(language);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        using var code = new UiCodeView("// 한글 group\n// more code", new(ShowToolbar : false), GalleryText.CodeViewLabels());
        var clipboard = new SelectionClipboard();
        ControlFontFixture.Configure(context);
        var fonts = GalleryText.ConfigureFonts(new());
        context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        context.SetTypographyFonts(fonts.Typography);
        context.SetAccessibilityTree(tree);
        context.SetClipboard(clipboard);
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        var screen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            code.Render(ui);
        });
        float? menuOpacity = null;

        UiAccessibilityNode[] Frame(UiInputState state)
        {
            context.NewFrame(new(.016f, new(640, 480), new(1, 1)), state, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var drawing = context.GetDrawData();
            menuOpacity = drawing.DrawLists.SelectMany(list => list.Commands)
                .Where(command => command.IsBackdropComposite).Select(command => (float?)command.Opacity).SingleOrDefault();
            return tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
        }

        bool IsCopy(UiAccessibilityNode node) => node.Role == UiAccessibilityRole.MenuItem && node.Name == copyLabel;
        bool IsSelectAll(UiAccessibilityNode node) => node.Role == UiAccessibilityRole.MenuItem && node.Name == selectAllLabel;
        bool HasMenuName(UiAccessibilityNode node) => node.Role == UiAccessibilityRole.Menu && node.Name == menuName;
        static UiVector2 Center(UiRect rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        void Click(UiVector2 position)
        {
            Frame(input with { MousePosition = position, LeftMouseDown = true, LeftMousePressed = true });
            Frame(input with { MousePosition = position, LeftMouseReleased = true });
        }

        var editor = Frame(input).Single(node => node.Role == UiAccessibilityRole.Edit);
        var text = editor.TextLayout!;
        var inside = Center(text.GetCharacterExtents(3));
        var outside = Center(text.GetCharacterExtents(0));
        UiInputState RightClick(UiVector2 position) => input with { MousePosition = position, RightMouseDown = true, RightMousePressed = true };
        var emptyMenu = Frame(RightClick(inside));
        var selectAll = emptyMenu.SingleOrDefault(IsSelectAll);
        check(selectAll.Id is not null && emptyMenu.Any(HasMenuName) && !emptyMenu.Any(IsCopy),
            $"{language}: empty CodeView selection exposes the localized Select All and menu name");
        Frame(input with { MousePosition = inside, RightMouseReleased = true });
        Click(Center(selectAll.Bounds));
        var selected = Frame(input).Single(node => node.Role == UiAccessibilityRole.Edit).TextInfo;
        check(selected?.SelectionStartUtf16 == 0 && selected.SelectionEndUtf16 == code.Code.Length && clipboard.GetText() == string.Empty,
            $"{language}: Select All highlights the entire source without writing the clipboard");
        Click(outside);
        var collapsedMenu = Frame(RightClick(outside));
        check(collapsedMenu.Any(IsSelectAll) && !collapsedMenu.Any(IsCopy), $"{language}: a left click clears Copy and restores Select All");
        Frame(input with { MousePosition = outside, RightMouseReleased = true });
        Frame(input with { KeyEvents = [new(UiKey.Escape, true, 0)] });
        Frame(input);

        var start = Center(text.GetRangeExtents(3, 3));
        var end = Center(text.GetRangeExtents(17, 17));
        Frame(input with { MousePosition = start, LeftMouseDown = true, LeftMousePressed = true });
        Frame(input with { MousePosition = end, LeftMouseDown = true });
        Frame(input with { MousePosition = end, LeftMouseReleased = true });
        var outsideSelection = Frame(RightClick(outside));
        var menu = outsideSelection.SingleOrDefault(IsCopy);
        check(menu.Id is not null && !menu.Offscreen && !outsideSelection.Any(IsSelectAll),
            $"{language}: right-clicking outside the selection inside CodeView immediately exposes localized Copy");
        check(!context.State.NavCursorVisible, $"{language}: opening CodeView Copy by right-click keeps keyboard focus styling hidden");
        Frame(input with { MousePosition = outside, RightMouseReleased = true });
        var earlyOpacity = menuOpacity;
        Frame(input with { MousePosition = inside });
        check(earlyOpacity is > 0 and < 1 && menuOpacity > earlyOpacity && menuOpacity < 1,
            "the CodeView menu fades in across consecutive presentation frames");
        Click(Center(menu.Bounds));
        check(clipboard.GetText() == "한글 group\n// mo", "Copy works mid-animation and preserves the selected source newline");
        check(!Frame(input).Any(IsCopy), "activating Copy removes the CodeView menu on the next frame");
        check(Frame(RightClick(inside)).Any(IsCopy), $"{language}: right-clicking inside the retained selection exposes Copy");
        Frame(input with { MousePosition = inside, RightMouseReleased = true });
        check(menuOpacity is > 0 and < 1, "reopening a CodeView menu restarts its fade");
        for (var frame = 0; frame < 12; frame++)
            Frame(input with { MousePosition = inside });
        check(Frame(input).Any(IsCopy) && menuOpacity is null,
            "the open CodeView menu returns to ordinary opaque drawing once the fade ends");
        var keyboardMenu = Frame(input with { KeyEvents = [new(UiKey.DownArrow, true, 0)] }).Single(IsCopy);
        check(context.State.NavCursorVisible, $"{language}: navigating the open CodeView menu with a key shows the keyboard focus outline");
        Frame(input with { MousePosition = Center(keyboardMenu.Bounds), KeyEvents = [new(UiKey.DownArrow, false, 0)] });
        check(!context.State.NavCursorVisible, $"{language}: moving the mouse onto Copy restores pointer styling");
        var clearedAtAnchor = Frame(input with { MousePosition = inside, LeftMouseDown = true, LeftMousePressed = true });
        var clearedText = clearedAtAnchor.Single(node => node.Role == UiAccessibilityRole.Edit).TextInfo;
        check(clearedText is not null && clearedText.SelectionStartUtf16 == clearedText.SelectionEndUtf16,
            $"{language}: clicking the context-menu anchor clears the selection");
        check(!clearedAtAnchor.Any(HasMenuName) && !clearedAtAnchor.Any(IsCopy) && code.SelectionMenu is { Input.Open: false },
            $"{language}: an open Copy menu closes on the same press that clears selection");
        Frame(input with { MousePosition = inside, LeftMouseReleased = true });
        var reopened = Frame(RightClick(inside));
        check(reopened.Any(IsSelectAll) && !reopened.Any(IsCopy),
            $"{language}: reopening after clearing selection offers only Select All");

        Frame(input with { MousePosition = inside, RightMouseReleased = true });
        Frame(input with { KeyEvents = [new(UiKey.Escape, true, 0)] });
        Frame(input with { KeyEvents = [new(UiKey.Escape, false, 0)] });
        const string original = "int count = 7;\n\n// 한글";
        var source = new UiState<string>(original);
        var labels = GalleryText.CodeEditorLabels();
        using var editable = Dux.CodeEditor("C#", source.Binding, new(Height: 130) { ToolbarLabels = labels });
        screen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            editable.Render(ui);
        });
        clipboard.SetText("");
        var field = Frame(input).Single(n => n.Role == UiAccessibilityRole.Edit);
        var anchor = Center(field.TextLayout!.GetCharacterExtents(3));
        Click(anchor);

        void Command(string label)
        {
            Frame(RightClick(anchor));
            Frame(input with { MousePosition = anchor, RightMouseReleased = true });
            var items = Frame(input with { MousePosition = anchor });
            var item = items.SingleOrDefault(n => n.Role == UiAccessibilityRole.MenuItem && n.Name == label);
            if (item.Id is null)
                throw new InvalidOperationException($"Missing {label} at {anchor} for {field.Bounds}. " +
                    string.Join(", ", items.Select(n => n.Role + "/" + n.Name)));
            check(!item.Offscreen && items.Any(n => n.Role == UiAccessibilityRole.Menu && n.Name == labels.Name),
                $"{language}: CodeEditor presents {label} in its localized editing menu");
            Click(Center(item.Bounds));
            Frame(input);
        }

        Command(selectAllLabel);
        Command(copyLabel);
        check(clipboard.GetText().ReplaceLineEndings("\n") == original && source.Value == original,
            $"{language}: copying all code preserves blank lines and the editor value");
        Command(selectAllLabel);
        clipboard.SetText("int n = 0;\r\n\r\n// 붙여넣기");
        Command(labels.Paste);
        check(source.Value.ReplaceLineEndings("\n") == "int n = 0;\n\n// 붙여넣기",
            $"{language}: pasting replaces exactly the selected text");
        Frame(input with { KeyEvents = [new(UiKey.Z, true, KeyModifiers.Ctrl)] });
        check(source.Value == original, $"{language}: a single undo restores the original code");
    }

    private sealed class SelectionClipboard : IUiClipboard
    {
        private string _text = string.Empty;
        public string GetText() => _text;
        public void SetText(string text) => _text = text;
    }
    internal static void VerifySharedLineLayouts(Action<bool, string> check)
    {
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var backend = Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance;
        var line = "var mix = \"한글 + English #42\"; // " + new string('x', 70);
        var source = string.Join("\n", line, line);
        var style = new PlatformTextParagraphStyle(0, line.Length, Path.Combine(fonts, "consola.ttf"),
            Path.Combine(fonts, "malgun.ttf"), 14);
        PlatformTextParagraphStyle[] styles = [style with { Length = line.Length + 1 }, style with { Start = line.Length + 1 }];
        var cache = new UiCodeLineLayoutCache();
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        context.NewFrame(new(.016f, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            var key = ui.LayoutMeasurementKey;
            var first = new UiCodeParagraphLayouts();
            first.Prepare(backend, line, [style], 220, false, key, cache);
            var second = new UiCodeParagraphLayouts();
            var reused = second.Prepare(backend, source, styles, 220, false, key, cache);
            var fresh = new UiCodeParagraphLayouts().Prepare(backend, source, styles, 220, false, key);
            check(first.NativeBuilds == 1 && second.NativeBuilds == 0,
                "the wrapped mixed-language line is shared across documents without measuring its natural width");
            check(reused.Width == fresh.Width && reused.Height == fresh.Height
                && reused.Carets.Span.SequenceEqual(fresh.Carets.Span) && reused.Runs.Length == fresh.Runs.Length
                && reused.Runs.ToArray().Zip(fresh.Runs.ToArray()).All(pair =>
                    pair.First.StyleIndex == pair.Second.StyleIndex && pair.First.Origin == pair.Second.Origin
                    && pair.First.Glyphs.Span.SequenceEqual(pair.Second.Glyphs.Span)),
                "shared native lines preserve source offsets, paint slots, glyph placement and caret geometry");

            var firstRun = reused.Runs.Span[0];
            var glyphs = firstRun.Glyphs.ToArray();
            var runCopy = new PlatformTextParagraphRun(firstRun.StyleIndex, firstRun.FontPath, firstRun.FontSize,
                firstRun.BidiLevel, firstRun.Origin, glyphs);
            glyphs[0] = glyphs[0] with { SourcePosition = -1 };
            check(runCopy.Glyphs.Span.SequenceEqual(firstRun.Glyphs.Span),
                "public paragraph runs copy caller-owned glyphs");

            var runs = reused.Runs.ToArray();
            var lines = reused.Lines.ToArray();
            var carets = reused.Carets.ToArray();
            var layoutCopy = new PlatformTextParagraphLayout(runs, lines, carets, reused.Width, reused.Height);
            runs[0] = null!;
            lines[0] = default;
            carets[0] = new(float.NaN, float.NaN);
            check(layoutCopy.Runs.Span.SequenceEqual(reused.Runs.Span)
                && layoutCopy.Lines.Span.SequenceEqual(reused.Lines.Span)
                && layoutCopy.Carets.Span.SequenceEqual(reused.Carets.Span),
                "public paragraph layouts copy caller-owned runs, lines and carets");

            second.Prepare(backend, source, styles, 200, false, key, cache);
            check(second.NativeBuilds == 1, "a new width shapes the shared wrapped line once");
            second.Prepare(backend, source, styles, 200, false, key with { BaseFontSize = 18 }, cache);
            check(second.NativeBuilds == 2, "changing layout resources invalidates shared native hard-line snapshots");

            var reflowSource = "int x = 1;\n" + new string('W', 120) + "\nreturn x;";
            PlatformTextParagraphStyle[] reflowStyle = [style with { Length = reflowSource.Length }];
            var reflow = new UiCodeParagraphLayouts();
            var narrow = reflow.Prepare(backend, reflowSource, reflowStyle, 220, false, key);
            var wide = reflow.Prepare(backend, reflowSource, reflowStyle, 500, false, key);
            var freshWide = new UiCodeParagraphLayouts().Prepare(backend, reflowSource, reflowStyle, 500, false, key);
            check(ReferenceEquals(narrow.Runs.Span[0], wide.Runs.Span[0]),
                "width reflow keeps the positioned runs of unchanged lines");
            var wideTail = wide.Runs.Span[^1];
            var freshTail = freshWide.Runs.Span[^1];
            check(narrow.Runs.Span[^1].Origin != wideTail.Origin && wideTail.Origin == freshTail.Origin
                && wideTail.Glyphs.Span.SequenceEqual(freshTail.Glyphs.Span),
                "width reflow recalculates the positions of unchanged lines moved by wrapping above");

            using var type = new UiControlContext(ui).BeginTypography<UiMonospaceTypeface, UiFluentType300>();
            const string mixed = "/* 한글\n\n multiline */\n\tvar value = \"한 and 123 헬로 !?\";\n";
            var code = new UiCodeDocument();
            var measurement = new UiVisualTextLines();
            var geometry = new UiVisualTextLines();
            foreach (var width in new[] { 96f, 180f, 360f })
            {
                check(measurement.TryMeasureCodeHeight(ui, code, mixed, width, type.LineHeight, out var measuredHeight)
                    && measurement.NativeParagraph is null, "code height measurement leaves document geometry unrealized at width " + width);
                geometry.Prepare(ui, mixed, width, float.MaxValue, type.LineHeight, 0, true, styled: code);
                check(geometry.NativeParagraph is { } paragraph && measuredHeight == geometry.Height
                    && paragraph.Carets.Length == mixed.Length + 1, "height-only code measurement matches full wrapped geometry at width " + width);
            }
        }));
        using var drawing = context.GetDrawData();
    }

    internal static void VerifyScrollbarDragging(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetAccessibilityTree(tree);
        var source = string.Join("\n", Enumerable.Repeat("var value = " + new string('W', 100) + ";", 35));
        using var sized = Dux.ConstrainedBox(new UiCodeView(source, new(Wrap: false, ShowToolbar: false)),
            new(MinWidth: 410, MaxWidth: 410, MinHeight: 210, MaxHeight: 210));
        var idle = new UiInputState(new(-10, -10), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var thickness = context.GetStyleData().ScrollbarSize;

        UiAccessibilityNode Frame(UiInputState input)
        {
            context.NewFrame(new(.016f, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                ui.RenderNaturalHeight(sized);
            }));
            using var drawing = context.GetDrawData();
            return tree.CaptureSnapshot().Elements.Single(element => element.Node.Role == UiAccessibilityRole.Edit).Node;
        }

        foreach (var horizontal in new[] { true, false })
        {
            var bounds = Frame(idle).Bounds;
            var text = new UiVector2(bounds.X + 80, bounds.Y + 32);
            Frame(idle with { MousePosition = text, LeftMouseDown = true, LeftMousePressed = true });
            var before = Frame(idle with { MousePosition = text, LeftMouseReleased = true });
            var point = ThumbCenter(before);
            var held = idle with { MousePosition = point, LeftMouseDown = true };
            Frame(held with { LeftMousePressed = true });
            var scrollbar = context.State.PreciseScrollbarDrag?.Id;
            var moved = horizontal ? point with { X = point.X + 48 } : point with { Y = point.Y + 36 };
            Frame(held with { MousePosition = moved });
            Frame(idle with { MousePosition = moved, LeftMouseReleased = true });
            var after = Frame(idle);
            var offset = after.Scroll!.Value.Offset;
            check(scrollbar is not null && (horizontal ? offset.X : offset.Y) > 0,
                $"code view {(horizontal ? "horizontal" : "vertical")} thumb captures after text focus and scrolls");
            var regrab = ThumbCenter(after);
            Frame(held with { MousePosition = regrab, LeftMousePressed = true });
            check(scrollbar is not null && context.State.PreciseScrollbarDrag?.Id == scrollbar,
                $"code view {(horizontal ? "horizontal" : "vertical")} thumb can be grabbed again at its new position");
            Frame(idle with { MousePosition = regrab, LeftMouseReleased = true });

            UiVector2 ThumbCenter(UiAccessibilityNode node)
            {
                var range = node.Scroll ?? throw new InvalidOperationException("The bounded code view must publish both scroll ranges.");
                var track = (horizontal ? node.Bounds.Width : node.Bounds.Height) - thickness;
                var content = horizontal ? range.Content.X : range.Content.Y;
                var offset = horizontal ? range.Offset.X : range.Offset.Y;
                var maximum = horizontal ? range.HorizontalMaximum : range.VerticalMaximum;
                var thumb = MathF.Min(track, MathF.Max(horizontal ? 24 : 16, track * (track / content)));
                var center = (float)(offset / maximum) * (track - thumb) + thumb / 2;
                return horizontal
                    ? new(node.Bounds.X + center, node.Bounds.Y + node.Bounds.Height - thickness / 2)
                    : new(node.Bounds.X + node.Bounds.Width - thickness / 2, node.Bounds.Y + center);
            }
        }
    }

    internal static void VerifyParagraphCacheAge(Action<bool, string> check)
    {
        VerifyCodeTextureAge(check, lineNumbers: false);
        VerifyCodeTextureAge(check, lineNumbers: true);
    }

    private static void VerifyCodeTextureAge(Action<bool, string> check, bool lineNumbers)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var code = new UiCodeView("var value = \"한글 and English\"; // comment",
            new(ShowToolbar: false, LineNumbers: lineNumbers));
        ControlFontFixture.Configure(context);
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        var visible = true;
        var screen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            if (visible)
                code.Render(ui);
        });

        var subject = lineNumbers ? "paragraph runs and line numbers" : "paragraph runs";
        check(UploadedTextures(), $"first display uploads CodeView {subject}");
        visible = false;
        for (var frame = 0; frame < 650; frame++)
            UploadedTextures();
        visible = true;
        check(!UploadedTextures(), $"returning after 650 fast frames reuses CodeView {subject}");
        visible = false;
        UploadedTextures();
        UploadedTextures(11);
        visible = true;
        check(UploadedTextures(), $"returning after a longer elapsed interval uploads expired CodeView {subject}");

        bool UploadedTextures(float deltaTime = .001f)
        {
            context.NewFrame(new(deltaTime, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
            return draw.TextureUpdates.Any(update => !update.RgbaPixels.IsEmpty
                && update.Kind is UiTextureUpdateKind.Create or UiTextureUpdateKind.Update);
        }
    }

    private static void VerifyClippedAccessibilityGeometry(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        using var code = new UiCodeView("var label = \"한글 abc\";\nvar amount = 42;");
        using var secondCode = new UiCodeView("var other = 27;");
        ControlFontFixture.Configure(context);
        context.SetAccessibilityTree(tree);
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);

        UiAccessibilityNode[] Frame(bool clipped = false, bool shown = true, float height = 480)
        {
            context.NewFrame(new(.016f, new(640, height), new(1, 1)), input, new(0, 0, 640, height), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                if (!shown)
                    return;
                if (clipped)
                    ui.PushClipRect(new(900, 900, 1, 1), true);
                ui.PushID("first");
                code.Render(ui);
                ui.PopID();
                ui.PushID("second");
                secondCode.Render(ui);
                ui.PopID();
                if (clipped)
                    ui.PopClipRect();
            }));
            using var drawing = context.GetDrawData();
            return tree.CaptureSnapshot().Elements
                .Where(element => element.Node.Name == "C# 예제 소스")
                .Select(element => element.Node).ToArray();
        }

        UiAccessibilityTextLayout? LayoutFor(UiAccessibilityNode[] nodes, UiCodeView view) =>
            nodes.Select(node => node.TextLayout).SingleOrDefault(layout => layout?.Content.Text == view.Code);

        var initial = Frame();
        var original = LayoutFor(initial, code) ?? throw new InvalidOperationException("Visible code must publish text geometry.");
        var secondOriginal = LayoutFor(initial, secondCode) ?? throw new InvalidOperationException("Both code blocks must publish geometry.");
        var hidden = Frame(clipped: true);
        Frame(clipped: true);
        check(hidden.Length == 2 && hidden.All(node => node is { Offscreen: true, TextLayout: null }),
            "fully clipped code blocks publish no accessible text geometry");
        var visible = Frame();
        check(ReferenceEquals(LayoutFor(visible, code), original) && ReferenceEquals(LayoutFor(visible, secondCode), secondOriginal),
            "both code blocks returning to their viewports reuse their pre-clip geometry");
        Frame(clipped: true);
        Frame(shown: false);
        visible = Frame();
        check(LayoutFor(visible, code) is { } restored && !ReferenceEquals(restored, original)
            && LayoutFor(visible, secondCode) is { } secondRestored && !ReferenceEquals(secondRestored, secondOriginal),
            "removing both code views retires their clipped geometry");
        Frame(clipped: true);
        code.Code += "\n// revised";
        visible = Frame();
        check(LayoutFor(visible, code) is { } revised && !ReferenceEquals(revised, original),
            "changed code discards clipped geometry from the previous source");
        code.Code = new('\n', 8000);
        var many = LayoutFor(Frame(height: 200_000), code) ?? throw new InvalidOperationException("A code block with many lines must publish geometry.");
        check(!many.CanRetainClippedGeometry && many.LineCount == 8001 && many.GetLine(8000).Start == 8000 && !many.CanRetainClippedGeometry,
            "the clipped geometry limit counts line ranges before a client reads them");
    }

    internal static void VerifyVisibleWorkingSet(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        var labels = Enumerable.Range(0, 600).Select(i => "Visible text " + i).ToArray();
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiDrawData Frame(bool visible)
        {
            context.NewFrame(new(.016f, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                if (!visible) return;
                foreach (var label in labels)
                {
                    ui.SetCursorScreenPos(new(20, 20));
                    ui.Text(label);
                }
            }));
            return context.GetDrawData();
        }
        using (var warm = Frame(true)) { }
        for (var i = 0; i < 4; i++)
        {
            using var next = Frame(true);
            check(!next.TextureUpdates.Any(update => update.Kind is UiTextureUpdateKind.Create or UiTextureUpdateKind.Destroy),
                "600 ordinary visible text entries survive the cold-cache limit without GPU texture churn, frame " + i);
        }
        using (var hidden = Frame(false)) { }
        using (var trim = Frame(false))
            check(trim.TextureUpdates.Any(update => update.Kind == UiTextureUpdateKind.Destroy),
                "hidden ordinary text becomes eligible for the bounded cold cache after one frame");
    }
    private sealed class Screen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
