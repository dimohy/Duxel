using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class EditingPage : UiWidget, IGallerySourcePage
{
    private readonly UiState<string> _name = new("");
    private readonly UiState<string> _notes = new(GalleryText.Get("Try typing, selecting, copying, pasting, and undoing text.") + "\n"
        + GalleryText.Get("Your input stays when you switch tabs."));
    private readonly UiWidget _root;
    public IReadOnlyList<IGallerySample> Samples { get; }

    internal EditingPage()
    {
        var nameSample = GallerySample.Create(() => Dux.Column(new(Spacing : 12, MainAxisSize : UiMainAxisSize.Min),
            new ValidatedNameExample(_name),
            Widget.Button(GalleryText.Get("Single-line caret example"), () => _name.Value = "abc אבגד 123 · AV e\u0301 · " + GalleryText.Get("Sample text")),
            Widget.Text(() => string.Format(GalleryText.Get("Name: {0}"), _name.Value))));
        var nameFactory = nameSample.Source;
        var declaration = GallerySample.LocalizeSource(GalleryPageSource.Declaration(nameof(ValidatedNameExample)));
        nameSample.BindSource(() => _name.Value, value => $"var _name = new UiState<string>({GallerySample.String(value)});\n\n"
            + nameFactory + "\n\n" + declaration);
        var editorDefinition = GallerySample.Define("editor", () => Fluent.Textarea(GalleryText.Get("Notes"), _notes.Binding, 16384, 620, 220));
        var editor = editorDefinition.Value;
        var textLayout = new UiTextInputLayoutState();
        var layoutSummary = new UiState<string>(string.Empty);
        void ReportLayout()
        {
            if (textLayout.Result is { } layout)
                layoutSummary.Value = GalleryText.Format("Visual lines: {0}", layout.Lines.Count);
        }
        editor.Options = editor.Options with { TextLayoutState = textLayout, OnTextLayout = ReportLayout };
        var labelDefinition = GallerySample.Define("memoLabel", () => Fluent.Label(GalleryText.Get("Notes"), editor));
        var memoLabel = labelDefinition.Value;
        var memoSample = GallerySample.Create(() => Dux.Column(new(Spacing : 12, MainAxisSize : UiMainAxisSize.Min),
            Dux.SizedBox(memoLabel, width : 620), editor,
            Dux.Wrap(new(Spacing : 16, RunSpacing : 12, CrossAlignment : UiWrapCrossAlignment.Center),
                Widget.Button(GalleryText.Get("Horizontal scale and shear"), () => editor.Options = editor.Options with
                {
                    TextGeometricTransform = editor.Options.TextGeometricTransform is null ? new(1.35f, -.25f) : null
                }),
                Widget.Button(GalleryText.Get("Toggle line wrapping"), () => editor.Options = editor.Options with { Wrap = editor.Options.Wrap == false }),
                Widget.Button(GalleryText.Get("Toggle read-only"), () => editor.Options = editor.Options with
                {
                    Flags = (editor.Options.Flags & UiInputTextFlags.ReadOnly) == 0 ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None
                }),
                Widget.Button(GalleryText.Get("Clear notes"), () => _notes.Value = string.Empty),
                Widget.Button(GalleryText.Get("Kerning and mixed-script example"), () => _notes.Value = "AV office\nabc אב 123\n"
                    + GalleryText.Get("Sample text and") + " e\u0301\nA \u202Bאב " + GalleryText.Get("Bidi sample character") + " גד\u202C Z"),
                Widget.Button(GalleryText.Get("Toggle required label"), () => memoLabel.Options = memoLabel.Options with { Required = !memoLabel.Options.Required }),
                Widget.Button(GalleryText.Get("Change label size"), () => memoLabel.Options = memoLabel.Options with { Size = (UiLabelSize)(((int)memoLabel.Options.Size + 1) % 3) }),
                Widget.Button(GalleryText.Get("Toggle label weight"), () => memoLabel.Options = memoLabel.Options with { Semibold = !memoLabel.Options.Semibold }),
                Widget.Button(GalleryText.Get("Toggle label availability"), () => memoLabel.Options = memoLabel.Options with { Disabled = !memoLabel.Options.Disabled }),
                Widget.Button(GalleryText.Get("Toggle long label"), () => memoLabel.Text = memoLabel.Text == GalleryText.Get("Notes")
                    ? GalleryText.Get("Enter your notes. This long label wraps within the allotted width. Select it to focus the notes field below.")
                    : GalleryText.Get("Notes"))),
            Widget.Text(() => string.Format(GalleryText.Get("Note length: {0}"), _notes.Value.Length)),
            Widget.Text(() => layoutSummary.Value),
            Widget.Text(GalleryText.Get("Use Tab or Shift+Tab to move and Ctrl+Z to undo. The wrap and read-only buttons change how the notes editor behaves."))));
        var memoFactory = memoSample.Source;
        memoSample.BindSource(() => (_notes.Value, editor.Options, Label : memoLabel.Text, LabelOptions : memoLabel.Options), state =>
        {
            var wrap = state.Options.Wrap is { } value ? GallerySample.Boolean(value) : "null";
            var flags = string.Join(" | ", state.Options.Flags.ToString().Split(", ").Select(flag => "UiInputTextFlags." + flag));
            var geometry = state.Options.TextGeometricTransform is { } transform
                ? $"new({GallerySample.Number(transform.ScaleX)}, {GallerySample.Number(transform.SkewX)})" : "null";
            return $"var _notes = new UiState<string>({GallerySample.String(state.Value)});\n\n" + editorDefinition.Source
                + "\nvar textLayout = new UiTextInputLayoutState();\nvar layoutSummary = new UiState<string>(string.Empty);\n"
                + "void ReportLayout()\n{\n    if (textLayout.Result is { } layout)\n        layoutSummary.Value = string.Format("
                + GallerySample.String(GalleryText.Get("Visual lines: {0}")) + ", layout.Lines.Count);\n}\n"
                + $"\neditor.Options = new UiMultilineInputOptions {{ Flags = {flags}, Wrap = {wrap},\n"
                + $"    Placeholder = {GallerySample.String(state.Options.Placeholder)}, Invalid = {GallerySample.Boolean(state.Options.Invalid)},\n"
                + $"    TextGeometricTransform = {geometry}, TextLayoutState = textLayout, OnTextLayout = ReportLayout }};\n\n"
                + labelDefinition.Source + $"\nmemoLabel.Text = {GallerySample.String(state.Label)};\n"
                + $"memoLabel.Options = new UiLabelOptions(Required : {GallerySample.Boolean(state.LabelOptions.Required)}, Disabled : {GallerySample.Boolean(state.LabelOptions.Disabled)},\n"
                + $"    Size : UiLabelSize.{state.LabelOptions.Size}, Semibold : {GallerySample.Boolean(state.LabelOptions.Semibold)});\n\n" + memoFactory;
        });
        Samples = [nameSample, memoSample];
        _root = Dux.Column(new(Spacing : 16, MainAxisSize : UiMainAxisSize.Min),
            Widget.Text(GalleryText.Get("Name input and validation"), UiTextRole.Subtitle), nameSample,
            Widget.Text(GalleryText.Get("Notes editor and linked label"), UiTextRole.Subtitle), memoSample);
        OwnChild("root", _root);
    }
    protected override IUiView Build(UiBuildContext context) => context.Child("root", () => _root);
}
