namespace Duxel.Core;

public readonly record struct UiCodeViewOptions(bool Wrap = true, bool LineNumbers = true, int? MaximumVisibleLines = 32, bool InitiallyExpanded = true, bool ShowToolbar = true)
{
    public UiCodeViewOptions() : this(true, true, 32, true, true) { }
    /// <summary>Syntax palette for the displayed source.</summary>
    public UiCodeLanguage Language { get; init; }

    internal void Validate()
    {
        if (!Enum.IsDefined(Language)) throw new ArgumentOutOfRangeException(nameof(Language));
        if (MaximumVisibleLines is <= 0) throw new ArgumentOutOfRangeException(nameof(MaximumVisibleLines));
    }
}

public sealed record UiCodeViewLabels(string Title, string LineCountFormat, string Wrap, string LineNumbers,
    string ShowAll, string Copy, string Copied, string AccessibleName)
{
    public string ContextMenuName { get; init; } = "Text actions";
    public string CopySelection { get; init; } = "Copy";
    public string SelectAll { get; init; } = "Select All";

    public static UiCodeViewLabels Default { get; } = new("C# 소스", "{0}줄", "줄바꿈",
        "줄 번호", "전체 표시", "소스 복사", "복사됨", "C# 예제 소스")
    {
        ContextMenuName = "텍스트 명령",
        CopySelection = "복사",
        SelectAll = "모두 선택"
    };
}

public readonly record struct UiCodeViewMetrics(int MeasurementBuilds, int PaintBuilds, int SyntaxParses);

/// <summary>A selectable, read-only code block with cached syntax, line numbers and shared text navigation.</summary>
public sealed class UiCodeView : UiWidget
{
    private string _code;
    private UiCodeViewOptions _options;
    private bool _expanded;
    internal UiCodeDocument Document { get; private set; }
    internal readonly UiMultilineInputOwner Owner = new();
    internal readonly UiVisualTextVariants Measurements = new();
    internal readonly UiVisualTextLines IndependentPaintLines = new();
    internal SelectionPopup? SelectionMenu { get; set; }
    internal readonly UiCodeLineNumbers Numbers = new();

    public string Code
    {
        get => _code;
        set
        {
            ThrowIfDisposed();
            var normalized = Normalize(value);
            if (_code == normalized) return;
            ThrowIfBuilding();
            _code = normalized;
            Numbers.Update(_code);
            Owner.ClearLines();
            RequestRebuild();
        }
    }
    public UiCodeViewOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed(); value.Validate();
            if (_options == value) return;
            ThrowIfBuilding();
            if (_options.Language != value.Language)
            {
                Document = new(value.Language);
                Owner.ClearLines();
                Measurements.Clear();
                IndependentPaintLines.Clear();
            }
            _options = value;
            RequestRebuild();
        }
    }
    public UiCodeViewLabels Labels { get; }

    public UiCodeView(string code, UiCodeViewOptions? options = null) : this(code, options, UiCodeViewLabels.Default) { }

    public UiCodeView(string code, UiCodeViewOptions? options, UiCodeViewLabels labels)
    {
        Labels = labels ?? throw new ArgumentNullException(nameof(labels));
        _code = Normalize(code);
        _options = options ?? new();
        _options.Validate();
        Document = new(_options.Language);
        _expanded = _options.InitiallyExpanded;
        Numbers.Update(_code);
    }
    internal bool Expanded => _expanded;
    public UiCodeViewMetrics Metrics => new(Measurements.Builds, IndependentPaintLines.Builds, Document.ParseCount);
    private static string Normalize(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (code.Length > 1_048_576) throw new ArgumentOutOfRangeException(nameof(code));
        return code.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }
    protected override IUiView Build(UiBuildContext context) => context.Child<UiWidget>("root", () =>
    {
        var source = Dux.Stack(new UiStackOptions(), new Surface(this),
            Dux.Positioned(new UiCopyButton(() => Code, Labels.Copy, Labels.Copied), new(Right : 8, Top : 8)));
        if (!Options.ShowToolbar) return source;
        return Dux.Column(new(Spacing : 8, MainAxisSize : UiMainAxisSize.Min, CrossAxisAlignment : UiCrossAxisAlignment.Stretch),
            Dux.Wrap(new(Spacing : 12, RunSpacing : 8, CrossAlignment : UiWrapCrossAlignment.Center),
                new UiFluentSubtitle2(Labels.Title),
                new UiFluentDynamicCaption1(() => string.Format(System.Globalization.CultureInfo.CurrentCulture, Labels.LineCountFormat, Numbers.Count)),
                new UiToggle<bool, UiBooleanToggleValue, UiSpaceButtonBehavior, UiSkinSwitchPresentation>(
                    Labels.Wrap, new(() => Options.Wrap, value => Options = Options with { Wrap = value })),
                new UiToggle<bool, UiBooleanToggleValue, UiSpaceButtonBehavior, UiSkinSwitchPresentation>(
                    Labels.LineNumbers, new(() => Options.LineNumbers, value => Options = Options with { LineNumbers = value })),
                new UiToggle<bool, UiBooleanToggleValue, UiSpaceButtonBehavior, UiSkinSwitchPresentation>(
                    Labels.ShowAll, new(() => _expanded, value => { _expanded = value; RequestRebuild(); }))), source);
    });
    private protected override void ReleaseOwnedResources()
    {
        if (SelectionMenu is { } popup)
        {
            popup.Input.Entrance?.Reset();
            popup.Input.ScrollOwner.Release();
            SelectionMenu = null;
        }
        Owner.Dispose();
        Measurements.Clear();
        IndependentPaintLines.Clear();
        Numbers.Clear();
        base.ReleaseOwnedResources();
    }

    internal sealed class SelectionPopup(UiCodeViewLabels labels)
    {
        internal readonly UiMenuInputState Input = new() { Entrance = new() };
        internal readonly UiMenuOption[] CopyItems = [new("copy", labels.CopySelection)];
        internal readonly UiMenuOption[] SelectAllItems = [new("select-all", labels.SelectAll)];
        internal UiRect Anchor;
        internal string? Source;
        internal UiTextSelection Selection;
    }

    private sealed class Surface(UiCodeView code) : UiControlWidget
    {
        protected override UiVector2 MeasureContent(UiControlContext context) => context.MeasureCodeView(code);
        protected override void RenderControl(UiImmediateContext ui) => ui.RenderCodeView(code, PrimaryInputId("code-source"));
    }
}

public readonly partial struct UiControlContext
{
    internal UiVector2 MeasureCodeView(UiCodeView code) => _ui.MeasureCodeView(code);
}
