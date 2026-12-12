using Duxel.Core;

namespace Duxel.Material3;

public sealed partial record Material3ModalBottomSheetOptions
{
    /// <summary>True uses dark status icons. Null derives the icon mode from the sheet's content color.</summary>
    [UiDslOptions] public bool? IsAppearanceLightStatusBars { get; init; }

    /// <summary>True uses dark navigation icons. Null derives the icon mode from the sheet's content color.</summary>
    [UiDslOptions] public bool? IsAppearanceLightNavigationBars { get; init; }

    internal UiWindowBarAppearance BarAppearance(UiColor foreground)
    {
        var darkContent = IsAppearanceLightStatusBars is null || IsAppearanceLightNavigationBars is null
            ? IsDark(foreground) : false;
        return new(IconColor(IsAppearanceLightStatusBars ?? darkContent),
            IconColor(IsAppearanceLightNavigationBars ?? darkContent));

        static UiColor IconColor(bool dark) => dark ? new(0, 0, 0) : new(255, 255, 255);
        static bool IsDark(UiColor color) => color != default &&
            .2126 * Linear(color.Rgba) + .7152 * Linear(color.Rgba >> 8) + .0722 * Linear(color.Rgba >> 16) <= .5;
        static double Linear(uint byteValue)
        {
            var channel = (byteValue & 255) / 255d;
            return channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4);
        }
    }
}

public enum Material3SheetValue
{
    Hidden = 0,
    PartiallyExpanded = 1,
    Expanded = 2
}

/// <summary>Layout and available resting positions of a standard bottom sheet.</summary>
/// <remarks>A positive infinite Height uses the available height or sizes to content in an unbounded layout.</remarks>
[UiDslOptions]
public sealed record Material3BottomSheetOptions(
    float Height = float.PositiveInfinity,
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
    Material3SheetContentInsets? ContentInsets = null)
{
    [UiDslOptions] public UiColor? ContainerColor { get; init; }
    [UiDslOptions] public UiColor? ContentColor { get; init; }
    [UiDslOptions] public bool UseFullWidth { get; init; }
    [UiDslOptions] public Material3SheetGestureThresholds? GestureThresholds { get; init; }
    /// <summary>Help text above the handle. Null disables the tooltip.</summary>
    [UiDslOptions] public string? DragHandleTooltip { get; init; } = Material.DefaultSheetDragHandleTooltip;
}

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

    [UiDslOptions] public bool AllowHidden { get; init; } = true;
    [UiDslOptions] public Material3SheetGestureThresholds? GestureThresholds { get; init; }
    /// <summary>Help text above the handle. Null disables the tooltip.</summary>
    [UiDslOptions] public string? DragHandleTooltip { get; init; } = Material.DefaultSheetDragHandleTooltip;
}

/// <summary>Distance in DIP and velocity in DIP per second for a moving release between anchors.</summary>
[UiDslOptions]
public sealed record Material3SheetGestureThresholds(float Position = 56, float Velocity = 125)
{
    internal static readonly Material3SheetGestureThresholds Default = new();

    internal void Validate()
    {
        if (!float.IsFinite(Position) || Position <= 0 || !float.IsFinite(Velocity) || Velocity <= 0)
            throw new ArgumentOutOfRangeException(nameof(Material3SheetGestureThresholds), "Sheet thresholds must be finite and positive.");
    }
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
    float? ShadowElevation = null)
{
    [UiDslOptions] public Material3SurfaceCorners? Corners { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? Polygon { get; init; }
    /// <summary>Uses straight cuts with the configured corners or the two default top corners.</summary>
    [UiDslOptions] public bool CutCorners { get; init; }
}

internal readonly record struct Material3SheetAnchors(float ExpandedHeight, float? PartialHeight, bool HasHidden,
    bool PartialFirst = false)
{
    internal bool HasDistinctPartial => PartialHeight < ExpandedHeight;

    internal static Material3SheetAnchors FromContent(float viewportHeight, float expandedHeight,
        bool skipPartiallyExpanded, bool allowHidden, bool deterministic = true)
    {
        var half = viewportHeight / 2;
        var hasPartial = !skipPartiallyExpanded && expandedHeight > 0 && (deterministic || expandedHeight > half);
        return new(expandedHeight, hasPartial ? MathF.Min(half, expandedHeight) : null, HasHidden: allowHidden);
    }

    internal bool ShouldPromoteFrom(Material3SheetAnchors previous, Material3SheetValue requested)
        => requested == Material3SheetValue.PartiallyExpanded && previous.PartialHeight == previous.ExpandedHeight
            && HasDistinctPartial;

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
        => anchor == Material3SheetValue.Expanded && PartialHeight is > 0
            ? Material3SheetValue.PartiallyExpanded : Minimum;

    internal UiAccessibilitySurfaceActions GetAccessibilityActions(Material3SheetValue current, bool enabled, string dismissLabel)
    {
        if (!enabled || current == Material3SheetValue.Hidden || HeightOf(current) <= 0)
            return default;
        var expand = current == Material3SheetValue.PartiallyExpanded && PartialHeight.HasValue;
        var collapse = current == Material3SheetValue.Expanded && PartialHeight is > 0;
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

    internal float DampenRelease(float height, float velocity, Material3SheetGestureThresholds thresholds)
    {
        const float maximumSpeed = 8000;
        const float boundaryZone = 125;
        var clamped = Math.Clamp(velocity, -maximumSpeed, maximumSpeed);
        if (clamped >= 0 || !HasHidden || height >= boundaryZone)
            return clamped;

        var fraction = MathF.Max(0, height) / boundaryZone;
        var damped = clamped * fraction * fraction;
        return clamped <= -thresholds.Velocity ? MathF.Min(damped, -thresholds.Velocity) : damped;
    }

    internal Material3SheetValue Settle(float height, float velocity, Material3SheetGestureThresholds thresholds)
    {
        var lower = Minimum;
        var upper = Resolve(Material3SheetValue.Expanded);
        if (PartialHeight is { } partial)
        {
            if (height == partial)
            {
                if (height == ExpandedHeight)
                    return upper;
                return height == 0 && PartialFirst && HasHidden ? lower : Material3SheetValue.PartiallyExpanded;
            }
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
        if (velocity == 0)
        {
            var lowerDistance = height - low;
            var upperDistance = high - height;
            // AndroidX chooses the last registered anchor when distances are equal.
            var preferLower = PartialFirst && lower == Material3SheetValue.Hidden && upper == Material3SheetValue.PartiallyExpanded;
            return lowerDistance < upperDistance || lowerDistance == upperDistance && preferLower ? lower : upper;
        }
        if (MathF.Abs(velocity) >= thresholds.Velocity)
            return velocity > 0 ? upper : lower;
        return velocity > 0 ? (height - low >= thresholds.Position ? upper : lower)
            : (high - height >= thresholds.Position ? lower : upper);
    }
}
