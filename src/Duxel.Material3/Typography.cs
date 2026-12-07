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
}

public static partial class Material
{
    /// <summary>Provides the selected Material type scale to text without an explicit style.</summary>
    public static UiWidget ProvideTextStyle(UiWidget content, Material3TextStyle style)
        => ProvideTextStyle(content, ToTextDefaults(style));

    private static UiTextDefaults ToTextDefaults(Material3TextStyle style)
    {
        var metrics = Material3Typography.GetMetrics(style);
        return new UiTextDefaults(metrics.Size, metrics.LineHeight,
            metrics.Weight switch
            {
                Material3FontWeight.Regular => UiTextWeight.Regular,
                Material3FontWeight.Medium => UiTextWeight.Semibold,
                _ => UiTextWeight.Bold,
            }) { LetterSpacing = metrics.LetterSpacing };
    }

    /// <summary>Merges only the supplied typography values and retains the enclosing defaults.</summary>
    public static UiWidget ProvideTextStyle(UiWidget content, UiTextDefaults style) => new UiTextDefaultsProvider(content, style);

    private readonly struct InheritedMaterialText : IUiTextPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static bool CanArrange => true;

        public static UiVector2 Measure(UiControlContext context, string text)
        {
            var defaults = context.TextDefaults;
            return defaults.HasTypography ? context.MeasureTypography(text, defaults) : context.MeasureText(text, 14);
        }

        public static void Render(UiControlContext context, string text, UiColor? color)
        {
            var defaults = context.TextDefaults;
            if (defaults != default)
                color ??= context.Theme.ForcedColors?.CanvasText;
            if (defaults.HasTypography)
                context.TypographyWrapped(text, defaults, color);
            else
                context.TextAtSize(text, 14, color ?? defaults.Color);
        }
    }

    public static UiWidget Text(string text, Material3TextStyle style) => StyledText<string, UiStaticTextSource>(text, style);
    public static UiWidget Text(Func<string> text, Material3TextStyle style) => StyledText<Func<string>, UiGetterTextSource>(text, style);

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
        Material3TextStyle.TitleMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, TitleMediumScale>>(text),
        Material3TextStyle.TitleSmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, TitleSmallScale>>(text),
        Material3TextStyle.BodyLarge => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, BodyLargeScale>>(text),
        Material3TextStyle.BodyMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, BodyMediumScale>>(text),
        Material3TextStyle.BodySmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiRegularTypeface, BodySmallScale>>(text),
        Material3TextStyle.LabelLarge => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, LabelLargeScale>>(text),
        Material3TextStyle.LabelMedium => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, LabelMediumScale>>(text),
        Material3TextStyle.LabelSmall => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, LabelSmallScale>>(text),
        Material3TextStyle.DisplayLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, DisplayLargeEmphasizedScale>>(text),
        Material3TextStyle.DisplayMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, DisplayMediumEmphasizedScale>>(text),
        Material3TextStyle.DisplaySmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, DisplaySmallEmphasizedScale>>(text),
        Material3TextStyle.HeadlineLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, HeadlineLargeEmphasizedScale>>(text),
        Material3TextStyle.HeadlineMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, HeadlineMediumEmphasizedScale>>(text),
        Material3TextStyle.HeadlineSmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, HeadlineSmallEmphasizedScale>>(text),
        Material3TextStyle.TitleLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, TitleLargeEmphasizedScale>>(text),
        Material3TextStyle.TitleMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, TitleMediumEmphasizedScale>>(text),
        Material3TextStyle.TitleSmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, TitleSmallEmphasizedScale>>(text),
        Material3TextStyle.BodyLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, BodyLargeEmphasizedScale>>(text),
        Material3TextStyle.BodyMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, BodyMediumEmphasizedScale>>(text),
        Material3TextStyle.BodySmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiSemiboldTypeface, BodySmallEmphasizedScale>>(text),
        Material3TextStyle.LabelLargeEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, LabelLargeEmphasizedScale>>(text),
        Material3TextStyle.LabelMediumEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, LabelMediumEmphasizedScale>>(text),
        Material3TextStyle.LabelSmallEmphasized => new UiText<TSource, TPolicy, TypeScalePresentation<UiBoldTypeface, LabelSmallEmphasizedScale>>(text),
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };

    private readonly struct TypeScalePresentation<TTypeface, TMetrics> : IUiTextPresentation
        where TTypeface : IUiTypographyTypeface where TMetrics : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static bool CanArrange => true;
        public static UiVector2 Measure(UiControlContext context, string text)
            => context.MeasureTypography<TTypeface, TMetrics>(text, wrap: true);
        public static void Render(UiControlContext context, string text, UiColor? color)
            => context.TypographyWrapped<TTypeface, TMetrics>(text, color);
    }

    private readonly struct DisplayLargeScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.DisplayLarge);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplayMediumScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.DisplayMedium);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplaySmallScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.DisplaySmall);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineLargeScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.HeadlineLarge);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineMediumScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.HeadlineMedium);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineSmallScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.HeadlineSmall);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleLargeScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.TitleLarge);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleMediumScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.TitleMedium);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleSmallScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.TitleSmall);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyLargeScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.BodyLarge);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyMediumScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.BodyMedium);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodySmallScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.BodySmall);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelLargeScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.LabelLarge);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelMediumScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.LabelMedium);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelSmallScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.LabelSmall);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplayLargeEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.DisplayLargeEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplayMediumEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.DisplayMediumEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct DisplaySmallEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.DisplaySmallEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineLargeEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.HeadlineLargeEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineMediumEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.HeadlineMediumEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct HeadlineSmallEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.HeadlineSmallEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleLargeEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.TitleLargeEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleMediumEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.TitleMediumEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct TitleSmallEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.TitleSmallEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyLargeEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.BodyLargeEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodyMediumEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.BodyMediumEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct BodySmallEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.BodySmallEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelLargeEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.LabelLargeEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelMediumEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.LabelMediumEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }

    private readonly struct LabelSmallEmphasizedScale : IUiTypographyMetrics
    {
        private static readonly Material3TextMetrics Metrics = Material3Typography.GetMetrics(Material3TextStyle.LabelSmallEmphasized);
        public static bool CanRetainMeasurement => true;
        public static float FontSize => Metrics.Size;
        public static float LineHeight => Metrics.LineHeight;
        public static float LetterSpacing => Metrics.LetterSpacing;
    }
}
