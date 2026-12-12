using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Appearance and logical window insets for a standard Material navigation bar.</summary>
[UiDslOptions]
public sealed record Material3NavigationBarOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    float TonalElevation = 0, UiEdgeInsets? WindowInsets = null);

/// <summary>Appearance and logical window insets for a short Material navigation bar.</summary>
[UiDslOptions]
public sealed record Material3ShortNavigationBarOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiEdgeInsets? WindowInsets = null);

/// <summary>Appearance, window insets, and optional header for a standard Material navigation rail.</summary>
[UiDslOptions]
public sealed record Material3NavigationRailOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiEdgeInsets? WindowInsets = null, UiWidget? Header = null);

public static partial class Material
{
    /// <summary>Places custom content on the Material navigation bar surface.</summary>
    public static UiWidget NavigationBar(UiWidget content, Material3NavigationBarOptions? options = null)
        => WrapNavigationBar(content, ValidateNavigationBarOptions(options ?? DefaultNavigationBarOptions));

    /// <summary>Arranges direct bar items with equal shares of the width left by other children.</summary>
    public static UiWidget NavigationBar(UiWidget[] children, Material3NavigationBarOptions? options = null, string? label = null)
    {
        options = ValidateNavigationBarOptions(options ?? DefaultNavigationBarOptions);
        return WrapNavigationBar(new StandardNavigationChildren(children, label ?? "", vertical: false), options);
    }

    private static UiWidget WrapNavigationBar(UiWidget content, Material3NavigationBarOptions options)
        => new StandardNavigationSurface<NavigationBarLayout<RegularNavigationBarHeight>>(content, options.ContainerColor,
            options.ContentColor, options.TonalElevation, options.WindowInsets);

    /// <summary>Places custom content on the short Material navigation bar surface.</summary>
    public static UiWidget ShortNavigationBar(UiWidget content, Material3ShortNavigationBarOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ValidateShortNavigationBarOptions(options);
        return WrapShortNavigationBar(content, options);
    }

    /// <summary>Arranges directly supplied destinations on the short Material navigation bar surface.</summary>
    public static UiWidget ShortNavigationBar(UiWidget[] children, Material3ShortNavigationBarOptions? options = null,
        Material3ShortNavigationBarArrangement arrangement = Material3ShortNavigationBarArrangement.EqualWeight, string? label = null)
    {
        ValidateShortNavigationBarOptions(options);
        ValidateShortNavigationArrangement(arrangement);
        return WrapShortNavigationBar(new ShortNavigationChildren(children, arrangement, label ?? ""), options);
    }

    private static void ValidateShortNavigationBarOptions(Material3ShortNavigationBarOptions? options)
        => new UiContainerOptions(Padding: options?.WindowInsets ?? default).Validate();

    private static void ValidateShortNavigationArrangement(Material3ShortNavigationBarArrangement arrangement)
    {
        if ((uint)arrangement > (uint)Material3ShortNavigationBarArrangement.Centered)
            throw new ArgumentOutOfRangeException(nameof(arrangement));
    }

    private static UiWidget WrapShortNavigationBar(UiWidget content, Material3ShortNavigationBarOptions? options)
    {
        return new StandardNavigationSurface<NavigationBarLayout<ShortNavigationBarHeight>>(content, options?.ContainerColor,
            options?.ContentColor, 0, options?.WindowInsets);
    }

    /// <summary>Places custom content beneath the optional header on the Material navigation rail.</summary>
    public static UiWidget NavigationRail(UiWidget content, Material3NavigationRailOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        options = ValidateNavigationRailOptions(options ?? DefaultNavigationRailOptions);
        return WrapNavigationRail(content, options);
    }

    /// <summary>Centers direct rail destinations beneath the optional header.</summary>
    public static UiWidget NavigationRail(UiWidget[] children, Material3NavigationRailOptions? options = null, string? label = null)
    {
        options = ValidateNavigationRailOptions(options ?? DefaultNavigationRailOptions);
        ArgumentNullException.ThrowIfNull(children);
        if (options.Header is { } header && Array.Exists(children, child => ReferenceEquals(child, header)))
            throw new ArgumentException("The rail header cannot also be a destination.", nameof(children));
        return WrapNavigationRail(new StandardNavigationChildren(children, label ?? "", vertical: true), options);
    }

    private static UiWidget WrapNavigationRail(UiWidget content, Material3NavigationRailOptions options)
    {
        if (options.Header is { } header)
            content = new NavigationRailWithHeader(header, content);
        return new StandardNavigationSurface<NavigationRailLayout>(content, options.ContainerColor, options.ContentColor,
            0, options.WindowInsets);
    }

    private static readonly Material3NavigationBarOptions DefaultNavigationBarOptions = new();
    private static readonly Material3NavigationRailOptions DefaultNavigationRailOptions = new();

    private static Material3NavigationBarOptions ValidateNavigationBarOptions(Material3NavigationBarOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!ValidSurfaceDimension(options.TonalElevation))
            throw new ArgumentOutOfRangeException(nameof(options), "Tonal elevation must be finite and nonnegative.");
        new UiContainerOptions(Padding: options.WindowInsets.GetValueOrDefault()).Validate();
        return options;
    }

    private static Material3NavigationRailOptions ValidateNavigationRailOptions(Material3NavigationRailOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        new UiContainerOptions(Padding: options.WindowInsets.GetValueOrDefault()).Validate();
        return options;
    }

    private interface IStandardNavigationLayout : IUiContainerLayout
    {
        static abstract bool Vertical { get; }
    }

    private sealed class StandardNavigationSurface<TLayout>(UiWidget content, UiColor? containerColor, UiColor? contentColor,
        float tonalElevation, UiEdgeInsets? windowInsets) : UiContainerBox<TLayout, UiPlainContainerPresentation>(content)
        where TLayout : IStandardNavigationLayout
    {
        private UiEdgeInsets Insets(UiImmediateContext ui)
        {
            var bars = ui.WindowInsets.SystemBars;
            var defaults = TLayout.Vertical
                ? ui.RightToLeft ? bars with { Left = 0 } : bars with { Right = 0 }
                : bars with { Top = 0 };
            return ui.RemainingWindowInsets(windowInsets ?? defaults);
        }

        protected override UiContainerOptions ResolveLayoutOptions(UiControlContext context)
            => new(Padding: Insets(context.Immediate));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            ref readonly var scheme = ref Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var container = containerColor ?? (TLayout.Vertical ? scheme.Surface : scheme.SurfaceContainer);
            var tone = AddSurfaceElevation(ui, tonalElevation);
            var fill = forced?.Canvas ?? ElevatedSurfaceColor(in scheme, container, tone);
            var ink = forced?.CanvasText ?? contentColor ?? SurfaceContentColor(in scheme, container,
                context.TextDefaults.Color ?? context.Theme.Text);
            using var elevation = ui.BeginSurfaceTonalScope(tone);
            using var text = ui.BeginTextDefaults(new(Color: ink));
            using var insets = ui.BeginWindowInsetsConsumption(Insets(ui));
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try
            {
                ui.RenderContainer<UiPlainContainerPresentation>(Child, layout,
                    new(fill, ink, 0, default, default));
            }
            finally
            {
                ui.PopStyleColor();
            }
        }
    }

    private interface INavigationBarHeight
    {
        static abstract float Minimum { get; }
    }

    private readonly struct RegularNavigationBarHeight : INavigationBarHeight
    {
        public static float Minimum => BottomDestinations.Height;
    }

    private readonly struct ShortNavigationBarHeight : INavigationBarHeight
    {
        public static float Minimum => ShortNavigationBarMinHeight;
    }

    private readonly struct NavigationBarLayout<THeight> : IStandardNavigationLayout where THeight : INavigationBarHeight
    {
        public static bool Vertical => false;

        public static UiContainerLayoutResult Measure(UiControlContext context, UiWidget child, UiContainerOptions options,
            UiBoxConstraints constraints)
        {
            var padding = options.Padding;
            var minimum = MathF.Min(constraints.MaxHeight, THeight.Minimum + padding.Top + padding.Bottom);
            var width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : (float?)null;
            using var insets = context.Immediate.BeginWindowInsetsConsumption(padding);
            var layout = UiBoxContainerLayout.Measure(context, child, options with { Width = width },
                constraints with { MinHeight = MathF.Max(minimum, constraints.MinHeight) });
            return UiBoxContainerLayout.CenterInMinimumTarget(layout, padding, new(0, layout.Surface.Height));
        }
    }

    private readonly struct NavigationRailLayout : IStandardNavigationLayout
    {
        public static bool Vertical => true;

        public static UiContainerLayoutResult Measure(UiControlContext context, UiWidget child, UiContainerOptions options,
            UiBoxConstraints constraints)
        {
            var insets = options.Padding;
            var padding = insets with { Top = insets.Top + 4, Bottom = insets.Bottom + 4 };
            var minimum = MathF.Min(constraints.MaxWidth, RailDestinations.MinWidth + insets.Left + insets.Right);
            var height = float.IsFinite(constraints.MaxHeight) ? constraints.MaxHeight : (float?)null;
            using var scope = context.Immediate.BeginWindowInsetsConsumption(insets);
            var layout = UiBoxContainerLayout.Measure(context, child, options with { Padding = padding, Height = height },
                constraints with { MinWidth = MathF.Max(minimum, constraints.MinWidth) });
            return UiBoxContainerLayout.CenterInMinimumTarget(layout, padding, new(layout.Surface.Width, 0));
        }
    }
}
