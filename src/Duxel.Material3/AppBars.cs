using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Logical horizontal alignment of a Material app bar's title and subtitle.</summary>
public enum Material3AppBarTitleAlignment { Start, Center, End }

/// <summary>Custom title and optional subtitle for one state of a Material top app bar.</summary>
[UiDslOptions]
public sealed record Material3AppBarTitleContent(UiWidget Title, UiWidget? Subtitle = null);

/// <summary>Window insets, interior padding, heights, and color roles of a Material top app bar.</summary>
[UiDslOptions]
public sealed record Material3TopAppBarOptions(UiEdgeInsets? WindowInsets = null, UiEdgeInsets? ContentPadding = null,
    UiColor? ContainerColor = null, UiColor? ScrolledContainerColor = null, UiColor? NavigationIconColor = null,
    UiColor? TitleColor = null, UiColor? ActionIconColor = null, UiColor? SubtitleColor = null,
    float? ExpandedHeight = null, float? CollapsedHeight = null,
    Material3AppBarTitleAlignment? TitleAlignment = null);

/// <summary>Window insets, interior padding, and colors of a Material bottom app bar.</summary>
[UiDslOptions]
public sealed record Material3BottomAppBarOptions(UiEdgeInsets? WindowInsets = null, UiEdgeInsets? ContentPadding = null,
    UiColor? ContainerColor = null, UiColor? ContentColor = null, float TonalElevation = 0,
    UiMainAxisAlignment? HorizontalArrangement = null, float Spacing = 0);

public static partial class Material
{
    private static readonly Material3TopAppBarOptions DefaultTopAppBarOptions = new();
    private static readonly Material3BottomAppBarOptions DefaultBottomAppBarOptions = new();
    private const float TopBarSlotPadding = 4;
    private const float TopBarTitleInset = 16 - TopBarSlotPadding;

    public static UiWidget TopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TopBar(title, navigation, actions, 64, centerTitle: false);

    public static UiWidget TopAppBar(Material3TopAppBarOptions options, string title, UiWidget? navigation = null,
        UiWidget? actions = null, string? subtitle = null)
        => CreateTopBar(title, subtitle, navigation, actions, 64, null, centerTitle: false, options: options);

    public static UiWidget TopAppBar(Material3AppBarTitleContent titleContent, Material3TopAppBarOptions? options = null,
        UiWidget? navigation = null, UiWidget? actions = null)
        => CreateContentTopBar(titleContent, null, navigation, actions, 64, null, centerTitle: false, options);

    public static UiWidget CenterAlignedTopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TopBar(title, navigation, actions, 64, centerTitle: true);

    public static UiWidget CenterAlignedTopAppBar(Material3TopAppBarOptions options, string title,
        UiWidget? navigation = null, UiWidget? actions = null) => TopBar(title, navigation, actions, 64, centerTitle: true, options);

    public static UiWidget CenterAlignedTopAppBar(Material3AppBarTitleContent titleContent, Material3TopAppBarOptions? options = null,
        UiWidget? navigation = null, UiWidget? actions = null)
        => CreateContentTopBar(titleContent, null, navigation, actions, 64, null, centerTitle: true, options);

    public static UiWidget MediumTopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TallTopBar(title, null, navigation, actions, 112, Material3TextStyle.HeadlineSmall);

    public static UiWidget MediumTopAppBar(Material3TopAppBarOptions options, string title, UiWidget? navigation = null,
        UiWidget? actions = null) => TallTopBar(title, null, navigation, actions, 112, Material3TextStyle.HeadlineSmall, options: options);

    public static UiWidget MediumTopAppBar(Material3AppBarTitleContent expandedContent, Material3AppBarTitleContent collapsedContent,
        Material3TopAppBarOptions? options = null, UiWidget? navigation = null, UiWidget? actions = null)
        => CreateContentTopBar(expandedContent, collapsedContent, navigation, actions, 112, Material3TextStyle.HeadlineSmall,
            centerTitle: false, options, titleBottomPadding: 24);

    public static UiWidget LargeTopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TallTopBar(title, null, navigation, actions, 152, Material3TextStyle.HeadlineMedium, titleBottomPadding: 28);

    public static UiWidget LargeTopAppBar(Material3TopAppBarOptions options, string title, UiWidget? navigation = null,
        UiWidget? actions = null) => TallTopBar(title, null, navigation, actions, 152, Material3TextStyle.HeadlineMedium,
            options: options, titleBottomPadding: 28);

    public static UiWidget LargeTopAppBar(Material3AppBarTitleContent expandedContent, Material3AppBarTitleContent collapsedContent,
        Material3TopAppBarOptions? options = null, UiWidget? navigation = null, UiWidget? actions = null)
        => CreateContentTopBar(expandedContent, collapsedContent, navigation, actions, 152, Material3TextStyle.HeadlineMedium,
            centerTitle: false, options, titleBottomPadding: 28);

    public static UiWidget MediumFlexibleTopAppBar(string title, string? subtitle = null, UiWidget? navigation = null,
        UiWidget? actions = null)
        => TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 112 : 136, Material3TextStyle.HeadlineMedium);

    public static UiWidget MediumFlexibleTopAppBar(Material3TopAppBarOptions options, string title, string? subtitle = null,
        UiWidget? navigation = null, UiWidget? actions = null)
        => TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 112 : 136, Material3TextStyle.HeadlineMedium, options: options);

    public static UiWidget MediumFlexibleTopAppBar(Material3AppBarTitleContent expandedContent, Material3AppBarTitleContent collapsedContent,
        Material3TopAppBarOptions? options = null, UiWidget? navigation = null, UiWidget? actions = null)
        => CreateContentTopBar(expandedContent, collapsedContent, navigation, actions, expandedContent?.Subtitle is null ? 112 : 136,
            Material3TextStyle.HeadlineMedium, centerTitle: false, options, titleBottomPadding: 24);

    public static UiWidget LargeFlexibleTopAppBar(string title, string? subtitle = null, UiWidget? navigation = null,
        UiWidget? actions = null)
        => TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 120 : 152, Material3TextStyle.DisplaySmall,
            titleBottomPadding: 28);

    public static UiWidget LargeFlexibleTopAppBar(Material3TopAppBarOptions options, string title, string? subtitle = null,
        UiWidget? navigation = null, UiWidget? actions = null)
        => TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 120 : 152, Material3TextStyle.DisplaySmall,
            options: options, titleBottomPadding: 28);

    public static UiWidget LargeFlexibleTopAppBar(Material3AppBarTitleContent expandedContent, Material3AppBarTitleContent collapsedContent,
        Material3TopAppBarOptions? options = null, UiWidget? navigation = null, UiWidget? actions = null)
        => CreateContentTopBar(expandedContent, collapsedContent, navigation, actions, expandedContent?.Subtitle is null ? 120 : 152,
            Material3TextStyle.DisplaySmall, centerTitle: false, options, titleBottomPadding: 28);

    public static UiWidget BottomAppBar(UiWidget actions, UiWidget? floatingAction = null)
        => BottomBar(actions, floatingAction, 80, flexible: false);

    public static UiWidget BottomAppBar(Material3BottomAppBarOptions options, UiWidget actions, UiWidget? floatingAction = null)
        => BottomBar(actions, floatingAction, 80, flexible: false, options);

    /// <summary>Arranges the supplied children directly from the logical start of the bottom app bar.</summary>
    public static UiWidget BottomAppBar(UiWidget[] content, Material3BottomAppBarOptions? options = null)
        => BottomBarChildren(content, 80, new(4, 4, 4, 0), UiMainAxisAlignment.Start, options);

    public static UiWidget FlexibleBottomAppBar(UiWidget actions, UiWidget? floatingAction = null, float height = 64)
        => BottomBar(actions, floatingAction, height, flexible: true);

    public static UiWidget FlexibleBottomAppBar(Material3BottomAppBarOptions options, UiWidget actions,
        UiWidget? floatingAction = null, float height = 64) => BottomBar(actions, floatingAction, height, flexible: true, options);

    /// <summary>Distributes the individual children of a flexible bottom app bar from its logical leading edge.</summary>
    public static UiWidget FlexibleBottomAppBar(UiWidget[] content, Material3BottomAppBarOptions? options = null, float height = 64)
        => BottomBarChildren(content, float.IsFinite(height) && height > 0 ? height : 64,
            new(16, 0, 16, 0), UiMainAxisAlignment.SpaceBetween, options);

    private static UiWidget BottomBarChildren(UiWidget[] content, float height, UiEdgeInsets padding,
        UiMainAxisAlignment defaultArrangement, Material3BottomAppBarOptions? options)
    {
        ArgumentNullException.ThrowIfNull(content);
        options ??= DefaultBottomAppBarOptions;
        var row = Dux.Row(new UiFlexOptions(options.Spacing,
            MainAxisAlignment: options.HorizontalArrangement ?? defaultArrangement,
            CrossAxisAlignment: UiCrossAxisAlignment.Center) { MirrorInRightToLeft = true }, content);
        return BottomBarSurface(row, height, padding, options);
    }

    private static UiWidget TopBar(string title, UiWidget? navigation, UiWidget? actions, float height, bool centerTitle,
        Material3TopAppBarOptions? options = null)
        => CreateTopBar(title, null, navigation, actions, height, null, centerTitle, options: options);

    private static UiWidget TallTopBar(string title, string? subtitle, UiWidget? navigation, UiWidget? actions,
        float height, Material3TextStyle titleStyle, UiWidget? extraRow = null, Material3TopAppBarOptions? options = null,
        float titleBottomPadding = 24)
        => CreateTopBar(title, subtitle, navigation, actions, height, titleStyle, false, extraRow, options, titleBottomPadding);

    private static UiWidget BottomBar(UiWidget actions, UiWidget? floatingAction, float height, bool flexible,
        Material3BottomAppBarOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(actions);
        options ??= DefaultBottomAppBarOptions;
        if (!float.IsFinite(height) || height < 48)
            throw new ArgumentOutOfRangeException(nameof(height));
        var padding = flexible ? new UiEdgeInsets(16, 0, 16, 0) : new(4, 4, 4, 0);
        if (!flexible && floatingAction is not null)
            floatingAction = new BottomBarFloatingAction(floatingAction);
        var row = BarSlots(actions, null, floatingAction, mirrorInRightToLeft: true, spacing: flexible ? 8 : 0);
        return BottomBarSurface(row, height, padding, options);
    }

    private static UiWidget BottomBarSurface(UiWidget content, float height, UiEdgeInsets padding, Material3BottomAppBarOptions options)
    {
        if (!ValidSurfaceDimension(options.TonalElevation))
            throw new ArgumentOutOfRangeException(nameof(options));
        new UiContainerOptions(Padding: options.WindowInsets ?? default).Validate();
        var body = new UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(new BottomBarContent(content),
            new(Height: height, Padding: options.ContentPadding ?? padding, Alignment: new UiAlignment(-1, 0)));
        return new StandardNavigationSurface<BottomAppBarLayout>(body, options.ContainerColor, options.ContentColor,
            options.TonalElevation, options.WindowInsets);
    }

    private sealed class BottomBarFloatingAction(UiWidget content) : UiArrangedChildrenWidget([content])
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var top = MathF.Min(8, limits.MaxHeight);
            var end = MathF.Min(12, limits.MaxWidth);
            var child = context.MeasureConstrained(content, new(0, limits.MaxWidth - end, 0, limits.MaxHeight - top));
            var height = float.IsFinite(limits.MaxHeight) ? limits.MaxHeight : child.Y + top;
            bounds[0] = new(context.RightToLeft ? end : 0, top, child.X, child.Y);
            return limits.Constrain(new(child.X + end, height));
        }
    }

    private sealed class BottomBarContent(UiWidget content) : UiArrangedChildrenWidget([content])
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var size = context.Immediate.MeasureClippedLayoutDecoration(content, context.LayoutConstraints);
            bounds[0] = new(0, 0, size.X, size.Y);
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            using var clip = new UiControlContext(ui).Clip(root);
            ui.RenderClippedLayoutChild(content, root, root);
        }
    }

    private readonly struct BottomAppBarLayout : IStandardNavigationLayout
    {
        public static bool Vertical => false;

        public static UiContainerLayoutResult Measure(UiControlContext context, UiWidget child, UiContainerOptions options,
            UiBoxConstraints constraints)
        {
            using var insets = context.Immediate.BeginWindowInsetsConsumption(options.Padding);
            return UiBoxContainerLayout.Measure(context, child,
                options with { Width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : null }, constraints);
        }
    }

    private static UiWidget BarSlots(UiWidget? center, UiWidget? leading, UiWidget? trailing,
        bool mirrorInRightToLeft = false, float spacing = 8)
    {
        var slots = new List<UiWidget>(3);
        if (leading is not null)
            slots.Add(leading);
        slots.Add(Dux.Expanded(center ?? EmptyBarSlot()));
        if (trailing is not null)
            slots.Add(trailing);
        return Dux.Row(new UiFlexOptions(Spacing: spacing, CrossAxisAlignment: UiCrossAxisAlignment.Center)
        {
            MirrorInRightToLeft = mirrorInRightToLeft
        }, slots.ToArray());
    }

    private static UiWidget EmptyBarSlot() => Dux.Row(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min));

    private static float TitleOffset(Material3AppBarTitleAlignment alignment, float free)
        => alignment switch
        {
            Material3AppBarTitleAlignment.Center => free / 2,
            Material3AppBarTitleAlignment.End => free,
            _ => 0
        };

    private static float TopBarTitleWidth(float width, float navigationSlot, float actionSlot)
        => MathF.Max(0, width - MathF.Max(TopBarTitleInset, navigationSlot) - actionSlot - 2 * TopBarSlotPadding);

    private static float TopBarTitleStart(Material3AppBarTitleAlignment alignment, float width, float titleWidth,
        float navigationSlot, float actionSlot)
    {
        var free = MathF.Max(0, width - titleWidth - 2 * TopBarSlotPadding);
        var end = MathF.Max(0, free - actionSlot);
        var start = MathF.Min(end, MathF.Max(TopBarTitleInset, navigationSlot));
        var offset = Math.Clamp(TitleOffset(alignment, free), start, end) + TopBarSlotPadding;
        return MathF.Min(offset, MathF.Max(0, width - titleWidth));
    }

    private sealed class TopBarLayout(UiWidget leading, UiWidget title, UiWidget trailing, Material3AppBarTitleAlignment alignment)
        : UiArrangedChildrenWidget([leading, title, trailing])
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var available = context.LayoutConstraints;
            var padding = MathF.Min(TopBarSlotPadding, available.MaxWidth / 2);
            var sides = new UiBoxConstraints(0, available.MaxWidth - 2 * padding, 0, available.MaxHeight);
            // Slots take the width of their content, including Dux.Row groups whose default is to fill a bounded width.
            var intrinsic = sides with { MaxWidth = float.PositiveInfinity };
            var start = sides.Constrain(context.MeasureConstrained(leading, intrinsic));
            var end = (sides with { MaxWidth = sides.MaxWidth - start.X }).Constrain(context.MeasureConstrained(trailing, intrinsic));
            var navigationSlot = start.X + padding;
            var actionSlot = end.X + padding;
            var text = context.MeasureConstrained(title, new(0, TopBarTitleWidth(available.MaxWidth, navigationSlot, actionSlot),
                0, available.MaxHeight));
            var width = float.IsFinite(available.MaxWidth) ? available.MaxWidth :
                MathF.Max(TopBarTitleInset, navigationSlot) + text.X + actionSlot + 2 * TopBarSlotPadding;
            var size = available.Constrain(new(width, MathF.Max(text.Y, MathF.Max(start.Y, end.Y))));
            var rtl = context.RightToLeft;
            var titleX = TopBarTitleStart(alignment, size.X, text.X, navigationSlot, actionSlot);
            bounds[0] = new(rtl ? size.X - navigationSlot : padding, (size.Y - start.Y) / 2, start.X, start.Y);
            bounds[1] = new(rtl ? size.X - titleX - text.X : titleX, (size.Y - text.Y) / 2, text.X, text.Y);
            bounds[2] = new(rtl ? padding : size.X - actionSlot, (size.Y - end.Y) / 2, end.X, end.Y);
            return size;
        }
    }
}
