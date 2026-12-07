using Duxel.Core;

namespace Duxel.Material3;

public enum Material3SheetValue
{
    Hidden = 0,
    PartiallyExpanded = 1,
    Expanded = 2
}

/// <summary>Layout and available resting positions of a standard bottom sheet.</summary>
[UiDslOptions]
public sealed record Material3BottomSheetOptions(
    float Height = 440,
    float PeekHeight = 56,
    float? ExpandedHeight = null,
    float MaxWidth = 640,
    bool AllowHidden = false,
    bool SkipPartiallyExpanded = false,
    bool SwipeEnabled = true,
    bool ShowDragHandle = true,
    bool ReducedMotion = false,
    string AccessibilityLabel = "Bottom sheet",
    Material3SheetSurfaceOptions? Surface = null,
    Material3SheetContentInsets? ContentInsets = null);

/// <summary>Appearance and input options for a non-modal sheet placed in a bounded layout.</summary>
[UiDslOptions]
public sealed record Material3StandaloneBottomSheetOptions(
    float? MaxWidth = 640,
    bool SkipPartiallyExpanded = false,
    bool SwipeEnabled = true,
    bool ShowDragHandle = true,
    bool DismissOnEscape = true,
    bool ReducedMotion = false,
    string AccessibilityLabel = "Bottom sheet",
    Material3SheetSurfaceOptions? Surface = null,
    Material3SheetContentInsets? ContentInsets = null)
{
    /// <summary>Overrides host bottom safe-drawing insets. An empty value disables the automatic padding.</summary>
    [UiDslOptions] public Material3SheetContentInsets? WindowInsets { get; init; }

    /// <summary>Enables Back key and predictive edge gestures while this non-modal sheet is visible.</summary>
    [UiDslOptions] public bool DismissOnBack { get; init; } = true;

    /// <summary>Allows a mouse drag to preview Back from the window edge.</summary>
    [UiDslOptions] public bool AllowMouseBackGesture { get; init; }
}

/// <summary>Explicit layout insets around the sheet's handle and content.</summary>
[UiDslOptions]
public sealed record Material3SheetContentInsets(float Left = 0, float Top = 0, float Right = 0, float Bottom = 0)
{
    internal UiEdgeInsets ToLayoutInsets()
    {
        if (!float.IsFinite(Left + Right) || !float.IsFinite(Top + Bottom) ||
            Left < 0 || Top < 0 || Right < 0 || Bottom < 0)
            throw new ArgumentOutOfRangeException(nameof(Material3SheetContentInsets), "Sheet insets must be finite and nonnegative.");
        return new(Left, Top, Right, Bottom);
    }
}

/// <summary>Surface roles and shape for a state-bound Material 3 bottom sheet.</summary>
[UiDslOptions]
public sealed record Material3SheetSurfaceOptions(
    float TopCornerRadius = 28,
    UiColor? ContainerColor = null,
    UiColor? ContentColor = null,
    float TonalElevation = 0,
    float? ShadowElevation = null);

internal readonly record struct Material3SheetAnchors(float ExpandedHeight, float? PartialHeight, bool HasHidden)
{
    internal const float VelocityThreshold = 125;
    private const float PositionalThreshold = 56;

    internal Material3SheetValue Minimum => HasHidden ? Material3SheetValue.Hidden
        : PartialHeight.HasValue ? Material3SheetValue.PartiallyExpanded : Material3SheetValue.Expanded;

    internal Material3SheetValue Resolve(Material3SheetValue requested) => requested switch
    {
        Material3SheetValue.Hidden => Minimum,
        Material3SheetValue.PartiallyExpanded when PartialHeight.HasValue => requested,
        Material3SheetValue.PartiallyExpanded or Material3SheetValue.Expanded =>
            ExpandedHeight > 0 ? Material3SheetValue.Expanded : Material3SheetValue.Hidden,
        _ => throw new ArgumentOutOfRangeException(nameof(requested))
    };

    internal float HeightOf(Material3SheetValue anchor) => anchor switch
    {
        Material3SheetValue.Hidden => 0,
        Material3SheetValue.PartiallyExpanded => PartialHeight!.Value,
        _ => ExpandedHeight
    };

    internal Material3SheetValue StepDown(Material3SheetValue anchor)
        => anchor == Material3SheetValue.Expanded && PartialHeight.HasValue
            ? Material3SheetValue.PartiallyExpanded : Minimum;

    internal UiAccessibilitySurfaceActions GetAccessibilityActions(Material3SheetValue current, bool enabled, string dismissLabel)
    {
        if (!enabled || current == Material3SheetValue.Hidden || HeightOf(current) <= 0)
            return default;
        var expand = current == Material3SheetValue.PartiallyExpanded && PartialHeight < ExpandedHeight;
        var collapse = current == Material3SheetValue.Expanded && PartialHeight is > 0 && PartialHeight < ExpandedHeight;
        UiAccessibilityExpansionState? expansion = expand ? UiAccessibilityExpansionState.PartiallyExpanded
            : collapse ? UiAccessibilityExpansionState.Expanded : null;
        return new(expansion, expand, collapse, HasHidden ? dismissLabel : null);
    }

    internal static Material3SheetValue AccessibilityTarget(UiAccessibilityAction action) => action switch
    {
        UiAccessibilityAction.Expand => Material3SheetValue.Expanded,
        UiAccessibilityAction.Collapse => Material3SheetValue.PartiallyExpanded,
        UiAccessibilityAction.Invoke => Material3SheetValue.Hidden,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    internal Material3SheetValue Settle(Material3SheetValue origin, float height, float velocity)
    {
        var lower = Minimum;
        var upper = Resolve(Material3SheetValue.Expanded);
        if (PartialHeight is { } partial)
        {
            if (height == partial)
                return Material3SheetValue.PartiallyExpanded;
            if (height < partial)
                upper = Material3SheetValue.PartiallyExpanded;
            else if (partial > 0)
                lower = Material3SheetValue.PartiallyExpanded;
        }

        var low = HeightOf(lower);
        var high = HeightOf(upper);
        if (height <= low)
            return lower;
        if (height >= high)
            return upper;
        if (MathF.Abs(velocity) > VelocityThreshold)
            return velocity > 0 ? upper : lower;
        var threshold = MathF.Min(PositionalThreshold, (high - low) / 2);
        return height < HeightOf(origin) ? (height > high - threshold ? upper : lower)
            : (height >= low + threshold ? upper : lower);
    }
}
