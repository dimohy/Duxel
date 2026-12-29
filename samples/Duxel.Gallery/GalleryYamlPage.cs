using Duxel.Core;
using Duxel.Dsl.Generator;

namespace Duxel.Gallery;

internal sealed class GalleryYamlPage(UiBinding<string?>? widgetTheme = null) : IObserverDocumentPage, IGallerySourcePage
{
    internal const string PageTitle = "YAML playground";
    private GalleryYamlEditor? _editor;
    internal GalleryYamlEditor Editor => _editor ??= new(GalleryYamlLesson.All[0], widgetTheme: widgetTheme);
    public string Title => PageTitle;
    public string Description => "Edit a .duxel file and try the result immediately. The preview reports callbacks without running application code.";
    public IReadOnlyList<IGallerySample> Samples => [Editor];
    public void Render(UiImmediateContext ui) => Editor.Render(ui);
    public void RenderDocument(UiImmediateContext ui, UiWidget header) => Editor.Render(ui, header);
    public void Dispose() => _editor?.Dispose();
}

internal sealed class GalleryYamlEditor : IGallerySample, IDisposable
{
    private readonly Dictionary<string, string> _drafts = new(StringComparer.Ordinal);
    private readonly UiWidget _toolbar;
    private readonly UiState<float> _ratio = new(.51f);
    private readonly UiState<bool> _showCode = new(false);
    private readonly GalleryYamlPreview _preview;
    private readonly UiCodeView _generated;
    private UiWidget? _hint;
    private UiWidget? _feedback;
    private string? _lastFeedback;
    private UiSizedBox? _split;
    private UiCodeEditor? _editor;
    internal UiCodeEditor? CodeEditor => _editor;
    private bool _stacked;
    private bool _pending = true;
    private bool _reset = true;
    private string _action = "";
    private int _invocations;
    private int _codeRevision;
    private GalleryYamlLesson _lesson;

    internal GalleryYamlEditor(GalleryYamlLesson initial, Action? back = null, UiBinding<string?>? widgetTheme = null)
    {
        _lesson = initial;
        _preview = new(action => _action = GalleryText.Format("Callback {0} · {1} calls", action, ++_invocations));
        var label = GalleryText.Get("YAML lesson");
        var choices = GalleryYamlLesson.All.Select(item => new UiSelectOption(item.File, GalleryText.Get(item.Title))).ToArray();
        var items = new List<UiWidget>();
        if (back is not null) items.Add(Widget.Button(GalleryText.Get("Back to example"), back));
        items.Add(Widget.Select(label, new UiBinding<string?>(() => _lesson.File, Select), choices, width: 230));
        if (widgetTheme is not null) items.Add(SharedWidgetsPage.ThemePicker(widgetTheme));
        items.Add(Widget.Button(GalleryText.Get("Reset example"), Reset));
        items.Add(new UiCopyButton(() => Source, GalleryText.Get("Copy YAML"), GalleryText.Get("Copied"), showHoverHint: true));
        items.Add(Widget.Switch(GalleryText.Get("Generated C#"), _showCode.Binding));
        items.Add(Widget.Text(() => GalleryText.Format("Ln {0} · Col {1}", _editor?.Line ?? 1, _editor?.Column ?? 1)));
        _toolbar = Dux.Wrap(new(Spacing: 10, RunSpacing: 6, CrossAlignment: UiWrapCrossAlignment.Center), items.ToArray());
        _generated = GallerySample.InlineCode("", localize: false);
        Load();
    }

    public string Source => _drafts[_lesson.File];
    public UiCodeViewMetrics Metrics => _generated.Metrics;
    public void SynchronizeSource() { }
    internal GalleryYamlPreview Preview => _preview;
    internal int Invocations => _invocations;

    internal void Select(string? file)
    {
        if (file is null || file == _lesson.File) return;
        _lesson = GalleryYamlLesson.All.Single(l => l.File == file);
        Load();
    }

    private void Load()
    {
        if (!_drafts.ContainsKey(_lesson.File)) _drafts.Add(_lesson.File, _lesson.Read());
        _hint?.Dispose();
        _hint = new UiInlineText([new(_lesson.File + ".duxel   ", UiInlineTextWeight.Semibold),
            new(GalleryText.Get(_lesson.Hint)), new("   " + GalleryText.Get("Ctrl+Space suggests · Enter or Tab inserts · Esc dismisses"))]);
        _reset = _pending = true;
        _action = "";
        _invocations = 0;
    }

    internal void Edit(string value)
    {
        if (value == Source) return;
        _drafts[_lesson.File] = value;
        _pending = true;
    }

    internal void Reset()
    {
        _drafts.Remove(_lesson.File);
        Load();
    }

    private UiSizedBox CreateSplit(bool stacked)
    {
        _editor = Dux.CodeEditor(GalleryText.Get("Duxel YAML editor"), new UiBinding<string>(() => Source, Edit),
            new(UiCodeLanguage.Yaml, MaxLength: 32768, Wrap: true, IndentSize: 2)
            {
                CompletionLabel = GalleryText.Get("YAML suggestions"),
                ToolbarLabels = GalleryText.CodeEditorLabels(),
                Completions = request => GalleryYamlCompletions.Get(request, _preview.Component)
            });
        var preview = new UiViewHost(new UiView(RenderPreview));
        var options = stacked ? new UiSplitterOptions(UiSplitDirection.Rows, 130, 120, 12, .51f)
            : new UiSplitterOptions(UiSplitDirection.Columns, 260, 230, 12, .51f);
        return Dux.SizedBox(Dux.SplitView(GalleryText.Get("Resize editor and preview"), _ratio.Binding,
            _editor, preview, options));
    }

    private void RenderPreview(UiImmediateContext ui)
    {
        var size = ui.GetContentRegionAvail();
        if (size.X <= 0 || size.Y <= 0) return;
        if (_pending)
        {
            var component = _lesson.File == "GalleryYamlComponents"
                ? _drafts.GetValueOrDefault("StatusCard") ?? GalleryPageSource.ReadAsset("StatusCard.duxel") : null;
            _preview.Apply(Source, component, _reset, ui, size);
            _pending = false;
            _reset = false;
            ui.RequestFrameAt(ui.GetTime());
        }
        _preview.Render(ui, size);
    }

    internal void Render(UiImmediateContext ui, UiWidget? header = null)
    {
        var size = ui.GetContentRegionAvail();
        if (ui.BeginChild("gallery-yaml-editor", new(size.X, MathF.Max(1, size.Y - 4)), border: false,
            coalesceDocumentScrollInputs: true, horizontalScroll: false))
        {
            if (header is not null) ui.RenderNaturalHeight(header);
            ui.RenderNaturalHeight(_toolbar);
            ui.RenderNaturalHeight(_hint!);
            var area = ui.GetContentRegionAvail();
            var stacked = area.X < 660;
            if (_split is null || _stacked != stacked)
            {
                _split?.Dispose();
                _stacked = stacked;
                _split = CreateSplit(stacked);
            }
            // Leave the first lines of generated C# visible when it is enabled.
            // Keep the same editor and preview mounted so the caret and draft survive.
            float available = MathF.Min(area.Y, size.Y) - 60;
            float codeHeight = _showCode.Value ? Math.Clamp(available * .4f, 0, 320) : 0;
            _split.Options = new(Height: MathF.Max(stacked ? 340 : 245, available - codeHeight));
            ui.RenderNaturalHeight(_split);
            var feedback = _preview.Error is { } error
                ? error + (_preview.Screen is null ? "" : "  " + GalleryText.Get("Keeping the last valid preview."))
                : _action.Length > 0 ? _action : GalleryText.Get("Live preview · Edits apply automatically");
            if (feedback != _lastFeedback)
            {
                _lastFeedback = feedback;
                _feedback?.Dispose();
                _feedback = new UiInlineText([new(feedback, UiInlineTextWeight.Semibold)]);
            }
            ui.RenderNaturalHeight(_feedback!);
            if (_showCode.Value && _preview.Screen is { } screen)
            {
                if (_codeRevision != _preview.Revision)
                {
                    _generated.Code = DslEmitter.Screen(screen);
                    _codeRevision = _preview.Revision;
                }
                ui.RenderNaturalHeight(_generated);
            }
        }
        ui.EndChild();
    }

    public void Dispose()
    {
        _split?.Dispose();
        _hint?.Dispose();
        _feedback?.Dispose();
        _toolbar.Dispose();
        _generated.Dispose();
        _preview.Dispose();
    }
}
