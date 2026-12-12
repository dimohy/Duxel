using Duxel.Core;

namespace Duxel.Material3;

public enum Material3ListItemPosition { Single, First, Middle, Last }
public enum Material3ListItemVerticalAlignment { Adaptive, Top, Center, Bottom }

/// <summary>Appearance and motion options shared by Material list rows.</summary>
[UiDslOptions]
public sealed record Material3ListItemOptions(Material3ListItemPosition Position = Material3ListItemPosition.Single,
    UiEdgeInsets? ContentPadding = null, float? CornerRadius = null,
    UiColor? ContainerColor = null, UiColor? SelectedContainerColor = null,
    UiColor? ContentColor = null, UiColor? SupportingColor = null, bool ReducedMotion = false)
{
    /// <summary>Accessible label for the separate long-click handler.</summary>
    [UiDslOptions] public string? LongClickLabel { get; init; }
    [UiDslOptions] public Material3ListItemShapes? Shapes { get; init; }
    [UiDslOptions] public Material3ListItemColors? Colors { get; init; }
    [UiDslOptions] public Material3ListItemElevation? Elevation { get; init; }
    /// <summary>Sets the classic passive row's surface tint elevation and selects its layout.</summary>
    [UiDslOptions] public float? TonalElevation { get; init; }
    /// <summary>Sets the classic passive row's shadow elevation and selects its layout.</summary>
    [UiDslOptions] public float? ShadowElevation { get; init; }
    [UiDslOptions] public Material3ListItemVerticalAlignment VerticalAlignment { get; init; }
    /// <summary>Uses the Material 3 precision-pointer vertical padding for interactive and segmented rows.</summary>
    [UiDslOptions] public bool PrecisionPointerSizing { get; init; }
}

public static partial class Material
{
    public static UiWidget ListItem(string headline, string? supportingText = null, UiWidget? leading = null,
        UiWidget? trailing = null, string? overline = null)
        => CreateListItem(false, headline, supportingText, leading, trailing, overline);

    public static UiWidget SegmentedListItem(string headline, string? supportingText = null, UiWidget? leading = null,
        UiWidget? trailing = null, string? overline = null)
        => CreateListItem(true, headline, supportingText, leading, trailing, overline);

    public static UiWidget ListItem(Material3ListItemOptions options, string headline, string? supportingText = null,
        UiWidget? leading = null, UiWidget? trailing = null, string? overline = null, bool enabled = true)
        => CreateListItem(false, headline, supportingText, leading, trailing, overline,
            options ?? throw new ArgumentNullException(nameof(options)), enabled);

    public static UiWidget SegmentedListItem(Material3ListItemOptions options, string headline, string? supportingText = null,
        UiWidget? leading = null, UiWidget? trailing = null, string? overline = null, bool enabled = true)
        => CreateListItem(true, headline, supportingText, leading, trailing, overline,
            options ?? throw new ArgumentNullException(nameof(options)), enabled);

    public static UiWidget ListItem(Action onClick, string headline, string? supportingText = null,
        UiWidget? leading = null, UiWidget? trailing = null, string? overline = null, bool enabled = true,
        Material3ListItemOptions? options = null, Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(false, headline, supportingText, leading, trailing, overline, options, enabled,
            ListItemAction(headline, enabled, onClick, interactionSource), onLongClick);

    public static UiWidget SegmentedListItem(Action onClick, string headline, string? supportingText = null,
        UiWidget? leading = null, UiWidget? trailing = null, string? overline = null, bool enabled = true,
        Material3ListItemOptions? options = null, Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(true, headline, supportingText, leading, trailing, overline, options, enabled,
            ListItemAction(headline, enabled, onClick, interactionSource), onLongClick);

    public static UiWidget ListItem(UiBinding<bool> selected, Action onClick, string headline,
        string? supportingText = null, UiWidget? leading = null, UiWidget? trailing = null, string? overline = null,
        bool enabled = true, Material3ListItemOptions? options = null, Action? onLongClick = null,
        UiInteractionSource? interactionSource = null)
        => CreateListItem(false, headline, supportingText, leading, trailing, overline, options, enabled,
            ListItemAction(headline, enabled, onClick, interactionSource, selected ?? throw new ArgumentNullException(nameof(selected))), onLongClick);

    public static UiWidget SegmentedListItem(UiBinding<bool> selected, Action onClick, string headline,
        string? supportingText = null, UiWidget? leading = null, UiWidget? trailing = null, string? overline = null,
        bool enabled = true, Material3ListItemOptions? options = null, Action? onLongClick = null,
        UiInteractionSource? interactionSource = null)
        => CreateListItem(true, headline, supportingText, leading, trailing, overline, options, enabled,
            ListItemAction(headline, enabled, onClick, interactionSource, selected ?? throw new ArgumentNullException(nameof(selected))), onLongClick);

    public static UiWidget ListItem(UiBinding<bool> isChecked, string headline, string? supportingText = null,
        UiWidget? leading = null, UiWidget? trailing = null, string? overline = null, bool enabled = true,
        Material3ListItemOptions? options = null, Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(false, headline, supportingText, leading, trailing, overline, options, enabled,
            ListItemToggle(headline, enabled, isChecked, interactionSource), onLongClick);

    public static UiWidget SegmentedListItem(UiBinding<bool> isChecked, string headline, string? supportingText = null,
        UiWidget? leading = null, UiWidget? trailing = null, string? overline = null, bool enabled = true,
        Material3ListItemOptions? options = null, Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(true, headline, supportingText, leading, trailing, overline, options, enabled,
            ListItemToggle(headline, enabled, isChecked, interactionSource), onLongClick);

    private static SurfaceActivation ListItemAction(string headline, bool enabled, Action onClick,
        UiInteractionSource? source, UiBinding<bool>? selected = null)
    {
        ArgumentNullException.ThrowIfNull(onClick);
        return new(headline, selected is null ? UiSurfaceInputKind.Click : UiSurfaceInputKind.Select, enabled, selected, onClick, source);
    }

    private static SurfaceActivation ListItemToggle(string headline, bool enabled, UiBinding<bool> isChecked, UiInteractionSource? source)
    {
        ArgumentNullException.ThrowIfNull(isChecked);
        return new(headline, UiSurfaceInputKind.Toggle, enabled, isChecked, null, source);
    }

    private static readonly Material3ListItemOptions DefaultListItemOptions = new();

    private static UiWidget CreateListItem(bool segmented, string headline, string? supportingText, UiWidget? leading,
        UiWidget? trailing, string? overline, Material3ListItemOptions? options = null, bool enabled = true,
        SurfaceActivation? activation = null, Action? onLongClick = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(headline);
        return CreateListItem(segmented, Text(headline, Material3TextStyle.BodyLarge),
            supportingText is null ? null : Text(supportingText, Material3TextStyle.BodyMedium), leading, trailing,
            overline is null ? null : Text(overline, Material3TextStyle.LabelSmall),
            options, enabled, widgetContent: false, activation, onLongClick);
    }

    private static UiWidget CreateListItem(bool segmented, UiWidget headlineContent, UiWidget? supportingContent,
        UiWidget? leading, UiWidget? trailing, UiWidget? overlineContent, Material3ListItemOptions? options,
        bool enabled, bool widgetContent, SurfaceActivation? activation = null, Action? onLongClick = null)
    {
        ArgumentNullException.ThrowIfNull(headlineContent);
        if (widgetContent && activation is { } action)
            ArgumentException.ThrowIfNullOrWhiteSpace(action.Label, "accessibleName");
        var classicElevation = options?.TonalElevation.HasValue == true || options?.ShadowElevation.HasValue == true;
        var classic = !segmented && activation is null && (options is null || classicElevation);
        options ??= DefaultListItemOptions;
        if (!Enum.IsDefined(options.Position) || !Enum.IsDefined(options.VerticalAlignment) ||
            options.CornerRadius is { } radius && !ValidSurfaceDimension(radius) ||
            options.TonalElevation is { } tonal && !ValidSurfaceDimension(tonal) ||
            options.ShadowElevation is { } shadow && !ValidSurfaceDimension(shadow) ||
            options.LongClickLabel is { } label && string.IsNullOrWhiteSpace(label) ||
            options.Elevation is { } elevation && (!ValidSurfaceDimension(elevation.Resting) || !ValidSurfaceDimension(elevation.Dragged)))
            throw new ArgumentOutOfRangeException(nameof(options));
        if (classicElevation && (!classic || options.Elevation is not null))
            throw new ArgumentException("TonalElevation and ShadowElevation are for the classic passive ListItem.", nameof(options));
        if (options.CornerRadius.HasValue && options.Shapes is not null)
            throw new ArgumentException("Specify either a single corner radius or shapes for each state.", nameof(options));
        options.Shapes?.Validate();
        new UiContainerOptions(Padding: options.ContentPadding ?? default).Validate();
        var children = new List<UiWidget>(5);
        if (leading is not null)
            children.Add(leading);
        if (overlineContent is not null)
            children.Add(overlineContent);
        var titleIndex = children.Count;
        children.Add(headlineContent);
        if (supportingContent is not null)
            children.Add(supportingContent);
        if (trailing is not null)
            children.Add(trailing);
        var content = new ListItemSlots(children.ToArray(), leading is not null, trailing is not null, titleIndex,
            classic, activation is not null, options.ContentPadding, options.VerticalAlignment, options.PrecisionPointerSizing, widgetContent);
        return new MaterialListItem(content, default, options, segmented, classic, enabled, activation, onLongClick);
    }
}

