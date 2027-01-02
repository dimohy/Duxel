using System.Diagnostics;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;
using Duxel.Metal;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal sealed unsafe partial class MacPlatformBackend : IPlatformBackend, IInputBackend, IPlatformEventWakeBackend,
    IPlatformThemeProvider, IPlatformAccessibilityBackend, IDesktopRendererSource, IUiClipboard, IUiImeHandler,
    IPlatformPresentationInvalidationBackend, IPlatformFileDialogs, IPlatformRefreshIntervalProvider
{
    private readonly Func<bool>? _canClose;
    private readonly Action _invalidate;
    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private volatile bool _closed;
    private volatile float _scale = 1;
    private volatile int _appearance;
    private volatile uint _accent;
    private volatile uint _invalidation;
    private double _refresh;
    double? IPlatformRefreshIntervalProvider.RefreshIntervalSeconds =>
        Volatile.Read(ref _refresh) is > 0 and var interval ? interval : null;
    public long PresentationInvalidationSequence => _invalidation;
    private volatile bool _resizing;
    private long _size;
    private int _wakePending;
    private UiHostVisibility _visibility;
    private nint _window;
    internal nint Handle => _window;

    internal MacPlatformBackend(DuxelWindowOptions options, Action invalidate)
    {
        _canClose = options.CanClose;
        _invalidate = invalidate;
        _window = dx_create(options.Title, options.Width, options.Height, options.MinWidth, options.MinHeight,
            (options.Resizable ? 1 : 0) | (options.ShowMinimizeButton ? 2 : 0) | (options.ShowMaximizeButton ? 4 : 0)
            | (options.CenterOnScreen ? 8 : 0));
        if (_window == 0) throw new InvalidOperationException("Create the AppKit window on the process main thread.");
        UiFontAtlasBuilder.ConfigurePlatformGlyphRasterizerFactory(static () => MacTextBackend.Shared);
        try
        {
            if (options.RelativePointer is { } pointer)
            {
                _relative = pointer;
                _relativeEnabled = () => pointer.Enabled ? 1 : 0;
                dx_relative(_window, Marshal.GetFunctionPointerForDelegate(_relativeEnabled));
            }
            PollEvents();
        }
        catch { Dispose(); throw; }
    }

    IDesktopRendererBackend IDesktopRendererSource.CreateRenderer(DuxelAppOptions options, int samples, Action<string>? diagnostics)
        => new MetalRendererBackend(dx_layer(_window), this, options.Window.VSync, samples, options.Renderer.MaxFramesInFlight,
            options.Renderer.FontLinearSampling, options.FontTextureId, options.WhiteTextureId, options.Renderer.CollectFrameMetrics, diagnostics);

    public IVulkanSurfaceSource? VulkanSurface => null;
    public IPlatformTextBackend TextBackend => MacTextBackend.Shared;
    public UiAccessibilityTree AccessibilityTree { get; } = new();
    public IUiImeHandler ImeHandler => this;
    public IInputBackend Input => this;
    public UiInputDevices InputDevices => UiInputDevices.Keyboard | UiInputDevices.Mouse;
    public PlatformSize WindowSize => FramebufferSize;
    public PlatformSize FramebufferSize
    {
        get
        {
            long packed = Volatile.Read(ref _size);
            return new((int)(packed >> 32), (int)packed);
        }
    }
    public float ContentScale => _scale;
    public bool ShouldClose => _closed;
    public bool IsInteractingResize => _resizing;
    public UiHostVisibility HostVisibility => _visibility;
    public double TimeSeconds => Stopwatch.GetElapsedTime(_start).TotalSeconds;
    public UiSystemColorScheme ColorScheme => (_appearance & 1) == 0 ? UiSystemColorScheme.Light : UiSystemColorScheme.Dark;
    public bool PrefersReducedMotion => (_appearance & 2) != 0;
    public UiSystemAppearance SystemAppearance
    {
        get
        {
            uint rgb = _accent;
            var color = new UiColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return new(color, (_appearance & 4) != 0, (_appearance & 8) != 0) { ControlImages = this, CompositesLayers = true };
        }
    }

    public void PollEvents() => Pump(-1);
    public void WaitEvents(int timeoutMilliseconds) => Pump(timeoutMilliseconds);
    public void WakeEvents()
    {
        if (!_closed && Interlocked.Exchange(ref _wakePending, 1) == 0) dx_wake();
    }

    private void Pump(int waitMs)
    {
        CheckThread();
        if (Interlocked.Exchange(ref _wakePending, 0) != 0) waitMs = -1;
        var count = dx_pump(_window, waitMs, out var state, out var events, _trackingCallback);
        _trackingError?.Throw();
        if (state.Close != 0)
        {
            if (_canClose?.Invoke() != false) _closed = true;
            else _invalidate();
        }
        _resizing = state.Resizing != 0;
        Volatile.Write(ref _refresh, state.Refresh);
        bool hidden = state.Hidden != 0;
        if (_visibility.IsHidden != hidden) _visibility = new(hidden, _visibility.HideSequence + (hidden ? 1 : 0));
        // AppKit retains the view bounds when the window is hidden or minimized.
        // Report an unavailable surface until it can present again, just as on Windows.
        Volatile.Write(ref _size, hidden ? 0 : ((long)state.Width << 32) | (uint)state.Height);
        int flags = state.Dark | (state.ReduceMotion << 1) | (state.ReduceTransparency << 2) | (state.HighContrast << 3);
        bool changed = flags != _appearance || _accent != state.Accent || _scale != state.Scale || _invalidation != state.Invalidation;
        _invalidation = state.Invalidation;
        _appearance = flags;
        _accent = state.Accent;
        _scale = state.Scale;
        ReadInput(new(events, count), state.Inactive != 0);
        PresentControls();
        if (RefreshControlImages(state) || changed) _invalidate();
    }

    public void SetMouseCursor(UiMouseCursor cursor) => dx_cursor((int)cursor);
    public string GetText()
    {
        var p = dx_paste();
        try { return Marshal.PtrToStringUTF8(p) ?? string.Empty; }
        finally { dx_free((void*)p); }
    }
    public void SetText(string text) => dx_copy(text);
    private void CheckThread()
    {
        if (Environment.CurrentManagedThreadId != _thread) throw new InvalidOperationException("AppKit requires its window thread.");
    }
    public void Dispose()
    {
        CheckThread();
        _closed = true;
        var window = Interlocked.Exchange(ref _window, 0);
        if (window != 0) dx_close(window);
        if (_relative?.Captured == true) _relative.End(cancelled: true);
        GC.KeepAlive(_relativeEnabled);
        AccessibilityTree.Dispose();
    }
}
