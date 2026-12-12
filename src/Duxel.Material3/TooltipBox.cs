using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Placement, input and focus options for caller-supplied tooltip content.</summary>
[UiDslOptions]
public sealed record Material3TooltipBoxOptions(
    Material3TooltipAnchorPosition AnchorPosition = Material3TooltipAnchorPosition.Above,
    float Gap = 4, bool Persistent = false, bool EnableUserInput = true,
    bool Focusable = false, bool HasAction = false, float HoverDelaySeconds = 0)
{
    [UiDslOptions] public float? MaximumWidth { get; init; }
    [UiDslOptions] public UiPopupPositionProvider? PositionProvider { get; init; }
    [UiDslOptions] public Action? OnDismissRequest { get; init; }
    [UiDslOptions] public string? ShowActionLabel { get; init; } = "Show tooltip";
}

public static partial class Material
{
    /// <summary>Anchors unstyled tooltip content to an existing widget.</summary>
    public static UiWidget TooltipBox(UiWidget target, UiWidget content, string accessibleName,
        Material3TooltipState? state = null, Material3TooltipBoxOptions? options = null)
    {
        ValidateTooltipContent(target, content, accessibleName);
        options ??= new();
        if (!float.IsFinite(options.Gap) || options.Gap < 0 || !float.IsFinite(options.HoverDelaySeconds) || options.HoverDelaySeconds < 0
            || options.MaximumWidth is { } limit && (!float.IsFinite(limit) || limit <= 0))
            throw new ArgumentOutOfRangeException(nameof(options));
        ValidateTooltipActionLabel(options.ShowActionLabel);
        var popup = TooltipPopoverOptions(options.MaximumWidth ?? float.MaxValue, UiPopupPosition.Above, options.Gap,
            false, options.Focusable, new(options.Persistent, options.EnableUserInput, options.HoverDelaySeconds, HasAction: options.HasAction),
            default, null, null, null, null, isPlain: false,
            MaterialTooltipPlacement.Resolve(options.PositionProvider, options.AnchorPosition), options.OnDismissRequest)
            with
            {
                ContentPadding = new UiEdgeInsets(), TooltipContentOwnsSurface = true, TrapFocus = options.Focusable,
                TooltipShowActionLabel = options.EnableUserInput ? options.ShowActionLabel : null
            };
        return new TooltipPopoverWidget(target, accessibleName, content, state ?? new(), popup);
    }
}
