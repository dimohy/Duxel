namespace Duxel.Core;

public enum UiTextWeight { Regular, Semibold, Bold, Medium }
public enum UiTextFontStyle { Normal, Italic }
public enum UiTextMotion { Static, Animated }

[Flags]
public enum UiTextFontSynthesis { None = 0, Weight = 1, Style = 2, All = Weight | Style }

/// <summary>Horizontal glyph scaling and shear in the text's baseline coordinate system.</summary>
[UiDslOptions]
public sealed record UiTextGeometricTransform(float ScaleX = 1, float SkewX = 0)
{
    internal bool IsIdentity => ScaleX == 1 && SkewX == 0;
    internal float AdvanceScale => MathF.Abs(ScaleX);
    internal void Validate()
    {
        if (!float.IsFinite(ScaleX) || !float.IsFinite(SkewX))
            throw new ArgumentOutOfRangeException(nameof(UiTextGeometricTransform));
    }

    internal UiVector2 Apply(UiVector2 point) => new(point.X * ScaleX + point.Y * SkewX, point.Y);
}

[Flags]
public enum UiTextDecoration
{
    None = 0,
    Underline = 1,
    LineThrough = 2,
    UnderlineAndLineThrough = Underline | LineThrough,
}

/// <summary>Optional defaults for text presentations that opt in to subtree typography.</summary>
[UiDslOptions]
public readonly record struct UiTextDefaults(float? FontSize = null, float? LineHeight = null,
    UiTextWeight? Weight = null, UiColor? Color = null)
{
    /// <summary>Letter spacing in logical units, scaled with the text size setting.</summary>
    [UiDslOptions] public float? LetterSpacing { get; init; }
    /// <summary>Text decoration. Specify None to clear inherited decoration.</summary>
    [UiDslOptions] public UiTextDecoration? Decoration { get; init; }
    /// <summary>Color behind the styled text advance. Specify transparent to clear an inherited background.</summary>
    [UiDslOptions] public UiColor? Background { get; init; }
    /// <summary>Paints a shadow behind the glyphs without changing their layout.</summary>
    [UiDslOptions] public UiTextShadow? Shadow { get; init; }
    /// <summary>Draws filled or outlined glyphs without changing their layout.</summary>
    [UiDslOptions] public UiTextDrawStyle? DrawStyle { get; init; }
    /// <summary>Paints the glyphs with a solid color or gradient. An empty brush clears the inherited brush.</summary>
    [UiDslOptions] public UiTextBrush? Brush { get; init; }
    /// <summary>Baseline displacement as a fraction of the font ascent. Positive values raise the text.</summary>
    [UiDslOptions] public float? BaselineShift { get; init; }
    /// <summary>OpenType features in CSS font-feature-settings syntax. Use normal to clear inherited features.</summary>
    [UiDslOptions] public string? FontFeatureSettings { get; init; }
    /// <summary>Use the upright or italic faces configured for this typography family.</summary>
    [UiDslOptions] public UiTextFontStyle? FontStyle { get; init; }
    /// <summary>Controls whether missing italic style or increased weight can be simulated.</summary>
    [UiDslOptions] public UiTextFontSynthesis? FontSynthesis { get; init; }
    /// <summary>Preferred BCP 47 language tags in order, separated by commas. An empty value resets inherited locales.</summary>
    [UiDslOptions] public string? LocaleList { get; init; }
    /// <summary>Horizontal scale affects advances. Shear changes the glyph ink around the baseline.</summary>
    [UiDslOptions] public UiTextGeometricTransform? TextGeometricTransform { get; init; }
    /// <summary>Selects regular typography or fractional glyph positioning for moving text.</summary>
    [UiDslOptions] public UiTextMotion? TextMotion { get; init; }
    /// <summary>Aligns the lines of each paragraph in the text scope.</summary>
    [UiDslOptions] public UiParagraphAlignment? TextAlign { get; init; }
    /// <summary>Sets a fixed reading direction or a first-strong rule for each paragraph.</summary>
    [UiDslOptions] public UiTextParagraphDirection? TextDirection { get; init; }

    /// <summary>Typeface files for this text or subtree. Omit to inherit the enclosing family.</summary>
    [UiDslOptions] public UiTypographyFonts? FontFamily { get; init; }

    /// <summary>Indents the first and following lines of each paragraph.</summary>
    [UiDslOptions] public UiParagraphIndent? TextIndent { get; init; }
    /// <summary>Places and trims space around the text within the chosen line height.</summary>
    [UiDslOptions] public UiParagraphLineHeightStyle? LineHeightStyle { get; init; }
    /// <summary>Fits the outer lines to the font bounds. False clears inherited padding.</summary>
    [UiDslOptions] public bool? IncludeFontPadding { get; init; }
    internal UiParagraphWrapping? ParagraphWrapping { get; init; }

    internal bool HasFontFaceOptions => FontFamily is not null || FontStyle is not null || FontSynthesis is not null;
    internal bool HasParagraphStyle => TextAlign is not null and not UiParagraphAlignment.Unspecified ||
        TextDirection is not null and not UiTextParagraphDirection.Unspecified ||
        TextIndent.HasValue || LineHeightStyle.HasValue || IncludeFontPadding == true || ParagraphWrapping.HasValue;
    // Use the default 14/20 ratio only when no explicit or inherited line
    // height is present. A fixed 20-DIP line clips larger glyphs.
    internal static float DefaultLineHeight(float fontSize) => fontSize * (20f / 14f);

    internal bool HasTypography => FontSize.HasValue || LineHeight.HasValue || Weight.HasValue || LetterSpacing.HasValue
        || Decoration is not null and not UiTextDecoration.None || BaselineShift is not null and not 0 || HasBackground
        || FontFeatureSettings is not null || LocaleList is not null || HasFontFaceOptions
        || TextGeometricTransform is { IsIdentity: false } || TextMotion.HasValue || Shadow is { IsVisible: true }
        || DrawStyle is { IsStroke: true } || Brush is not null;
    internal bool HasBackground => Background is { } color && (color.Rgba >> 24) != 0;

    internal UiTextBrush? ResolveBrush(UiTextBrush? inherited) => Brush ?? (Color.HasValue ? null : inherited);

    internal UiTextDefaults Merge(UiTextDefaults parent) => new(FontSize ?? parent.FontSize, LineHeight ?? parent.LineHeight,
        Weight ?? parent.Weight, Color ?? parent.Color)
    {
        LetterSpacing = LetterSpacing ?? parent.LetterSpacing,
        Decoration = Decoration ?? parent.Decoration,
        BaselineShift = BaselineShift ?? parent.BaselineShift,
        Background = Background ?? parent.Background,
        Shadow = Shadow ?? parent.Shadow,
        DrawStyle = DrawStyle ?? parent.DrawStyle,
        Brush = ResolveBrush(parent.Brush),
        FontFeatureSettings = FontFeatureSettings ?? parent.FontFeatureSettings,
        FontFamily = FontFamily ?? parent.FontFamily,
        FontStyle = FontStyle ?? parent.FontStyle,
        FontSynthesis = FontSynthesis ?? parent.FontSynthesis,
        LocaleList = LocaleList ?? parent.LocaleList,
        TextGeometricTransform = TextGeometricTransform ?? parent.TextGeometricTransform,
        TextMotion = TextMotion ?? parent.TextMotion,
        TextAlign = TextAlign is null or UiParagraphAlignment.Unspecified ? parent.TextAlign : TextAlign,
        TextDirection = TextDirection is null or UiTextParagraphDirection.Unspecified ? parent.TextDirection : TextDirection,
        TextIndent = TextIndent ?? parent.TextIndent,
        LineHeightStyle = LineHeightStyle ?? parent.LineHeightStyle,
        IncludeFontPadding = IncludeFontPadding ?? parent.IncludeFontPadding,
        ParagraphWrapping = ParagraphWrapping?.WithDefaults(parent.ParagraphWrapping) ?? parent.ParagraphWrapping,
    };

    internal UiTextDefaults Validate()
    {
        if (FontSize is { } size && (!float.IsFinite(size) || size <= 0) ||
            LineHeight is { } height && (!float.IsFinite(height) || height <= 0) ||
            Weight is { } weight && !Enum.IsDefined(weight) ||
            FontStyle is { } style && !Enum.IsDefined(style) ||
            TextMotion is { } motion && !Enum.IsDefined(motion) ||
            TextAlign is { } align && !Enum.IsDefined(align) ||
            TextDirection is { } direction && !Enum.IsDefined(direction) ||
            FontSynthesis is { } synthesis && (synthesis & ~UiTextFontSynthesis.All) != 0 ||
            LetterSpacing is { } spacing && !float.IsFinite(spacing) ||
            BaselineShift is { } shift && !float.IsFinite(shift) ||
            Decoration is { } decoration && (decoration & ~UiTextDecoration.UnderlineAndLineThrough) != 0)
            throw new ArgumentOutOfRangeException(nameof(UiTextDefaults));
        if (FontFeatureSettings is not null)
            _ = UiOpenTypeFontFeatures.Parse(FontFeatureSettings);
        if (LocaleList is not null)
            _ = UiTextLocaleList.Parse(LocaleList);
        TextGeometricTransform?.Validate();
        Shadow?.Validate();
        DrawStyle?.Validate();
        if (FontFamily is { } family)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(family.Regular);
            ArgumentException.ThrowIfNullOrWhiteSpace(family.Semibold);
            ArgumentException.ThrowIfNullOrWhiteSpace(family.Bold);
        }
        return this;
    }
}

/// <summary>Merges typography defaults for measurement and rendering, then restores the parent defaults.</summary>
public sealed class UiTextDefaultsProvider : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>
{
    private readonly bool _hasRangedParagraph;

    public UiTextDefaultsProvider(UiWidget child, UiTextDefaults defaults) : base(child)
    {
        Defaults = defaults.Validate();
        _hasRangedParagraph = child is UiInlineText { HasAuthoredParagraphRanges: true }
            or UiTextDefaultsProvider { _hasRangedParagraph: true };
    }

    public UiTextDefaults Defaults { get; }

    protected override UiContainerOptions ResolveLayoutOptions(UiControlContext context)
        => base.ResolveLayoutOptions(context) with { PropagateMinimumWidth = _hasRangedParagraph || context.TextDefaults.HasParagraphStyle };

    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        using var scope = context.BeginTextDefaults(Defaults);
        return base.MeasureContent(context);
    }

    protected override void RenderControl(UiImmediateContext ui)
    {
        using var scope = ui.BeginTextDefaults(Defaults);
        base.RenderControl(ui);
    }
}

internal readonly struct UiTextDefaultsScope(UiImmediateContext? owner, UiTextDefaults previous) : IDisposable
{
    public void Dispose()
    {
        if (owner is not null)
            owner.TextDefaults = previous;
    }
}

public readonly partial struct UiControlContext
{
    internal UiTextDefaultsScope BeginTextDefaults(UiTextDefaults defaults) => _ui.BeginTextDefaults(defaults);

    public UiTextDefaults TextDefaults => _ui.TextDefaults;

    public void TextAtSize(string text, float size, UiColor? color = null)
    {
        _ui.PushFontSize(size);
        try { UiContextTextPresentation.Render(this, text, color); }
        finally { _ui.PopFontSize(); }
    }

    public UiVector2 MeasureTypography(string text, UiTextDefaults style)
        => MeasureTypography(text, style, wrap: true);

    internal UiVector2 MeasureTypography(string text, UiTextDefaults style, bool wrap)
    {
        using var scope = _ui.BeginDefaultTypography(style, text.Length > 0);
        return _ui.MeasureTypographyBlock(wrap && text.Length > 0 ? _ui.WrapControlText(text) : text, scope.LineHeight,
            style.BaselineShift ?? 0);
    }

    public void TypographyWrapped(string text, UiTextDefaults style, UiColor? color = null)
        => Typography(text, style, color, wrap: true);

    internal void Typography(string text, UiTextDefaults style, UiColor? color, bool wrap)
    {
        using var scope = _ui.BeginDefaultTypography(style, text.Length > 0);
        if (text.Length == 0)
        {
            _ui.PlaceControlText(new(0, scope.LineHeight));
            return;
        }
        var block = _ui.MeasureControlTextBlock(wrap ? _ui.WrapControlText(text) : text);
        var layout = PlaceText(block.Size);
        if (layout.Visible)
            _ui.PaintControlTextBlock(block, new(layout.Position.X, layout.Position.Y, layout.Size.X, layout.Size.Y),
                color ?? style.Color ?? Theme.Text, UiItemHorizontalAlign.Left,
                style.Decoration ?? UiTextDecoration.None, style.BaselineShift ?? 0, style.Background);
    }
}

public sealed partial class UiImmediateContext
{
    // Read individual settings in place. Returning this large value from a property
    // copies the entire style for every inherited shadow, brush and draw style.
    internal UiTextDefaults TextDefaults;

    internal UiTextDefaultsScope BeginTextDefaults(UiTextDefaults defaults)
    {
        var previous = TextDefaults;
        TextDefaults = defaults.Merge(previous);
        return new(this, previous);
    }

    internal UiControlTypographyScope BeginDefaultTypography(UiTextDefaults style, bool hasText)
        => BeginControlTypographyCore(style.FontSize ?? 14, style.LineHeight ?? UiTextDefaults.DefaultLineHeight(style.FontSize ?? 14),
            style.LetterSpacing ?? 0, hasText, 1,
            style.Weight switch
            {
                UiTextWeight.Semibold => UiSemiboldTypeface.Select,
                UiTextWeight.Bold => UiBoldTypeface.Select,
                UiTextWeight.Medium => UiMediumTypeface.Select,
                _ => UiRegularTypeface.Select
            }, style);
}
