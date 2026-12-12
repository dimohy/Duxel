using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Dux.TypographyFonts", "Duxel.Core.UiTypographyFonts")]

namespace Duxel.Core;

public sealed record UiTypographyFonts(string Regular, string Semibold, string Bold,
    string? SecondaryRegular = null, string? SecondarySemibold = null, string? SecondaryBold = null)
{
    public string? Monospace
    {
        get; init;
    }
    public string? Medium { get; init; }
    public string? SecondaryMedium { get; init; }
    public string? Italic { get; init; }
    public string? MediumItalic { get; init; }
    public string? SecondaryMediumItalic { get; init; }
    public string? SemiboldItalic { get; init; }
    public string? BoldItalic { get; init; }
    public string? SecondaryItalic { get; init; }
    public string? SecondarySemiboldItalic { get; init; }
    public string? SecondaryBoldItalic { get; init; }

    internal UiTypographyFontPaths SelectFontFace(UiTextDefaults options, IPlatformFontVariantBackend? variants)
    {
        var weight = options.Weight ?? UiTextWeight.Regular;
        var italic = options.FontStyle == UiTextFontStyle.Italic;
        var synthesis = options.FontSynthesis ?? UiTextFontSynthesis.All;
        var primary = Resolve(Regular, Medium, Semibold, Bold, Italic, MediumItalic, SemiboldItalic, BoldItalic)!;
        var secondary = Resolve(SecondaryRegular, SecondaryMedium, SecondarySemibold, SecondaryBold,
            SecondaryItalic, SecondaryMediumItalic, SecondarySemiboldItalic, SecondaryBoldItalic);
        return new(primary, secondary);

        string? Resolve(string? regular, string? medium, string? semibold, string? bold,
            string? italicFace, string? mediumItalic, string? semiboldItalic, string? boldItalic)
        {
            var hasItalic = italic && (italicFace is not null || mediumItalic is not null || semiboldItalic is not null || boldItalic is not null);
            if (hasItalic)
                (regular, medium, semibold, bold) = (italicFace, mediumItalic, semiboldItalic, boldItalic);
            var pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            // A family supplied with the same path for all three slots has only a regular face.
            if (string.Equals(regular, semibold, pathComparison))
                semibold = null;
            if (string.Equals(regular, bold, pathComparison))
                bold = null;
            var face = weight switch
            {
                UiTextWeight.Bold => bold ?? semibold ?? medium ?? regular,
                UiTextWeight.Semibold => semibold ?? bold ?? medium ?? regular,
                UiTextWeight.Medium => medium ?? semibold ?? bold ?? regular,
                _ => regular ?? medium ?? semibold ?? bold,
            };
            if (face is null)
                return null;
            var simulation = PlatformFontSimulation.None;
            if (italic && !hasItalic && (synthesis & UiTextFontSynthesis.Style) != 0)
                simulation |= PlatformFontSimulation.Oblique;
            if (weight != UiTextWeight.Regular && face == regular &&
                (weight != UiTextWeight.Medium || medium is null) && (synthesis & UiTextFontSynthesis.Weight) != 0)
                simulation |= PlatformFontSimulation.Bold;
            if (simulation == PlatformFontSimulation.None)
                return face;
            if (variants is null)
                throw new NotSupportedException("The configured text backend cannot synthesize a font face.");
            return variants.GetFontVariantResource(face, simulation);
        }
    }
}
public readonly record struct UiTypographyFontPaths(string Primary, string? Secondary);
public interface IUiTypographyTypeface
{
    static virtual bool CanRetainMeasurement => false;
    static virtual UiTextWeight Weight => UiTextWeight.Regular;
    static abstract UiTypographyFontPaths Select(UiTypographyFonts fonts);
}
public readonly struct UiRegularTypeface : IUiTypographyTypeface
{
    public static bool CanRetainMeasurement => true;
    public static UiTypographyFontPaths Select(UiTypographyFonts fonts) => new(fonts.Regular, fonts.SecondaryRegular);
}
public readonly struct UiMediumTypeface : IUiTypographyTypeface
{
    public static bool CanRetainMeasurement => true;
    public static UiTextWeight Weight => UiTextWeight.Medium;
    public static UiTypographyFontPaths Select(UiTypographyFonts fonts) =>
        new(fonts.Medium ?? fonts.Semibold, fonts.SecondaryMedium ?? fonts.SecondarySemibold);
}
public readonly struct UiSemiboldTypeface : IUiTypographyTypeface
{
    public static bool CanRetainMeasurement => true;
    public static UiTextWeight Weight => UiTextWeight.Semibold;
    public static UiTypographyFontPaths Select(UiTypographyFonts fonts) => new(fonts.Semibold, fonts.SecondarySemibold);
}
public readonly struct UiBoldTypeface : IUiTypographyTypeface
{
    public static bool CanRetainMeasurement => true;
    public static UiTextWeight Weight => UiTextWeight.Bold;
    public static UiTypographyFontPaths Select(UiTypographyFonts fonts) => new(fonts.Bold, fonts.SecondaryBold);
}
public readonly struct UiMonospaceTypeface : IUiTypographyTypeface
{
    public static bool CanRetainMeasurement => true;
    public static UiTypographyFontPaths Select(UiTypographyFonts fonts) =>
        new(fonts.Monospace ?? throw new InvalidOperationException("Code typography requires a configured monospace font."), fonts.SecondaryRegular);
}
public interface IUiTypographyMetrics
{
    static virtual bool CanRetainMeasurement => false;
    static virtual float LetterSpacing => 0;
    /// <summary>Supplies scoped overrides for these metrics. Include their identity in UiTheme.LayoutStyleKey.</summary>
    static virtual UiTextDefaults? ThemeOverride(in UiTheme theme) => null;
    static abstract float FontSize
    {
        get;
    }
    static abstract float LineHeight
    {
        get;
    }
}
public readonly struct UiFluentTypographyPresentation<TTypeface, TMetrics> : IUiTextPresentation
    where TTypeface : IUiTypographyTypeface where TMetrics : IUiTypographyMetrics
{
    public static bool CanRetainMeasurement => TTypeface.CanRetainMeasurement && TMetrics.CanRetainMeasurement;
    public static bool CanArrange => true;
    public static bool UsesInheritedFontFeatures => true;
    public static bool UsesInheritedTextLocales => true;
    public static bool UsesInheritedTextGeometry => true;
    public static bool UsesInheritedParagraphStyle => true;
    public static bool WrapInheritedParagraph => false;

    public static UiTextDefaults ResolveParagraphStyle(UiControlContext context)
    {
        var role = new UiTextDefaults(TMetrics.FontSize, TMetrics.LineHeight, TTypeface.Weight)
        {
            LetterSpacing = TMetrics.LetterSpacing
        };
        return context.TextDefaults.Merge(TMetrics.ThemeOverride(context.Theme)?.Merge(role) ?? role);
    }

    public static UiVector2 Measure(UiControlContext context, string text) => context.TextDefaults == default
        ? context.MeasureTypography<TTypeface, TMetrics>(text)
        : context.MeasureTypography(text, ResolveParagraphStyle(context), wrap: false);

    public static void Render(UiControlContext context, string text, UiColor? color)
    {
        if (context.TextDefaults == default)
            context.Typography<TTypeface, TMetrics>(text, color);
        else
            context.Typography(text, ResolveParagraphStyle(context), color, wrap: false);
    }
}
