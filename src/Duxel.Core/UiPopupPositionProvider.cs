using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.Reference.Dux.PopupPositionProvider", "Duxel.Core.UiPopupPositionProvider")]

namespace Duxel.Core;

/// <summary>Measured popup size and anchor and viewport rectangles, in screen layout units.</summary>
public readonly record struct UiPopupPositionRequest(UiRect Anchor, UiVector2 PopupSize, UiRect Viewport, UiPopupPositioning Options);

/// <summary>Screen origin and logical side used to orient the caret and transition.</summary>
public readonly record struct UiPopupPositionResult(UiVector2 Origin, UiPopupPosition Position)
{
    /// <summary>Optional distance to the caret center along the connected edge, from the left or top.</summary>
    public float? CaretCenter { get; init; }
}

/// <summary>Supplies custom popup coordinates. An unset calculation uses standard placement.</summary>
public sealed class UiPopupPositionProvider
{
    /// <summary>Pure placement function evaluated when the open popup is laid out.</summary>
    public Func<UiPopupPositionRequest, UiPopupPositionResult>? Calculate { get; set; }
}
