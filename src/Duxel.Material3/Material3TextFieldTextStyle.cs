using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Editor font metrics and foreground color. Unspecified values inherit the local text style.</summary>
[UiDslOptions]
public sealed record Material3TextFieldTextStyle(float? FontSize = null, float? LineHeight = null,
    UiTextWeight? Weight = null, float? LetterSpacing = null, UiColor? Color = null)
{
    [UiDslOptions] public UiTypographyFonts? FontFamily { get; init; }
    [UiDslOptions] public UiTextFontStyle? FontStyle { get; init; }
    [UiDslOptions] public UiTextFontSynthesis? FontSynthesis { get; init; }
    [UiDslOptions] public UiTextGeometricTransform? TextGeometricTransform { get; init; }
    [UiDslOptions] public UiTextMotion? TextMotion { get; init; }
    [UiDslOptions] public UiTextShadow? Shadow { get; init; }
    [UiDslOptions] public UiTextDrawStyle? DrawStyle { get; init; }
    [UiDslOptions] public UiTextBrush? Brush { get; init; }
    [UiDslOptions] public string? FontFeatureSettings { get; init; }
    [UiDslOptions] public string? LocaleList { get; init; }
    [UiDslOptions] public UiTextParagraphStyle? ParagraphStyle { get; init; }
    /// <summary>Chooses the Material line-breaking preset and optional language-specific overrides.</summary>
    [UiDslOptions] public Material3LineBreakOptions? LineBreak { get; init; }
    /// <summary>Chooses whether the editor inserts discretionary hyphens at wrapped lines.</summary>
    [UiDslOptions] public Material3Hyphens? Hyphens { get; init; }
    /// <summary>Selects the hyphenation dictionary independently of the line-breaking locale.</summary>
    [UiDslOptions] public string? HyphenationLocale { get; init; }

    internal UiTextShapingOptions CreateShaping()
    {
        var paragraph = ParagraphStyle;
        if (LineBreak is not null || Hyphens.HasValue || HyphenationLocale is not null)
        {
            var locale = LocaleList is { } locales ? UiTextLocaleList.Parse(locales).FirstOrDefault() : null;
            var lineBreak = LineBreak is { Locale: null } rules && locale is not null ? rules with { Locale = locale } : LineBreak;
            var wrapping = Material.ResolveEditorWrapping(lineBreak, Hyphens, HyphenationLocale,
                locale, paragraph?.LineWrapping);
            paragraph = (paragraph ?? default) with { Wrapping = wrapping };
        }
        return new(FontFeatureSettings, LocaleList) { ParagraphStyle = paragraph, UseAddressWordBreaks = true };
    }

    internal UiTextDefaults ToDefaults() => new(FontSize, ParagraphStyle?.LineHeight ?? LineHeight, Weight, Color)
    {
        LetterSpacing = LetterSpacing,
        FontFamily = FontFamily,
        FontStyle = FontStyle,
        FontSynthesis = FontSynthesis,
        TextGeometricTransform = TextGeometricTransform,
        TextMotion = TextMotion,
        Shadow = Shadow,
        DrawStyle = DrawStyle,
        Brush = Brush,
        FontFeatureSettings = FontFeatureSettings,
        LocaleList = LocaleList,
    };
}

public static partial class Material
{
    internal static UiParagraphWrapping ResolveEditorWrapping(Material3LineBreakOptions? lineBreak,
        Material3Hyphens? hyphens, string? hyphenationLocale, string? locale, UiParagraphWrapping? wrapping)
        => ResolveParagraphWrapping(lineBreak, hyphens ?? Material3Hyphens.None,
            hyphenationLocale ?? lineBreak?.Locale ?? locale, wrapping?.Strategy ?? UiParagraphBreakStrategy.Simple,
            honorAuthoredSoftHyphens: false, inheritLineBreak: lineBreak is null,
            inheritHyphenation: hyphens is null && hyphenationLocale is null).WithDefaults(wrapping);

    private static UiControlTypographyScope BeginMaterialEditorTypography(UiControlContext context,
        Material3TextFieldTextStyle? custom, Material3TextStyle role)
    {
        var defaults = ToTextDefaults(context.Theme, role);
        var editor = (custom?.ToDefaults() ?? default).Merge(context.TextDefaults.Merge(defaults));
        return context.Immediate.BeginDefaultTypography(editor with
        {
            TextMotion = editor.TextMotion ?? UiTextMotion.Static
        }, hasText: true);
    }
}
