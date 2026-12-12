using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Controls the popup attached to one adaptive app bar.</summary>
public sealed class Material3AppBarMenuState
{
    private Action? _requestFrame;

    public Material3AppBarMenuState() => Expanded = new(() => IsShowing, SetShowing);

    public bool IsShowing { get; private set; }
    public UiBinding<bool> Expanded { get; }

    public void Show() => SetShowing(true);
    public void Dismiss() => SetShowing(false);

    internal void ValidateAvailable()
    {
        if (_requestFrame is not null)
            throw new InvalidOperationException("The menu state is already attached to an app bar.");
    }

    internal void Attach(Action requestFrame) => _requestFrame = requestFrame;

    internal void Detach() => _requestFrame = null;

    private void SetShowing(bool value)
    {
        if (IsShowing == value)
            return;
        IsShowing = value;
        _requestFrame?.Invoke();
    }
}

/// <summary>Configures the presentation and open state of an adaptive app bar's overflow menu.</summary>
[UiDslOptions]
public sealed record Material3AppBarOverflowOptions(Material3AppBarMenuState? State = null, UiBinding<bool>? Expanded = null,
    UiWidget? Trigger = null, Material3IconButtonOptions? Indicator = null,
    Material3MenuPopupOptions? Popup = null, Material3MenuSurfaceOptions? Surface = null);
