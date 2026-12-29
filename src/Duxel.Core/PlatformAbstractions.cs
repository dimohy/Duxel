using Duxel.Core;

namespace Duxel.Core;

public readonly record struct PlatformSize(int Width, int Height);

public enum UiSystemColorScheme
{
    Light,
    Dark,
}

public enum DuxelTitleBarMode
{
    Default,
    System,
    Duxel,
    ExtendedContent,
}

public readonly record struct InputSnapshot(
    UiVector2 MousePosition,
    bool LeftMouseDown,
    bool RightMouseDown,
    bool MiddleMouseDown,
    bool LeftMousePressedEvent,
    bool LeftMouseReleasedEvent,
    bool RightMousePressedEvent,
    bool RightMouseReleasedEvent,
    bool MiddleMousePressedEvent,
    bool MiddleMouseReleasedEvent,
    float MouseWheel,
    float MouseWheelHorizontal,
    IReadOnlyList<UiKeyEvent> KeyEvents,
    IReadOnlyList<UiCharEvent> CharEvents,
    UiKeyRepeatSettings KeyRepeatSettings,
    KeyModifiers Modifiers
)
{
    /// <summary>The primary pointer sequence comes from a touchscreen.</summary>
    public bool IsTouchContact { get; init; }
    /// <summary>Ordered complete input states in native client pixels. Null selects legacy aggregate
    /// input; an empty list selects ordered capture with no pending events. Empty ordered capture cannot
    /// publish aggregate transient events. Capture mode is fixed per session.</summary>
    public IReadOnlyList<UiInputState>? OrderedInputs
    {
        get; init;
    }
    /// <summary>Captured native top-level window activation; false preserves hosts without activation events.</summary>
    public bool IsWindowInactive { get; init; }
}

public interface IKeyRepeatSettingsProvider
{
    UiKeyRepeatSettings GetSettings();
}

public interface IInputBackend
{
    InputSnapshot Snapshot
    {
        get;
    }
}

public interface IVulkanSurfaceSource
{
    /// <summary>Whether the surface and its initial swapchain can be created off the window thread.</summary>
    bool SupportsBackgroundInitialization => false;

    IReadOnlyList<string> RequiredInstanceExtensions
    {
        get;
    }
    nuint CreateSurface(nuint instanceHandle);
}

/// <summary>Native popup geometry in physical pixels relative to the owner window's client origin.</summary>
public readonly record struct PlatformPopupBounds(int X, int Y, int Width, int Height)
{
    internal void Validate()
    {
        if (Width <= 0 || Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(PlatformPopupBounds), "Popup dimensions must be positive.");
    }
}

/// <summary>Creates a hidden popup on the platform event thread. The popup does not take the owner's activation.</summary>
public interface IPlatformOwnedPopupHost
{
    IPlatformOwnedPopup CreateOwnedPopup();
}

internal interface IPlatformOwnedPopupDispatcher
{
    void DispatchOwnedPopupAction(Action action);
}

/// <summary>
/// An owned native surface whose mouse events are reported through the owner's input
/// in owner-client coordinates. Dispose Vulkan presentation resources before closing the popup.
/// </summary>
public interface IPlatformOwnedPopup : IVulkanSurfaceSource, IDisposable
{
    PlatformSize FramebufferSize { get; }
    /// <summary>Applies geometry on the owner's event thread, including after the owner moves.</summary>
    void Place(PlatformPopupBounds bounds);
    void SetVisible(bool visible);
}

public interface IPlatformBackend : IDisposable
{
    PlatformSize WindowSize
    {
        get;
    }
    PlatformSize FramebufferSize
    {
        get;
    }
    float ContentScale => 1f;
    /// <summary>Native accessibility/desktop font scaling, independent of display DPI.</summary>
    float TextScale => 1f;
    bool IsInteractingResize
    {
        get;
    }
    bool ShouldClose
    {
        get;
    }
    double TimeSeconds
    {
        get;
    }
    IInputBackend Input
    {
        get;
    }
    IVulkanSurfaceSource? VulkanSurface
    {
        get;
    }
    IPlatformTextBackend? TextBackend
    {
        get;
    }
    IUiImeHandler? ImeHandler => null;
    /// <summary>Optional unobstructed client rectangle in window pixels. Wake the render loop when it changes.</summary>
    UiRect? PopupWorkArea => null;
    /// <summary>The display rectangle relative to the client origin, in window pixels.</summary>
    UiRect? DisplayBoundsInClient => null;
    /// <summary>Current client-edge obstructions in window pixels. Wake the event loop when they change.</summary>
    UiWindowInsets WindowInsets => default;
    /// <summary>Whether the native host window is configured for exclusion from operating-system capture.</summary>
    bool IsWindowCaptureExcluded => false;
    IWindowTitleBarPlatform? WindowTitleBar => null;
    long InteractiveResizeSequence => 0;
    UiHostVisibility HostVisibility => default;
    /// <summary>Connected input device types. Backends wake the UI when the reported types change.</summary>
    UiInputDevices InputDevices => UiInputDevices.None;

    void PollEvents();
    /// <summary>Waits for native events or an explicit wake, then dispatches pending events. Zero means an indefinite wait.</summary>
    void WaitEvents(int timeoutMilliseconds);
    void SetMouseCursor(UiMouseCursor cursor);
    void NotifyFirstFramePresented()
    {
    }
    void NotifyFramePresented(long interactiveResizeSequence)
    {
    }
    void CancelInteractiveResizeWait()
    {
    }
}

[Flags]
public enum UiInputDevices
{
    None = 0,
    Mouse = 1,
    Keyboard = 2
}

/// <summary>A host contract for retaining an already-presented native surface until its token changes.</summary>
public interface IPlatformPresentationInvalidationBackend
{
    /// <summary>Thread-safe monotonic token advanced whenever native contents require a fresh presentation.</summary>
    long PresentationInvalidationSequence
    {
        get;
    }
}

/// <summary>Thread-safe, latched wake for the owner thread's WaitEvents call,
/// including a signal issued before waiting begins.</summary>
public interface IPlatformEventWakeBackend
{
    void WakeEvents();
}

public interface IWindowTitleBarPlatform
{
    bool TryGetCaptionButtonBounds(out UiRect bounds);
    void SetTitleBarDragRegions(ReadOnlySpan<UiRect> regions);
    UiCaptionButtonVisualState CaptionButtonVisualState => default;
}

public enum UiCaptionButtonKind
{
    None,
    Minimize,
    Maximize,
    Close,
}

public readonly record struct UiCaptionButtonVisualState(
    UiCaptionButtonKind Hovered,
    UiCaptionButtonKind Pressed);

/// <summary>Appearance choices that can be honored by any widget set. Unavailable choices have neutral defaults.</summary>
public readonly record struct UiSystemAppearance(UiColor? AccentColor, bool ReduceTransparency, bool IncreaseContrast)
{
    internal IUiSystemControlImages? ControlImages { get; init; }
    internal bool CompositesLayers { get; init; }
}

public interface IPlatformThemeProvider
{
    UiSystemAppearance SystemAppearance => default;
    UiForcedColorPalette? ForcedColors => null;
    bool PrefersReducedMotion => false;
    double MinimumNotificationDurationSeconds => 0;
    UiSystemColorScheme ColorScheme
    {
        get;
    }
}

public interface IWin32PlatformBackend
{
    nint WindowHandle
    {
        get;
    }
}

/// <summary>Waits for the next refresh of the display presenting this window.</summary>
public interface IPlatformVerticalBlankWaiter
{
    bool TryWaitForVerticalBlank();
}

/// <summary>Waits exactly. Other waits on Windows end at a tick of its system clock, which can be 15.6 ms late.</summary>
internal interface IPlatformFrameTimer
{
    /// <summary>Wait until the signal is set or the time has passed. False means that nothing was waited for.</summary>
    bool TryWait(WaitHandle? signal, TimeSpan time);
}

/// <summary>Reports the refresh interval of the display that shows the window.</summary>
internal interface IPlatformRefreshIntervalProvider
{
    /// <summary>Seconds between two refreshes, or null if unknown.</summary>
    double? RefreshIntervalSeconds
    {
        get;
    }
}

public interface IWindowIconProvider
{
    bool HasWindowIcon => true;
    UiImageData GetWindowIconImage();
}

/// <summary>Receives application window colors on the platform's owning event thread.</summary>
public interface IWindowThemeController
{
    void SetWindowColors(UiColor caption, UiColor text, UiColor border);
}

public interface IWindowChromeController
{
    string WindowTitle
    {
        get;
    }
    bool CanMinimize
    {
        get;
    }
    bool CanMaximize
    {
        get;
    }
    bool IsMaximized
    {
        get;
    }

    void BeginWindowMove();
    void MinimizeWindow();
    void ToggleMaximizeWindow();
    void CloseWindow();
}

public sealed record class DuxelTrayOptions
{
    public bool Enabled
    {
        get; init;
    }
    public string? ToolTip
    {
        get; init;
    }
    public string? IconPath
    {
        get; init;
    }
    public ReadOnlyMemory<byte> IconData
    {
        get; init;
    }
    public bool HideWindowOnMinimize
    {
        get; init;
    }
    public bool HideWindowOnClose
    {
        get; init;
    }
    public Action? DoubleClick
    {
        get; init;
    }
    public IReadOnlyList<DuxelTrayMenuItem> MenuItems { get; init; } = [];
}

public sealed record class DuxelTrayMenuItem
{
    public string Text { get; init; } = string.Empty;
    public bool IsSeparator
    {
        get; init;
    }
    public bool Enabled { get; init; } = true;
    public Action? Invoked
    {
        get; init;
    }
}

