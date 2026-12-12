using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget AppBarRow(string label, UiWidget[] actions)
        => new UiToolbar<BarActions>(label, actions);

    public static UiWidget AppBarColumn(string label, UiWidget[] actions)
        => new UiToolbar<BarActions>(label, actions, new(Vertical: true));

    public static UiWidget HorizontalFloatingToolbar(string label, UiWidget[] actions)
        => CreateAdaptiveToolbar(label, actions, AlwaysExpandedToolbar, null, vertical: false);

    public static UiWidget VerticalFloatingToolbar(string label, UiWidget[] actions)
        => CreateAdaptiveToolbar(label, actions, AlwaysExpandedToolbar, null, vertical: true);

    public static UiWidget TwoRowsTopAppBar(string title, UiWidget bottomRow, string? subtitle = null,
        UiWidget? navigation = null, UiWidget? actions = null)
        => TwoRowsTopAppBar(DefaultTopAppBarOptions, title, bottomRow, subtitle, navigation, actions);

    public static UiWidget TwoRowsTopAppBar(Material3TopAppBarOptions options, string title, UiWidget bottomRow,
        string? subtitle = null, UiWidget? navigation = null, UiWidget? actions = null)
    {
        ArgumentNullException.ThrowIfNull(bottomRow);
        return TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 112 : 136,
            Material3TextStyle.HeadlineMedium, bottomRow, options, titleBottomPadding: 0);
    }

    /// <summary>Provides separate text for the expanded and collapsed rows of a two-row app bar.</summary>
    public static UiWidget TwoRowsTopAppBar(Material3TopAppBarOptions options, string expandedTitle, string collapsedTitle,
        string? expandedSubtitle = null, string? collapsedSubtitle = null, UiWidget? navigation = null, UiWidget? actions = null)
    {
        ArgumentNullException.ThrowIfNull(collapsedTitle);
        return CreateTopBar(expandedTitle, expandedSubtitle, navigation, actions, expandedSubtitle is null ? 112 : 136,
            Material3TextStyle.HeadlineMedium, centerTitle: false, options: options, titleBottomPadding: 0,
            collapsedTitle: collapsedTitle, collapsedSubtitle: collapsedSubtitle);
    }

    public static UiWidget TwoRowsTopAppBar(Material3AppBarTitleContent expandedContent, Material3AppBarTitleContent collapsedContent,
        Material3TopAppBarOptions? options = null, UiWidget? navigation = null, UiWidget? actions = null)
        => CreateContentTopBar(expandedContent, collapsedContent, navigation, actions, expandedContent?.Subtitle is null ? 112 : 136,
            Material3TextStyle.HeadlineMedium, centerTitle: false, options);

    private readonly struct BarActions : IUiToolbarPresentation
    {
        public static UiEdgeInsets Padding(UiToolbarOptions options)
            => options.Vertical ? new(4, 8, 4, 8) : new(8, 4, 8, 4);
    }

}
