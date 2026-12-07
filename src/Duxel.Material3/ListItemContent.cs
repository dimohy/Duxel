using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    /// <summary>Creates a passive list row with widget content in each slot.</summary>
    public static UiWidget ListItem(UiWidget headlineContent, UiWidget? supportingContent = null,
        UiWidget? leading = null, UiWidget? trailing = null, UiWidget? overlineContent = null,
        Material3ListItemOptions? options = null, bool enabled = true)
        => CreateListItem(false, headlineContent, supportingContent, leading, trailing, overlineContent,
            options, enabled, widgetContent: true);

    /// <summary>Creates a passive segmented row with widget content in each slot.</summary>
    public static UiWidget SegmentedListItem(UiWidget headlineContent, UiWidget? supportingContent = null,
        UiWidget? leading = null, UiWidget? trailing = null, UiWidget? overlineContent = null,
        Material3ListItemOptions? options = null, bool enabled = true)
        => CreateListItem(true, headlineContent, supportingContent, leading, trailing, overlineContent,
            options, enabled, widgetContent: true);

    public static UiWidget ListItem(Action onClick, UiWidget headlineContent, string accessibleName,
        UiWidget? supportingContent = null, UiWidget? leading = null, UiWidget? trailing = null,
        UiWidget? overlineContent = null, bool enabled = true, Material3ListItemOptions? options = null,
        Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(false, headlineContent, supportingContent, leading, trailing, overlineContent, options,
            enabled, widgetContent: true, ListItemAction(accessibleName, enabled, onClick, interactionSource), onLongClick);

    public static UiWidget SegmentedListItem(Action onClick, UiWidget headlineContent, string accessibleName,
        UiWidget? supportingContent = null, UiWidget? leading = null, UiWidget? trailing = null,
        UiWidget? overlineContent = null, bool enabled = true, Material3ListItemOptions? options = null,
        Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(true, headlineContent, supportingContent, leading, trailing, overlineContent, options,
            enabled, widgetContent: true, ListItemAction(accessibleName, enabled, onClick, interactionSource), onLongClick);

    public static UiWidget ListItem(UiBinding<bool> selected, Action onClick, UiWidget headlineContent,
        string accessibleName, UiWidget? supportingContent = null, UiWidget? leading = null, UiWidget? trailing = null,
        UiWidget? overlineContent = null, bool enabled = true, Material3ListItemOptions? options = null,
        Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(false, headlineContent, supportingContent, leading, trailing, overlineContent, options,
            enabled, widgetContent: true, ListItemAction(accessibleName, enabled, onClick, interactionSource,
                selected ?? throw new ArgumentNullException(nameof(selected))), onLongClick);

    public static UiWidget SegmentedListItem(UiBinding<bool> selected, Action onClick, UiWidget headlineContent,
        string accessibleName, UiWidget? supportingContent = null, UiWidget? leading = null, UiWidget? trailing = null,
        UiWidget? overlineContent = null, bool enabled = true, Material3ListItemOptions? options = null,
        Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(true, headlineContent, supportingContent, leading, trailing, overlineContent, options,
            enabled, widgetContent: true, ListItemAction(accessibleName, enabled, onClick, interactionSource,
                selected ?? throw new ArgumentNullException(nameof(selected))), onLongClick);

    public static UiWidget ListItem(UiBinding<bool> isChecked, UiWidget headlineContent, string accessibleName,
        UiWidget? supportingContent = null, UiWidget? leading = null, UiWidget? trailing = null,
        UiWidget? overlineContent = null, bool enabled = true, Material3ListItemOptions? options = null,
        Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(false, headlineContent, supportingContent, leading, trailing, overlineContent, options,
            enabled, widgetContent: true, ListItemToggle(accessibleName, enabled, isChecked, interactionSource), onLongClick);

    public static UiWidget SegmentedListItem(UiBinding<bool> isChecked, UiWidget headlineContent, string accessibleName,
        UiWidget? supportingContent = null, UiWidget? leading = null, UiWidget? trailing = null,
        UiWidget? overlineContent = null, bool enabled = true, Material3ListItemOptions? options = null,
        Action? onLongClick = null, UiInteractionSource? interactionSource = null)
        => CreateListItem(true, headlineContent, supportingContent, leading, trailing, overlineContent, options,
            enabled, widgetContent: true, ListItemToggle(accessibleName, enabled, isChecked, interactionSource), onLongClick);
}
