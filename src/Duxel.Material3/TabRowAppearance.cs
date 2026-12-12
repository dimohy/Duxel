using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Reference.Material.TabIndicatorLayout", "Duxel.Material3.Material3TabIndicatorLayout")]

namespace Duxel.Material3;

/// <summary>A tab's start and size in the row's logical reading direction.</summary>
public readonly record struct Material3TabPosition(float Start, float Width, float ContentWidth)
{
    public float End => Start + Width;
}

/// <summary>Geometry supplied for one layout pass of a Material tab indicator.</summary>
public readonly ref struct Material3TabIndicatorLayoutRequest
{
    private readonly UiTabIndicatorGeometry _geometry;
    private readonly ReadOnlySpan<UiTabOption> _items;
    private readonly UiControlContext _context;
    private readonly Func<UiControlContext, UiTabOption, float, float> _measureContent;

    internal Material3TabIndicatorLayoutRequest(UiTabIndicatorGeometry geometry, ReadOnlySpan<UiTabOption> items,
        UiControlContext context, UiRect defaultBounds, bool rightToLeft,
        Func<UiControlContext, UiTabOption, float, float> measureContent)
    {
        _geometry = geometry;
        _items = items;
        _context = context;
        _measureContent = measureContent;
        RightToLeft = rightToLeft;
        DefaultBounds = defaultBounds with { X = LogicalStart(defaultBounds) };
    }

    public int SelectedIndex => _geometry.SelectedIndex;
    public int TabCount => _items.Length;
    public float RowWidth => _geometry.ContentWidth;
    public float RowHeight => _geometry.Viewport.Y;
    public float ViewportWidth => _geometry.Viewport.X;
    public bool RightToLeft { get; }
    /// <summary>The built-in placement, with X measured from the logical start of the entire row.</summary>
    public UiRect DefaultBounds { get; }

    public Material3TabPosition GetTabPosition(int index)
    {
        var tab = _geometry.GetTabBounds(index);
        var item = _items[index];
        return new(LogicalStart(tab), tab.Width, _measureContent(_context, item, tab.Width));
    }

    private float LogicalStart(UiRect bounds) => RightToLeft ? RowWidth - bounds.X - bounds.Width : bounds.X;
}

/// <summary>Returns indicator bounds in logical row coordinates, or null to hide it for this layout pass.</summary>
public delegate UiRect? Material3TabIndicatorMeasure(Material3TabIndicatorLayoutRequest request);

/// <summary>Supplies custom indicator placement to a fixed or scrollable Material tab row.</summary>
public sealed class Material3TabIndicatorLayout
{
    public Material3TabIndicatorMeasure? Calculate { get; set; }
    /// <summary>Use the Material spatial spring for changes to the supplied start and width.</summary>
    public bool Animate { get; set; }
}

/// <summary>Surface and decorative slots for a Material tab row.</summary>
[UiDslOptions]
public sealed record Material3TabRowAppearance(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiColor? DividerColor = null, UiColor? IndicatorColor = null, bool ShowDivider = true, bool ShowIndicator = true)
{
    [UiDslOptions] public UiWidget? Divider { get; init; }
    [UiDslOptions] public UiWidget? Indicator { get; init; }
    [UiDslOptions] public bool? MatchIndicatorContent { get; init; }
    [UiDslOptions] public float? IndicatorHeight { get; init; }
    [UiDslOptions] public Material3TabIndicatorLayout? IndicatorLayout { get; init; }

    internal void Validate()
    {
        if (IndicatorHeight is { } height && (!float.IsFinite(height) || height < 0))
            throw new ArgumentOutOfRangeException(nameof(IndicatorHeight));
    }
}

public static partial class Material
{
    public static UiWidget PrimaryTabRow(string label, UiBinding<int> selected, string[] labels, Material3TabRowAppearance appearance)
        => Destinations<PrimaryTabs>(label, selected, labels, equalTabWidths: true, tabAppearance: appearance);

    public static UiWidget SecondaryTabRow(string label, UiBinding<int> selected, string[] labels, Material3TabRowAppearance appearance)
        => Destinations<SecondaryTabs>(label, selected, labels, equalTabWidths: true, tabAppearance: appearance);

    public static UiWidget PrimaryTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        Material3TabRowAppearance appearance, bool reducedMotion = false)
        => ConfiguredTabs<PrimaryTabs>(label, selected, items, reducedMotion, tabAppearance: appearance);

    public static UiWidget SecondaryTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        Material3TabRowAppearance appearance, bool reducedMotion = false)
        => ConfiguredTabs<SecondaryTabs>(label, selected, items, reducedMotion, tabAppearance: appearance);

    public static UiWidget PrimaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        Material3TabRowAppearance appearance, Material3TabRowScrollOptions? scroll = null,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<PrimaryTabs>(label, selected, labels, scroll: TabRowScroll(previousLabel, nextLabel, scroll), tabAppearance: appearance);

    public static UiWidget SecondaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        Material3TabRowAppearance appearance, Material3TabRowScrollOptions? scroll = null,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<SecondaryTabs>(label, selected, labels, scroll: TabRowScroll(previousLabel, nextLabel, scroll), tabAppearance: appearance);

    public static UiWidget PrimaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        Material3TabRowAppearance appearance, Material3TabRowScrollOptions? scroll = null, string previousLabel = "Previous tabs",
        string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<PrimaryTabs>(label, selected, items, reducedMotion, TabRowScroll(previousLabel, nextLabel, scroll), appearance);

    public static UiWidget SecondaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        Material3TabRowAppearance appearance, Material3TabRowScrollOptions? scroll = null, string previousLabel = "Previous tabs",
        string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<SecondaryTabs>(label, selected, items, reducedMotion, TabRowScroll(previousLabel, nextLabel, scroll), appearance);
}
