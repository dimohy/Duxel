using Duxel.Core;

namespace Duxel.Material3;

public enum Material3TextStyle
{
    DisplayLarge,
    DisplayMedium,
    DisplaySmall,
    HeadlineLarge,
    HeadlineMedium,
    HeadlineSmall,
    TitleLarge,
    TitleMedium,
    TitleSmall,
    BodyLarge,
    BodyMedium,
    BodySmall,
    LabelLarge,
    LabelMedium,
    LabelSmall,
    DisplayLargeEmphasized,
    DisplayMediumEmphasized,
    DisplaySmallEmphasized,
    HeadlineLargeEmphasized,
    HeadlineMediumEmphasized,
    HeadlineSmallEmphasized,
    TitleLargeEmphasized,
    TitleMediumEmphasized,
    TitleSmallEmphasized,
    BodyLargeEmphasized,
    BodyMediumEmphasized,
    BodySmallEmphasized,
    LabelLargeEmphasized,
    LabelMediumEmphasized,
    LabelSmallEmphasized,
}

public enum Material3FontWeight { Regular, Medium, Bold }

/// <summary>Selects the base metrics of the emphasized roles when the theme does not override them.</summary>
public enum Material3TypographyPreset { Standard, Emphasized }

/// <summary>Typeface weight, line height and tracking for a Material 3 text role.</summary>
public readonly record struct Material3TextMetrics(float Size, float LineHeight, float LetterSpacing, Material3FontWeight Weight);

public static class Material3Typography
{
    // Reference type scale from AndroidX Material 3 1.5.0.
    public static Material3TextMetrics GetMetrics(Material3TextStyle style) => style switch
    {
        Material3TextStyle.DisplayLarge => new(57, 64, -0.2f, Material3FontWeight.Regular),
        Material3TextStyle.DisplayMedium => new(45, 52, 0f, Material3FontWeight.Regular),
        Material3TextStyle.DisplaySmall => new(36, 44, 0f, Material3FontWeight.Regular),
        Material3TextStyle.HeadlineLarge => new(32, 40, 0f, Material3FontWeight.Regular),
        Material3TextStyle.HeadlineMedium => new(28, 36, 0f, Material3FontWeight.Regular),
        Material3TextStyle.HeadlineSmall => new(24, 32, 0f, Material3FontWeight.Regular),
        Material3TextStyle.TitleLarge => new(22, 28, 0f, Material3FontWeight.Regular),
        Material3TextStyle.TitleMedium => new(16, 24, 0.2f, Material3FontWeight.Medium),
        Material3TextStyle.TitleSmall => new(14, 20, 0.1f, Material3FontWeight.Medium),
        Material3TextStyle.BodyLarge => new(16, 24, 0.5f, Material3FontWeight.Regular),
        Material3TextStyle.BodyMedium => new(14, 20, 0.2f, Material3FontWeight.Regular),
        Material3TextStyle.BodySmall => new(12, 16, 0.4f, Material3FontWeight.Regular),
        Material3TextStyle.LabelLarge => new(14, 20, 0.1f, Material3FontWeight.Medium),
        Material3TextStyle.LabelMedium => new(12, 16, 0.5f, Material3FontWeight.Medium),
        Material3TextStyle.LabelSmall => new(11, 16, 0.5f, Material3FontWeight.Medium),
        Material3TextStyle.DisplayLargeEmphasized => new(57, 64, 0f, Material3FontWeight.Medium),
        Material3TextStyle.DisplayMediumEmphasized => new(45, 52, 0f, Material3FontWeight.Medium),
        Material3TextStyle.DisplaySmallEmphasized => new(36, 44, 0f, Material3FontWeight.Medium),
        Material3TextStyle.HeadlineLargeEmphasized => new(32, 40, 0f, Material3FontWeight.Medium),
        Material3TextStyle.HeadlineMediumEmphasized => new(28, 36, 0f, Material3FontWeight.Medium),
        Material3TextStyle.HeadlineSmallEmphasized => new(24, 32, 0f, Material3FontWeight.Medium),
        Material3TextStyle.TitleLargeEmphasized => new(22, 28, 0f, Material3FontWeight.Medium),
        Material3TextStyle.TitleMediumEmphasized => new(16, 24, 0.15f, Material3FontWeight.Bold),
        Material3TextStyle.TitleSmallEmphasized => new(14, 20, 0.1f, Material3FontWeight.Bold),
        Material3TextStyle.BodyLargeEmphasized => new(16, 24, 0.15f, Material3FontWeight.Medium),
        Material3TextStyle.BodyMediumEmphasized => new(14, 20, 0.25f, Material3FontWeight.Medium),
        Material3TextStyle.BodySmallEmphasized => new(12, 16, 0.4f, Material3FontWeight.Medium),
        Material3TextStyle.LabelLargeEmphasized => new(14, 20, 0.1f, Material3FontWeight.Bold),
        Material3TextStyle.LabelMediumEmphasized => new(12, 16, 0.5f, Material3FontWeight.Bold),
        Material3TextStyle.LabelSmallEmphasized => new(11, 16, 0.5f, Material3FontWeight.Bold),
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };

    /// <summary>Gets the text style for a Material role, including any override in the given theme.</summary>
    public static UiTextDefaults GetStyle(in UiTheme theme, Material3TextStyle style) => Material.ToTextDefaults(theme, style);
}

public static partial class Material
{
    /// <summary>Provides the selected Material type scale to text without an explicit style.</summary>
    public static UiWidget ProvideTextStyle(UiWidget content, Material3TextStyle style)
    {
        var defaults = ToTextDefaults(style);
        return new MaterialTextStyleScope(content, style, defaults);
    }

    private sealed class MaterialTextStyleScope(UiWidget content, Material3TextStyle style, UiTextDefaults defaults)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        protected override UiContainerOptions ResolveLayoutOptions(UiControlContext context)
            => base.ResolveLayoutOptions(context) with { PropagateMinimumWidth = context.TextDefaults.HasParagraphStyle };

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var scope = context.BeginTextDefaults(Resolve(context.Theme));
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var scope = ui.BeginTextDefaults(Resolve(ui.GetStyle()));
            base.RenderControl(ui);
        }

        private UiTextDefaults Resolve(in UiTheme theme) => Material3Theme.TextRole(theme, style)?.Merge(defaults) ?? defaults;
    }

    internal static UiTextDefaults ToTextDefaults(in UiTheme theme, Material3TextStyle style)
    {
        var defaults = ToTextDefaults(style);
        return Material3Theme.TextRole(theme, style)?.Merge(defaults) ?? defaults;
    }

    private static UiControlTypographyScope BeginMaterialTypography(UiControlContext context,
        Material3TextStyle role, bool hasText = true)
        => context.Immediate.BeginDefaultTypography(ToTextDefaults(context.Theme, role), hasText);

    internal static UiTextDefaults ToTextDefaults(Material3TextStyle style)
    {
        var metrics = Material3Typography.GetMetrics(style);
        return new UiTextDefaults(metrics.Size, metrics.LineHeight,
            metrics.Weight switch
            {
                Material3FontWeight.Regular => UiTextWeight.Regular,
                Material3FontWeight.Medium => UiTextWeight.Medium,
                _ => UiTextWeight.Bold,
            }) { LetterSpacing = metrics.LetterSpacing };
    }

    /// <summary>Merges only the supplied typography values and retains the enclosing defaults.</summary>
    public static UiWidget ProvideTextStyle(UiWidget content, UiTextDefaults style) => new UiTextDefaultsProvider(content, style);

    /// <summary>Provides paragraph defaults, including line breaking and hyphenation, to descendant text and editors.</summary>
    public static UiWidget ProvideTextStyle(UiWidget content, Material3TextParagraphStyle paragraphStyle, UiTextDefaults style = default)
    {
        ArgumentNullException.ThrowIfNull(paragraphStyle);
        var wrapping = style.ParagraphWrapping;
        if (paragraphStyle.LineBreak is not null || paragraphStyle.Hyphens.HasValue || paragraphStyle.HyphenationLocale is not null)
        {
            wrapping = ResolveParagraphWrapping(paragraphStyle.LineBreak, paragraphStyle.Hyphens ?? Material3Hyphens.None,
                paragraphStyle.HyphenationLocale, UiParagraphBreakStrategy.Simple, honorAuthoredSoftHyphens: true,
                inheritLineBreak: paragraphStyle.LineBreak is null,
                inheritHyphenation: !paragraphStyle.Hyphens.HasValue && paragraphStyle.HyphenationLocale is null);
        }
        return new UiTextDefaultsProvider(content, style with
        {
            TextAlign = paragraphStyle.Alignment ?? style.TextAlign,
            TextDirection = paragraphStyle.TextDirection == Material3TextDirection.Unspecified ? style.TextDirection
                : (UiTextParagraphDirection)paragraphStyle.TextDirection,
            LineHeight = paragraphStyle.LineHeight ?? style.LineHeight,
            LineHeightStyle = ResolveLineHeightStyle(paragraphStyle.LineHeightStyle) ?? style.LineHeightStyle,
            TextIndent = ResolveIndent(paragraphStyle.Indent) ?? style.TextIndent,
            IncludeFontPadding = paragraphStyle.IncludeFontPadding ?? style.IncludeFontPadding,
            TextMotion = paragraphStyle.TextMotion ?? style.TextMotion,
            ParagraphWrapping = wrapping,
        });
    }

    private readonly struct InheritedMaterialText : IUiTextPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static bool CanArrange => true;
        public static bool UsesInheritedFontFeatures => true;
        public static bool UsesInheritedTextGeometry => true;
        public static bool UsesInheritedTextLocales => true;
        public static bool UsesInheritedParagraphStyle => true;

        public static UiVector2 Measure(UiControlContext context, string text)
        {
            var defaults = context.TextDefaults;
            // A platform's glyph bounds can be shorter or taller than the
            // Material line. Keep the default single line on the same grid.
            return defaults.HasTypography ? context.MeasureTypography(text, defaults)
                : context.MeasureTypography(text, ToTextDefaults(context.Theme, Material3TextStyle.BodyMedium), wrap: false);
        }

        public static void Render(UiControlContext context, string text, UiColor? color)
        {
            var defaults = context.TextDefaults;
            if (defaults != default)
                color ??= context.Theme.ForcedColors?.CanvasText;
            if (defaults.HasTypography)
                context.TypographyWrapped(text, defaults, color);
            else
                context.Typography(text, ToTextDefaults(context.Theme, Material3TextStyle.BodyMedium), color ?? defaults.Color, wrap: false);
        }
    }

    public static UiWidget Text(string text, Material3TextStyle style) => StyledText<string, UiStaticTextSource>(text, style);
    public static UiWidget Text(Func<string> text, Material3TextStyle style) => StyledText<Func<string>, UiGetterTextSource>(text, style);
    public static UiWidget Text(string text, UiTextDefaults style) => ProvideTextStyle(Text(text), style);
    public static UiWidget Text(Func<string> text, UiTextDefaults style) => ProvideTextStyle(Text(text), style);

    /// <summary>Shapes and wraps literal styled spans as a single accessible paragraph.</summary>
    public static UiWidget Text(Material3TextSpan[] spans, bool wrap = true, bool rightToLeft = false)
        => CreateInlineParagraph(CreateInlineRuns(spans), wrap, rightToLeft);

    private static UiInlineTextRun[] CreateInlineRuns(Material3TextSpan[] spans)
    {
        ArgumentNullException.ThrowIfNull(spans);
        var runs = new UiInlineTextRun[spans.Length];
        for (var index = 0; index < runs.Length; index++)
            runs[index] = new(spans[index].Text) { Defaults = spans[index].Style };
        return runs;
    }

    /// <summary>Shapes literal text with ordered, possibly overlapping style ranges.</summary>
    public static UiWidget Text(string text, Material3TextStyleRange[] ranges, bool wrap = true, bool rightToLeft = false)
        => CreateInlineParagraph(Material3TextStyleRange.Resolve(text, ranges), wrap, rightToLeft);

    /// <summary>Shapes one paragraph containing independently focusable link ranges.</summary>
    public static UiWidget TextWithLinks(string text, Material3TextLink[] links, Material3TextStyleRange[]? ranges = null,
        bool wrap = true, bool rightToLeft = false)
        => CreateLinkedParagraph(text, links, ranges, wrap, rightToLeft, null);

    private static UiWidget CreateLinkedParagraph(string text, Material3TextLink[] links, Material3TextStyleRange[]? ranges,
        bool wrap, bool rightToLeft, UiInlineParagraphOptions? paragraph, UiParagraphLayoutObserver? observeLayout = null,
        UiParagraphStyleInterval<UiInlineParagraphRangeStyle>[]? paragraphRanges = null, Func<UiColor>? foreground = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(links);
        if (links.Length == 0)
            return CreateInlineParagraph(Material3TextStyleRange.Resolve(text, ranges ?? []), wrap, rightToLeft,
                paragraph: paragraph, observeLayout: observeLayout, paragraphRanges: paragraphRanges, foreground: foreground);

        var ordered = (Material3TextLink[])links.Clone();
        Array.Sort(ordered, static (left, right) => left.Start.CompareTo(right.Start));
        var annotations = new UiInlineLink[ordered.Length];
        var rangeCount = ranges?.Length ?? 0;
        var styles = new Material3TextStyleRange[checked(rangeCount + ordered.Length)];
        ranges?.CopyTo(styles, 0);
        var boundaries = System.Globalization.StringInfo.ParseCombiningCharacters(text);
        var previousEnd = 0;
        for (var index = 0; index < ordered.Length; index++)
        {
            var link = ordered[index];
            if (link.Start < previousEnd || link.End <= link.Start || link.End > text.Length ||
                Array.BinarySearch(boundaries, link.Start) < 0 ||
                link.End < text.Length && Array.BinarySearch(boundaries, link.End) < 0)
                throw new ArgumentException("Links must be nonoverlapping ranges on Unicode text element boundaries.", nameof(links));
            ArgumentException.ThrowIfNullOrWhiteSpace(link.Target);
            var activate = link.OnClick;
            string? destination = null;
            if (activate is null)
            {
                if (!Uri.TryCreate(link.Target, UriKind.Absolute, out var uri))
                    throw new ArgumentException("An absolute URL is required for links with no callback.", nameof(links));
                UiLinkNavigation.ValidateExternal(uri);
                activate = () => UiLinkNavigation.OpenExternal(uri);
                destination = uri.AbsoluteUri;
            }
            var focused = link.FocusedStyle.Validate();
            var hovered = link.HoveredStyle.Validate();
            var pressed = link.PressedStyle.Validate();
            var interactionStyle = focused != default || hovered != default || pressed != default
                ? new UiInlineLinkStyle(focused, hovered, pressed) : null;
            annotations[index] = new(link.Start, link.End, text[link.Start..link.End], destination, activate, interactionStyle);
            styles[rangeCount + index] = new(link.Start, link.End, link.Style.Merge(new() { Decoration = UiTextDecoration.Underline }));
            previousEnd = link.End;
        }

        var runs = Material3TextStyleRange.Resolve(text, styles);
        var offset = 0;
        var annotation = 0;
        for (var index = 0; index < runs.Length; index++)
        {
            while (annotation < annotations.Length && annotations[annotation].End <= offset)
                annotation++;
            // Each base link style supplies its own range boundaries in the span sweep.
            if (annotation < annotations.Length && annotations[annotation].Start <= offset)
                runs[index] = runs[index] with { LinkStyle = annotations[annotation].Style };
            offset += runs[index].Text.Length;
        }
        return CreateInlineParagraph(runs, wrap, rightToLeft, new(annotations), paragraph,
            observeLayout: observeLayout, paragraphRanges: paragraphRanges, foreground: foreground);
    }

    private static UiInlineText CreateInlineParagraph(UiInlineTextRun[] runs, bool wrap, bool rightToLeft, UiInlineLinkSet? links = null,
        UiInlineParagraphOptions? paragraph = null, Func<string>? getText = null, UiTextDefaults? paragraphStyle = null,
        UiParagraphLayoutObserver? observeLayout = null, UiParagraphStyleInterval<UiInlineParagraphRangeStyle>[]? paragraphRanges = null,
        Func<UiColor>? foreground = null)
        => new(runs, wrap, color: null, UiWidgetIdentity.Parent, UiStyledTextFlags.None, inheritTextDefaults: true, links: links,
            paragraph: paragraph, getText: getText, paragraphStyle: paragraphStyle, observeLayout: observeLayout, paragraphRanges: paragraphRanges)
        {
            ForegroundProvider = foreground,
            RightToLeft = rightToLeft,
            HorizontalAlignment = rightToLeft ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left
        };

    private static UiWidget StyledText<TSource, TPolicy>(TSource text, Material3TextStyle style)
        where TPolicy : IUiTextSource<TSource> => style switch
    {
        Material3TextStyle.DisplayLarge => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, DisplayLargeScale>>(text),
        Material3TextStyle.DisplayMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, DisplayMediumScale>>(text),
        Material3TextStyle.DisplaySmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, DisplaySmallScale>>(text),
        Material3TextStyle.HeadlineLarge => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, HeadlineLargeScale>>(text),
        Material3TextStyle.HeadlineMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, HeadlineMediumScale>>(text),
        Material3TextStyle.HeadlineSmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, HeadlineSmallScale>>(text),
        Material3TextStyle.TitleLarge => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, TitleLargeScale>>(text),
        Material3TextStyle.TitleMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, TitleMediumScale>>(text),
        Material3TextStyle.TitleSmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, TitleSmallScale>>(text),
        Material3TextStyle.BodyLarge => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, BodyLargeScale>>(text),
        Material3TextStyle.BodyMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, BodyMediumScale>>(text),
        Material3TextStyle.BodySmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, BodySmallScale>>(text),
        Material3TextStyle.LabelLarge => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, LabelLargeScale>>(text),
        Material3TextStyle.LabelMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, LabelMediumScale>>(text),
        Material3TextStyle.LabelSmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, LabelSmallScale>>(text),
        Material3TextStyle.DisplayLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, DisplayLargeEmphasizedScale>>(text),
        Material3TextStyle.DisplayMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, DisplayMediumEmphasizedScale>>(text),
        Material3TextStyle.DisplaySmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, DisplaySmallEmphasizedScale>>(text),
        Material3TextStyle.HeadlineLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, HeadlineLargeEmphasizedScale>>(text),
        Material3TextStyle.HeadlineMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, HeadlineMediumEmphasizedScale>>(text),
        Material3TextStyle.HeadlineSmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, HeadlineSmallEmphasizedScale>>(text),
        Material3TextStyle.TitleLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, TitleLargeEmphasizedScale>>(text),
        Material3TextStyle.TitleMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, TitleMediumEmphasizedScale>>(text),
        Material3TextStyle.TitleSmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, TitleSmallEmphasizedScale>>(text),
        Material3TextStyle.BodyLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, BodyLargeEmphasizedScale>>(text),
        Material3TextStyle.BodyMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, BodyMediumEmphasizedScale>>(text),
        Material3TextStyle.BodySmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiMediumTypeface, BodySmallEmphasizedScale>>(text),
        Material3TextStyle.LabelLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, LabelLargeEmphasizedScale>>(text),
        Material3TextStyle.LabelMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, LabelMediumEmphasizedScale>>(text),
        Material3TextStyle.LabelSmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, LabelSmallEmphasizedScale>>(text),
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };

    private interface IMaterialTypeScale : IUiTypographyMetrics
    {
        static abstract Material3TextStyle Role { get; }
    }

    private readonly struct TypeScalePresentation<TTypeface, TMetrics> : IUiTextPresentation
        where TTypeface : IUiTypographyTypeface where TMetrics : IMaterialTypeScale
    {
        public static bool CanRetainMeasurement => true;
        public static bool CanArrange => true;
        public static bool UsesInheritedFontFeatures => true;
        public static bool UsesInheritedTextGeometry => true;
        public static bool UsesInheritedTextLocales => true;
        public static bool UsesInheritedParagraphStyle => true;
        public static UiTextDefaults ResolveParagraphStyle(UiControlContext context)
            => ToTextDefaults(context.Theme, TMetrics.Role).Merge(context.TextDefaults);
        public static UiVector2 Measure(UiControlContext context, string text)
            => Material3Theme.TextRole(context.Theme, TMetrics.Role) is { } style
                ? context.MeasureTypography(text, style.Merge(ToTextDefaults(TMetrics.Role)))
                : context.MeasureTypography<TTypeface, TMetrics>(text, wrap: true);
        public static void Render(UiControlContext context, string text, UiColor? color)
        {
            if (Material3Theme.TextRole(context.Theme, TMetrics.Role) is { } style)
                context.TypographyWrapped(text, style.Merge(ToTextDefaults(TMetrics.Role)), color);
            else
                context.TypographyWrapped<TTypeface, TMetrics>(text, color);
        }
    }

    private readonly struct DisplayLargeScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.DisplayLarge;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplayMediumScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.DisplayMedium;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplaySmallScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.DisplaySmall;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineLargeScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.HeadlineLarge;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineMediumScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.HeadlineMedium;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineSmallScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.HeadlineSmall;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleLargeScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.TitleLarge;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleMediumScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.TitleMedium;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleSmallScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.TitleSmall;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyLargeScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.BodyLarge;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyMediumScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.BodyMedium;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodySmallScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.BodySmall;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelLargeScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.LabelLarge;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelMediumScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.LabelMedium;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelSmallScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.LabelSmall;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplayLargeEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.DisplayLargeEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplayMediumEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.DisplayMediumEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplaySmallEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.DisplaySmallEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineLargeEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.HeadlineLargeEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineMediumEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.HeadlineMediumEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineSmallEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.HeadlineSmallEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleLargeEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.TitleLargeEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleMediumEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.TitleMediumEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleSmallEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.TitleSmallEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyLargeEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.BodyLargeEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyMediumEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.BodyMediumEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodySmallEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.BodySmallEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelLargeEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.LabelLargeEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelMediumEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.LabelMediumEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelSmallEmphasizedScale : IMaterialTypeScale
    {
        public static Material3TextStyle Role => Material3TextStyle.LabelSmallEmphasized;
        public static UiTextDefaults? ThemeOverride(in UiTheme theme) => Material3Theme.TextRole(theme, Role);
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Role);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }
}
