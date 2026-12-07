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
    {
        ArgumentNullException.ThrowIfNull(bottomRow);
        return TallTopBar(title, subtitle, navigation, actions, subtitle is null ? 112 : 136,
            Material3TextStyle.HeadlineMedium, Surface(bottomRow));
    }

    private readonly struct BarActions : IUiToolbarPresentation
    {
        public static UiEdgeInsets Padding(UiToolbarOptions options)
            => options.Vertical ? new(4, 8, 4, 8) : new(8, 4, 8, 4);
    }

}
