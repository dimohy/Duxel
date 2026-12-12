using Duxel.Core;

namespace Duxel.Material3;

[UiDslOptions]
public sealed record Material3PlainTooltipOptions(float MaxWidth = 200, UiPopupPosition Position = UiPopupPosition.Above,
    float Gap = 4, bool WithCaret = false, bool Persistent = false, bool EnableUserInput = true, bool FocusOnOpen = false,
    float HoverDelaySeconds = 0, float CornerRadius = 4, float ShadowElevation = 0,
    UiColor? ContainerColor = null, UiColor? ContentColor = null)
{
    /// <summary>Elevation added to the surrounding Material surface for tonal color and nested content.</summary>
    [UiDslOptions]
    public float TonalElevation { get; init; }

    [UiDslOptions]
    public Material3SurfaceCorners? Corners { get; init; }

    [UiDslOptions]
    public Material3TooltipCaretSize? CaretSize { get; init; }

    [UiDslOptions]
    public Material3SurfacePolygon? Polygon { get; init; }

    [UiDslOptions]
    public Material3SurfacePolygon? CaretPolygon { get; init; }

    /// <summary>Applies Material anchor placement, including flip and viewport clamping.</summary>
    [UiDslOptions]
    public Material3TooltipAnchorPosition? AnchorPosition { get; init; }

    [UiDslOptions]
    public UiPopupPositionProvider? PositionProvider { get; init; }

    /// <summary>Moves focus into the tooltip and keeps input there until dismissal.</summary>
    [UiDslOptions]
    public bool Focusable { get; init; }

    /// <summary>Lets keyboard and accessibility focus enter an action provided in the tooltip content.</summary>
    [UiDslOptions]
    public bool HasAction { get; init; }

    /// <summary>Handles outside presses and Escape. Dismiss the tooltip state to accept the request.</summary>
    [UiDslOptions]
    public Action? OnDismissRequest { get; init; }

    /// <summary>Accessible name for the action that reveals the tooltip. Null hides this action.</summary>
    [UiDslOptions]
    public string? ShowActionLabel { get; init; } = "Show tooltip";

    internal void Validate()
    {
        if (!float.IsFinite(MaxWidth) || MaxWidth <= 0 || !float.IsFinite(Gap) || Gap < 0 ||
            !float.IsFinite(HoverDelaySeconds) || HoverDelaySeconds < 0 ||
            !float.IsFinite(CornerRadius) || CornerRadius < 0 || !float.IsFinite(ShadowElevation) || ShadowElevation < 0 ||
            !float.IsFinite(TonalElevation) || TonalElevation < 0)
            throw new ArgumentOutOfRangeException(nameof(Material3PlainTooltipOptions));
        Corners?.Validate();
        CaretSize?.Validate();
        Material.ValidateTooltipActionLabel(ShowActionLabel);
        if (Corners is not null && Polygon is not null)
            throw new ArgumentException("Specify corner radii or a body polygon.", nameof(Polygon));
    }
}

public static partial class Material
{
    public static UiWidget PlainTooltip(UiWidget target, string text, float delaySeconds = .5f)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (!float.IsFinite(delaySeconds) || delaySeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(delaySeconds));
        var name = UiAccessibilityTree.ContainsControl(text) ? string.Create(text.Length, text, static (characters, source) =>
        {
            for (var i = 0; i < source.Length; i++)
                characters[i] = char.IsControl(source[i]) ? ' ' : source[i];
        }).Trim() : text;
        ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(text));
        return CreatePlainTooltip(target, Text(text, Material3TextStyle.BodySmall), name, new(),
            new(HoverDelaySeconds: delaySeconds), text);
    }

    /// <summary>Adds Material 3 help content to an existing widget without replacing its input behavior.</summary>
    public static UiWidget PlainTooltip(UiWidget target, UiWidget content, string accessibleName,
        Material3TooltipState? state = null, Material3PlainTooltipOptions? options = null)
    {
        ValidateTooltipContent(target, content, accessibleName);
        options ??= new();
        options.Validate();
        return CreatePlainTooltip(target, content, accessibleName, state ?? new(), options);
    }

    private static UiWidget CreatePlainTooltip(UiWidget target, UiWidget content, string accessibleName, Material3TooltipState state,
        Material3PlainTooltipOptions options, string? description = null, bool dismissOnTouchRelease = false)
    {
        var body = new TooltipContentSlot(content, TooltipContentRole.Plain, options.ContentColor);
        return new TooltipPopoverWidget(target, accessibleName, body, state,
            TooltipPopoverOptions(options.MaxWidth, options.Position, options.Gap, options.WithCaret, options.FocusOnOpen || options.Focusable,
                new(options.Persistent, options.EnableUserInput, options.HoverDelaySeconds, HasAction: options.HasAction,
                    DismissOnTouchRelease: dismissOnTouchRelease),
                new(options.ContainerColor, options.ContentColor, options.CornerRadius, MaterialSurfaceShadow(options.ShadowElevation),
                    options.TonalElevation),
                options.Corners, options.CaretSize, options.Polygon, options.CaretPolygon, isPlain: true,
                MaterialTooltipPlacement.Resolve(options.PositionProvider, options.AnchorPosition),
                options.OnDismissRequest, UiPopoverAppearance.Inverted)
                with
                {
                    ContentPadding = new(8, 4), TooltipAnchorDescription = description, TrapFocus = options.Focusable,
                    TooltipShowActionLabel = options.EnableUserInput ? options.ShowActionLabel : null
                });
    }

    internal static void ValidateTooltipActionLabel(string? label)
    {
        if (label is not null && (string.IsNullOrWhiteSpace(label) || UiAccessibilityTree.ContainsControl(label, false)))
            throw new ArgumentException("The tooltip action requires a nonempty name on one line.", "showActionLabel");
    }
}
