namespace Duxel.Core;

public enum UiInlineTextWeight
{
    Regular, Semibold, Bold
}

/// <summary>A literal span. Use Markdown or Code explicitly to parse formatted content.</summary>
public readonly record struct UiInlineTextRun(string Text, UiInlineTextWeight Weight = UiInlineTextWeight.Regular)
{
    /// <summary>Override the label's foreground for this span. System high contrast still takes priority.</summary>
    public UiColor? Color { get; init; }

    internal UiStyledTextFlags Flags { get; init; }
    internal UiCodeToken Token { get; init; }
    internal bool CodeScript { get; init; }
    internal UiTextDefaults? Defaults { get; init; }
    internal UiInlineLinkStyle? LinkStyle { get; init; }

    /// <summary>Read emphasis, strikethrough and code from a Markdown label. Link captions are passive.</summary>
    public static UiInlineTextRun[] Markdown(string markdown)
    {
        var document = new UiMarkdownDocument(markdown);
        if (document.Images.Count != 0 || document.Tables.Count != 0)
            throw new ArgumentException("Use MarkdownView for images and tables.", nameof(markdown));
        var spans = new List<UiInlineTextRun>();
        foreach (var run in document.Runs)
        {
            if (run.Syntax || run.Display.Length == 0) continue;
            var flags = run.Style.Flags;
            var weight = (flags & UiStyledTextFlags.Bold) != 0 ? UiInlineTextWeight.Bold : UiInlineTextWeight.Regular;
            spans.Add(new(run.Display, weight)
            {
                Flags = flags & (UiStyledTextFlags.Italic | UiStyledTextFlags.Strike | UiStyledTextFlags.Code)
            });
        }
        return spans.ToArray();
    }

    /// <summary>Highlight a snippet with the same language and theme as CodeView, inside a wrapping label.</summary>
    public static UiInlineTextRun[] Code(string source, UiCodeLanguage language = UiCodeLanguage.CSharp)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (language is not (UiCodeLanguage.CSharp or UiCodeLanguage.Yaml))
            throw new ArgumentOutOfRangeException(nameof(language));
        var code = new UiCodeDocument(language);
        code.Prepare(source, -1);
        return code.Runs.Select(run => new UiInlineTextRun(run.Display)
        {
            Token = run.Style.CodeToken,
            CodeScript = run.Style.CodeScript
        }).ToArray();
    }
}

public static partial class Dux
{
    /// <summary>One accessible label containing literal, colored, Markdown or code spans.</summary>
    public static UiInlineText InlineText(IReadOnlyList<UiInlineTextRun> runs, bool wrap = true, UiColor? color = null) =>
        new(runs, wrap, color);

    /// <summary>Display inline Markdown at its natural height, without an editor frame or inner scrollbar.</summary>
    public static UiInlineText MarkdownLabel(string markdown, bool wrap = true, UiColor? color = null) =>
        new(UiInlineTextRun.Markdown(markdown), wrap, color);
}

/// <summary>One Body1 text root with retained, mixed-weight wrapping and passive accessibility.</summary>
[UiComponent("InlineText", UiComponentExposure.Infrastructure)]
public class UiInlineText : UiControlWidget
{
    private readonly UiInlineTextSource _source;
    private readonly UiInlineLinkSet? _links;
    private readonly Func<string>? _getText;
    private readonly UiParagraphLayoutObserver? _observeLayout;
    // Nested scroll and flex containers may measure a probe width at each level.
    private readonly UiVisualTextVariants _layouts = new(capacity: 4);
    private bool _wrap;
    private bool _declaredRightToLeft;
    private UiColor? _color;
    private UiItemHorizontalAlign _horizontalAlignment;
    private string? _accessibilityIdentity;

    public UiInlineText(IReadOnlyList<UiInlineTextRun> runs, bool wrap = true, UiColor? color = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Parent)
        : this(runs, wrap, color, identity, UiStyledTextFlags.None) { }

    internal UiInlineText(IReadOnlyList<UiInlineTextRun> runs, bool wrap, UiColor? color,
        UiWidgetIdentity identity, UiStyledTextFlags baseFlags, bool inheritTextDefaults = false, UiInlineLinkSet? links = null,
        UiInlineParagraphOptions? paragraph = null, Func<string>? getText = null, UiTextDefaults? paragraphStyle = null,
        UiParagraphLayoutObserver? observeLayout = null,
        UiParagraphStyleInterval<UiInlineParagraphRangeStyle>[]? paragraphRanges = null) : base(identity)
    {
        _source = new(baseFlags, inheritTextDefaults, paragraph, paragraphStyle, paragraphRanges);
        if (getText is null)
            _source.Replace(runs);
        _links = links;
        _getText = getText;
        _observeLayout = observeLayout;
        _wrap = wrap;
        _color = color;
    }

    /// <summary>The immutable snapshot owned by this widget. Replacing it invalidates layout.</summary>
    public IReadOnlyList<UiInlineTextRun> Runs
    {
        get
        {
            ThrowIfDisposed();
            return _source.InlineRuns;
        }
        set
        {
            ThrowIfDisposed();
            ThrowIfBuilding();
            if (_links is not null)
                throw new InvalidOperationException("Text with links has fixed source ranges.");
            if (_source.Replace(value))
                RequestRebuild();
        }
    }

    public string Text
    {
        get
        {
            ThrowIfDisposed();
            return _source.Source;
        }
    }
    public bool Wrap
    {
        get => _wrap;
        set
        {
            ThrowIfDisposed();
            if (_wrap == value)
                return;
            ThrowIfBuilding();
            _wrap = value;
            RequestRebuild();
        }
    }

    /// <summary>Sets paragraph bidi direction. HorizontalAlignment controls physical line alignment independently.</summary>
    public bool RightToLeft
    {
        get
        {
            ThrowIfDisposed();
            return _source.RightToLeft;
        }
        set
        {
            ThrowIfDisposed();
            if (_declaredRightToLeft == value)
                return;
            ThrowIfBuilding();
            _declaredRightToLeft = value;
            _source.SetRightToLeft(value);
            RequestRebuild();
        }
    }

    public UiItemHorizontalAlign HorizontalAlignment
    {
        get => _horizontalAlignment;
        set
        {
            ThrowIfDisposed();
            if ((uint)value > (uint)UiItemHorizontalAlign.Right)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_horizontalAlignment == value)
                return;
            ThrowIfBuilding();
            _horizontalAlignment = value;
            RequestRebuild();
        }
    }

    public UiColor? Color
    {
        get => _color;
        set
        {
            ThrowIfDisposed();
            if (_color == value)
                return;
            ThrowIfBuilding();
            _color = value;
            RequestRebuild();
        }
    }

    /// <summary>Supplies the default foreground during drawing, before per-span colors are applied.</summary>
    public Func<UiColor>? ForegroundProvider { get; init; }

    internal UiVisualTextLines VisualLines => _layouts.Latest;
    internal bool HasAuthoredParagraphRanges => _source.HasAuthoredParagraphRanges;
    internal int LayoutBuilds => _layouts.Builds;
    protected override bool CanRetainMeasurement => _getText is null;
    internal override bool AllowsContentOverflow => _source.Paragraph is { Overflow: UiInlineTextOverflow.Visible };
    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        PrepareSource(context);
        return context.MeasureInlineText(_source, ChooseLayout(context), _wrap);
    }
    protected override void RenderControl(UiImmediateContext ui)
    {
        var context = new UiControlContext(ui);
        PrepareSource(context);
        var alignment = _source.Paragraph?.PhysicalAlignment(_source.RightToLeft) ?? HorizontalAlignment;
        ui.RenderInlineText(_source, ChooseLayout(context), _wrap, _color,
            ref _accessibilityIdentity, alignment: alignment, links: _links, observeLayout: _observeLayout, foreground: ForegroundProvider);
        if (_links?.TakeStyleChange() is not { } change || change == UiInlineLinkStyle.Change.None || IsDisposed)
            return;
        if (change == UiInlineLinkStyle.Change.Layout)
        {
            _source.InvalidateStyleLayout();
            RequestRebuild();
        }
        else
            RequestFrame();
    }

    private UiVisualTextLines ChooseLayout(UiControlContext context)
        => _layouts.ForWidth(_wrap || _source.Paragraph.HasValue ? context.InlineTextLayoutWidth : 0,
            _source.Paragraph is { Ellipsis: true } or { UsesAutoSize: true } ? context.LayoutConstraints.MaxHeight : 0);

    private void PrepareSource(UiControlContext context)
    {
        if (_getText is { } getText)
        {
            var text = getText() ?? string.Empty;
            if (text != _source.Source || _source.InlineRuns.Count == 0)
                _source.Replace([new(text)]);
        }
        _source.PrepareParagraph(context, _declaredRightToLeft);
    }

    private protected override void ReleaseOwnedResources()
    {
        _layouts.Clear();
        _source.Clear();
        _links?.Release();
        _observeLayout?.Dispose();
        _accessibilityIdentity = null;
        base.ReleaseOwnedResources();
    }
}

internal sealed class UiInlineTextSource(UiStyledTextFlags baseFlags = UiStyledTextFlags.None, bool inheritTextDefaults = false,
    UiInlineParagraphOptions? paragraph = null, UiTextDefaults? paragraphStyle = null,
    UiParagraphStyleInterval<UiInlineParagraphRangeStyle>[]? paragraphRanges = null) : UiStyledTextSource
{
    internal bool HasAuthoredParagraphRanges { get; } = paragraphRanges is { Length: > 0 };
    internal UiParagraphStyleInterval<UiInlineParagraphRangeStyle>[] ParagraphRanges { get; private set; } = [];
    private readonly UiInlineParagraphOptions? _authoredParagraph = paragraph;
    internal UiInlineParagraphOptions? Paragraph { get; private set; } = paragraph;
    internal float? AutoSizeLineHeight { get; } = paragraphStyle?.LineHeight;
    internal UiStyledTextStyle BaseStyle { get; } = new(Flags : baseFlags)
    {
        Defaults = inheritTextDefaults ? new(ResolveBaseDefaults(paragraph, paragraphStyle)) : null
    };

    private static UiTextDefaults ResolveBaseDefaults(UiInlineParagraphOptions? paragraph, UiTextDefaults? style)
    {
        var validated = style?.Validate() ?? default;
        return paragraph is { UsesAutoSize: true } ? validated with { FontSize = null, LineHeight = null } : validated;
    }

    internal void PrepareParagraph(UiControlContext context, bool? legacyRightToLeft = null,
        bool applyScopedStyle = true)
    {
        var resolved = _authoredParagraph;
        if (inheritTextDefaults && applyScopedStyle)
        {
            var style = paragraphStyle?.Merge(context.TextDefaults) ?? context.TextDefaults;
            if (style.HasParagraphStyle)
            {
                var options = _authoredParagraph ?? new UiInlineParagraphOptions(1, int.MaxValue, UiInlineTextOverflow.Clip,
                    UiParagraphAlignment.Unspecified, legacyRightToLeft == true ? true : null);
                var (rightToLeft, resolveDirection) = UnicodeParagraphDirection.Resolve(
                    style.TextDirection ?? UiTextParagraphDirection.Unspecified, null);
                var explicitDirection = options.RightToLeft.HasValue || options.ResolveDirection is not null;
                resolved = options with
                {
                    Alignment = options.Alignment == UiParagraphAlignment.Unspecified
                        ? style.TextAlign ?? UiParagraphAlignment.Start : options.Alignment,
                    RightToLeft = explicitDirection ? options.RightToLeft : rightToLeft,
                    ResolveDirection = explicitDirection ? options.ResolveDirection : resolveDirection,
                    Indent = options.Indent ?? style.TextIndent,
                    LineHeightStyle = options.LineHeightStyle ?? style.LineHeightStyle,
                    IncludeFontPadding = options.IncludeFontPadding ?? style.IncludeFontPadding,
                    Wrapping = _authoredParagraph.HasValue ? options.Wrapping.WithDefaults(style.ParagraphWrapping)
                        : style.ParagraphWrapping.GetValueOrDefault()
                };
            }
        }
        if (Paragraph != resolved)
        {
            Paragraph = resolved;
            InvalidateStyleLayout();
        }
        SetRightToLeft(resolved.HasValue ? resolved.Value.RightToLeft ?? context.RightToLeft : legacyRightToLeft ?? context.RightToLeft);
    }
    internal bool RightToLeft
    {
        get; private set;
    }

    internal void SetRightToLeft(bool value)
    {
        if (RightToLeft == value)
            return;
        RightToLeft = value;
        _revision++;
        InvalidateStyleLayout();
        ReleaseProjection();
    }
    private IReadOnlyList<UiInlineTextRun> _inlineRuns = Array.AsReadOnly(Array.Empty<UiInlineTextRun>());
    private UiStyledSourceRun[] _runs = [];
    private string _source = string.Empty;
    private long _revision;
    private long _layoutRevision;
    internal IReadOnlyList<UiInlineTextRun> InlineRuns => _inlineRuns;
    internal override long Revision => _revision;
    internal override long StyleLayoutRevision => _layoutRevision;
    internal void InvalidateStyleLayout() => _layoutRevision++;
    internal override string Source => _source;
    internal override IReadOnlyList<UiStyledSourceRun> Runs => _runs;
    internal override UiSourceTextRange? ActiveBlock => null;
    internal override UiStyledTextSource Composition
        => throw new NotSupportedException("Literal inline text is not an editable composition source.");

    internal bool Replace(IReadOnlyList<UiInlineTextRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        var snapshot = new UiInlineTextRun[runs.Count];
        var length = 0;
        for (var i = 0; i < snapshot.Length; i++)
        {
            var run = runs[i];
            ArgumentNullException.ThrowIfNull(run.Text);
            if ((uint)run.Weight > (uint)UiInlineTextWeight.Bold)
                throw new ArgumentOutOfRangeException(nameof(runs), "Inline text requires a supported face.");
            run.Defaults?.Validate();
            snapshot[i] = run;
            length = checked(length + run.Text.Length);
        }
        if (_inlineRuns.SequenceEqual(snapshot))
            return false;
        var source = new System.Text.StringBuilder(length);
        var styled = new List<UiStyledSourceRun>(snapshot.Length);
        foreach (var run in snapshot)
        {
            if (run.Text.Length == 0)
                continue;
            var flags = run.Weight switch
            {
                UiInlineTextWeight.Regular => UiStyledTextFlags.None,
                UiInlineTextWeight.Semibold => UiStyledTextFlags.Semibold,
                UiInlineTextWeight.Bold => UiStyledTextFlags.Bold,
                _ => throw new InvalidOperationException("Inline face was not validated.")
            };
            var style = BaseStyle with
            {
                Flags = flags | baseFlags | run.Flags,
                CodeToken = run.Color.HasValue ? UiCodeToken.None : run.Token,
                CodeScript = run.CodeScript,
                Defaults = run.LinkStyle is { } link ? new(run.Defaults ?? default, link)
                    : run.Color is { } color ? new(new UiTextDefaults(Weight: run.Weight switch
                    {
                        UiInlineTextWeight.Bold => UiTextWeight.Bold,
                        UiInlineTextWeight.Semibold => UiTextWeight.Semibold,
                        _ => UiTextWeight.Regular
                    }, Color: color))
                    : run.Defaults is { } defaults && defaults != default ? new(defaults) : BaseStyle.Defaults
            };
            if (styled.Count > 0 && styled[^1].Style == style)
            {
                var previous = styled[^1];
                styled[^1] = previous with
                {
                    Source = previous.Source with
                    {
                        Length = checked(previous.Source.Length + run.Text.Length)
                    }
                };
            }
            else
                styled.Add(new(new(source.Length, run.Text.Length), string.Empty, style, Syntax: false));
            source.Append(run.Text);
        }
        var literal = source.ToString();
        var normalized = paragraphRanges is { Length: > 0 }
            ? UiParagraphStyleInterval<UiInlineParagraphRangeStyle>.Resolve(literal, paragraphRanges,
                static (child, parent) => child.NestIn(parent)) : [];
        var boundaries = System.Globalization.StringInfo.ParseCombiningCharacters(literal);
        for (var i = 0; i < styled.Count; i++)
        {
            var run = styled[i];
            if (i > 0 && Array.BinarySearch(boundaries, run.Source.Start) < 0)
                throw new ArgumentException("An inline style change cannot split a Unicode text element.", nameof(runs));
            styled[i] = run with
            {
                Display = literal.Substring(run.Source.Start, run.Source.Length)
            };
        }
        _inlineRuns = Array.AsReadOnly(snapshot);
        ParagraphRanges = normalized;
        _source = literal;
        _runs = styled.ToArray();
        _revision++;
        InvalidateStyleLayout();
        ReleaseProjection();
        return true;
    }

    internal override void Prepare(string source, int activeIndex, bool preserveActiveBlock = false)
    {
        if (!string.Equals(source, _source, StringComparison.Ordinal) || activeIndex >= 0 || preserveActiveBlock)
            throw new InvalidOperationException("Literal inline layout must use its owned source without an editing block.");
    }

    internal void Clear()
    {
        _inlineRuns = Array.AsReadOnly(Array.Empty<UiInlineTextRun>());
        ParagraphRanges = [];
        _source = string.Empty;
        _runs = [];
        _revision++;
        InvalidateStyleLayout();
        ReleaseProjection();
    }
}
