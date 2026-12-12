using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget TextWithLayout(string text, Material3TextLayoutOptions layout, UiTextDefaults style = default)
        => CreateLayoutParagraph([new(text ?? string.Empty)], layout, paragraphStyle: style);

    public static UiWidget TextWithLayout(Func<string> text, Material3TextLayoutOptions layout, UiTextDefaults style = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return CreateLayoutParagraph([], layout, text, style);
    }

    public static UiWidget TextWithLayout(Material3TextSpan[] spans, Material3TextLayoutOptions layout)
        => CreateLayoutParagraph(CreateInlineRuns(spans), layout);

    public static UiWidget TextWithLayout(string text, Material3TextStyleRange[] ranges, Material3TextLayoutOptions layout)
        => CreateLayoutParagraph(Material3TextStyleRange.Resolve(text, ranges), layout);

    public static UiWidget TextWithLayout(string text, Material3TextLink[] links, Material3TextLayoutOptions layout,
        Material3TextStyleRange[]? ranges = null)
    {
        var paragraph = ResolveParagraphOptions(layout);
        return CreateLinkedParagraph(text, links, ranges, layout.SoftWrap, rightToLeft: false, paragraph,
            ObserveParagraphLayout(layout), ResolveParagraphRanges(layout), layout.ForegroundProvider);
    }

    private static UiInlineText CreateLayoutParagraph(UiInlineTextRun[] runs, Material3TextLayoutOptions layout,
        Func<string>? getText = null, UiTextDefaults? paragraphStyle = null)
    {
        var paragraph = ResolveParagraphOptions(layout);
        if (layout.ForegroundProvider is not null && paragraphStyle is { } style)
            paragraphStyle = style with { Color = null };
        return CreateInlineParagraph(runs, layout.SoftWrap, rightToLeft: false, paragraph: paragraph, getText: getText,
            paragraphStyle: paragraphStyle, observeLayout: ObserveParagraphLayout(layout), paragraphRanges: ResolveParagraphRanges(layout),
            foreground: layout.ForegroundProvider);
    }

    private static UiParagraphStyleInterval<UiInlineParagraphRangeStyle>[]? ResolveParagraphRanges(Material3TextLayoutOptions layout)
    {
        if (layout.ParagraphRanges is not { Length: > 0 } ranges)
            return null;
        var resolved = new UiParagraphStyleInterval<UiInlineParagraphRangeStyle>[ranges.Length];
        for (var index = 0; index < ranges.Length; index++)
        {
            var (start, end, style) = ranges[index];
            if (style is null || style.Alignment is { } alignment && !Enum.IsDefined(alignment) ||
                style.LineHeight is { } height && (!float.IsFinite(height) || height <= 0))
                throw new ArgumentException("Paragraph ranges require a style with valid alignment and positive finite line height.", nameof(layout));
            var (rightToLeft, resolveDirection) = UnicodeParagraphDirection.Resolve((UiTextParagraphDirection)style.TextDirection, null);
            if (style.TextMotion is { } motion && !Enum.IsDefined(motion))
                throw new ArgumentOutOfRangeException(nameof(layout), "A paragraph text motion must be Static or Animated.");
            var paragraph = new UiInlineParagraphStyle(style.Alignment is UiParagraphAlignment.Unspecified ? null : style.Alignment,
                rightToLeft, resolveDirection, style.LineHeight, ResolveLineHeightStyle(style.LineHeightStyle), ResolveIndent(style.Indent),
                IncludeFontPadding: style.IncludeFontPadding, Wrapping: ResolveRangeWrapping(layout, style), TextMotion: style.TextMotion);
            resolved[index] = new(start, end, new(paragraph));
        }
        return resolved;
    }

    private static UiParagraphWrapping? ResolveRangeWrapping(Material3TextLayoutOptions layout, Material3TextParagraphStyle style)
    {
        if (style.LineBreak is null && style.Hyphens is null && style.HyphenationLocale is null)
            return null;
        return ResolveParagraphWrapping(style.LineBreak, style.Hyphens ?? layout.Hyphens,
            style.HyphenationLocale ?? layout.HyphenationLocale, layout.BreakStrategy, honorAuthoredSoftHyphens: true,
            inheritLineBreak: style.LineBreak is null,
            inheritHyphenation: style.Hyphens is null && style.HyphenationLocale is null);
    }

    private static UiParagraphLayoutObserver? ObserveParagraphLayout(Material3TextLayoutOptions layout)
        => layout.LayoutState is not null || layout.OnTextLayout is not null ? new(layout.LayoutState, layout.OnTextLayout) : null;

    private static UiInlineParagraphOptions ResolveParagraphOptions(Material3TextLayoutOptions layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.MinLines < 1 || layout.MaxLines < layout.MinLines || !Enum.IsDefined(layout.Overflow) ||
            !Enum.IsDefined(layout.Alignment) || !Enum.IsDefined(layout.BreakStrategy) || !Enum.IsDefined(layout.Hyphens))
            throw new ArgumentOutOfRangeException(nameof(layout), "Text layout requires valid alignment and overflow with 1 <= MinLines <= MaxLines.");
        var overflow = layout.Overflow switch
        {
            Material3TextOverflow.Clip => UiInlineTextOverflow.Clip,
            Material3TextOverflow.Ellipsis => UiInlineTextOverflow.Ellipsis,
            Material3TextOverflow.StartEllipsis => UiInlineTextOverflow.StartEllipsis,
            Material3TextOverflow.MiddleEllipsis => UiInlineTextOverflow.MiddleEllipsis,
            Material3TextOverflow.Visible => UiInlineTextOverflow.Visible,
            _ => throw new ArgumentOutOfRangeException(nameof(layout))
        };
        var autoSizePolicy = layout.AutoSizePolicy;
        if (layout.FontSizeCandidates is { } candidates)
        {
            if (autoSizePolicy is not null || candidates.Length == 0 || Array.Exists(candidates, size => !float.IsFinite(size) || size <= 0))
                throw new ArgumentOutOfRangeException(nameof(layout), "Font size candidates must be positive and finite and cannot be combined with a policy.");
            var descending = candidates.Distinct().OrderDescending().ToArray();
            autoSizePolicy = scope =>
            {
                foreach (var candidate in descending)
                    if (scope.Measure(candidate).Fits)
                        return candidate;
                return descending[^1];
            };
        }
        if (layout.AutoSize is not null && autoSizePolicy is not null)
            throw new ArgumentException("Use only one automatic font sizing option.", nameof(layout));
        var autoSize = layout.AutoSize is { } size ? new UiInlineTextAutoSize(size.MinFontSize, size.MaxFontSize, size.StepSize) : (UiInlineTextAutoSize?)null;
        var wrapping = ResolveParagraphWrapping(layout.LineBreak, layout.Hyphens, layout.HyphenationLocale, layout.BreakStrategy,
            honorAuthoredSoftHyphens: true, inheritLineBreak: layout.LineBreak is null && layout.BreakStrategyOverride is null,
            inheritHyphenation: layout.HyphensOverride is null && layout.HyphenationLocale is null);
        if (layout.RightToLeft.HasValue && layout.TextDirection != Material3TextDirection.Unspecified)
            throw new ArgumentException("Specify either TextDirection or RightToLeft.", nameof(layout));
        var (rightToLeft, resolveDirection) = UnicodeParagraphDirection.Resolve(
            (UiTextParagraphDirection)layout.TextDirection, layout.RightToLeft);
        return new(layout.MinLines, layout.MaxLines ?? int.MaxValue, overflow, layout.Alignment, rightToLeft,
            autoSize, ResolveLineHeightStyle(layout.LineHeightStyle), ResolveIndent(layout.Indent), wrapping, AutoSizePolicy: autoSizePolicy,
            ResolveDirection: resolveDirection, IncludeFontPadding: layout.FontPadding);
    }

    private static UiParagraphLineHeightStyle? ResolveLineHeightStyle(Material3LineHeightStyle? style) => style is null ? null
        : new(style.Alignment, style.Trim, style.Mode, style.TopRatio);

    private static UiParagraphIndent? ResolveIndent(Material3TextIndent? indent) => indent is null ? null
        : new(indent.FirstLine, indent.RestLine, indent.FirstLineUnit, indent.RestLineUnit);

    /// <summary>Creates the wrapping rules used by Material text and editor paragraphs.</summary>
    public static UiParagraphWrapping ParagraphWrapping(Material3LineBreakOptions? lineBreak = null,
        Material3Hyphens hyphens = Material3Hyphens.None, string? hyphenationLocale = null,
        UiParagraphBreakStrategy strategy = UiParagraphBreakStrategy.Simple) =>
        ResolveParagraphWrapping(lineBreak, hyphens, hyphenationLocale, strategy, honorAuthoredSoftHyphens: false);

    private static UiParagraphWrapping ResolveParagraphWrapping(Material3LineBreakOptions? lineBreak,
        Material3Hyphens hyphens, string? hyphenationLocale, UiParagraphBreakStrategy strategy, bool honorAuthoredSoftHyphens,
        bool inheritLineBreak = false, bool inheritHyphenation = false)
    {
        if (!Enum.IsDefined(hyphens))
            throw new ArgumentOutOfRangeException(nameof(hyphens));
        var (breakStrategy, findBreaks) = MaterialLineBreaks.Resolve(lineBreak, strategy);
        var automatic = hyphens == Material3Hyphens.Auto;
        return new(breakStrategy)
        {
            FindBreaks = findBreaks,
            Hyphenate = automatic || honorAuthoredSoftHyphens
                ? MaterialHyphenationEdits.Resolve(automatic, hyphenationLocale ?? lineBreak?.Locale) : null,
            HyphenationOnlyWithAuthoredMark = !automatic && honorAuthoredSoftHyphens,
            IgnoreAuthoredSoftHyphens = !automatic && !honorAuthoredSoftHyphens,
            SuppressNativeHyphens = true,
            UseAddressWordBreaks = true,
            ResolveBidiIsolates = UnicodeParagraphDirection.ResolveBidiIsolates,
            InheritLineBreak = inheritLineBreak,
            InheritHyphenation = inheritHyphenation,
        };
    }
}
