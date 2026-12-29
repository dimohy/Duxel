using Duxel.Core;
using Duxel.Dsl.Generator;
using Duxel.Gallery;
using Duxel.Material3;
using Duxel.Scenes;

internal static class GalleryWorkflowTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var locale = GalleryText.Use(GalleryLanguage.English);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var clipboard = new SingleLineInsertionTests.Clipboard("");
        context.SetClipboard(clipboard);
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

        void Frame(UiInputState? input = null, float deltaSeconds = .033f)
        {
            context.NewFrame(new(deltaSeconds, new(1440, 1100), new(1, 1)), input ?? idle, new(0, 0, 1440, 1100), UiTextSettings.Default);
            context.Render(gallery);
            using var data = context.GetDrawData();
        }

        void Settle(int frames = 2)
        {
            for (var i = 0; i < frames; i++)
                Frame();
        }

        UiAccessibilityNode[] Visible() => tree.CaptureSnapshot().Elements.Select(element => element.Node)
            .Where(node => !node.Offscreen && node.Bounds.Width > 0 && node.Bounds.Height > 0).ToArray();
        bool Seen(string label) => Visible().Any(node => node.Name == label);
        UiAccessibilityNode Find(string name, UiAccessibilityRole? role = null)
        {
            var nodes = Visible();
            var hits = nodes.Where(node => node.Name == name && (role is null || node.Role == role)).ToArray();
            if (hits.Length != 1)
                throw new InvalidOperationException($"Expected one visible {name} ({role}), found {hits.Length}. " +
                    string.Join(", ", (hits.Length == 0 ? nodes : hits).Select(node => $"{node.Role}:{node.Name}")));
            return hits[0];
        }

        void Click(string label, UiAccessibilityRole? role = null)
        {
            var bounds = Find(label, role).Bounds;
            var point = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Frame(idle with { MousePosition = point, LeftMouseReleased = true });
            Settle();
        }

        void Type(string text) => Frame(idle with { CharEvents = text.Select(character => new UiCharEvent(character)).ToArray() });
        void Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Frame(idle with { KeyEvents = [new(key, true, modifiers)] });
            Frame(idle with { KeyEvents = [new(key, false, modifiers)] });
        }
        void Navigate(UiKey key, KeyModifiers modifiers = KeyModifiers.None, bool repeat = false)
        {
            // Mouse app commands arrive as down and up in the same ordered input step.
            Frame(idle with { Modifiers = modifiers, KeyEvents = [
                new(key, true, modifiers) { IsRepeat = repeat }, new(key, false, modifiers)] });
            Settle();
        }
        void CtrlSpace(bool translatedSpace = false, KeyModifiers modifiers = KeyModifiers.Ctrl)
        {
            var ctrl = idle with { Modifiers = modifiers };
            var steps = new List<UiInputState> { ctrl with { KeyEvents = [new(UiKey.Space, true, modifiers)] } };
            if (translatedSpace) steps.Add(ctrl with { CharEvents = [new(' ')] });
            steps.Add(ctrl with { KeyEvents = [new(UiKey.Space, false, modifiers)] });
            context.NewInputBatch(new(.033f, new(1440, 1100), new(1, 1)), steps.ToArray(), new(0, 0, 1440, 1100), UiTextSettings.Default);
            context.Render(gallery);
            using var data = context.GetDrawData();
        }
        float RowY(string task) => Find(task, UiAccessibilityRole.GridCell).Bounds.Y;
        bool IsTaskSelected(string task)
        {
            var cell = Find(task, UiAccessibilityRole.GridCell);
            return Visible().Single(node => node.Id == cell.ParentId).Selected == true;
        }

        using (var formatted = Dux.MarkdownLabel("**Draft** · *edit* ~~old~~ `save` [help](https://example.org)"))
        {
            check(formatted.Text == "Draft · edit old save help" && formatted.Runs[0].Weight == UiInlineTextWeight.Bold,
                "a Markdown label drops markers and exposes one readable value");
        }
        using (var rich = Dux.InlineText([new("PASS", UiInlineTextWeight.Bold) { Color = new(47, 143, 133) },
                   .. UiInlineTextRun.Code(" string title"), .. UiInlineTextRun.Markdown(" **확인**")]))
            check(rich.Text == "PASS string title 확인" && rich.Runs[0].Color == new UiColor(47, 143, 133),
                "colored runs mix with C# syntax and Korean Markdown without additional whitespace");
        var known = gallery.PageTitles.ToArray();
        var missing = known.Where(page => (gallery.NavigationKindForPage(page) == GalleryDestinationKind.Fluent ||
            page.StartsWith("Material 3 / ", StringComparison.Ordinal) || page.StartsWith(GlassGallery.Prefix, StringComparison.Ordinal) ||
            page.StartsWith(DeskGallery.Prefix, StringComparison.Ordinal)) &&
            gallery.ApisForPage(page).Length == 0).ToArray();
        var broken = known.SelectMany(gallery.ApisForPage).Where(k => GalleryApiIndex.Find(k) is null).ToArray();
        check(missing.Length == 0 && broken.Length == 0,
            $"All Fluent, Material, Liquid Glass and macOS routes map to public APIs ({known.Count(p => gallery.ApisForPage(p).Length > 0)} reference pages). Missing: " +
            string.Join(", ", missing) + ". Unresolved: " + string.Join(", ", broken));
        var sceneApis = new[] { "Moonlake", "Sprite throughput", "Layers and caching", "Camera and picking",
            "GPU particle simulation", "Motion and easing", BezierPage.PageTitle, WindpostPage.PageTitle, LightGridPage.PageTitle,
            MaterialLabPage.PageTitle, PortableTexturePage.PageTitle, FontAtlasPage.PageTitle, "렌더링" }
            .SelectMany(gallery.ApisForPage).Distinct().ToArray();
        check(sceneApis.Length >= 16 && sceneApis.All(api => GalleryApiCalls.For(api) is { } code &&
            code.StartsWith("static void DrawExample(") && code.Contains(api.Split('.').Last()) && !code.Contains("Gallery")),
            "Every rendering API has a compiler-checked call without Gallery dependencies");
        var inputApi = GalleryApiIndex.Find("Fluent.Input")!;
        check(inputApi.Signatures.Length >= 2 && inputApi.Signatures.Any(s => s.Contains("float width = 0")) &&
            inputApi.Parameters.Any(p => p is { Name: "value", Role: ApiRole.Binding }) &&
            GalleryApiIndex.Find("Material.Button")!.Parameters.Any(p => p is { Name: "onClick", Role: ApiRole.Callback }) &&
            GalleryApiIndex.Members("UiPopoverOptions").Any(p => p.Name == "Viewport" && p.Choices!.Contains("WorkArea")) &&
            !GalleryApiIndex.Members("UiTeachingPopoverOptions").Any(p => p.Name.Contains('<')),
            "API reference reflects overloads, defaults, bindings, callbacks and public enum choices");

        gallery.SelectedPage = "Button";
        Settle();
        Click("API reference", UiAccessibilityRole.Button);
        check(Seen("Back to example") && Seen("Fluent.Button") && Seen("State and callbacks"),
            "Button opens an API page with a working call and callback guidance");
        Click("Copy example", UiAccessibilityRole.Button);
        check(clipboard.GetText().Contains("using Duxel.Core;") && clipboard.GetText().Contains("Fluent.Button(") &&
              !clipboard.GetText().Contains("GalleryText."), "Copy the callable Button example without Gallery localization dependencies");
        Click("Find a parameter or property", UiAccessibilityRole.SearchBox);
        Type("activated");
        Settle();
        check(Seen("State and callbacks") && !Seen("Parameters and defaults"), "Reference property search filters members");
        Click("Back to example", UiAccessibilityRole.Button);
        check(gallery.SelectedPage == "Button" && Seen("API reference"), "Reference returns to its original example");
        Navigate(UiKey.BrowserForward);
        check(Seen("Back to example") && Seen("State and callbacks") && !Seen("Parameters and defaults") &&
            Find("Find a parameter or property", UiAccessibilityRole.SearchBox).Value == "activated",
            "Mouse Forward restores the API page with the selected filter after the on-screen Back button");
        Navigate(UiKey.BrowserBack, repeat: true);
        Navigate(UiKey.BrowserBack, KeyModifiers.Ctrl);
        check(Seen("Back to example"), "Repeated and modified side-button presses do not leave a detail view");
        Navigate(UiKey.BrowserBack);
        check(Seen("API reference") && !Seen("Back to example"), "Mouse Back returns to the original example");
        Click("Edit YAML", UiAccessibilityRole.Button);
        check(Seen("Duxel YAML editor") && Seen("Quick note"), "Button links to an editable YAML example");
        Click("Duxel YAML editor", UiAccessibilityRole.Edit);
        Key(UiKey.End, KeyModifiers.Ctrl);
        Type("\n# keep this draft");
        Navigate(UiKey.BrowserBack);
        check(!Seen("Duxel YAML editor") && Seen("Edit YAML"), "Mouse Back leaves the inline editor");
        gallery.SelectedPage = "Input";
        Settle();
        Navigate(UiKey.BrowserForward);
        check(!Seen("Back to example") && !Seen("Duxel YAML editor"), "Forward never opens a different page's detail");
        gallery.SelectedPage = "Button";
        Settle();
        Navigate(UiKey.BrowserForward);
        check(Find("Duxel YAML editor", UiAccessibilityRole.Edit).Value?.Contains("# keep this draft") == true &&
              Seen("Quick note"), "Mouse Forward reopens the most recent YAML draft instead of a stale reference");
        Navigate(UiKey.LeftArrow, KeyModifiers.Alt);
        check(!Seen("Back to example") && Seen("Edit YAML"), "Alt+Left shares the example history");
        Navigate(UiKey.RightArrow, KeyModifiers.Alt);
        check(Seen("Back to example") && Seen("Duxel YAML editor"), "Alt+Right reopens the edited lesson");
        Click("Back to example", UiAccessibilityRole.Button);
        gallery.SelectedPage = GalleryYamlPage.PageTitle;
        Settle();
        var editor = gallery.YamlPage.Editor;
        foreach (var lesson in GalleryYamlLesson.All)
        {
            editor.Select(lesson.File);
            Settle();
            check(editor.Preview.Screen?.Name == lesson.File && editor.Preview.Error is null,
                $"Live YAML renders {lesson.File}: {editor.Preview.Error}");
        }
        editor.Select("GalleryWidgetSwitch");
        Settle();
        var fullEditor = Find("Duxel YAML editor", UiAccessibilityRole.Edit);
        Click("Generated C#", UiAccessibilityRole.Switch);
        Settle();
        var code = Find(GalleryText.CodeViewLabels().AccessibleName, UiAccessibilityRole.Edit);
        var reducedEditor = Find("Duxel YAML editor", UiAccessibilityRole.Edit);
        check(code.ReadOnly && code.Value?.Contains("GalleryWidgetSwitch") == true &&
            code.Bounds.Y < 1100 - 180 && reducedEditor.Id == fullEditor.Id &&
            reducedEditor.Bounds.Height >= 240 && reducedEditor.Bounds.Height < fullEditor.Bounds.Height,
            $"Turning on generated C# shows the code below the same editor without scrolling (code starts at {code.Bounds.Y})");
        Click("Generated C#", UiAccessibilityRole.Switch);
        Settle();
        check(Find("Duxel YAML editor", UiAccessibilityRole.Edit).Bounds == fullEditor.Bounds &&
            !Seen(GalleryText.CodeViewLabels().AccessibleName), "Hiding generated C# restores the editor");
        editor.Select("GalleryMenu");
        Settle();
        Click("Open menu", UiAccessibilityRole.Switch);
        check(editor.Preview.Value<bool>("Open") && Find("Duxel", UiAccessibilityRole.MenuItem).Focused && !context.State.NavCursorVisible,
            "Clicking the separate YAML switch opens the menu with logical focus and no keyboard outline");
        Key(UiKey.DownArrow);
        check(Find("Fluent", UiAccessibilityRole.MenuItem).Focused && context.State.NavCursorVisible,
            "Arrow navigation in the YAML menu shows the keyboard outline");
        var material = Find("Material", UiAccessibilityRole.MenuItem).Bounds;
        Frame(idle with { MousePosition = new(material.X + material.Width / 2, material.Y + material.Height / 2) });
        check(Find("Material", UiAccessibilityRole.MenuItem).Focused && !context.State.NavCursorVisible,
            "Hovering a YAML menu item hides the keyboard outline");
        Key(UiKey.Escape);
        check(!editor.Preview.Value<bool>("Open") && editor.Preview.Value<string>("Selection") == "Duxel",
            "Escape dismisses the YAML menu without changing its bound selection");
        Key(UiKey.Space);
        check(editor.Preview.Value<bool>("Open") && Find("Duxel", UiAccessibilityRole.MenuItem).Focused && context.State.NavCursorVisible,
            "Space on the restored switch reopens the YAML menu with a keyboard outline");
        Click("Fluent", UiAccessibilityRole.MenuItem);
        check(!editor.Preview.Value<bool>("Open") && editor.Preview.Value<string>("Selection") == "Fluent",
            "Clicking a YAML menu item updates the selection and closes the menu");
        editor.Select("GalleryNote");
        Settle();
        var initial = editor.Source;
        check(!initial.Contains("using:") && !initial.Contains("Widget.") && !initial.Contains("Dux.") &&
              initial.Contains("Column:") && initial.Contains("TextField:") && initial.Contains("Button:"),
            "The first runnable YAML example has no imports or factory prefixes");
        var change = initial.Replace("Quick note", "Release summary", StringComparison.Ordinal);
        Click("Duxel YAML editor", UiAccessibilityRole.Edit);
        Frame(idle with { KeyEvents = [new(UiKey.A, true, KeyModifiers.Ctrl)] });
        Frame(idle with { KeyEvents = [new(UiKey.A, false, KeyModifiers.Ctrl)] });
        clipboard.SetText(change);
        Frame(idle with { KeyEvents = [new(UiKey.V, true, KeyModifiers.Ctrl)] });
        Frame(idle with { KeyEvents = [new(UiKey.V, false, KeyModifiers.Ctrl)] });
        Settle();
        check(editor.Source == change, "Pasting a multi-line .duxel into the actual editor updates its binding");
        clipboard.SetText("");
        Click("Copy YAML", UiAccessibilityRole.Button);
        check(clipboard.GetText() == change, "Copy YAML returns the edited source");
        check(Seen("Release summary") && !Seen("Quick note"), "Editing YAML replaces the live title");
        var revision = editor.Preview.Revision;
        var invalid = change.Replace("onClick: Save", "onClick: Save, typo: 1", StringComparison.Ordinal);
        int invalidLine = Array.FindIndex(invalid.Split('\n'), line => line.Contains("typo:", StringComparison.Ordinal)) + 1;
        check(invalidLine > 0, "The malformed YAML fixture adds an unknown button property");
        editor.Edit(invalid);
        Settle();
        check(editor.Preview.Error?.Contains($"Line {invalidLine},") == true && editor.Preview.Revision == revision &&
              Seen("Release summary"), "Invalid property reports its line and retains the previous surface: " + editor.Preview.Error);
        editor.Edit("");
        Settle();
        check(editor.Preview.Error is not null && Seen("Release summary"), "An empty edit preserves the preview");
        editor.Edit(change.Replace("Release summary", "Repaired", StringComparison.Ordinal));
        Settle();
        check(Seen("Repaired") && editor.Preview.Error is null, "Preview recovers as soon as the YAML is valid");
        Click("Note", UiAccessibilityRole.Edit);
        Type("!");
        Settle();
        check(editor.Preview.Value<string>("Note").Contains('!') && Seen(editor.Preview.Value<string>("Note")),
            "Live YAML writes through bind and updates read");
        Click("Save", UiAccessibilityRole.Button);
        check(Visible().Any(n => n.Name.Contains("Callback Save")), "The playground reports actions without invoking application code");
        Click("Reset example", UiAccessibilityRole.Button);
        check(editor.Source == initial && Seen("Quick note") && editor.Preview.Value<string>("Note") == "Duxel",
            "Reset restores both the original file and the starting model");
        editor.Edit(initial + "\n    - Input: { ");
        Settle();
        check(editor.Preview.Error?.Contains("Finish the open collection with }.") == true && Seen("Quick note"),
            "An incomplete mapping indicates the closing delimiter without replacing the preview. " + editor.Preview.Error);
        foreach (var draft in new[] { "\n    - Input: {\nlabel: Name }", "\n    - Input: {\nl" })
        {
            var unindented = initial.TrimEnd() + draft;
            editor.Edit(unindented);
            Settle();
            var line = unindented.Split('\n').Length;
            check(editor.Preview.Error == $"Line {line}, column 1 · Check the value and its indentation." && Seen("Quick note"),
                "Unindented text in an open mapping reports its line without replacing the preview. " + editor.Preview.Error);
        }
        editor.Edit(initial + "\n    - Input: { ");
        Settle();
        editor.Select("GallerySettings");
        Settle();
        editor.Select("GalleryNote");
        Settle();
        check(editor.Preview.Error is not null && editor.Preview.Screen is null &&
            editor.Source.EndsWith("Input: { "), "An invalid draft never displays a different lesson as its preview");
        editor.Reset();
        Settle();
        editor.Select("StatusCard");
        Settle();
        editor.Edit("schema: 1\ncomponent: StatusCard\nview: {");
        Settle();
        editor.Select("GalleryYamlComponents");
        Settle();
        check(editor.Preview.Error?.StartsWith("StatusCard.duxel") == true && editor.Preview.Screen is null,
            "A component error names the draft that needs fixing");
        editor.Select("StatusCard");
        Settle();
        editor.Reset();
        Settle();
        editor.Select("GalleryYamlComponents");
        Settle();
        check(editor.Preview.Error is null, "The parent preview recovers with its repaired child");
        editor.Select("GalleryNote");
        Settle();
        TestYamlSuggestions(check);
        TestCSharpCalls(check);
        const string yamlHead = "schema: 1\nscreen: Live\nusing: [Dux, Fluent]\nview:\n  Column:\n    - ";
        void EditAtEnd(string source)
        {
            editor.Edit(source);
            Settle();
            Click("Duxel YAML editor", UiAccessibilityRole.Edit);
            Key(UiKey.End, KeyModifiers.Ctrl);
        }
        EditAtEnd(yamlHead);
        Type("But");
        Settle();
        check(editor.CodeEditor!.SuggestionsOpen && Seen("Button") && editor.Source == yamlHead + "But",
            "Typing a widget prefix opens a suggestion menu at the caret");
        Key(UiKey.Enter);
        Settle();
        check(!editor.CodeEditor.SuggestionsOpen && editor.Source == yamlHead + "Button: { label: \"Save\", onClick: Save }"
            && editor.Preview.Error is null && Seen("Save"), "Enter inserts a callable button and immediately renders the new preview");
        Key(UiKey.Z, KeyModifiers.Ctrl);
        check(editor.Source == yamlHead + "But", "Undo reverses the entire suggestion in one operation");
        Key(UiKey.Space, KeyModifiers.Ctrl);
        check(editor.CodeEditor.SuggestionsOpen, "Ctrl+Space reopens suggestions at the current prefix");
        Key(UiKey.Escape);
        check(!editor.CodeEditor.SuggestionsOpen && editor.Source == yamlHead + "But", "Escape dismisses without changing the source");
        CtrlSpace();
        check(editor.CodeEditor.SuggestionsOpen && editor.Source == yamlHead + "But",
            "Ordered Ctrl+Space remains open through key release");
        Key(UiKey.Escape);
        CtrlSpace(translatedSpace: true);
        check(editor.CodeEditor.SuggestionsOpen && editor.Source == yamlHead + "But",
            $"Translated Ctrl+Space opens suggestions without inserting a space ({editor.Source.Length}, {editor.CodeEditor.SuggestionsOpen})");
        Key(UiKey.Escape);
        Type("t");
        Key(UiKey.Tab);
        check(!editor.CodeEditor.SuggestionsOpen && editor.Source.Contains("Button: { label:", StringComparison.Ordinal),
            "Tab inserts the focused widget without transferring focus");
        EditAtEnd(yamlHead + "Button:");
        CtrlSpace();
        check(Seen("label"), "Ctrl+Space accepts a widget colon with no trailing space");
        Key(UiKey.Enter);
        Type("Run now");
        Settle();
        check(editor.Source == yamlHead + "Button: { label: \"Run now\" }" && editor.Preview.Error?.Contains("onClick") == true,
            "Completion puts the caret inside the quotes and reports the remaining required callback");
        Key(UiKey.RightArrow);
        Type(", on");
        CtrlSpace();
        Key(UiKey.Enter);
        Settle();
        check(editor.Source == yamlHead + "Button: { label: \"Run now\", onClick: Save }" &&
            editor.Preview.Error is null && Seen("Run now"), "Completing the callback updates the live button");
        EditAtEnd(yamlHead + "Button: { ");
        Key(UiKey.Space, KeyModifiers.Ctrl);
        Settle();
        check(editor.CodeEditor.SuggestionsOpen && Seen("label") && Seen("onClick"), "An unfinished inline button shows both supported attributes");
        Key(UiKey.DownArrow);
        Key(UiKey.Enter);
        check(editor.Source == yamlHead + "Button: { onClick: Save", "Down then Enter inserts the second attribute without a stray newline");
        Type(", la");
        Settle();
        check(editor.CodeEditor.SuggestionsOpen && Seen("label") && !Seen("onClick"), "The completion menu removes assigned keys while typing");
        Click("label");
        Type("Publish");
        Key(UiKey.End);
        Type(" }");
        Settle();
        check(editor.Source == yamlHead + "Button: { onClick: Save, label: \"Publish\" }" &&
            editor.Preview.Error is null && Seen("Publish"), "Clicking a property returns the caret to its quotes and updates the preview");
        Key(UiKey.Enter);
        check(editor.Source.EndsWith("\n    ", StringComparison.Ordinal), "Enter preserves the indentation of the current YAML line");
        Click("Reset example", UiAccessibilityRole.Button);
        gallery.SelectedPage = "CodeEditor";
        Settle();
        Click("C#", UiAccessibilityRole.Edit);
        Key(UiKey.End, KeyModifiers.Ctrl);
        var original = Find("C#", UiAccessibilityRole.Edit).Value;
        check(original?.Contains("return Widget.Button(") == true, "CodeEditor starts with a theme-neutral button");
        CtrlSpace();
        Settle();
        check(Seen("Fluent") && Find("C#", UiAccessibilityRole.Edit).Value == original,
            "C# editor opens Ctrl+Space at the end of the example with no existing prefix");
        Key(UiKey.Escape);
        Key(UiKey.A, KeyModifiers.Ctrl);
        Key(UiKey.Backspace);
        CtrlSpace();
        check(Seen("Widget") && Seen("Fluent") && Seen("UiWidget"), "C# editor also completes on an empty line");
        Key(UiKey.Enter);
        check(Find("C#", UiAccessibilityRole.Edit).Value == "Widget", "The first suggestion is the common widget API");
        Key(UiKey.A, KeyModifiers.Ctrl);
        Type("Fluent.Body1");
        Key(UiKey.Escape);
        Key(UiKey.LeftArrow);
        CtrlSpace();
        check(Seen("Body1"), "Ctrl+Space handles digits after the caret in an existing member name");
        Key(UiKey.Tab);
        check(Find("C#", UiAccessibilityRole.Edit).Value == "Fluent.Body1",
            "Inserting a member replaces the complete identifier including the suffix");
        foreach (var method in new[] { "Widget.Button", "Glass.Button", "Fluent.TeachingPopover", "Material.FilledTonalIconButton", "Dux.MarkdownLabel" })
        {
            Key(UiKey.A, KeyModifiers.Ctrl);
            Type(method[..^2]);
            Key(UiKey.Escape);
            CtrlSpace();
            var name = method[(method.IndexOf('.') + 1)..];
            check(Seen(name), "Ctrl+Space uses the generated method catalog for " + method);
            Key(UiKey.Enter);
            check(Find("C#", UiAccessibilityRole.Edit).Value == method, "Accept the full identifier for " + method);
        }
        UiAccessibilityNode? Hint() => Visible().Where(n => n.Role == UiAccessibilityRole.Tooltip)
            .Select(n => (UiAccessibilityNode?)n).SingleOrDefault();
        void Call(string text)
        {
            Key(UiKey.A, KeyModifiers.Ctrl);
            Type(text);
            Settle();
        }
        Call("Widget.Button(");
        check(Hint() is { Hint: "string label" } widget && widget.Name.Contains("Widget.Button("),
            "Widget.Button( shows help for the common button");
        Call("Fluent.Button(");
        check(Hint() is { Hint: "string label" } hint && hint.Name.Contains("Fluent.Button(")
            && hint.Name.Contains("meaningful name"), "Fluent.Button( opens parameter help at label: " + Hint()?.Name);
        Type("\"One, two\", ");
        check(Hint()?.Hint?.Contains("activated") == true, "A comma outside the quoted label advances to the callback: " + Hint()?.Hint);
        Key(UiKey.Escape);
        check(Hint() is null, "Escape hides parameter help without moving the caret");
        CtrlSpace(true, KeyModifiers.Ctrl | KeyModifiers.Shift);
        check(Hint()?.Hint?.Contains("activated") == true && Find("C#", UiAccessibilityRole.Edit).Value == "Fluent.Button(\"One, two\", ",
            "Ctrl+Shift+Space restores the signature without inserting a translated space");
        CtrlSpace();
        check(Seen("activated:") && !Seen("label:"), "Ctrl+Space offers only unassigned parameter names");
        Key(UiKey.Tab);
        check(Find("C#", UiAccessibilityRole.Edit).Value == "Fluent.Button(\"One, two\", activated: ",
            "Tab inserts a named argument and a separator");
        Type("() => Save())");
        check(Hint() is null, "Closing the outer call hides the parameter hint");
        Key(UiKey.LeftArrow);
        check(Hint()?.Hint?.Contains("activated") == true, "Moving into a call restores its active parameter");
        Call("Fluent.Button(activated: ");
        check(Hint()?.Hint?.Contains("activated") == true, "A named argument selects the corresponding parameter out of order");
        Call("Fluent.Button(Dux.MarkdownLabel(");
        check(Hint()?.Hint == "string markdown", "An inner call supplies its own parameter help");
        Type("\"ok\").Text, ");
        check(Hint()?.Hint?.Contains("activated") == true, "Finishing an inner call restores the outer parameter");
        Call("Material.Button(");
        var firstOverload = Hint()?.Name;
        Key(UiKey.DownArrow, KeyModifiers.Alt);
        check(firstOverload?.Contains("1/") == true && Hint()?.Name.Contains("2/") == true && Hint()?.Name != firstOverload,
            "Alt+Down cycles through actual Material.Button overloads");
        Key(UiKey.UpArrow, KeyModifiers.Alt);
        check(Hint()?.Name == firstOverload, "Alt+Up returns to the first overload");
        gallery.SelectedPage = "개요";
        Settle();
        if (!Seen("Project board · Fluent 2"))
            Click("Combined examples", UiAccessibilityRole.Button);
        check(Seen("Project board · Fluent 2") && Seen("Document library · Material 3") &&
              Seen("Support inbox · Fluent 2") && Seen("Order desk · Material 3") && Seen("Moonlake") &&
              !Seen("Moonlake · combined") && !Seen("Selection lists"),
            "combined menu names the workflows and identifies both widget systems");
        Click("Project board · Fluent 2");
        check(gallery.SelectedPage == ProjectBoardPage.PageTitle && Seen("2 of 7 tasks complete") &&
              Seen("Draft the release notes") && Seen("Prepare the demo data"),
            "board shows the release progress and populated table");
        var firstTask = Find("Draft the release notes", UiAccessibilityRole.GridCell);
        var cells = Visible().Where(node => node.ParentId == firstTask.ParentId &&
            node.Role == UiAccessibilityRole.GridCell && node.Name != "Select row").OrderBy(node => node.Bounds.X).ToArray();
        var headers = new[] { "Task name", "Owner", "Priority", "Status" }.Select(text => Find(text, UiAccessibilityRole.Button)).ToArray();
        check(cells.Length == headers.Length && cells.Zip(headers).All(pair =>
                MathF.Abs(pair.First.Bounds.X - pair.Second.Bounds.X) < .5f &&
                MathF.Abs(pair.First.Bounds.Width - pair.Second.Bounds.Width) < .5f),
            "all four task column headings align with their data cells");

        Click("Verify the Linux build", UiAccessibilityRole.GridCell);
        Click("Task name", UiAccessibilityRole.Button);
        var ascending = RowY("Capture the gallery preview") < RowY("Verify the Linux build");
        check(IsTaskSelected("Verify the Linux build") && ascending, "name sorting reorders the grid and retains selection");
        Click("Task name, ascending", UiAccessibilityRole.Button);
        check(RowY("Capture the gallery preview") > RowY("Verify the Linux build") && IsTaskSelected("Verify the Linux build"),
            "clicking the same header reverses the visible ordering without losing selection");
        Click("Edit selected task", UiAccessibilityRole.Button);
        Settle(14);
        check(Find("Task name", UiAccessibilityRole.Edit).Value == "Verify the Linux build" &&
              Find("Notes", UiAccessibilityRole.Edit).Value == "Run the sample from a clean package cache.",
            "the details drawer loads the selected task and notes after sorting");
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(14);
        Click("Board view");
        check(Seen("Start task · Verify the Linux build") && Seen("Reopen task · Prepare the demo data") && !Seen("Release tasks"),
            "The same checklist can be arranged by status without duplicating the grid");
        Click("Start task · Verify the Linux build");
        check(Seen("Mark complete · Verify the Linux build") && !Seen("Start task · Verify the Linux build"),
            "Starting a card moves the matching stable task into the active column");
        Click("Mark complete · Verify the Linux build");
        check(Seen("3 of 7 tasks complete") && Seen("Reopen task · Verify the Linux build"), "Finishing a card updates progress");
        Click("Undo change", UiAccessibilityRole.Button);
        check(Seen("2 of 7 tasks complete") && Seen("Mark complete · Verify the Linux build"), "Undo returns the card to its previous column");
        Click("Undo change", UiAccessibilityRole.Button);
        Click("Edit Verify the Linux build", UiAccessibilityRole.Button);
        Settle(14);
        check(Find("Notes", UiAccessibilityRole.Edit).Value == "Run the sample from a clean package cache.",
            "The card opens the same detail record as the table");
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(14);
        Click("Board view");
        check(IsTaskSelected("Verify the Linux build") && RowY("Capture the gallery preview") > RowY("Verify the Linux build"),
            "The table preserves selection and order after card edits and undo");
        Click("Open tasks", UiAccessibilityRole.Tab);
        check(!Seen("Prepare the demo data") && Seen("Verify the Linux build"), "open tasks excludes completed work");
        Click("Find a task", UiAccessibilityRole.SearchBox);
        Type("Linux");
        check(Seen("Verify the Linux build") && !Seen("Draft the release notes") && IsTaskSelected("Verify the Linux build"),
            "search narrows the status filter and keeps the selected task");
        Click("Complete selected task", UiAccessibilityRole.Button);
        check(!Seen("Verify the Linux build") && Seen("No tasks match these filters.") && Seen("3 of 7 tasks complete"),
            "completing a task updates the dashboard and removes it from the open filter");
        Click("Add task", UiAccessibilityRole.Button);
        Settle(14);
        Click("Save task", UiAccessibilityRole.Button);
        check(Seen("Enter a task name before saving.") && !Seen("Record the demo"), "blank task names keep the drawer open and display a validation message");
        Click("Task name", UiAccessibilityRole.Edit);
        Type("Record the demo");
        Click("Notes", UiAccessibilityRole.Edit);
        Type("Use the Linux build.");
        Click("Save task", UiAccessibilityRole.Button);
        Settle(14);
        check(Seen("Record the demo") && Seen("3 of 8 tasks complete"), "saving a new task reveals it even when the previous filter would hide it");
        Click("Record the demo", UiAccessibilityRole.GridCell);
        Click("Edit selected task", UiAccessibilityRole.Button);
        Settle(14);
        check(Find("Notes", UiAccessibilityRole.Edit).Value == "Use the Linux build.", "reopening a newly added task restores the saved notes");
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(14);
        Click("Undo change", UiAccessibilityRole.Button);
        check(!Seen("Record the demo") && Seen("3 of 7 tasks complete"), "Undo removes a newly created task without changing previous items");
        check(gallery.FullImplementationForPage(ProjectBoardPage.PageTitle).Contains("private void SaveTask()", StringComparison.Ordinal),
            "board source includes its actual data and editor behavior");

        Click("Document library · Material 3");
        check(gallery.SelectedPage == DocumentLibraryPage.PageTitle && Seen("Alpine lake weekend") &&
              Seen("2 of 4 trip documents available offline") && Seen("Walking route") && Seen("Expense tracker"),
            "library opens its trip overview and the newest documents");
        Click("Sort documents", UiAccessibilityRole.ComboBox);
        Click("Name A to Z");
        check(Seen("City guide") && Find("City guide", UiAccessibilityRole.Button).Bounds.Y <
              Find("Expense tracker", UiAccessibilityRole.Button).Bounds.Y, "library changes the visible list to name order");
        Click("Trip pack", UiAccessibilityRole.Tab);
        check(!Seen("City guide") && !Seen("Expense tracker") && Seen("Packing checklist"),
            "trip pack shows the selected documents while keeping the chosen sort");
        Click("Prepare trip pack");
        check(Seen("4 of 4 trip documents available offline") && Seen("Undo"), "bulk action makes every packed document available offline");
        Click("Undo", UiAccessibilityRole.Button);
        check(Seen("2 of 4 trip documents available offline"), "bulk undo restores the previous readiness");
        Click("Find a document", UiAccessibilityRole.Edit);
        Type("route");
        check(Seen("Walking route") && !Seen("Packing checklist"), "library search filters the active collection");
        Click("Available offline", UiAccessibilityRole.Checkbox);
        Click("Walking route", UiAccessibilityRole.Button);
        Settle(22);
        Click("Keep available offline", UiAccessibilityRole.Switch);
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(22);
        check(Seen("Walking route"), "cancelling the detail sheet keeps the saved offline setting");
        Click("Walking route", UiAccessibilityRole.Button);
        Settle(22);
        check(Find("Keep available offline", UiAccessibilityRole.Switch).Checked == true &&
              Find("Include in trip pack", UiAccessibilityRole.Switch).Checked == true,
            "opening details again restores the saved offline and trip pack settings");
        Click("Keep available offline", UiAccessibilityRole.Switch);
        Click("Save", UiAccessibilityRole.Button);
        Settle(22);
        check(!Seen("Walking route") && Seen("No documents match these filters.") && Seen("Undo"),
            "saving updates the filtered list and offers undo");
        Click("Undo", UiAccessibilityRole.Button);
        check(Seen("Walking route") && Seen("2 of 4 trip documents available offline"),
            "undo restores the document to its previous offline group");
        Click("Clear filters", UiAccessibilityRole.Button);
        check(Seen("Packing checklist") && !Seen("City guide"), "clearing search and filters keeps the trip pack tab selected");
        check(Seen("To download · 411 KB") && Seen("0 of 4 reviewed"), "trip summary counts only packed documents and missing bytes");
        Click("Review next", UiAccessibilityRole.Button);
        Settle(22);
        check(Seen("Lake loop · 8 km. Meet at the north gate at 09:00."), "review opens the first pending document");
        Click("Reviewed", UiAccessibilityRole.Switch);
        Click("Notes", UiAccessibilityRole.Edit);
        Type("raincheck");
        Click("Save", UiAccessibilityRole.Button);
        Settle(22);
        Click("Find a document", UiAccessibilityRole.Edit);
        Type("raincheck");
        check(Seen("Walking route") && !Seen("Packing checklist") && Seen("1 of 4 reviewed"), "saved notes are searchable");
        Click("Copy trip summary");
        var summary = clipboard.GetText();
        check(summary.Contains("[x] Walking route") && summary.Contains("raincheck") && summary.Contains("[ ] Train tickets") &&
              !summary.Contains("City guide"), "trip summary includes saved notes and the whole trip, independent of filters");
        Click("Review next");
        Settle(22);
        check(Seen("Outbound 07:15 · Coach 4, seats 12–15. Return 18:20."), "review advances to the next pending item");
        Click("Cancel", UiAccessibilityRole.Button);
        Settle(22);
        check(gallery.FullImplementationForPage(DocumentLibraryPage.PageTitle).Contains("private void PrepareTripPack()", StringComparison.Ordinal),
            "library source includes the actual trip pack operation");

        Click("Support inbox · Fluent 2");
        check(Seen("Assign to me") && Seen("Urgent") && Seen("Open ticket 1048"), "inbox opens on the newest unassigned request");
        Click("Assign to me");
        Click("Add reply");
        check(Seen("Write a reply first."), "empty replies are rejected");
        Click("Resolve ticket");
        check(Seen("Add a reply before resolving this ticket."), "unanswered tickets cannot be marked resolved");
        Click("Draft reply", UiAccessibilityRole.Edit);
        Type("Check the Downloads folder.");
        Click("Open ticket 1047", UiAccessibilityRole.Card);
        check(Find("Draft reply", UiAccessibilityRole.Edit).Value == string.Empty, "each request keeps an independent draft");
        Click("Open ticket 1048", UiAccessibilityRole.Card);
        check(Find("Draft reply", UiAccessibilityRole.Edit).Value == "Check the Downloads folder.", "switching tickets preserves drafts");
        Click("Resolve ticket");
        check(Seen("Add or discard your draft first."), "a draft cannot disappear on resolve");
        Click("Add reply");
        Click("Copy conversation");
        check(clipboard.GetText().Contains("#1048 Missing export") && clipboard.GetText().Contains("My reply · Check the Downloads folder."),
            "the copied conversation includes the question and reply");
        Click("Resolve ticket");
        check(Seen("Reopen ticket") && !Seen("Draft reply"), "resolved conversations are read-only");
        Click("Reopen ticket");
        check(Seen("Draft reply") && Seen("Open ticket 1046") && !Seen("Open ticket 1047"), "reopening returns to My queue");
        Click("Search tickets", UiAccessibilityRole.SearchBox);
        Type("downloads");
        Settle();
        check(Seen("Open ticket 1048") && !Seen("Open ticket 1046"), "search includes replies");
        Type("xxxx");
        Settle();
        check(Seen("No matching tickets"), "an empty inbox search offers recovery");
        Click("Show inbox");
        check(Seen("Open ticket 1047") && Seen("Open ticket 1048"), "show inbox restores the entire active queue");
        check(gallery.FullImplementationForPage(SupportInboxPage.PageTitle).Contains("class GalleryWorkspaceBody"),
            "the inbox source includes its responsive layout");

        Click("Order desk · Material 3");
        Click("Review order");
        check(Seen("Add an item to the order first."), "an empty order cannot be submitted");
        Click("Drinks");
        check(Seen("Add Café latte") && !Seen("Add Berry donut"), "the drinks filter hides baked goods");
        Click("Add Café latte");
        Click("Increase Café latte");
        Click("Bakery");
        Click("Add Berry donut");
        check(Seen("Café latte × 2") && Seen("Berry donut × 1") && Seen("₩12,200"),
            "changing the menu filter keeps the cart and line totals");
        Click("Reusable cups · ₩300 off each drink");
        check(Seen("−₩600") && Seen("₩11,600"), "cup discount counts both drinks and excludes the donut");
        Click("Review order");
        check(Seen("Enter a pickup name."), "review requires a pickup name");
        Click("Pickup name", UiAccessibilityRole.Edit);
        Type("Hana");
        Click("Review order");
        check(Seen("Pickup for Hana") && Seen("Order #1") && !Seen("Increase Café latte"), "review locks a complete order");
        Click("Edit order");
        Click("Decrease Café latte");
        check(Seen("−₩300") && Seen("₩7,400") && Find("Pickup name", UiAccessibilityRole.Edit).Value == "Hana",
            "editing a review keeps the pickup name and recalculates the discount");
        Click("Review order");
        Click("Confirm order");
        Click("Copy receipt");
        var receipt = clipboard.GetText();
        check(receipt.Contains("Café latte × 1") && receipt.Contains("Total   ₩7,400") && receipt.Contains("Pickup for Hana")
            && Seen("Confirmed orders · 1   Sales · ₩7,400"), "confirm records the total once and copies the itemized receipt");
        Click("Repeat order");
        Click("Remove Berry donut");
        check(!Seen("Berry donut × 1") && Seen("₩4,200"), "repeating an order creates an editable copy");
        Click("Review order");
        Click("Confirm order");
        check(Seen("Order #2") && Seen("Confirmed orders · 2   Sales · ₩11,600") && clipboard.GetText() == receipt,
            "a second sale updates the count and total without altering the first receipt");
        Click("New order");
        check(Seen("₩0") && !Seen("Café latte × 1") && Find("Pickup name", UiAccessibilityRole.Edit).Value == "",
            "new order clears the previous cart, pickup name and discount");
        check(gallery.FullImplementationForPage(OrderDeskPage.PageTitle).Contains("class CafeArtwork"),
            "full order desk source includes the product illustrations");

        Click("Moonlake");
        var sceneHeight = Find("Moonlake preview").Bounds.Height;
        Click("Enlarge scene");
        check(Find("Moonlake preview").Bounds.Height > sceneHeight + 100, "enlarge the scene within the page");
        Click("Restore scene size");
        Click("Watch a perfect run");
        Settle(59);
        Click("Pause animation");
        var score = Visible().Single(n => n.Name.StartsWith("Demonstration · Gates ")).Name;
        check(score.Contains("1/8"), "training crosses the first gate");
        Click("3D regatta");
        Settle(60);
        check(Seen(score), "switching cameras while paused keeps the race at the same gate");
        Click("Start new race");
        check(Seen("Racing · Gates 0/8 · Score 0 · Best –"), "new race returns the boat to the start and ignores training scores");
        for (int i = 0; i < 146; i++) Frame(deltaSeconds: .1f);
        var finish = Visible().Single(n => n.Name.StartsWith("Finish · Gates 8/8")).Name;
        check(Seen("Replay last race") && finish.Contains("Score 3 · Best 3") && finish.Contains("Missed gates 2, 3, 5, 6, 7"),
            "finish reports the actual missed gates and makes the last race available");
        Click("Replay last race");
        Click("2D regatta");
        for (int i = 0; i < 146; i++) Frame(deltaSeconds: .1f);
        check(Seen(finish.Replace("Finish", "Replay")), "replay through the Gallery reproduces the crossing results from another camera");
        var race = new RegattaRace();
        race.Start(RaceMode.Training);
        race.Step(16, 1);
        check(race.Boat.Score == 8 && !race.HasRecording && race.Best is null, "training demonstrates a perfect run without changing personal records");
        race.Start(RaceMode.Player);
        for (var frame = 0; frame < 160; frame++)
            race.Step(.1f, frame < 32 ? 0 : frame < 70 ? .35f : -.55f);
        var gates = Enumerable.Range(0, 8).Select(race.Boat.PassedGate).ToArray();
        var best = race.Best;
        race.Start(RaceMode.Replay);
        for (var frame = 0; frame < 1000; frame++) race.Step(1f / 64, 1);
        check(best is > 0 and < 8 && race.Boat.Score == best && race.Best == best &&
              gates.SequenceEqual(Enumerable.Range(0, 8).Select(race.Boat.PassedGate)),
            "replay preserves the results at each gate at a different frame rate, ignoring live steering");
        check(gallery.FullImplementationForPage("Moonlake").Contains("class MoonlakeScene") &&
              gallery.FullImplementationForPage("Moonlake").Contains("class MoonlakeRegatta"), "full Moonlake source includes both scenes");
    }

    private static void TestCSharpCalls(Action<bool, string> check)
    {
        static UiCSharpCall? At(string text) => new UiCodeCompletionRequest(text, text.Length, false).GetCSharpCall();
        foreach (var value in new[]
        {
            "\"a, b\"", "'\\''", "@\"a(\"\",b)\"", "\"\"\"(,raw)\"\"\"", "/* , ) */ label", "label // ) ,\n",
            "$\"{Join(a, b)}\"", "Pick((a, b), new[]{1, 2})", "new Dictionary<string, List<int>>()",
            "new[] { (1, 2), (3, 4) }", "items[0, 1]", "a < b ? first : last", "(a, b) => a > b"
        })
        {
            var source = "Fluent.Button(" + value + ", ";
            check(At(source) is { Name: "Fluent.Button", ArgumentIndex: 1, ArgumentName: null } call &&
                  call.ArgumentStart == source.Length - 1, "C# argument boundaries ignore nested delimiters in " + value.TrimEnd());
        }
        check(At("// Fluent.Button(") is null && At("\"Fluent.Button(") is null && At("Fluent.Button()") is null,
            "Comments, string contents and completed calls never open parameter help");
        check(At("Dux.Item<T, V>(other: 1, name: ") is { Name: "Dux.Item", ArgumentName: "name", ArgumentIndex: 1 },
            "Generic and named calls resolve method and parameter names");
        var parameters = new UiCodeParameter[][]
        {
            [new("label", "string label")],
            [new("label", "string label"), new("items", "params UiWidget[] items")]
        };
        var active = At("Dux.Item(name, a, b, ")!.Describe(parameters);
        check(active is { Signatures.Count: 1 } && active.Signatures[0].ActiveLength == "params UiWidget[] items".Length,
            "Additional variadic arguments keep the params slot active");
        var named = "Dux.Item(items: value, la";
        var request = new UiCodeCompletionRequest(named, named.Length, false);
        var completion = request.GetCSharpCall()!.CompleteNames(request, parameters);
        check(completion is { Length: 2, Items.Count: 1 } && completion.Items[0].InsertText == "label: ",
            "A prefix completes the remaining named argument without repeating a supplied one");
    }

    private static void TestYamlSuggestions(Action<bool, string> check)
    {
        static string[] Items(string source)
        {
            var position = source.IndexOf('|');
            var result = GalleryYamlCompletions.Get(new(source.Remove(position, 1), position, true));
            return result?.Items.Select(item => item.Label).ToArray() ?? [];
        }
        const string fluent = "schema: 1\nscreen: Demo\nusing: [Dux, Fluent]\nstate:\n  Done: false\nview:\n  Column:\n    - ";
        const string material = "schema: 1\nscreen: Demo\nusing: [Dux, Material]\nview:\n  ";
        static string Insert(string text, string label)
        {
            var caret = text.IndexOf('|');
            var source = text.Remove(caret, 1);
            var result = GalleryYamlCompletions.Get(new(source, caret, true))
                ?? throw new InvalidOperationException("Expected a completion for " + text);
            var completion = result.Items.Single(item => item.Label == label);
            return source.Remove(result.Start, result.Length).Insert(result.Start, completion.InsertText.Insert(
                completion.CaretOffset ?? completion.InsertText.Length, "|"));
        }
        const string common = "schema: 1\nscreen: Demo\nview:\n  ";
        check(Items(common + "Bu|").Contains("Button") && Items(common + "Co|").Contains("Column") &&
            Insert(common + "Co|", "Column").Contains("Column: [ { Text:") &&
            Insert(common + "Bu|", "Button").Contains("Button: { label:") &&
            Items(common + "Column:\n    - Button: { la| }").Contains("label") &&
            Items(common + "Widget.Bu|").Contains("Widget.Button"),
            "With no imports, complete short common names and their properties, and still allow qualification");
        const string menuScroll = common + "ScrollView:\n    ";
        check(Items(menuScroll + "owns|").Contains("ownsWheelInput") &&
            Items(menuScroll + "ownsWheelInput: |").Order().SequenceEqual(["false", "true"]),
            "ScrollView offers wheel ownership as a boolean without an import");
        var menu = GalleryYamlDocument.Compile(DslYaml.Parse(menuScroll +
            "ownsWheelInput: true\n    child: { Text: { text: Menu } }"), new Dictionary<string, DslComponent>());
        var runtime = new GalleryYamlRuntime(menu, _ => { });
        try
        {
            using var view = runtime.Build(null, null);
            check(view is UiScrollView { Options.OwnsWheelInput: true },
                "The Gallery preview applies the same wheel setting as generated code");
        }
        finally { runtime.Release(); }
        const string oneGroup = "schema: 1\nscreen: Demo\nusing: [Glass]\nview:\n  ";
        check(Items(oneGroup + "Co|").Contains("Column") && Items(oneGroup + "Bu|").Contains("Button") &&
            Items(oneGroup + "TextFi|").Contains("TextField") &&
            Items(oneGroup + "Column:\n    - Button: { la| }").Contains("label") &&
            !Items(oneGroup + "Bu|").Contains("Widget.Button") && Items(oneGroup + "Widget.Bu|").Contains("Widget.Button"),
            "A theme import keeps short layout and common names available without shadowing explicit controls");
        check(!Items("using: [Fluent, Widget]\nview:\n  Bu|").Contains("Button") &&
            !Items("using: []\nview:\n  Co|").Contains("Column"),
            "Completion requires a qualified widget for explicit ambiguity or an empty import list");
        const string queue = "using: [Glass]\nstate:\n  Queue: { type: ";
        check(Items("state: { Bands: { type: Shad| } }") is ["ShaderBrush"] &&
            Items("using: []\nstate: { Bands: { type: Shad| } }").Length == 0 &&
            Items("using: []\nstate: { Bands: { type: Dux.Shad| } }") is ["Dux.ShaderBrush"] &&
            Items(queue + "Toa| }") is ["Toaster"] &&
            Items(queue + "Toaster }\nview:\n  Toaster: { toaster: { ref: | } }") is ["Queue"] &&
            Insert(queue + "str|ing? }", "string?") == queue + "'string?'| }",
            "State types and references follow the same short names and strict imports as the compiler");
        check(Insert(fluent + "Button:|", "label") == fluent + "Button: { label: \"|\" }" &&
              Insert(fluent + "Text: { style:Ti| }", "Title2") == fluent + "Text: { style: Title2| }" &&
              Insert("using: [Dux]\nview: |", "MarkdownLabel") == "using: [Dux]\nview: { MarkdownLabel: { markdown: \"**Duxel**\" }| }",
            "Completion adds required separators and braces for inline values");
        check(Items(fluent + "Bu|") is ["Button"] && Items(fluent + "Button: { la|bel: \"Save\" }") is ["label"],
            "The prefix and replacement range honor the active widget group and the rest of the word");
        check(Items(fluent + "Button:\n        label: \"A\"\n        |") is ["onClick"] &&
              Items(fluent + "Text: { style: Ti| }").Contains("Title2"), "Block properties exclude duplicates and text styles offer enum values");
        check(Items(fluent + "$sp|") is ["$spacing"] && Items(fluent + "Switch: { value: { bind: Do| } }") is ["Done"],
            "Layout shorthand and state references follow the current document");
        const string typed = "schema: 1\ncomponent: Entry\nusing: [Dux, Fluent]\n" +
            "inputs: { Title: string, Writable: { type: string, bind: true } }\n" +
            "state: { Done: false, Name: \"true\", Page: 2, Value: { type: float, initial: 1.5 } }\nview:\n  ";
        check(Items(typed + "Input: { value: { bind: | } }") is ["Name", "Writable"] &&
            Items(typed + "Text: { text: { read: | } }") is ["Name", "Title", "Writable"] &&
            Items(typed + "Switch: { value: { bind: | } }") is ["Done"] &&
            Items(typed + "ProgressBar: { value: { read: | } }") is ["Value"] &&
            Items(typed + "PageSwitch: { selected: { ref: | } }") is ["Page"] &&
            Items(typed + "Animate: { active: { | } }") is ["ref"],
            "References filter by compiler type, quoted scalar, component mutability and reference kind");
        check(Insert(typed + "Switch: { va| }", "value") == typed + "Switch: { value: { bind: | } }" &&
            Insert(typed + "PageSwitch: { se| }", "selected") == typed + "PageSwitch: { selected: { ref: | } }",
            "The caret goes inside the binding or state reference offered for a property");
        check(Items(typed.Replace("Dux, Fluent", "Dux, Material") + "Switch: { value: { bind: | } }") is ["Done"],
            "Generated widget signatures use typed state suggestions");
        check(Items(material + "ElevatedB|").Contains("ElevatedButton") &&
              Items(material + "ListItem: { headline: \"A\", supp| }").Contains("supportingText") &&
              !Items(fluent + "ElevatedB|").Contains("ElevatedButton"), "Material suggestions use generated factory metadata and respect imports");
        check(Items(fluent + "Text: { text: \"Bu|\" }").Length == 0 && Items(fluent + "Text: {} # Bu|").Length == 0,
            "Completion ignores strings and comments");
    }

    internal static void ReferenceInput(Action<bool, string> check)
    {
        using var locale = GalleryText.Use(GalleryLanguage.Korean);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        var fonts = GalleryText.ConfigureFonts(new());
        context.SetTypographyFonts(fonts.Typography);
        context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        context.SetDesign(UiCompiledDesign.Windows11Dark);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var width = 1440f;
        var scale = 1.25f;
        void Frame(params UiInputState[] steps)
        {
            context.NewInputBatch(new(.016f, new(width, 900), new(scale, scale)), steps.Length > 0 ? steps : [idle],
                new(0, 0, width, 900), UiTextSettings.Default);
            context.Render(gallery);
            using var data = context.GetDrawData();
        }
        UiAccessibilityNode Node(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Select(e => e.Node).Single(n => !n.Offscreen && n.Name == GalleryText.Get(name) && n.Role == role);
        void Click(string name, UiAccessibilityRole role = UiAccessibilityRole.Button)
        {
            var rect = Node(name, role).Bounds;
            var down = idle with { MousePosition = new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2) };
            Frame(down with { LeftMouseDown = true, LeftMousePressed = true }, down with { LeftMouseReleased = true });
            Frame();
        }
        UiInputState Press(UiKey key, KeyModifiers mods = KeyModifiers.None) => idle with
            { KeyEvents = [new(key, true, mods), new(key, false, mods)] };
        const string search = "Find a parameter or property";
        var clear = new[] { Press(UiKey.A, KeyModifiers.Ctrl), Press(UiKey.Backspace) };
        foreach (var page in new[] { "CodeEditor", "Button", "Input", "TeachingPopover", "MarkdownLabel" })
        {
            gallery.SelectedPage = page;
            Frame();
            Frame();
            Click("API reference");
            Click(search, UiAccessibilityRole.SearchBox);
            var full = Node("API reference", UiAccessibilityRole.Pane).Scroll?.Content;
            var shown = page == "CodeEditor" ? "UiCodeEditor" : "label";
            foreach (var query in new[] { "UiCodeEditor", "value", "옵션", "label", "string", "a" })
            {
                Frame(query.Select(ch => idle with { CharEvents = [new(ch)] }).ToArray());
                Frame();
                check(Node(search, UiAccessibilityRole.SearchBox).Value == query, page + " ordered input " + query);
                Frame(clear);
                Frame();
                check(Node("API reference", UiAccessibilityRole.Pane).Scroll?.Content == full,
                    page + " restores the complete scroll extent after clearing " + query);
            }
            Frame(idle with { CharEvents = shown.Select(ch => new UiCharEvent(ch)).ToArray() });
            Frame();
            Click("Back to example");
            Frame(Press(UiKey.BrowserForward));
            Frame();
            check(Node(search, UiAccessibilityRole.SearchBox).Value == shown, page + " restores the filtered reference");
            Click(search, UiAccessibilityRole.SearchBox);
            Frame(clear);
            Frame();
            check(Node("API reference", UiAccessibilityRole.Pane).Scroll?.Content == full,
                page + " restores all content after returning and clearing the search");
            if (page == "CodeEditor")
            {
                var active = "Dux.CodeEditor";
                Click(active);
                check(Node(active, UiAccessibilityRole.Button).ToggleState == UiAccessibilityToggleState.On,
                    "Clicking the current reference keeps it selected");
                foreach (var api in new[] { "UiCodeSignature", "UiCodeCompletionRequest", "UiCodeSignatureHelp",
                    "UiCodeCompletion", "UiCodeCompletionList", "UiCodeParameter", "UiCSharpCall", "Dux.CodeEditor" })
                {
                    Click(api);
                    check(Node(active, UiAccessibilityRole.Button).ToggleState == UiAccessibilityToggleState.Off &&
                          Node(api, UiAccessibilityRole.Button).ToggleState == UiAccessibilityToggleState.On,
                        "Reference selection follows " + api);
                    active = api;
                    var snippet = "using Duxel.Core;\n\n" + GalleryApiCalls.For(api);
                    check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Edit && e.Node.Value == snippet)
                        && !snippet.Contains("GalleryText."), api + " publishes a reusable localized editor example");
                }
            }
            Frame(Press(UiKey.BrowserBack));
        }
    }

    internal static void CaptureWorkspaces(string directory, Action<bool, string> check)
    {
        foreach (var (width, height, label, language) in new[] {
            (1440, 1040, "wide", GalleryLanguage.Korean), (800, 980, "narrow", GalleryLanguage.Korean),
            (1440, 1040, "wide-en", GalleryLanguage.English), (800, 980, "narrow-en", GalleryLanguage.English) })
        {
            using var locale = GalleryText.Use(language);
            using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height),
                useR8ParagraphCoverage: true);
            var fonts = GalleryText.ConfigureFonts(new());
            fixture.Context.SetTypographyFonts(fonts.Typography);
            fixture.Context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
            var design = width >= 1000 ? UiCompiledDesign.Windows11Dark : UiCompiledDesign.Windows11;
            fixture.Context.SetDesign(design);
            using var tree = new UiAccessibilityTree();
            fixture.Context.SetAccessibilityTree(tree);
            using var gallery = new ObserverScreen(ObserverServices.CreateWindows(), language: language,
                requestLanguage: static _ => throw new InvalidOperationException("Workspace captures have a fixed language."));
            foreach (var (page, name) in new[] { (ProjectBoardPage.PageTitle, "project-board"), (DocumentLibraryPage.PageTitle, "document-library"),
                (OrderDeskPage.PageTitle, "orders"), (SupportInboxPage.PageTitle, "inbox"), ("Moonlake", "moonlake"), ("MarkdownLabel", "label"), ("CodeEditor", "codeeditor"), (GalleryYamlPage.PageTitle, "yaml"), ("Button", "button"), ("TeachingPopover", "teaching") })
            {
                // Capture linked views as well as inline screenshots in both guide languages.
                if (language == GalleryLanguage.English && (width < 1000
                    ? page != SupportInboxPage.PageTitle
                    : page is not ("CodeEditor" or GalleryYamlPage.PageTitle or OrderDeskPage.PageTitle))) continue;
                gallery.SelectedPage = page;
                void Draw(UiImmediateContext ui)
                {
                    ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg);
                    gallery.Render(ui);
                }
                fixture.Capture(Draw);
                var pixels = fixture.Capture(Draw);
                fixture.WriteCapturePng(Path.Combine(directory, $"{name}-{label}.png"), pixels);
                bool ContainsColor(UiRect bounds)
                {
                    var count = 0;
                    for (int y = Math.Max(0, (int)bounds.Y); y < Math.Min(height, bounds.Y + bounds.Height); y++)
                        for (int x = Math.Max(0, (int)bounds.X); x < Math.Min(width, bounds.X + bounds.Width); x++)
                        {
                            var p = (y * width + x) * 4;
                            if (Math.Abs(pixels[p] - pixels[p + 1]) > 34 && ++count > 8) return true;
                        }
                    return false;
                }
                var nodes = tree.CaptureSnapshot().Elements.Select(element => element.Node).Where(node => !node.Offscreen).ToArray();
                void ClickControl(string name, float? offset = null)
                {
                    var bounds = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name && !e.Node.Offscreen).Node.Bounds;
                    var point = new UiVector2(bounds.X + (offset ?? bounds.Width / 2), bounds.Y + bounds.Height / 2);
                    var idle = new UiInputState(point, false, false, false, false, false, false, 0, 0, [], [], default, default);
                    fixture.Capture(Draw, idle with { LeftMouseDown = true, LeftMousePressed = true });
                    fixture.Capture(Draw, idle with { LeftMouseReleased = true });
                    fixture.Capture(Draw);
                }
                if (page == OrderDeskPage.PageTitle && width >= 1000)
                {
                    var latte = GalleryText.Get("Café latte");
                    ClickControl(GalleryText.Format("Add {0}", latte));
                    ClickControl(GalleryText.Format("Increase {0}", latte));
                    ClickControl(GalleryText.Format("Add {0}", GalleryText.Get("Berry donut")));
                    ClickControl(GalleryText.Get("Reusable cups · ₩300 off each drink"), 20);
                    // Switching the Gallery chrome must preserve the live order and its discount.
                    var previousTheme = gallery.GalleryTheme;
                    gallery.GalleryTheme = Widget.GetTheme("Material 3");
                    fixture.Capture(Draw);
                    fixture.Capture(Draw);
                    var order = fixture.Capture(Draw);
                    check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == "₩11,600" && !e.Node.Offscreen),
                        $"Order summary shows the discounted total in {language}");
                    check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Role == UiAccessibilityRole.Link &&
                        e.Node.IsCurrent && !e.Node.Offscreen && e.Node.Name == gallery.SelectedNavigationLabel),
                        $"The current order page remains visible after changing the Gallery theme in {language}");
                    fixture.WriteCapturePng(Path.Combine(directory, $"orders-active-{label}.png"), order);
                    gallery.GalleryTheme = previousTheme;
                    fixture.Capture(Draw);
                }
                if (page == OrderDeskPage.PageTitle && language == GalleryLanguage.Korean)
                {
                    // In an ellipsized label only three dots near the baseline occupy
                    // the final character cell. Check the upper strokes of the Hangul.
                    foreach (var key in new[] { "All", "Drinks", "Bakery" })
                    {
                        var chip = nodes.Single(node => node.Name == GalleryText.Get(key)).Bounds;
                        var right = (int)MathF.Round(chip.X + chip.Width - 16);
                        var middle = (int)(chip.Y + chip.Height / 2);
                        var background = pixels[((middle - 10) * width + right) * 4];
                        var strokes = 0;
                        for (int y = middle - 7; y < middle + 1; y++)
                            for (int x = right - 10; x < right; x++)
                                if (Math.Abs(pixels[(y * width + x) * 4] - background) > 55) strokes++;
                        check(strokes > 4, $"Material chip {key} retains its last syllable at {width} DIP ({strokes} pixels)");
                    }
                }
                if (page == "MarkdownLabel")
                {
                    var line = nodes.Single(n => n.Name.StartsWith(GalleryText.Get("Passed") + "   bool Wrap = true"));
                    check(ContainsColor(line.Bounds), $"inline color survives native paragraph rasterization at {width} DIP");
                    var scaled = new UiTextSettings(1.14f, 1, true, true);
                    fixture.Capture(Draw, null, textSettings: scaled);
                    var enlarged = fixture.Capture(Draw, null, textSettings: scaled);
                    fixture.WriteCapturePng(Path.Combine(directory, $"label-114-{label}.png"), enlarged);
                    var final = tree.CaptureSnapshot().Elements.Single(n => n.Node.Name.StartsWith(GalleryText.Get("Passed") + "   bool Wrap = true")).Node;
                    void CheckEnding(ReadOnlySpan<byte> frame, UiAccessibilityNode node, int percent)
                    {
                        var bounds = node.Bounds;
                        var right = (int)MathF.Round(bounds.X + bounds.Width);
                        var glyphInk = 0;
                        var periodInk = 0;
                        for (var y = (int)bounds.Y; y < (int)(bounds.Y + bounds.Height); y++)
                            for (var x = right - 14; x < right; x++)
                            {
                                var p = (y * width + x) * 4;
                                if (Math.Abs(frame[p] - frame[((int)bounds.Y * width + right) * 4]) < 50) continue;
                                if (x < right - 4) glyphInk++;
                                else if (y > bounds.Y + bounds.Height * .60f) periodInk++;
                            }
                        check(node.Name.EndsWith("바꿉니다.", StringComparison.Ordinal) && glyphInk >= 8 && periodInk >= 1,
                            $"MarkdownLabel draws the last Korean syllable and period at {width} DIP, {percent}% ({glyphInk}, {periodInk})");
                    }
                    CheckEnding(pixels, line, 100);
                    CheckEnding(enlarged, final, 114);
                }
                string[] markers = page switch
                {
                    "Moonlake" => ["Moonlake preview", "Start new race", "Watch a perfect run"],
                    ProjectBoardPage.PageTitle => ["Release checklist", "Add task", "Release tasks"],
                    DocumentLibraryPage.PageTitle => ["Alpine lake weekend", "Find a document", "Sort documents"],
                    SupportInboxPage.PageTitle => ["Search tickets", "Assign to me", "Draft reply"],
                    OrderDeskPage.PageTitle => ["Drinks", "Bakery", "Café latte", "Berry donut"],
                    GalleryYamlPage.PageTitle => ["Duxel YAML editor", "Quick note", "Reset example"],
                    "Button" or "CodeEditor" or "MarkdownLabel" => ["API reference", "Edit YAML"],
                    _ => ["API reference", "TeachingPopover"]
                };
                var markersVisible = markers.Select(GalleryText.Get).All(marker => nodes.Any(node => node.Name == marker &&
                    node.Bounds is { Width: > 0, Height: > 0 } bounds && bounds.X >= 0 && bounds.X + bounds.Width <= width + 1));
                check(markersVisible, $"{name}: {language} heading and key controls fit at {width} DIP");
                if (page == ProjectBoardPage.PageTitle)
                {
                    ClickControl(GalleryText.Get("Board view"), 12);
                    pixels = fixture.Capture(Draw);
                    fixture.WriteCapturePng(Path.Combine(directory, $"cards-{label}.png"), pixels);
                    check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == GalleryText.Format("{0} · {1}",
                        GalleryText.Get("Start task"), GalleryText.Get("Verify the Linux build")) && !e.Node.Offscreen),
                        $"First release card is actionable at {width} DIP");
                }
                if (page == GalleryYamlPage.PageTitle)
                {
                    var editor = gallery.YamlPage.Editor;
                    var bounds = nodes.Single(n => n.Name == GalleryText.Get("Duxel YAML editor")).Bounds;
                    var point = new UiVector2(bounds.X + 70, bounds.Y + 20);
                    var idle = new UiInputState(point, false, false, false, false, false, false, 0, 0, [], [], default, default);
                    fixture.Capture(Draw, idle with { LeftMouseDown = true, LeftMousePressed = true });
                    fixture.Capture(Draw, idle with { LeftMouseReleased = true });
                    fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.End, true, KeyModifiers.Ctrl)] });
                    fixture.Capture(Draw, idle with { KeyEvents = [new(UiKey.End, false, KeyModifiers.Ctrl)] });
                    const string partialField = "    - TextField: { ";
                    var suffix = (editor.Source.EndsWith('\n') ? "" : "\n") + partialField;
                    var draft = editor.Source + suffix;
                    fixture.Capture(Draw, idle with { CharEvents = suffix.Select(c => new UiCharEvent(c)).ToArray() });
                    pixels = fixture.Capture(Draw, idle);
                    fixture.WriteCapturePng(Path.Combine(directory, $"suggest-{label}.png"), pixels);
                    int line = draft.Count(c => c == '\n') + 1, column = partialField.Length + 1;
                    var expected = GalleryText.Format("Line {0}, column {1} · {2}", line, column,
                        GalleryText.Format("Finish the open collection with {0}.", "}"));
                    check(editor.Source == draft && editor.CodeEditor!.Line == line && editor.CodeEditor.Column == column &&
                        editor.Preview.Error == expected,
                        $"Incomplete YAML points to the real caret and names the missing brace ({editor.Preview.Error})");
                    var choices = tree.CaptureSnapshot().Elements.Select(e => e.Node)
                        .Where(n => !n.Offscreen && n.Name is "label" or "maxLength" or "onTextLayout").ToArray();
                    check(editor.CodeEditor!.SuggestionsOpen && choices.Length >= 2 &&
                        choices.All(n => n.Bounds.X >= 0 && n.Bounds.Y >= 0 && n.Bounds.X + n.Bounds.Width <= width && n.Bounds.Y + n.Bounds.Height <= height),
                        $"YAML suggestions remain on screen at {width} DIP");
                    editor.Reset();

                    if (language == GalleryLanguage.English) continue;
                    editor.Select("GalleryMenu");
                    fixture.Capture(Draw);
                    fixture.Capture(Draw);
                    UiRect Bounds(string caption, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(e =>
                        !e.Node.Offscreen && e.Node.Role == role && e.Node.Name == caption).Node.Bounds;
                    UiVector2 Center(UiRect row) => new(row.X + row.Width / 2, row.Y + row.Height / 2);
                    uint Edge(byte[] frame, UiRect row) => BitConverter.ToUInt32(frame,
                        ((int)(row.Y + row.Height / 2) * width + (int)(row.X + row.Width - 3)) * 4);
                    var toggle = Center(Bounds(GalleryText.Get("Open menu"), UiAccessibilityRole.Switch));
                    var input = idle with { MousePosition = toggle };
                    fixture.Capture(Draw, input with { LeftMouseDown = true, LeftMousePressed = true });
                    var released = fixture.Capture(Draw, input with { LeftMouseReleased = true });
                    var mouse = fixture.Capture(Draw, input, deltaTime: .3f);
                    fixture.WriteCapturePng(Path.Combine(directory, $"yaml-menu-mouse-{label}.png"), mouse);
                    var first = Bounds("Duxel", UiAccessibilityRole.MenuItem);
                    var second = Bounds("Fluent", UiAccessibilityRole.MenuItem);
                    var keyboard = fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.DownArrow, true, default)] });
                    fixture.WriteCapturePng(Path.Combine(directory, $"yaml-menu-keyboard-{label}.png"), keyboard);
                    var hover = fixture.Capture(Draw, input with { MousePosition = Center(first), KeyEvents = [new(UiKey.DownArrow, false, default)] });
                    fixture.WriteCapturePng(Path.Combine(directory, $"yaml-menu-hover-{label}.png"), hover);
                    var outline = design.Theme.Text.Rgba;
                    check(Edge(released, first) != outline && Edge(mouse, first) != outline,
                        $"The YAML menu opens without a keyboard outline on click at {width} DIP");
                    check(Edge(keyboard, second) == outline && Edge(hover, second) != outline &&
                        Edge(hover, first) != outline && Edge(mouse, first) != Edge(hover, first),
                        $"Keyboard navigation paints the outline and mouse movement restores hover at {width} DIP");
                    fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Escape, true, default)] });
                    fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Escape, false, default)] });
                }
                if (page == "CodeEditor")
                {
                    var editor = nodes.Single(n => n.Name == "C#" && n.Role == UiAccessibilityRole.Edit).Bounds;
                    var input = new UiInputState(new(editor.X + 44, editor.Y + 20),
                        false, false, false, false, false, false, 0, 0, [], [], default, default);
                    fixture.Capture(Draw, input with { LeftMouseDown = true, LeftMousePressed = true });
                    fixture.Capture(Draw, input with { LeftMouseReleased = true });
                    fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.A, true, KeyModifiers.Ctrl)] });
                    fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.A, false, KeyModifiers.Ctrl)] });
                    foreach (var line in new[] { "UiWidget Build()", "{" })
                    {
                        fixture.Capture(Draw, input with { CharEvents = line.Select(c => new UiCharEvent(c)).ToArray() });
                        fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] });
                        fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
                    }
                    string call = $"return Fluent.Button(\"{GalleryText.Get("Save")}\", ";
                    fixture.Capture(Draw, input with { CharEvents = call.Select(c => new UiCharEvent(c)).ToArray() });
                    pixels = fixture.Capture(Draw);
                    fixture.WriteCapturePng(Path.Combine(directory, $"signature-{label}.png"), pixels);
                    var hint = tree.CaptureSnapshot().Elements.Select(e => e.Node)
                        .Single(n => !n.Offscreen && n.Role == UiAccessibilityRole.Tooltip);
                    check(hint.Hint?.Contains("activated") == true && ContainsColor(hint.Bounds)
                        && hint.Bounds.X >= editor.X && hint.Bounds.Y >= 0 && hint.Bounds.X + hint.Bounds.Width <= editor.X + editor.Width
                        && hint.Bounds.Y + hint.Bounds.Height <= height,
                        $"The current parameter is highlighted in a visible Korean hint at {width} DIP");
                    fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Space, true, KeyModifiers.Ctrl)] });
                    pixels = fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Space, false, KeyModifiers.Ctrl)] });
                    fixture.WriteCapturePng(Path.Combine(directory, $"arguments-{label}.png"), pixels);
                    var item = tree.CaptureSnapshot().Elements.Single(e => !e.Node.Offscreen && e.Node.Name == "activated:").Node;
                    check(item.Bounds.X >= editor.X && item.Bounds.X + item.Bounds.Width <= editor.X + editor.Width &&
                        (item.Bounds.Y >= hint.Bounds.Y + hint.Bounds.Height || item.Bounds.Y + item.Bounds.Height <= hint.Bounds.Y),
                        $"Named argument suggestions leave room for the signature at {width} DIP");
                    fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] });
                    fixture.Capture(Draw, input with { KeyEvents = [new(UiKey.Escape, false, KeyModifiers.None)] });
                }
                if (page is "Button" or "CodeEditor")
                {
                    var action = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == GalleryText.Get("API reference") &&
                        e.Node.Role == UiAccessibilityRole.Button);
                    check(tree.RequestAction(action.Node.Id, action.RuntimeId, UiAccessibilityAction.Invoke, wait: false)
                        == UiAccessibilityResult.Success, "Open reference through the accessibility tree");
                    fixture.Capture(Draw);
                    pixels = fixture.Capture(Draw);
                    if (page == "CodeEditor")
                    {
                        var search = tree.CaptureSnapshot().Elements.Single(e =>
                            e.Node.Name == GalleryText.Get("Find a parameter or property") && e.Node.Role == UiAccessibilityRole.SearchBox);
                        var center = new UiVector2(search.Node.Bounds.X + search.Node.Bounds.Width / 2, search.Node.Bounds.Y + search.Node.Bounds.Height / 2);
                        var input = new UiInputState(center, false, false, false, false, false, false, 0, 0, [], [], default, default);
                        fixture.Capture(Draw, input with { LeftMouseDown = true, LeftMousePressed = true });
                        fixture.Capture(Draw, input with { LeftMouseReleased = true });
                        fixture.Capture(Draw, input with { CharEvents = "UiCodeEditor".Select(c => new UiCharEvent(c)).ToArray() });
                        pixels = fixture.Capture(Draw);
                        fixture.WriteCapturePng(Path.Combine(directory, $"editor-api-{label}.png"), pixels);
                        var caret = tree.CaptureSnapshot().Elements.Single(e => !e.Node.Offscreen && e.Node.Name.StartsWith("int CaretIndex"));
                        check(ContainsColor(caret.Node.Bounds) && caret.Node.Name.Contains("UTF-16"),
                            "CodeEditor reference paints colored code with its description in one accessible label");
                    }
                    else fixture.WriteCapturePng(Path.Combine(directory, $"reference-{label}.png"), pixels);
                    check(tree.CaptureSnapshot().Elements.Any(e => e.Node.Name == GalleryText.Get("Back to example") &&
                        !e.Node.Offscreen), "Reference opens from the visible preview");
                }
            }
        }
    }

    internal static void RunCarouselOutline(string directory, Action<bool, string> check)
    {
        var border = new UiColor(230, 21, 97);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(530, 220));
        fixture.Context.SetDesign(Material3Theme.Dark);

        UiWidget Card() => Material.OutlinedCard("Garden path", Material.Text("Evening"),
            new Material3CardOptions(Border: new(2, border)));
        using var outside = Dux.SizedBox(Card(), width: 228, height: 150);
        UiWidget Nested(UiWidget card) => Dux.ScrollView(Dux.Row(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Material.HorizontalUncontainedCarousel("Photo collection", new UiState<int>(0).Binding,
                    [card, Material.Card("Forest", Material.Text("Afternoon"))], itemWidth: 228, width: 410, height: 150, itemSpacing: 8,
                    reducedMotion: true),
                Dux.SizedBox(Material.ElevatedCard("Harbor", Material.Text("Recent activity")), width: 260, height: 150)),
                new(UiScrollAxis.Horizontal, Width: 470, Height: 178));
        using var nested = Nested(Card());
        using var previousMask = Nested(Material.CarouselItem(Card(), cornerRadius: 24));

        byte[] Capture(UiWidget widget) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            widget.Render(ui);
        });
        var control = Capture(outside);
        Capture(previousMask);
        var clipped = Capture(previousMask);
        fixture.WriteCapturePng(Path.Combine(directory, "nested-carousel-previous-mask.png"), clipped);
        Capture(nested);
        var result = Capture(nested);
        fixture.WriteCapturePng(Path.Combine(directory, "nested-carousel-outline.png"), result);
        bool IsBorder(byte[] pixels, int x, int y)
        {
            var index = (y * 530 + x) * 4;
            return pixels[index] == 230 && pixels[index + 1] == 21 && pixels[index + 2] == 97;
        }
        (int Left, int Top, int Right, int Bottom) Bounds(byte[] pixels)
        {
            var left = 530;
            var top = 220;
            var right = 0;
            var bottom = 0;
            for (var y = 0; y < 220; y++)
            for (var x = 0; x < 530; x++)
            {
                if (!IsBorder(pixels, x, y))
                    continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
            return (left, top, right, bottom);
        }
        int Count(byte[] pixels, (int Left, int Top, int Right, int Bottom) bounds, bool right, bool bottom)
        {
            var xStart = right ? bounds.Right - 20 : bounds.Left;
            var yStart = bottom ? bounds.Bottom - 20 : bounds.Top;
            var count = 0;
            for (var y = yStart; y < yStart + 20; y++)
                for (var x = xStart; x < xStart + 20; x++)
                    if (IsBorder(pixels, x, y))
                        count++;
            return count;
        }
        var controlBounds = Bounds(control);
        var clippedBounds = Bounds(clipped);
        var resultBounds = Bounds(result);
        check(controlBounds.Right - controlBounds.Left >= 200 && clippedBounds.Right - clippedBounds.Left >= 200 &&
              resultBounds.Right - resultBounds.Left >= 200, "the compared carousel cards have two visible side edges");
        foreach (var right in new[] { false, true })
        foreach (var bottom in new[] { false, true })
        {
            var expected = Count(control, controlBounds, right, bottom);
            var before = Count(clipped, clippedBounds, right, bottom);
            var actual = Count(result, resultBounds, right, bottom);
            check(expected > 5 && before < expected - 3 && actual >= expected - 3,
                $"nested carousel {(bottom ? "bottom" : "top")} {(right ? "right" : "left")} corner preserves its stroke ({before} before, {actual} fixed, {expected} standalone pixels)");
        }
    }
}
