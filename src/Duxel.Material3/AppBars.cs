using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget TopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TopBar(title, navigation, actions, 64, centerTitle: false);

    public static UiWidget CenterAlignedTopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TopBar(title, navigation, actions, 64, centerTitle: true);

    public static UiWidget MediumTopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TallTopBar(title, null, navigation, actions, 112, Material3TextStyle.HeadlineSmall);

    public static UiWidget LargeTopAppBar(string title, UiWidget? navigation = null, UiWidget? actions = null)
        => TallTopBar(title, null, navigation, actions, 152, Material3TextStyle.HeadlineMedium);

    public static UiWidget MediumFlexibleTopAppBar(string title, string? subtitle = null, UiWidget? navigation = null,
        UiWidget? actions = null)
        => TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 112 : 136, Material3TextStyle.HeadlineMedium);

    public static UiWidget LargeFlexibleTopAppBar(string title, string? subtitle = null, UiWidget? navigation = null,
        UiWidget? actions = null)
        => TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 120 : 152, Material3TextStyle.DisplaySmall);

    public static UiWidget BottomAppBar(UiWidget actions, UiWidget? floatingAction = null)
        => BottomBar(actions, floatingAction, 80, 16);

    public static UiWidget FlexibleBottomAppBar(UiWidget actions, UiWidget? floatingAction = null, float height = 64)
        => BottomBar(actions, floatingAction, height, 8);

    private static UiWidget TopBar(string title, UiWidget? navigation, UiWidget? actions, float height, bool centerTitle)
        => CreateTopBar(title, null, navigation, actions, height, null, centerTitle);

    private static UiWidget TallTopBar(string title, string? subtitle, UiWidget? navigation, UiWidget? actions,
        float height, Material3TextStyle titleStyle, UiWidget? extraRow = null)
        => CreateTopBar(title, subtitle, navigation, actions, height, titleStyle, false, extraRow);

    private static UiWidget BottomBar(UiWidget actions, UiWidget? floatingAction, float height, float padding)
    {
        ArgumentNullException.ThrowIfNull(actions);
        if (!float.IsFinite(height) || height < 48)
            throw new ArgumentOutOfRangeException(nameof(height));
        return new UiContainerBox<UiBoxContainerLayout, NavigationSurface<BottomDestinations>>(BarSlots(actions, null, floatingAction),
            new(Height: height, Padding: new UiEdgeInsets(padding, 0, padding, 0), Alignment: new UiAlignment(-1, 0)));
    }

    private static UiWidget BarSlots(UiWidget? center, UiWidget? leading, UiWidget? trailing, bool mirrorInRightToLeft = false)
    {
        var slots = new List<UiWidget>(3);
        if (leading is not null)
            slots.Add(leading);
        slots.Add(Dux.Expanded(center ?? EmptyBarSlot()));
        if (trailing is not null)
            slots.Add(trailing);
        return Dux.Row(new UiFlexOptions(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center)
        {
            MirrorInRightToLeft = mirrorInRightToLeft
        }, slots.ToArray());
    }

    private static UiWidget EmptyBarSlot() => Dux.Row(new UiFlexOptions());

    private sealed class CenteredBarLayout(UiWidget leading, UiWidget title, UiWidget trailing)
        : UiArrangedChildrenWidget([leading, title, trailing])
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var available = context.LayoutConstraints;
            var sides = new UiBoxConstraints(0, available.MaxWidth / 2, 0, available.MaxHeight);
            var start = context.MeasureConstrained(leading, sides);
            var end = context.MeasureConstrained(trailing, sides);
            var reserve = MathF.Max(start.X, end.X);
            var text = context.MeasureConstrained(title, new(0, MathF.Max(0, available.MaxWidth - 2 * reserve),
                0, available.MaxHeight));
            var width = float.IsFinite(available.MaxWidth) ? available.MaxWidth : text.X + 2 * reserve;
            var size = available.Constrain(new(width, MathF.Max(text.Y, MathF.Max(start.Y, end.Y))));
            var rtl = context.RightToLeft;
            bounds[0] = new(rtl ? size.X - start.X : 0, (size.Y - start.Y) / 2, start.X, start.Y);
            bounds[1] = new((size.X - text.X) / 2, (size.Y - text.Y) / 2, text.X, text.Y);
            bounds[2] = new(rtl ? 0 : size.X - end.X, (size.Y - end.Y) / 2, end.X, end.Y);
            return size;
        }
    }
}
