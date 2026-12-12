namespace Duxel.Core;

public static partial class Fluent
{
    /// <summary>Shows a Fluent menu at a caller-owned anchor and binds its open state.</summary>
    public static UiWidget Menu(string label, UiWidget anchor, UiBinding<bool> expanded,
        ReadOnlySpan<UiMenuOption> items, Action<string> onSelect, Action? onDismissRequest = null,
        bool useWindowWorkArea = false, UiMenuOptions? options = null)
        => UiAnchoredMenuPopup<UiFluentMenuPresentation>.Create(label, anchor, expanded, items, onSelect,
            onDismissRequest, useWindowWorkArea, options);

    /// <summary>Shows a value-bound Fluent menu at a controlled anchor. Also available in YAML.</summary>
    public static UiWidget Menu(string label, UiWidget anchor, UiBinding<bool> expanded,
        string[] choices, UiBinding<string> selected, Action? onDismissRequest = null, bool useWindowWorkArea = false,
        bool dismissOnBack = false, float? maximumWidth = null)
        => UiAnchoredMenuPopup<UiFluentMenuPresentation>.Create(label, anchor, expanded, choices, selected,
            onDismissRequest, useWindowWorkArea, dismissOnBack, maximumWidth);
}
