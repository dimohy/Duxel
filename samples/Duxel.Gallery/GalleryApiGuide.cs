namespace Duxel.Gallery;

internal static class GalleryApiGuide
{
    // Navigation keys are stable even when a legacy page title or the UI language changes.
    internal static string[] Keys(string key, GalleryDestinationKind kind)
    {
        if (key.StartsWith(SharedControlPage.Prefix, StringComparison.Ordinal))
            return [key];
        if (key == SharedWidgetsPage.PageTitle)
            return ["Widget.Theme", "Widget.Text", "Widget.Button", "Widget.Checkbox", "Widget.Switch",
                "Widget.TextField", "Widget.Slider", "Widget.Select", "Widget.RadioGroup", "Widget.SegmentedControl", "Widget.ProgressBar"];
        if (kind == GalleryDestinationKind.Fluent)
        {
            var primary = "Fluent." + key;
            var related = CatalogPage.Groups.SelectMany(group =>
                group.Components.Contains(key) && group.Components[0] == key && group.Page != "Fluent"
                    ? group.Components.Skip(1) : []);
            return key switch
            {
                "ColorPicker" => [primary, "Fluent.ColorArea", "Fluent.ColorSlider", "Fluent.AlphaSlider"],
                "Toast" => [primary, "Fluent.Toaster"],
                "Text" => [primary, "Fluent.Body1", "Fluent.Title2", "Fluent.Caption1", "Dux.InlineText", "Dux.MarkdownLabel"],
                "Button" => [primary, "Fluent.CompoundButton", "Fluent.SplitButton", "Fluent.ToggleButton"],
                _ => [primary, .. related.Select(name => "Fluent." + name)]
            };
        }
        if (key.StartsWith(GlassGallery.Prefix, StringComparison.Ordinal))
            return GlassGallery.ForPage(key).Apis;
        if (key.StartsWith(DeskGallery.Prefix, StringComparison.Ordinal))
            return DeskGallery.All.Single(entry => entry.Page == key).Apis;
        const string material = "Material 3 / ";
        if (key.StartsWith(material, StringComparison.Ordinal))
        {
            var name = key[material.Length..];
            var example = MaterialWidgetExamples.All.Single(item => item.Name == name);
            var primary = name switch
            {
                "Material3Theme" => "Material3Theme.Scope",
                "Save autofill values" => "Material.TextField",
                "BottomSheetScaffoldZeroPeek" => "Material.BottomSheetScaffold",
                _ => "Material." + name
            };
            return new[] { primary }.Concat((example.ApiText ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Where(api => GalleryApiIndex.Keywords(api).Length > 0)
                .Distinct(StringComparer.Ordinal).ToArray();
        }
        return key switch
        {
            "CodeView" => ["UiCodeView"],
            "CodeEditor" or GalleryYamlPage.PageTitle => ["Dux.CodeEditor", "UiCodeCompletionRequest",
                "UiCodeCompletionList", "UiCodeCompletion", "UiCodeSignatureHelp", "UiCodeSignature", "UiCodeParameter",
                "UiCSharpCall", "UiCodeView"],
            "SVG" => ["UiSvg"],
            "Markdown" => ["Dux.MarkdownView", "Dux.MarkdownEditor", "Dux.MarkdownLabel"],
            "MarkdownLabel" => ["Dux.MarkdownLabel", "Dux.InlineText", "UiInlineTextRun.Markdown", "UiInlineTextRun.Code"],
            "Localization" => ["UiLocalization"],
            "Animation" => ["Dux.Animate", "UiImmediateContext.AnimateFloat"],
            "가상 목록" => ["Dux.VirtualList"],
            "가상 그리드" => ["Dux.VirtualGrid"],
            "컨테이너" => ["Dux.Row", "Dux.Column", "Dux.Wrap", "Dux.SplitView"],
            "위젯 배치" => ["Widget.Button", "Widget.Checkbox", "Widget.Slider", "Widget.TextField", "Dux.SizedBox", "Dux.Stack", "Dux.Positioned", "Dux.Align"],
            "배치 통합" => ["Dux.Overflow", "Fluent.TabList", "Fluent.Menu"],
            "팝업 입력" => ["Widget.Button", "Fluent.Popover", "Fluent.Dialog"],
            "입력·IME" => ["Widget.TextField", "Fluent.Textarea", "Fluent.Field"],
            "공휴일 제공자" => ["Dux.Calendar", "Dux.DatePicker"],
            "선택 목록" => ["Fluent.Dropdown", "Fluent.Combobox", "Fluent.TagPicker"],
            "Fluent" => ["Fluent.Button", "Fluent.Checkbox", "Fluent.Switch", "Fluent.Slider"],
            "Material 3" => ["Material3Theme.Scope", "Material.Button", "Material.TextField"],
            ProjectBoardPage.PageTitle => ["Fluent.DataGrid", "Fluent.OverlayDrawer", "Fluent.SearchBox", "Fluent.Dropdown"],
            DocumentLibraryPage.PageTitle => ["Dux.VirtualList", "Material.ModalBottomSheet", "Material.FilterChip", "Material.SnackbarHost"],
            SupportInboxPage.PageTitle => ["Fluent.Card", "Fluent.TabList", "Fluent.SearchBox", "Fluent.Textarea", "Fluent.Badge"],
            OrderDeskPage.PageTitle => ["Material.Card", "Material.FilterChip", "Material.OutlinedTextField", "Material.Switch", "Material.IconButton", "Material.FilledTonalIconButton", "Material.Button"],
            "Moonlake" => ["UiCamera2D", "UiParallaxCamera", "UiDrawListBuilder.AddSpriteInstances"],
            "Sprite throughput" => ["UiDrawListBuilder.AddSprites", "UiDrawListBuilder.AddSpriteInstances", "UiDrawListBuilder.AddImage"],
            "Layers and caching" => ["UiImmediateContext.BeginLayer", "UiImmediateContext.TryReplayLayer", "UiImmediateContext.EndLayer"],
            "Camera and picking" => ["UiCamera2D", "UiCamera2D.WithZoomAt", "UiCamera2D.PanByScreenDelta", "UiCamera2D.ScreenToWorld"],
            "GPU particle simulation" => ["UiDrawListBuilder.AddGpuParticles"],
            MaterialLabPage.PageTitle => ["UiTsncTextureSet.Read", "UiTsncTextureSet.Prepare", "UiTsncTextureSet.TranscodeAtLoad", "UiTsncTextureSet.TranscodePairsAtLoad", "UiTsncTextureSet.DecodeAtLoad", "UiBlockTexture.ReadDds", "UiMeshMaterial.UploadBlocks", "UiMeshMaterial.UploadDecoded", "UiImmediateContext.SubmitMaterialMesh", "UiImmediateContext.GetRendererFrameMetrics", "UiMeshMaterial.Release"],
            PortableTexturePage.PageTitle => ["UiTextureFeatures.PreferredColorFormat", "UiBlockTexture.ReadKtx2", "UiBlockTexture.CreateTextureUpdate", "UiDrawListBuilder.AddImage"],
            FontAtlasPage.PageTitle => ["UiImmediateContext.GetFont", "UiFontAtlasBuilder.MeasureCachePixels", "UiDrawListBuilder.AddImage", "UiDrawListBuilder.AddRectFilled"],
            WindpostPage.PageTitle => ["UiDynamicResolution.Update", "UiImmediateContext.SetTargetFrameRate", "UiImmediateContext.SubmitMeshBuffer", "UiImmediateContext.SubmitMesh", "UiDrawListBuilder.AddMesh", "UiImmediateContext.BeginLayer", "UiImmediateContext.EndLayer"],
            LightGridPage.PageTitle => ["UiLightGrid.Follow", "UiLightGrid.Write", "UiLightGrid.Fill", "UiLightGrid.Read", "UiImmediateContext.SubmitMesh", "UiImmediateContext.BeginLayer", "UiImmediateContext.EndLayer"],
            "Motion and easing" => ["UiImmediateContext.AnimateFloat", "UiAnimationCurve.Evaluate"],
            BezierPage.PageTitle => ["UiDrawListBuilder.AddBezierCubic", "UiDrawListBuilder.AddPolyline", "UiImmediateContext.CaptureLeftPointer"],
            "렌더링" => ["UiImmediateContext.PushClipRect", "UiImmediateContext.PopClipRect", "UiDrawListBuilder.AddImage"],
            _ when GalleryApiIndex.Keywords("Dux." + key).Length > 0 => ["Dux." + key],
            _ => []
        };
    }

    internal static string Imports(string api) => api.StartsWith("Glass", StringComparison.Ordinal)
        ? "using Duxel.Core;\nusing Duxel.LiquidGlass;" : api.StartsWith("Material", StringComparison.Ordinal)
        ? "using Duxel.Core;\nusing Duxel.Material3;" : api == "UiSvg"
        ? "using Duxel.Core;\nusing Duxel.Svg;" : "using Duxel.Core;";

    internal static string Help(string api, GalleryApiMember member) => GalleryText.Get(member.Name switch
    {
        "Label" when api == "UiCodeCompletion" => "Display this text in the suggestion list.",
        "InsertText" when api == "UiCodeCompletion" => "Replace the selected range with this text when the user accepts the suggestion.",
        "Detail" when api == "UiCodeCompletion" => "Show the parameter type or another short explanation next to the suggestion.",
        "Start" when api == "UiCodeCompletionList" => "Start replacing at this UTF-16 offset in the source. Include the typed prefix.",
        "Length" when api == "UiCodeCompletionList" => "Replace this many UTF-16 code units. The replacement range must contain the caret.",
        "Items" when api == "UiCodeCompletionList" => "Put the first choice at the top. Enter or Tab inserts the selected item.",
        "Label" when api == "UiCodeSignature" => "Show the call with its parameter types and defaults. Highlight a range in this text.",
        "Start" when api is "UiCodeSignatureHelp" or "UiCSharpCall" => "Identify the call by its opening parenthesis in the source. Use the same offset while editing its arguments.",
        "Names" when api == "UiCSharpCall" => "One entry per argument through the caret. A positional argument has a null name.",
        "ArgumentStart" when api == "UiCSharpCall" => "Read the source position just after the opening parenthesis or the last argument separator.",
        "Name" when api == "UiCodeParameter" => "Use the parameter name without the colon. The editor adds it when inserting a named argument.",
        "Name" when api == "UiCSharpCall" => "Use the method name, including its qualifier, to look up the available signatures.",
        "Explicit" when api == "UiCodeCompletionRequest" => "True for a keyboard request. Use this to offer suggestions even before the user types a prefix.",
        "Text" when api == "UiCodeCompletionRequest" => "Read the source as it appears in the editor, before inserting a suggestion.",
        "CurrentSignature" => "Read the visible signature and the range of its active parameter. The value is null when the hint is closed.",
        "SignatureHelp" => "Return the overloads for the call at the caret. Ctrl+Shift+Space requests help again.",
        "ActiveStart" => "Count UTF-16 code units from the start of Label to the active parameter.",
        "ActiveLength" => "Highlight this many UTF-16 code units. Use zero for a call with no parameters.",
        "Documentation" => "Explain the active parameter below the signature.",
        "Signatures" => "Put the preferred overload first. Alt+↑/↓ selects another one.",
        "Declaration" => "Include the parameter type, name and default value as they appear in code.",
        "CaretIndex" or "Caret" => "Read the zero-based UTF-16 offset of the caret.",
        "Line" when api == "Dux.CodeEditor" => "Read the current source line, starting at 1. Wrapping does not add line numbers.",
        "Column" when api == "Dux.CodeEditor" => "Read the caret column in the source line, starting at 1.",
        "SuggestionsOpen" => "Check whether the completion list is open before handling Enter or Escape.",
        "SyntaxParses" => "Count syntax parses since the editor was created or its language changed.",
        "MaxLength" when api == "Dux.CodeEditor" => "Limit the number of UTF-16 code units accepted when editing or pasting.",
        "CompletionLabel" => "Give the suggestion list a localized name for screen readers.",
        "wrap" or "Wrap" => "Wrap long lines at the available width without changing the source.",
        "markdown" => "Use **bold**, *emphasis*, ~~strikethrough~~ or inline code. Use MarkdownView for tables, images and interactive links.",
        "runs" or "Runs" => "Combine literal, Markdown and code spans. Set Color and Weight on each run as needed.",
        "Completions" => "Return the replacement range and suggestions for the current text and caret. Return null to close the list.",
        "IndentSize" => "Set the number of spaces added after a block opener. Use two for Duxel YAML.",
        "LineNumbers" => "Show the original line number once, even when a line wraps.",
        "Language" when api is "Dux.CodeEditor" or "UiCodeView" => "Select CSharp or Yaml for syntax highlighting. Suggestions come from the completion provider.",
        "CaretOffset" => "Place the caret inside the inserted text. Omit this to leave it at the end.",
        "completed" when api == "Fluent.TeachingPopover" => "Runs only when the user finishes the last step. Dismissing the tour leaves it incomplete.",
        "steps" when api == "Fluent.TeachingPopover" => "Supply at least one step. Each step needs a title and a description.",
        "Viewport" when api.StartsWith("Fluent.", StringComparison.Ordinal) => "Auto checks both sides in the window first. WorkArea can extend a native popup to the monitor's work area.",
        "onClick" or "Activated" or "activated" => "Run the command here. Update shared state to refresh the rest of the view.",
        "onDismissRequest" or "OnDismissRequest" => "Handle a dismissal request by clearing the state that keeps the surface open.",
        "onValueChangeFinished" or "OnValueChangeFinished" => "Commit expensive work when adjustment ends. Use the binding for live feedback.",
        "onSubmit" or "OnSubmit" => "Handle the submitted value here. Keep editing separate from committing changes.",
        "label" or "Label" => "Give the control a short, meaningful name for users and assistive technology.",
        "identity" => "Instance keeps identity with the widget. Parent uses its place in the parent scope.",
        "maxLength" or "MaxLength" => "Limit the amount of text the editor accepts.",
        "placeholder" or "Placeholder" => "Show an example or hint while the field is empty.",
        "items" or "children" or "Children" => "Supply items in display order. Keep a stable key for items that can move.",
        "content" or "child" or "Content" or "Child" => "Pass the widget to display here. Use a Row or Column to compose several controls.",
        "enabled" or "Enabled" => "Turn interaction on or off without removing the control.",
        "ReadOnly" or "readOnly" => "Keep the text visible while preventing edits.",
        "width" or "Width" => "Set the horizontal extent in logical pixels, subject to the parent constraints.",
        "height" or "Height" => "Set the vertical extent in logical pixels, subject to the parent constraints.",
        "spacing" or "Spacing" => "Set the gap between adjacent children in logical pixels.",
        "RunSpacing" => "Set the gap between successive lines of wrapped content.",
        "ContentPadding" or "Padding" => "Set the space between the content and its edges.",
        "framesPerSecond" => "Give the lowest rate that is enough. Zero draws at every refresh of the display.",
        "minimum" or "maximum" or "Minimum" or "Maximum" => "Set the lower or upper bound of the range.",
        "step" or "Step" => "Choose the increment between adjacent values.",
        "key" or "rowKey" or "getKey" => "Use a stable identifier so the selection follows the item after sorting.",
        "interactionSource" or "InteractionSource" => "Share an interaction source to observe focus, hover and press changes.",
        "ReducedMotion" or "reducedMotion" => "Reduce motion for people who prefer fewer animations.",
        "Colors" or "colors" => "Override state colors while keeping the theme for unspecified values.",
        "LeadingIcon" or "TrailingIcon" => "Place a visual cue before or after the label.",
        "selected" or "Selected" when member.Role == ApiRole.Binding => "Bind the selection to state shared by the control and the content it selects.",
        _ when member.Role == ApiRole.Binding => "Create a UiState<T> once. Pass its .Binding here and read .Value from other controls.",
        _ when member.Role == ApiRole.Callback => "Supply a handler with the argument types shown. Change the model in the handler.",
        _ when member.Role == ApiRole.Function => "Supply a function that returns the requested value. Avoid changing state while reading it.",
        _ when member.Role == ApiRole.Options => "Use the options type below to override individual settings.",
        _ => string.Empty
    });
}
