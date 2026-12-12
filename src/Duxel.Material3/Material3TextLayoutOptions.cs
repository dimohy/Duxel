using Duxel.Core;

namespace Duxel.Material3;

public enum Material3TextOverflow { Clip, Ellipsis, StartEllipsis, MiddleEllipsis, Visible }
public enum Material3Hyphens { None, Auto }
public enum Material3TextDirection
{
    Unspecified = (int)UiTextParagraphDirection.Unspecified,
    Ltr = (int)UiTextParagraphDirection.Ltr,
    Rtl = (int)UiTextParagraphDirection.Rtl,
    Content = (int)UiTextParagraphDirection.Content,
    ContentOrLtr = (int)UiTextParagraphDirection.ContentOrLtr,
    ContentOrRtl = (int)UiTextParagraphDirection.ContentOrRtl,
}
public enum Material3LineBreakPreset { Simple, Heading, Paragraph }
public enum Material3LineBreakStrictness { Default, Loose, Normal, Strict }
public enum Material3LineBreakWordStyle { Default, Phrase }

/// <summary>Paragraph line limits, wrapping, alignment and optional base direction.</summary>
[UiDslOptions]
public sealed record Material3TextLayoutOptions(bool SoftWrap = true, int MinLines = 1, int? MaxLines = null,
    Material3TextOverflow Overflow = Material3TextOverflow.Clip, UiParagraphAlignment Alignment = UiParagraphAlignment.Unspecified,
    bool? RightToLeft = null)
{
    /// <summary>Receives the latest immutable paragraph layout.</summary>
    [UiDslOptions] public UiParagraphLayoutState? LayoutState { get; init; }
    /// <summary>Runs after a changed paragraph layout has been published.</summary>
    [UiDslOptions] public Action? OnTextLayout { get; init; }

    /// <summary>Reads the base foreground when drawing. Individual spans can still specify their own color.</summary>
    [UiDslOptions] public Func<UiColor>? ForegroundProvider { get; init; }
    /// <summary>Sets a fixed direction or resolves each paragraph from its first strong character.</summary>
    [UiDslOptions] public Material3TextDirection TextDirection { get; init; }
    /// <summary>Chooses the largest configured font size that fits the paragraph.</summary>
    [UiDslOptions] public Material3TextAutoSize? AutoSize { get; init; }
    /// <summary>Tries the largest listed font size first and uses the smallest when none fit.</summary>
    [UiDslOptions] public float[]? FontSizeCandidates { get; init; }
    /// <summary>Chooses a font size using the styled paragraph and its current layout constraints.</summary>
    public UiTextSizePolicy? AutoSizePolicy { get; init; }
    /// <summary>Distributes and trims space between the native font bounds and the chosen line height.</summary>
    [UiDslOptions] public Material3LineHeightStyle? LineHeightStyle { get; init; }
    /// <summary>Fits the fonts' ink bounds at the top of the first line and bottom of the last visible line.</summary>
    [UiDslOptions] public bool IncludeFontPadding
    {
        get => FontPadding ?? false;
        init => FontPadding = value;
    }
    internal bool? FontPadding { get; private init; }
    /// <summary>Offsets the logical leading edge of each hard paragraph and of its wrapped continuation lines.</summary>
    [UiDslOptions] public Material3TextIndent? Indent { get; init; }
    /// <summary>Uses greedy, paragraph-quality or balanced automatic wrapping.</summary>
    [UiDslOptions] public UiParagraphBreakStrategy BreakStrategy
    {
        get => BreakStrategyOverride.GetValueOrDefault();
        init => BreakStrategyOverride = value;
    }
    internal UiParagraphBreakStrategy? BreakStrategyOverride { get; private init; }
    /// <summary>Uses locale-aware line breaking with optional Android-style presets.</summary>
    [UiDslOptions] public Material3LineBreakOptions? LineBreak { get; init; }
    /// <summary>Enables language-specific discretionary hyphens at automatic line breaks.</summary>
    [UiDslOptions] public Material3Hyphens Hyphens
    {
        get => HyphensOverride.GetValueOrDefault();
        init => HyphensOverride = value;
    }
    internal Material3Hyphens? HyphensOverride { get; private init; }
    /// <summary>Language tag for automatic hyphenation. Defaults to the current culture.</summary>
    [UiDslOptions] public string? HyphenationLocale { get; init; }
    /// <summary>Applies paragraph styles to UTF-16 ranges. Each boundary starts a visual paragraph.</summary>
    [UiDslOptions] public Material3TextParagraphRange[]? ParagraphRanges { get; init; }
}

/// <summary>Applies a paragraph style to a half-open range on Unicode text element boundaries.</summary>
[UiDslOptions]
public readonly record struct Material3TextParagraphRange(int Start, int End, Material3TextParagraphStyle Style);

/// <summary>Overrides paragraph settings in a range. The text's base style fills its unspecified settings before nested styles merge.</summary>
[UiDslOptions]
public sealed record Material3TextParagraphStyle(UiParagraphAlignment? Alignment = null,
    Material3TextDirection TextDirection = Material3TextDirection.Unspecified, float? LineHeight = null,
    Material3LineHeightStyle? LineHeightStyle = null, Material3TextIndent? Indent = null, bool? IncludeFontPadding = null)
{
    /// <summary>Overrides the base line break preset, strategy, strictness, or locale for this range.</summary>
    [UiDslOptions] public Material3LineBreakOptions? LineBreak { get; init; }
    /// <summary>Overrides automatic hyphenation. None still honors soft hyphens in the source.</summary>
    [UiDslOptions] public Material3Hyphens? Hyphens { get; init; }
    /// <summary>Overrides the language used for automatic hyphenation in this range.</summary>
    [UiDslOptions] public string? HyphenationLocale { get; init; }
    /// <summary>Chooses regular glyph placement or fractional placement for animated text in this range.</summary>
    [UiDslOptions] public UiTextMotion? TextMotion { get; init; }
}

/// <summary>Sets the locale and optional overrides for the selected line break preset.</summary>
[UiDslOptions]
public sealed record Material3LineBreakOptions(Material3LineBreakPreset? Preset = null,
    UiParagraphBreakStrategy? Strategy = null, Material3LineBreakStrictness? Strictness = null,
    Material3LineBreakWordStyle? WordBreak = null, string? Locale = null);

/// <summary>Candidate font sizes in logical units, starting from MinFontSize in increments of StepSize.</summary>
[UiDslOptions]
public sealed record Material3TextAutoSize(float MinFontSize = 12, float MaxFontSize = 112, float StepSize = .25f);

/// <summary>Controls baseline alignment, outer line spacing, and short line height behavior.</summary>
[UiDslOptions]
public sealed record Material3LineHeightStyle(UiLineHeightAlignment Alignment = UiLineHeightAlignment.Proportional,
    UiLineHeightTrim Trim = UiLineHeightTrim.Both, UiLineHeightMode Mode = UiLineHeightMode.Fixed, float? TopRatio = null);

/// <summary>Independent leading indents for the first and subsequent visual lines.</summary>
[UiDslOptions]
public sealed record Material3TextIndent(float FirstLine = 0, float RestLine = 0,
    UiParagraphIndentUnit FirstLineUnit = UiParagraphIndentUnit.ScaledLogical,
    UiParagraphIndentUnit RestLineUnit = UiParagraphIndentUnit.ScaledLogical);
