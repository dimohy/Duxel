namespace Duxel.Core;

[UiDslOptions]
public sealed record FluentTabListScrollOptions(float EdgePadding = 0, float MinimumTabWidth = 0, bool CenterSelectedTab = false,
    string PreviousLabel = "Previous tabs", string NextLabel = "Next tabs")
{
    [UiDslOptions] public bool AnimateSelection { get; init; }
    [UiDslOptions] public bool TouchFling { get; init; } = true;
    [UiDslOptions] public bool FillViewportWidth { get; init; }
    [UiDslOptions] public bool ShowEdgeActions { get; init; } = true;
    [UiDslOptions] public bool ShowOverlayScrollbar { get; init; } = true;
    [UiDslOptions] public UiBinding<float>? Offset { get; init; }
    [UiDslOptions] public UiBinding<float?>? AnimatedTarget { get; init; }
    [UiDslOptions] public UiBinding<float>? MaximumOffset { get; init; }
    [UiDslOptions] public UiBinding<float>? ViewportWidth { get; init; }
    [UiDslOptions] public UiBinding<bool>? IsAnimating { get; init; }

    internal UiTabListScrollOptions ToCore() => new(PreviousLabel, NextLabel)
    {
        EdgePadding = EdgePadding,
        MinimumTabWidth = MinimumTabWidth,
        CenterSelectedTab = CenterSelectedTab,
        AnimateSelection = AnimateSelection,
        TouchFling = TouchFling,
        FillViewportWidth = FillViewportWidth,
        ShowEdgeActions = ShowEdgeActions,
        ShowOverlayScrollbar = ShowOverlayScrollbar,
        Offset = Offset,
        AnimatedTarget = AnimatedTarget,
        MaximumOffset = MaximumOffset,
        ViewportWidth = ViewportWidth,
        IsAnimating = IsAnimating
    };
}

public static partial class Fluent
{
    /// <summary>Creates a tab list whose unique labels double as selection values. Also available in YAML.</summary>
    public static UiWidget TabList(string label, string[] labels, UiBinding<string?> selected, FluentTabListScrollOptions? scroll = null)
    {
        ArgumentNullException.ThrowIfNull(labels);
        var items = Array.ConvertAll(labels, static title => new UiTabOption(title, title));
        return TabList(label, selected, items, new UiTabListOptions { Scroll = scroll?.ToCore() });
    }
}
