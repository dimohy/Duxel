using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public readonly record struct WindowsPlatformBackendOptions(
    int Width,
    int Height,
    int MinWidth,
    int MinHeight,
    string Title,
    bool VSync,
    bool Resizable,
    bool ShowMinimizeButton,
    bool ShowMaximizeButton,
    bool CenterOnScreen,
    bool CenterOnOwner,
    nint OwnerWindowHandle,
    string? IconPath,
    ReadOnlyMemory<byte> IconData,
    Action<nint>? WindowCreated,
    bool IntegrateSystemChrome,
    bool UseDuxelTitleBar,
    float DuxelTitleBarHeight,
    bool FollowSystemTheme,
    UiColor ChromeCaptionColor,
    UiColor ChromeTextColor,
    UiColor ChromeBorderColor,
    DuxelTrayOptions TrayOptions,
    IKeyRepeatSettingsProvider KeyRepeatSettingsProvider,
    Action? FrameInvalidated
)
{
    public bool ExcludeFromCapture { get; init; }
    public Func<bool>? CanClose { get; init; }
    public DuxelTitleBarMode TitleBarMode { get; init; } = DuxelTitleBarMode.Default;
    public bool FollowSystemForcedColors { get; init; } = true;
    public bool UseLetterKeysOutsideEditors { get; init; }
    public UiRelativePointer? RelativePointer { get; init; }
    public bool EnableOrderedInput
    {
        get; init;
    }
}

[SupportedOSPlatform("windows")]
public sealed partial class WindowsPlatformBackend : IPlatformBackend, IWin32PlatformBackend, IPlatformPresentationInvalidationBackend
    , IWindowChromeController
    , IWindowThemeController
    , IWindowTitleBarPlatform
    , IWindowIconProvider
    , IPlatformThemeProvider
    , IPlatformEventWakeBackend
    , IPlatformOwnedPopupHost
{
    private const uint VkStructureTypeWin32SurfaceCreateInfoKhr = 1000009000;
    private const int VkSuccess = 0;

    private const uint WsOverlapped = 0x00000000;
    private const uint WsCaption = 0x00C00000;
    private const uint WsSysMenu = 0x00080000;
    private const uint WsThickFrame = 0x00040000;
    private const uint WsMinimizeBox = 0x00020000;
    private const uint WsMaximizeBox = 0x00010000;
    private const uint WsOverlappedWindow = WsOverlapped | WsCaption | WsSysMenu | WsThickFrame | WsMinimizeBox | WsMaximizeBox;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private const float DuxelChromeButtonLogicalWidth = 48f;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaAllowNcPaint = 4;
    private const int DwmwaTransitionsForceDisabled = 3;
    private const int DwmWindowCornerPreferenceRound = 2;
    private const uint ImageIcon = 1;
    private const uint LrLoadFromFile = 0x0010;
    private const uint LrShared = 0x8000;
    private const uint CsDblClks = 0x0008;
    private const int SmCxIcon = 11;
    private const int SmCyIcon = 12;
    private const int SmCxSmallIcon = 49;
    private const int SmCySmallIcon = 50;
    private const int IdiApplication = 32512;
    private const uint TpmLeftAlign = 0x0000;
    private const uint TpmTopAlign = 0x0000;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmReturnCmd = 0x0100;

    private const int CwUseDefault = unchecked((int)0x80000000);

    private const uint SwShow = 5;
    private const uint PmRemove = 0x0001;
    private const uint QsAllInput = 0x04FF;
    private const uint QsSendMessage = 0x0040;
    private const uint QsPaint = 0x0020;
    private const uint QsPostMessage = 0x0008;
    private const uint MwmoInputAvailable = 0x0004;
    private const uint WaitTimeout = 0x00000102;
    private const uint MonitorDefaultToNearest = 2;

    private const int GwlpUserData = -21;
    private const uint ScMinimize = 0xF020;
    private const uint ScMaximize = 0xF030;
    private const uint ScRestore = 0xF120;
    private const uint ScMove = 0xF010;
    private const uint SwMinimize = 6;

    private const uint WmNccreate = 0x0081;
    private const uint WmDestroy = 0x0002;
    private const uint WmClose = 0x0010;
    private const uint WmQuit = 0x0012;
    private const uint WmGetMinMaxInfo = 0x0024;
    private const uint WmNcCalcSize = 0x0083;
    private const nint WvrRedraw = 0x0300;
    private const uint WmNcHitTest = 0x0084;
    private const uint WmNcMouseMove = 0x00A0;
    private const uint WmNcLButtonDown = 0x00A1;
    private const uint WmNcLButtonUp = 0x00A2;
    private const uint WmNcRButtonUp = 0x00A5;
    private const uint WmActivate = 0x0006;
    private const uint WmCancelMode = 0x001F;
    private const uint WmCaptureChanged = 0x0215;
    private const uint WmCommand = 0x0111;
    private const uint WmSetCursor = 0x0020;
    private const uint WmKeyDown = 0x0100;
    private const uint WmKeyUp = 0x0101;
    private const uint WmSysKeyDown = 0x0104;
    private const uint WmSysKeyUp = 0x0105;
    private const uint WmAppCommand = 0x0319;
    private const uint WmChar = 0x0102;
    private const uint WmMouseMove = 0x0200;
    private const uint WmLButtonDown = 0x0201;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmRButtonDown = 0x0204;
    private const uint WmRButtonUp = 0x0205;
    private const uint WmMButtonDown = 0x0207;
    private const uint WmMButtonUp = 0x0208;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmMouseWheel = 0x020A;
    private const uint WmMouseHWheel = 0x020E;
    private const uint WmSize = 0x0005;
    private const uint WmSetFocus = 0x0007;
    private const uint WmWindowPosChanging = 0x0046;
    private const uint WmWindowPosChanged = 0x0047;
    private const uint WmSizing = 0x0214;
    private const uint WmEnterSizeMove = 0x0231;
    private const uint WmExitSizeMove = 0x0232;
    private const uint WmEraseBkgnd = 0x0014;
    private const uint WmPaint = 0x000F;
    private const uint WmSettingChange = 0x001A;
    private const uint WmSysColorChange = 0x0015;
    private const uint WmThemeChanged = 0x031A;
    private const uint WmDpiChanged = 0x02E0;
    private const uint WmDisplayChange = 0x007E;
    private const uint WmDwmCompositionChanged = 0x031E;
    private const uint WmNcMouseLeave = 0x02A2;
    private const uint WmMouseLeave = 0x02A3;
    private const uint WmApp = 0x8000;
    private const uint WmTrayCallback = WmApp + 1;
    private const uint WmShowFirstFrame = WmApp + 2;
    private const uint WmInputPaneChanged = WmApp + 3;
    private const uint WmAttachInputPane = WmApp + 4;

    private const int HtClient = 1;
    private const int HtCaption = 2;
    private const int HtSysMenu = 3;
    private const int HtMinButton = 8;
    private const int HtMaxButton = 9;
    private const int HtLeft = 10;
    private const int HtRight = 11;
    private const int HtTop = 12;
    private const int HtTopLeft = 13;
    private const int HtTopRight = 14;
    private const int HtBottom = 15;
    private const int HtBottomLeft = 16;
    private const int HtBottomRight = 17;
    private const int HtClose = 20;
    private const nuint SizeRestored = 0;
    private const nuint SizeMinimized = 1;
    private const uint WmSysCommand = 0x0112;
    private const uint TmeLeave = 0x00000002;
    private const uint TmeNonClient = 0x00000010;

    private const int VkTab = 0x09;
    private const int VkLeft = 0x25;
    private const int VkUp = 0x26;
    private const int VkRight = 0x27;
    private const int VkDown = 0x28;
    private const int VkPrior = 0x21;
    private const int VkNext = 0x22;
    private const int VkHome = 0x24;
    private const int VkEnd = 0x23;
    private const int VkInsert = 0x2D;
    private const int VkDelete = 0x2E;
    private const int VkBack = 0x08;
    private const int VkSpace = 0x20;
    private const int VkReturn = 0x0D;
    private const int VkEscape = 0x1B;
    private const int VkApps = 0x5D;
    private const int VkBrowserBack = 0xA6;
    private const int VkBrowserForward = 0xA7;
    private const int VkOemPeriod = 0xBE;
    private const int VkF1 = 0x70;
    private const int VkF12 = 0x7B;
    private const int VkA = 0x41;
    private const int VkZ = 0x5A;
    private const int VkControl = 0x11;
    private const int VkShift = 0x10;
    private const int VkMenu = 0x12;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;

    private const int IdcArrow = 32512;
    private const int IdcIBeam = 32513;
    private const int IdcSizeAll = 32646;
    private const int IdcSizeNs = 32645;
    private const int IdcSizeWe = 32644;
    private const int IdcSizeNesw = 32643;
    private const int IdcSizeNwse = 32642;
    private const int IdcHand = 32649;
    private const int IdcNo = 32648;

    internal static readonly IReadOnlyList<string> VulkanExtensions = ["VK_KHR_surface", "VK_KHR_win32_surface"];

    private readonly nint _instanceHandle;
    private readonly nint _windowHandle;
    private readonly nint _classNamePtr;
    private readonly GCHandle _selfHandle;
    private readonly WndProcDelegate _wndProc;
    private readonly Stopwatch _stopwatch;
    private readonly WindowsInputBackend _inputBackend;
    private readonly WindowsVulkanSurfaceSource _vulkanSurface;
    private readonly bool _ownsFirstShowTransition;
    private readonly Dictionary<UiMouseCursor, nint> _cursorHandles;
    private readonly Action? _frameInvalidated;
    private readonly Func<bool>? _canClose;
    private int _minTrackWidth;
    private int _minTrackHeight;
    private readonly int _logicalMinWidth;
    private readonly int _logicalMinHeight;
    private readonly uint _windowStyle;
    private readonly string _windowTitle;
    private readonly bool _resizable;
    private readonly bool _integrateSystemChrome;
    private readonly DuxelTitleBarMode _titleBarMode;
    private readonly bool _useDuxelTitleBar;
    private readonly float _duxelTitleBarHeight;
    private int _duxelTitleBarHeightPx;
    private readonly bool _followSystemTheme;
    private readonly bool _followSystemForcedColors;
    private readonly UiColor _chromeCaptionColor;
    private readonly UiColor _chromeTextColor;
    private readonly UiColor _chromeBorderColor;
    private (UiColor Caption, UiColor Text, UiColor Border)? _applicationChromeColors;
    private readonly bool _showMinimizeButton;
    private readonly bool _showMaximizeButton;
    private readonly bool _centerOnScreen;
    private readonly bool _centerOnOwner;
    private readonly nint _ownerWindowHandle;
    private readonly nint _largeIconHandle;
    private readonly nint _smallIconHandle;
    private readonly bool _ownsWindowIconHandles;
    private readonly WindowsTrayIconHost? _trayIcon;
    private readonly WindowsImeHandler _imeHandler;
    private readonly bool _useLetterKeysOutsideEditors;
    private readonly object _titleBarDragRegionLock = new();
    private UiRect[] _titleBarDragRegions = [];
    private int _titleBarDragRegionCount;
    private int _captionButtonHits;

    private float _dpiScale;

    private bool _shouldClose;
    private bool _closeRequested;
    private bool _disposed;
    private int _sizeMoveActive;
    private int _clientWidth;
    private int _clientHeight;
    private long _presentationInvalidationSequence;
    private long _interactiveResizeSequence;
    private long _presentedResizeSequence;
    private readonly int _windowThreadId = Environment.CurrentManagedThreadId;
    private int _independentPresentationThread;
    private int _interactiveResizeWaitCancelled;
    private bool _resizePresentationWaitActive;
    private readonly AutoResetEvent _resizeFramePresented = new(false);
    private int _firstFrameShowPosted;
    private int _windowShown;
    private long _hostVisibilityBits = 1;
    private readonly AutoResetEvent _eventWake = new(false);
    private UiSystemColorScheme _colorScheme;
    private UiForcedColorPalette? _forcedColors;
    private volatile bool _prefersReducedMotion;
    private volatile uint _minimumNotificationDuration;
    private UiMouseCursor _currentCursor = UiMouseCursor.Arrow;

    static WindowsPlatformBackend()
    {
        _ = SetProcessDpiAwarenessContext(DpiAwarenessContextPerMonitorAwareV2);
    }

    public WindowsPlatformBackend(WindowsPlatformBackendOptions options)
        : this(options, clientSizeInPhysicalPixels : false) { }

    private WindowsPlatformBackend(WindowsPlatformBackendOptions options, bool clientSizeInPhysicalPixels)
    {
        if (options.ExcludeFromCapture && !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        {
            _eventWake.Dispose();
            _resizeFramePresented.Dispose();
            throw new PlatformNotSupportedException("Window capture exclusion requires Windows 10 version 2004 or later.");
        }
        _ownsFirstShowTransition = options.WindowCreated is null;
        ArgumentNullException.ThrowIfNull(options.KeyRepeatSettingsProvider);
        UiFontAtlasBuilder.ConfigurePlatformGlyphRasterizerFactory(static () => WindowsDirectWriteGlyphRasterizer.Instance);
        LogGlyphRasterizerWiring("GlyphRasterizerPolicy=DWrite(default)");

        _useLetterKeysOutsideEditors = options.UseLetterKeysOutsideEditors;
        _relativePointer = options.RelativePointer;
        _inputBackend = new WindowsInputBackend(options.KeyRepeatSettingsProvider.GetSettings(), options.EnableOrderedInput, GetInputCoordinateScale);
        _cursorHandles = CreateCursorMap();
        _frameInvalidated = options.FrameInvalidated;
        _canClose = options.CanClose;
        _colorScheme = WindowsSystemTheme.GetAppColorScheme();
        _forcedColors = WindowsSystemTheme.GetForcedColors();
        _prefersReducedMotion = WindowsSystemTheme.GetPrefersReducedMotion();
        _screenReaderEnabled = WindowsSystemTheme.GetScreenReaderEnabled();
        _minimumNotificationDuration = WindowsSystemTheme.GetMinimumNotificationDurationSeconds();
        RefreshInputDevices();

        if (options.Width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Window width must be positive.");
        }

        if (options.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Window height must be positive.");
        }

        if (options.MinWidth < 0 || options.MinHeight < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Window minimum size must be zero or greater.");
        }

        _windowTitle = string.IsNullOrWhiteSpace(options.Title) ? "Duxel" : options.Title;
        var systemDpi = GetDpiForSystem();
        _dpiScale = systemDpi > 0 ? systemDpi / 96f : 1f;
        _resizable = options.Resizable;
        _integrateSystemChrome = options.IntegrateSystemChrome;
        _titleBarMode = options.TitleBarMode is DuxelTitleBarMode.Default
            ? options.UseDuxelTitleBar ? DuxelTitleBarMode.Duxel : DuxelTitleBarMode.System
            : options.TitleBarMode;
        _useDuxelTitleBar = _titleBarMode is DuxelTitleBarMode.Duxel;
        _duxelTitleBarHeight = MathF.Max(32f, options.DuxelTitleBarHeight);
        _duxelTitleBarHeightPx = Math.Max(1, (int)MathF.Round(_duxelTitleBarHeight * _dpiScale));
        _followSystemTheme = options.FollowSystemTheme;
        _followSystemForcedColors = options.FollowSystemForcedColors;
        _chromeCaptionColor = options.ChromeCaptionColor;
        _chromeTextColor = options.ChromeTextColor;
        _chromeBorderColor = options.ChromeBorderColor;
        _showMinimizeButton = options.ShowMinimizeButton;
        _showMaximizeButton = options.ShowMaximizeButton;
        _windowStyle = CreateWindowStyle(options.Resizable, options.ShowMinimizeButton, options.ShowMaximizeButton);
        _centerOnScreen = options.CenterOnScreen;
        _centerOnOwner = options.CenterOnOwner;
        _ownerWindowHandle = options.OwnerWindowHandle;
        (_largeIconHandle, _smallIconHandle, _ownsWindowIconHandles) = LoadWindowIcons(options.IconPath, options.IconData);

        if (options.MinWidth > 0 || options.MinHeight > 0)
        {
            _logicalMinWidth = options.MinWidth;
            _logicalMinHeight = options.MinHeight;
            RecalculateMinTrackSize();
        }

        _instanceHandle = GetModuleHandleW(nint.Zero);
        if (_instanceHandle == nint.Zero)
        {
            throw new InvalidOperationException($"GetModuleHandleW failed: {Marshal.GetLastPInvokeError()}");
        }

        _wndProc = WindowProc;
        _classNamePtr = Marshal.StringToHGlobalUni($"Duxel.WindowClass.{Guid.NewGuid():N}");
        _selfHandle = GCHandle.Alloc(this);

        unsafe
        {
            var windowClass = new WndClassExW
            {
                cbSize = (uint)sizeof(WndClassExW),
                style = CsDblClks,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                cbClsExtra = 0,
                cbWndExtra = 0,
                hInstance = _instanceHandle,
                hIcon = _largeIconHandle,
                hCursor = nint.Zero,
                hbrBackground = nint.Zero,
                lpszMenuName = nint.Zero,
                lpszClassName = _classNamePtr,
                hIconSm = _smallIconHandle,
            };

            var atom = RegisterClassExW(ref windowClass);
            if (atom == 0)
            {
                var error = Marshal.GetLastPInvokeError();
                _selfHandle.Free();
                Marshal.FreeHGlobal(_classNamePtr);
                throw new InvalidOperationException($"RegisterClassExW failed: {error}");
            }
        }

        var widthScale = clientSizeInPhysicalPixels ? 1f : _dpiScale;
        var scaledWidth = (int)MathF.Round(options.Width * widthScale);
        var scaledHeight = (int)MathF.Round(options.Height * widthScale);

        var windowTitle = _windowTitle;

        var createWidth = scaledWidth;
        var createHeight = scaledHeight;
        if (_titleBarMode is DuxelTitleBarMode.System)
        {
            var createRect = UnsafeRectForCreate(scaledWidth, scaledHeight);
            if (!AdjustWindowRectEx(ref createRect, _windowStyle, false, 0))
            {
                var error = Marshal.GetLastPInvokeError();
                CleanupRegistrationOnly();
                throw new InvalidOperationException($"AdjustWindowRectEx failed: {error}");
            }

            createWidth = createRect.right - createRect.left;
            createHeight = createRect.bottom - createRect.top;
        }

        try
        {
            LoadCompanionCursors(options.IconPath);
        }
        catch
        {
            CleanupRegistrationOnly();
            throw;
        }

        _windowHandle = CreateWindowExW(
            0,
            _classNamePtr,
            windowTitle,
            _windowStyle,
            CwUseDefault,
            CwUseDefault,
            createWidth,
            createHeight,
            _ownerWindowHandle,
            nint.Zero,
            _instanceHandle,
            GCHandle.ToIntPtr(_selfHandle)
        );

        if (_windowHandle == nint.Zero)
        {
            var error = Marshal.GetLastPInvokeError();
            CleanupRegistrationOnly();
            throw new InvalidOperationException($"CreateWindowExW failed: {error}");
        }

        if (options.ExcludeFromCapture && !SetWindowDisplayAffinity(_windowHandle, ExcludeCaptureAffinity))
        {
            var error = Marshal.GetLastPInvokeError();
            _disposed = true;
            _ = DestroyWindow(_windowHandle);
            CleanupRegistrationOnly();
            _eventWake.Dispose();
            _resizeFramePresented.Dispose();
            throw new System.ComponentModel.Win32Exception(error, "The host window could not be excluded from capture.");
        }
        IsWindowCaptureExcluded = options.ExcludeFromCapture;

        UpdateCachedClientSize(_windowHandle);
        UpdateHostVisibility(_windowHandle);
        UpdateWindowInsets(_windowHandle);

        _accessibilityHost = new WindowsAccessibility(_windowHandle, RequestAccessibilityCleanup, RequestScrollFlush);

        _imeHandler = new WindowsImeHandler(_windowHandle, options.FrameInvalidated, _inputBackend.ResetCharacterSequence,
            options.EnableOrderedInput ? _inputBackend.CaptureIme : null);

        if (_integrateSystemChrome || _titleBarMode is not DuxelTitleBarMode.System)
        {
            ApplyCurrentSystemChrome();
        }
        if (_titleBarMode is DuxelTitleBarMode.ExtendedContent)
        {
            ApplyExtendedContentFrame();
        }
        if (_titleBarMode is not DuxelTitleBarMode.System)
        {
            _ = SetWindowPos(
                _windowHandle,
                nint.Zero,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        }

        _inputBackend.SetWindowHandle(_windowHandle);
        _ = SetWindowTextW(_windowHandle, windowTitle);
        if (_centerOnOwner && _ownerWindowHandle != nint.Zero)
        {
            CenterWindowOnOwner(_ownerWindowHandle, createWidth, createHeight);
        }
        else if (_centerOnScreen)
        {
            CenterWindowOnPrimaryMonitor(createWidth, createHeight);
        }
        options.WindowCreated?.Invoke(_windowHandle);

        if (options.TrayOptions.Enabled)
        {
            var trayIconPath = string.IsNullOrWhiteSpace(options.TrayOptions.IconPath)
                ? options.IconPath
                : options.TrayOptions.IconPath;
            var trayIconData = options.TrayOptions.IconData.Length is 0
                ? options.IconData
                : options.TrayOptions.IconData;
            _trayIcon = new WindowsTrayIconHost(
                _windowHandle,
                options.TrayOptions,
                trayIconPath,
                trayIconData,
                WmTrayCallback,
                WmLButtonDblClk,
                RestoreWindowFromTray);
        }

        _vulkanSurface = new WindowsVulkanSurfaceSource(_instanceHandle, _windowHandle);
        _stopwatch = Stopwatch.StartNew();
        try
        {
            _systemTextScale = new(() => _eventWake.Set());
        }
        catch { Dispose(); throw; }
    }

    private static void LogGlyphRasterizerWiring(string message)
    {
        var path = Environment.GetEnvironmentVariable("DUXEL_DWRITE_DIAG_LOG");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var line = $"{DateTime.UtcNow:O} [WindowsPlatformBackend] {message}";
            File.AppendAllText(path, line + Environment.NewLine);
        }
        catch
        {
        }
    }

    public PlatformSize WindowSize
    {
        get
        {
            return new PlatformSize(
                Volatile.Read(ref _clientWidth),
                Volatile.Read(ref _clientHeight));
        }
    }

    public PlatformSize FramebufferSize => WindowSize;

    public float ContentScale => _dpiScale;
    public float TextScale => _systemTextScale?.Scale ?? 1f;
    private readonly WindowsSystemTextScale? _systemTextScale;

    public bool IsInteractingResize => Volatile.Read(ref _sizeMoveActive) == 1;

    long IPlatformPresentationInvalidationBackend.PresentationInvalidationSequence => Volatile.Read(ref _presentationInvalidationSequence);

    public long InteractiveResizeSequence => Volatile.Read(ref _interactiveResizeSequence);

    public UiHostVisibility HostVisibility
    {
        get
        {
            var bits = Volatile.Read(ref _hostVisibilityBits);
            return new((bits & 1) != 0, bits >> 1);
        }
    }

    public bool ShouldClose => _shouldClose;

    public UiSystemColorScheme ColorScheme => _colorScheme;
    public UiForcedColorPalette? ForcedColors => _forcedColors;
    public bool PrefersReducedMotion => _prefersReducedMotion;
    public double MinimumNotificationDurationSeconds => _minimumNotificationDuration;

    public double TimeSeconds => _stopwatch.Elapsed.TotalSeconds;

    public IInputBackend Input => _inputBackend;

    public IVulkanSurfaceSource? VulkanSurface => _vulkanSurface;

    public IPlatformTextBackend? TextBackend => WindowsPlatformTextBackend.Instance;

    public IUiImeHandler? ImeHandler => _imeHandler;

    public IWindowTitleBarPlatform? WindowTitleBar => this;

    public UiCaptionButtonVisualState CaptionButtonVisualState
    {
        get
        {
            var hits = Volatile.Read(ref _captionButtonHits);
            var pressed = hits >> 8;
            return new(CaptionButtonKindFromHitTest(hits & 0xff), CaptionButtonKindFromHitTest(pressed));
        }
    }

    public bool TryGetCaptionButtonBounds(out UiRect bounds)
    {
        ThrowIfDisposed();
        bounds = default;
        if (_titleBarMode is not DuxelTitleBarMode.ExtendedContent)
        {
            return false;
        }

        var clientWidthPx = Volatile.Read(ref _clientWidth);
        if (clientWidthPx <= 0)
        {
            return false;
        }

        var scale = MathF.Max(1f, _dpiScale);
        var buttonCount = 1 + (_showMinimizeButton ? 1 : 0) + (_showMaximizeButton ? 1 : 0);
        var width = DuxelChromeButtonLogicalWidth * buttonCount;
        var clientWidth = clientWidthPx / scale;
        bounds = new UiRect(
            MathF.Max(0f, clientWidth - width),
            0f,
            width,
            _duxelTitleBarHeight);
        return true;
    }

    public void SetTitleBarDragRegions(ReadOnlySpan<UiRect> regions)
    {
        ThrowIfDisposed();
        if (_titleBarMode is not DuxelTitleBarMode.ExtendedContent)
        {
            throw new InvalidOperationException("Title-bar drag regions require DuxelTitleBarMode.ExtendedContent.");
        }

        lock (_titleBarDragRegionLock)
        {
            if (_titleBarDragRegions.Length < regions.Length)
            {
                _titleBarDragRegions = new UiRect[Math.Max(regions.Length, _titleBarDragRegions.Length * 2)];
            }

            regions.CopyTo(_titleBarDragRegions);
            _titleBarDragRegionCount = regions.Length;
        }
    }

    public nint WindowHandle => _windowHandle;

    public void PollEvents()
    {
        ThrowIfDisposed();
        _inputBackend.BeginFrame();
        PumpPendingMessages();
    }

    public unsafe void WaitEvents(int timeoutMilliseconds)
    {
        ThrowIfDisposed();
        _inputBackend.BeginFrame();

        var safeHandle = _eventWake.SafeWaitHandle;
        var handleAcquired = false;
        try
        {
            // Keep the kernel handle alive for the entire native wait.
            safeHandle.DangerousAddRef(ref handleAcquired);
            var wakeHandle = safeHandle.DangerousGetHandle();
            var timeout = timeoutMilliseconds > 0 ? (uint)timeoutMilliseconds : uint.MaxValue;
            var waitResult = MsgWaitForMultipleObjectsEx(1, (nint)(&wakeHandle), timeout, QsAllInput, MwmoInputAvailable);
            if (waitResult == uint.MaxValue)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError(), "Platform event wait failed.");
            if (waitResult != 0 && waitResult != 1 && waitResult != WaitTimeout)
                throw new InvalidOperationException($"Unexpected platform wait result: 0x{waitResult:X8}.");
            if (waitResult != WaitTimeout)
                PumpPendingMessages();
        }
        finally
        {
            if (handleAcquired)
                safeHandle.DangerousRelease();
        }
    }

    public void WakeEvents()
    {
        ThrowIfDisposed();
        _eventWake.Set();
    }

    public void SetMouseCursor(UiMouseCursor cursor)
    {
        ThrowIfDisposed();

        if (_currentCursor == cursor)
        {
            return;
        }

        _currentCursor = cursor;
        if (_relativePointer?.Captured != true && _cursorHandles.TryGetValue(cursor, out var handle) && handle != nint.Zero)
        {
            _ = SetCursor(handle);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        EndRelativePointer(cancelled: true);
        _disposed = true;
        CancelInteractiveResizeWait();
        CloseVerticalBlankOutput();
        _frameTimer?.Dispose();
        _imeHandler.Dispose();
        _trayIcon?.Dispose();

        try
        {
            try
            {
                _inputPane?.Dispose();
                _systemTextScale?.Dispose();
            }
            finally { _accessibilityHost?.Dispose(); }
        }
        finally
        {
            DisposeOwnedPopups();
            if (_windowHandle != nint.Zero)
            {
                // Re-enable the modal owner before destroying its child to preserve activation order.
                if (_closeRequested && _ownerWindowHandle != nint.Zero)
                {
                    _ = EnableWindow(_ownerWindowHandle, true);
                }
                _ = DestroyWindow(_windowHandle);
            }

            CleanupRegistrationOnly();
            _eventWake.Dispose();
            _resizeFramePresented.Dispose();
        }
    }

    private static Rect UnsafeRectForCreate(int width, int height) => new()
    {
        left = 0,
        top = 0,
        right = width,
        bottom = height
    };

    private void RecalculateMinTrackSize()
    {
        if (_logicalMinWidth <= 0 && _logicalMinHeight <= 0)
        {
            return;
        }

        var scaledMinWidth = (int)MathF.Round(Math.Max(1, _logicalMinWidth) * _dpiScale);
        var scaledMinHeight = (int)MathF.Round(Math.Max(1, _logicalMinHeight) * _dpiScale);
        if (_useDuxelTitleBar)
        {
            _minTrackWidth = _logicalMinWidth > 0 ? scaledMinWidth : 0;
            _minTrackHeight = _logicalMinHeight > 0 ? scaledMinHeight : 0;
            return;
        }

        var minRect = UnsafeRectForCreate(scaledMinWidth, scaledMinHeight);
        if (!AdjustWindowRectEx(ref minRect, _windowStyle, false, 0))
        {
            return;
        }

        _minTrackWidth = _logicalMinWidth > 0 ? minRect.right - minRect.left : 0;
        _minTrackHeight = _logicalMinHeight > 0 ? minRect.bottom - minRect.top : 0;
    }

    private void CleanupRegistrationOnly()
    {
        ReleaseCompanionCursors();
        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }

        if (_classNamePtr != nint.Zero)
        {
            _ = UnregisterClassW(_classNamePtr, _instanceHandle);
            Marshal.FreeHGlobal(_classNamePtr);
        }

        if (_ownsWindowIconHandles && _smallIconHandle != nint.Zero)
        {
            _ = DestroyIcon(_smallIconHandle);
        }

        if (_ownsWindowIconHandles && _largeIconHandle != nint.Zero)
        {
            _ = DestroyIcon(_largeIconHandle);
        }
    }

    public string WindowTitle => _windowTitle;

    public bool CanMinimize => _showMinimizeButton;

    public bool CanMaximize => _showMaximizeButton;

    public bool IsMaximized => IsZoomed(_windowHandle);

    public UiImageData GetWindowIconImage()
    {
        ThrowIfDisposed();
        return WindowsWicImageCodec.DecodeIcon(_largeIconHandle);
    }

    public void BeginWindowMove()
    {
        ThrowIfDisposed();
        BeginWindowMoveCore();
    }

    public void NotifyFramePresented(long interactiveResizeSequence)
    {
        long current;
        do
        {
            current = Volatile.Read(ref _presentedResizeSequence);
            if (current >= interactiveResizeSequence)
                return;
        } while (Interlocked.CompareExchange(ref _presentedResizeSequence, interactiveResizeSequence, current) != current);
        _resizeFramePresented.Set();
    }

    public void CancelInteractiveResizeWait()
    {
        ObserveResizeCancellation();
        Volatile.Write(ref _interactiveResizeWaitCancelled, 1);
        _resizeFramePresented.Set();
    }

    private unsafe void PresentCommittedResize()
    {
        if (_frameInvalidated is null || Volatile.Read(ref _independentPresentationThread) == 0
            || _resizePresentationWaitActive || !IsInteractingResize || Volatile.Read(ref _windowShown) == 0
            || Volatile.Read(ref _clientWidth) <= 0 || Volatile.Read(ref _clientHeight) <= 0)
            return;
        var enabled = true;
        SelectValidationResizePresentationWait(ref enabled);
        if (!enabled)
            return;
        _resizePresentationWaitActive = true;
        var safeHandle = _resizeFramePresented.SafeWaitHandle;
        var acquired = false;
        try
        {
            safeHandle.DangerousAddRef(ref acquired);
            var handle = safeHandle.DangerousGetHandle();
            while (Volatile.Read(ref _presentedResizeSequence) < InteractiveResizeSequence
                && Volatile.Read(ref _interactiveResizeWaitCancelled) == 0 && !_shouldClose)
            {
                // Keep WSI sent messages and native System paints dispatchable;
                // do not consume the next queued mouse/size gesture recursively.
                var systemChrome = _titleBarMode is DuxelTitleBarMode.System;
                var queueMask = QsSendMessage | (systemChrome ? QsPaint | QsPostMessage : 0u);
                var result = MsgWaitForMultipleObjectsEx(1, (nint)(&handle), uint.MaxValue, queueMask, MwmoInputAvailable);
                if (result == uint.MaxValue)
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError(), "Resize presentation wait failed.");
                if (result == 1)
                {
                    if (!systemChrome)
                        _ = PeekMessageW(out _, nint.Zero, 0, 0, QsSendMessage << 16);
                    else if (PeekMessageW(out var pending, nint.Zero, 0, 0x009F, (queueMask << 16) | PmRemove)
                        || PeekMessageW(out pending, nint.Zero, 0x031A, 0x0326, (queueMask << 16) | PmRemove)
                        || PeekMessageW(out pending, nint.Zero, 0x0400, 0xFFFF, (queueMask << 16) | PmRemove))
                    {
                        ObserveResizeSystemMessage(pending.message);
                        if (pending.message == WmQuit)
                        {
                            _shouldClose = true;
                            CancelInteractiveResizeWait();
                        }
                        else
                            _ = DispatchMessageW(ref pending);
                    }
                }
                else if (result != 0)
                    throw new InvalidOperationException($"Unexpected resize presentation wait result: 0x{result:X8}.");
            }
        }
        finally
        {
            if (acquired)
                safeHandle.DangerousRelease();
            _resizePresentationWaitActive = false;
        }
    }

    partial void ObserveResizeCommit(long committedSequence, long presentedSequence);
    partial void ObserveResizeSystemMessage(uint message);
    partial void ObserveResizeCancellation();
    partial void SelectValidationResizePresentationWait(ref bool enabled);

    private void BeginWindowMoveCore()
    {
        // A Win32 system move loop is not guaranteed to send the matching client WM_LBUTTONUP.
        _inputBackend.CancelMouseButtons();
        _ = SendMessageW(_windowHandle, WmSysCommand, ScMove | HtCaption, 0);
        _inputBackend.CancelMouseButtons();
        _frameInvalidated?.Invoke();
    }

    public void MinimizeWindow()
    {
        ThrowIfDisposed();
        _ = ShowWindow(_windowHandle, SwMinimize);
    }

    public void ToggleMaximizeWindow()
    {
        ThrowIfDisposed();
        _ = SendMessageW(_windowHandle, WmSysCommand, IsMaximized ? ScRestore : ScMaximize, 0);
    }

    public void CloseWindow()
    {
        ThrowIfDisposed();
        _ = SendMessageW(_windowHandle, WmClose, 0, 0);
    }

    private static uint CreateWindowStyle(bool resizable, bool showMinimizeButton, bool showMaximizeButton)
    {
        var style = WsOverlapped | WsCaption | WsSysMenu;

        if (resizable)
        {
            style |= WsThickFrame;
        }

        if (showMinimizeButton)
        {
            style |= WsMinimizeBox;
        }

        if (showMaximizeButton)
        {
            style |= WsMaximizeBox;
        }

        return style;
    }

    private static void ApplyIntegratedSystemChrome(nint hwnd, UiColor captionColor, UiColor textColor, UiColor borderColor)
    {
        var cornerPreference = DwmWindowCornerPreferenceRound;
        SetDwmAttribute(hwnd, DwmwaWindowCornerPreference, ref cornerPreference);

        var caption = ToColorRef(captionColor);
        SetDwmAttribute(hwnd, DwmwaCaptionColor, ref caption);

        var text = ToColorRef(textColor);
        SetDwmAttribute(hwnd, DwmwaTextColor, ref text);

        var border = ToColorRef(borderColor);
        SetDwmAttribute(hwnd, DwmwaBorderColor, ref border);

        var darkMode = IsDarkColor(captionColor) ? 1 : 0;
        SetDwmAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref darkMode);
    }

    private void ApplyExtendedContentFrame()
    {
        var allowNcPaint = 1;
        SetDwmAttribute(_windowHandle, DwmwaAllowNcPaint, ref allowNcPaint);

        const int smCyCaption = 4;
        const int smCySizeFrame = 33;
        const int smCyPaddedBorder = 92;
        var dpi = Math.Max(96u, GetDpiForWindow(_windowHandle));
        var topFrameHeight = GetSystemMetricsForDpi(smCyCaption, dpi)
            + GetSystemMetricsForDpi(smCySizeFrame, dpi)
            + GetSystemMetricsForDpi(smCyPaddedBorder, dpi);
        var extendedTitleBarFrameHeightPx = Math.Max(1, topFrameHeight);
        var margins = new Margins
        {
            cyTopHeight = extendedTitleBarFrameHeightPx,
        };
        var result = DwmExtendFrameIntoClientArea(_windowHandle, ref margins);
        if (result != 0)
        {
            throw new InvalidOperationException($"DwmExtendFrameIntoClientArea failed: 0x{result:X8}.");
        }
    }

    public void NotifyFirstFramePresented()
    {
        ThrowIfDisposed();
        // A host rendering on the window thread cannot produce another frame
        // while this thread is inside WM_SIZE. Only independent producers join.
        Volatile.Write(ref _independentPresentationThread, Environment.CurrentManagedThreadId != _windowThreadId ? 1 : 0);
        if (Interlocked.Exchange(ref _firstFrameShowPosted, 1) is not 0)
        {
            return;
        }

        if (!PostMessageW(_windowHandle, WmShowFirstFrame, 0, 0))
        {
            throw new InvalidOperationException($"PostMessageW(WM_SHOW_FIRST_FRAME) failed: {Marshal.GetLastPInvokeError()}");
        }
    }

    private static void SetDwmAttribute(nint hwnd, int attribute, ref int value)
    {
        var result = DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));
        if (result != 0)
        {
            throw new InvalidOperationException($"DwmSetWindowAttribute({attribute}) failed: 0x{result:X8}.");
        }
    }

    private void ShowFirstFrame(nint hwnd)
    {
        // The renderer has already presented the first frame. Reveal it directly
        // and restore normal system transitions after this composition update.
        // A caller that customized the HWND retains control of its DWM attributes.
        var disabled = 1;
        var restore = _ownsFirstShowTransition
            && DwmSetWindowAttribute(hwnd, DwmwaTransitionsForceDisabled, ref disabled, sizeof(int)) == 0;
        try
        {
            _ = ShowWindow(hwnd, SwShow);
            _ = UpdateWindow(hwnd);
            if (restore)
                _ = DwmFlush();
        }
        finally
        {
            if (restore)
            {
                disabled = 0;
                _ = DwmSetWindowAttribute(hwnd, DwmwaTransitionsForceDisabled, ref disabled, sizeof(int));
            }
        }
    }

    private static int ToColorRef(UiColor color) => unchecked((int)(color.Rgba & 0x00FFFFFFu));

    private static bool IsDarkColor(UiColor color)
    {
        var r = (int)(color.Rgba & 0xFF);
        var g = (int)((color.Rgba >> 8) & 0xFF);
        var b = (int)((color.Rgba >> 16) & 0xFF);
        return ((r * 299) + (g * 587) + (b * 114)) < 128000;
    }

    private static (nint LargeIconHandle, nint SmallIconHandle, bool OwnsHandles) LoadWindowIcons(
        string? iconPath,
        ReadOnlyMemory<byte> iconData)
    {
        if (iconData.Length > 0)
        {
            var largeCx = GetSystemMetrics(SmCxIcon);
            var largeCy = GetSystemMetrics(SmCyIcon);
            var smallCx = GetSystemMetrics(SmCxSmallIcon);
            var smallCy = GetSystemMetrics(SmCySmallIcon);

            var largeHandle = LoadIconFromIcoData(iconData.Span, largeCx, largeCy);
            var smallHandle = LoadIconFromIcoData(iconData.Span, smallCx, smallCy);
            var icons = ValidateWindowIcons(largeHandle, smallHandle, "IconData", ownsHandles: true);
            return (icons.LargeIconHandle, icons.SmallIconHandle, true);
        }

        if (string.IsNullOrWhiteSpace(iconPath))
        {
            return LoadSystemDefaultWindowIcons();
        }

        if (!File.Exists(iconPath))
        {
            throw new FileNotFoundException("The window icon file does not exist.", iconPath);
        }

        var largeHandleFile = LoadImageW(
            nint.Zero,
            iconPath,
            ImageIcon,
            GetSystemMetrics(SmCxIcon),
            GetSystemMetrics(SmCyIcon),
            LrLoadFromFile);
        var smallHandleFile = LoadImageW(
            nint.Zero,
            iconPath,
            ImageIcon,
            GetSystemMetrics(SmCxSmallIcon),
            GetSystemMetrics(SmCySmallIcon),
            LrLoadFromFile);

        var fileIcons = ValidateWindowIcons(largeHandleFile, smallHandleFile, iconPath, ownsHandles: true);
        return (fileIcons.LargeIconHandle, fileIcons.SmallIconHandle, true);
    }

    private static (nint LargeIconHandle, nint SmallIconHandle, bool OwnsHandles) LoadSystemDefaultWindowIcons()
    {
        var largeIconHandle = LoadImageResourceW(
            nint.Zero,
            (nint)IdiApplication,
            ImageIcon,
            GetSystemMetrics(SmCxIcon),
            GetSystemMetrics(SmCyIcon),
            LrShared);
        var smallIconHandle = LoadImageResourceW(
            nint.Zero,
            (nint)IdiApplication,
            ImageIcon,
            GetSystemMetrics(SmCxSmallIcon),
            GetSystemMetrics(SmCySmallIcon),
            LrShared);
        var icons = ValidateWindowIcons(largeIconHandle, smallIconHandle, "IDI_APPLICATION", ownsHandles: false);
        return (icons.LargeIconHandle, icons.SmallIconHandle, false);
    }

    private static (nint LargeIconHandle, nint SmallIconHandle) ValidateWindowIcons(
        nint largeIconHandle,
        nint smallIconHandle,
        string source,
        bool ownsHandles)
    {
        if (largeIconHandle != nint.Zero && smallIconHandle != nint.Zero)
        {
            return (largeIconHandle, smallIconHandle);
        }

        var error = Marshal.GetLastPInvokeError();
        if (ownsHandles && smallIconHandle != nint.Zero)
        {
            _ = DestroyIcon(smallIconHandle);
        }

        if (ownsHandles && largeIconHandle != nint.Zero)
        {
            _ = DestroyIcon(largeIconHandle);
        }

        throw new InvalidDataException($"Failed to load the large and small window icons from '{source}'. Win32 error: {error}.");
    }

    internal static nint LoadIconFromIcoData(ReadOnlySpan<byte> icoData, int desiredWidth, int desiredHeight)
    {
        // ICO header: [2 reserved][2 type=1][2 count]
        if (icoData.Length < 6)
        {
            return nint.Zero;
        }

        var type = BinaryPrimitives.ReadUInt16LittleEndian(icoData[2..]);
        if (type is not 1)
        {
            return nint.Zero;
        }

        var count = BinaryPrimitives.ReadUInt16LittleEndian(icoData[4..]);
        if (count is 0 || icoData.Length < 6 + count * 16)
        {
            return nint.Zero;
        }

        // Find best matching entry (closest size)
        var bestIndex = 0;
        var bestDiff = int.MaxValue;
        for (var i = 0; i < count; i++)
        {
            var entryOffset = 6 + i * 16;
            var w = icoData[entryOffset] is 0 ? 256 : icoData[entryOffset];
            var h = icoData[entryOffset + 1] is 0 ? 256 : icoData[entryOffset + 1];
            var diff = Math.Abs(w - desiredWidth) + Math.Abs(h - desiredHeight);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                bestIndex = i;
            }
        }

        var bestEntryOffset = 6 + bestIndex * 16;
        var imageSize = BinaryPrimitives.ReadInt32LittleEndian(icoData[(bestEntryOffset + 8)..]);
        var imageFileOffset = BinaryPrimitives.ReadInt32LittleEndian(icoData[(bestEntryOffset + 12)..]);

        if (imageFileOffset + imageSize > icoData.Length || imageSize <= 0)
        {
            return nint.Zero;
        }

        var imageSlice = icoData.Slice(imageFileOffset, imageSize);
        unsafe
        {
            fixed (byte* ptr = imageSlice)
            {
                return CreateIconFromResourceEx((nint)ptr, (uint)imageSize, true, 0x00030000, desiredWidth, desiredHeight, 0);
            }
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private void UpdateCachedClientSize(nint hwnd)
    {
        if (!GetClientRect(hwnd, out var rect))
        {
            throw new InvalidOperationException($"GetClientRect failed: {Marshal.GetLastPInvokeError()}");
        }

        Volatile.Write(ref _clientWidth, rect.right - rect.left);
        Volatile.Write(ref _clientHeight, rect.bottom - rect.top);
    }

    private void PumpPendingMessages()
    {
        while (PeekMessageW(out var message, nint.Zero, 0, 0, PmRemove))
        {
            if (message.message == WmQuit)
            {
                _shouldClose = true;
                break;
            }

            DispatchQueuedInput(ref message);
        }
        if (_relativePointer is { Captured: true } && (!_relativePointer.Enabled ||
            GetForegroundWindow() != _windowHandle || GetCapture() != _windowHandle))
            EndRelativePointer(cancelled: true);
        if (_systemTextScale?.Refresh() == true)
        {
            _frameInvalidated?.Invoke();
        }
        if (_inputDevicesDirty)
        {
            _inputDevicesDirty = false;
            if (RefreshInputDevices())
                _frameInvalidated?.Invoke();
        }
    }

    private void CenterWindowOnPrimaryMonitor(int windowWidth, int windowHeight)
    {
        var screenWidth = GetSystemMetrics(0);
        var screenHeight = GetSystemMetrics(1);
        if (screenWidth <= 0 || screenHeight <= 0)
        {
            return;
        }

        var x = Math.Max(0, (screenWidth - windowWidth) / 2);
        var y = Math.Max(0, (screenHeight - windowHeight) / 2);
        _ = SetWindowPos(_windowHandle, nint.Zero, x, y, 0, 0, 0x0001 | 0x0004);
    }

    private void CenterWindowOnOwner(nint ownerWindowHandle, int windowWidth, int windowHeight)
    {
        if (!GetWindowRect(ownerWindowHandle, out var ownerRect))
        {
            CenterWindowOnPrimaryMonitor(windowWidth, windowHeight);
            return;
        }

        var ownerWidth = ownerRect.right - ownerRect.left;
        var ownerHeight = ownerRect.bottom - ownerRect.top;
        if (ownerWidth <= 0 || ownerHeight <= 0)
        {
            CenterWindowOnPrimaryMonitor(windowWidth, windowHeight);
            return;
        }

        var x = ownerRect.left + Math.Max(0, (ownerWidth - windowWidth) / 2);
        var y = ownerRect.top + Math.Max(0, (ownerHeight - windowHeight) / 2);
        _ = SetWindowPos(_windowHandle, nint.Zero, x, y, 0, 0, 0x0001 | 0x0004);
    }

    private void RestoreWindowFromTray()
    {
        _ = ShowWindow(_windowHandle, 9);
        _ = SetActiveWindow(_windowHandle);
        _ = SetForegroundWindow(_windowHandle);
    }

    private void HideWindowToTray()
    {
        _ = ShowWindow(_windowHandle, 0);
    }

    private void UpdateHostVisibility(nint hwnd)
    {
        var previous = HostVisibility;
        var hidden = !IsWindowVisible(hwnd) || IsIconic(hwnd);
        if (hidden != previous.IsHidden)
        {
            var sequence = previous.HideSequence + (hidden ? 1 : 0);
            Volatile.Write(ref _hostVisibilityBits, (sequence << 1) | (hidden ? 1L : 0L));
        }
    }

    private nint WindowProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        if (message == WmDispatchOwnedPopup)
        {
            Interlocked.Exchange(ref _ownedPopupAction, null)?.Run();
            return 0;
        }
        if (message is 0x0007 or 0x0008)
            RequestAccessibilityFocusSync();
        if (message == WmAccessibilityFocus)
        {
            Interlocked.Exchange(ref _accessibilityFocusPosted, 0);
            _accessibilityHost?.SynchronizeFocus();
            return 0;
        }
        if (message == WmAccessibilityScroll || message == WmTimer && wParam == WmAccessibilityScroll)
        {
            ProcessScrollFlush(hwnd, message);
            return 0;
        }
        if (message == WmAccessibilityCleanup)
        {
            _accessibilityHost?.DrainRetiredProviders();
            return 0;
        }
        // UIA uses a signed 32-bit object ID even on 64-bit Windows.
        if (message == 0x003D && unchecked((int)lParam) == -25
            && _accessibilityHost is { Serving: true } accessibility)
        {
            return accessibility.Return(wParam, lParam);
        }

        if (message == WmNccreate)
        {
            unsafe
            {
                var createStruct = (CreateStructW*)lParam;
                _ = SetWindowLongPtrW(hwnd, GwlpUserData, createStruct->lpCreateParams);
            }
            return 1;
        }

        if (message == WmShowFirstFrame)
        {
            if (Interlocked.Exchange(ref _windowShown, 1) is 0)
                ShowFirstFrame(hwnd);
            return 0;
        }

        if (_titleBarMode is DuxelTitleBarMode.ExtendedContent)
        {
            if (HandleExtendedCaptionButtonClick(hwnd, message, wParam, lParam))
                return 0;
            UpdateExtendedCaptionButtonVisualState(hwnd, message, wParam, lParam);
            if (message == WmNcHitTest)
            {
                if (TryHitTestExtendedCaptionButtons(hwnd, lParam, out var hitTest))
                {
                    return hitTest;
                }

                if (_resizable && TryHitTestResizeBorder(hwnd, lParam, out hitTest))
                {
                    return hitTest;
                }

                return IsExtendedTitleBarDragPoint(hwnd, lParam) ? HtCaption : HtClient;
            }

            if (message == WmNcRButtonUp
                && unchecked((int)wParam) is HtCaption or HtSysMenu)
            {
                ShowWindowSystemMenuAtScreenPoint(hwnd, PointFromLParam(lParam));
                return 0;
            }

            if (DwmDefWindowProc(hwnd, message, wParam, lParam, out var dwmResult))
            {
                return dwmResult;
            }
        }

        if (HandleDirectContactPointer(hwnd, message, wParam, lParam))
            return 0;
        if (_relativePointer?.Captured == true && DispatchRelativePointer(hwnd, message, wParam, lParam))
            return 1;
        _inputBackend.HandleMessage(message, wParam, lParam);
        if (message == WmRButtonDown && _relativePointer is { Enabled: true, Captured: false } &&
            (!_useDuxelTitleBar || !IsDuxelCaptionDragClientPoint(hwnd, lParam, _duxelTitleBarHeightPx, _showMinimizeButton, _showMaximizeButton, _dpiScale)))
            BeginRelativePointer(hwnd, lParam);

        if (_trayIcon?.HandleWindowMessage(message, wParam, lParam) == true)
        {
            return 0;
        }

        switch (message)
        {
            case WmSetFocus:
                ScheduleInputPane(hwnd);
                break;
            case WmAttachInputPane:
                if (InitializeInputPane(hwnd))
                    _frameInvalidated?.Invoke();
                return 0;
            case WmInputPaneChanged:
                if (UpdateWindowInsets(hwnd, refreshSystemBars: false))
                    _frameInvalidated?.Invoke();
                return 0;
            case WmAppCommand when BrowserCommand(lParam) != UiKey.None:
                return 1;
            case WmNcCalcSize:
                if (_titleBarMode is not DuxelTitleBarMode.System)
                {
                    if (wParam != 0)
                    {
                        ConstrainMaximizedClientRectToWorkArea(hwnd, lParam);
                    }
                    return 0;
                }

                // Keep Windows' native non-client geometry, but do not copy the
                // old client bitmap over a freshly presented Vulkan surface.
                var ncResult = DefWindowProcW(hwnd, message, wParam, lParam);
                return wParam != 0 ? WvrRedraw : ncResult;
            case WmNcHitTest:
                if (_useDuxelTitleBar && _resizable && TryHitTestResizeBorder(hwnd, lParam, out var hitTest))
                {
                    return hitTest;
                }

                if (_useDuxelTitleBar && TryHitTestDuxelTitleBar(hwnd, lParam, _duxelTitleBarHeightPx, out hitTest))
                {
                    return hitTest;
                }

                break;
            case WmLButtonDown:
                if (_useDuxelTitleBar
                    && IsDuxelCaptionDragClientPoint(hwnd, lParam, _duxelTitleBarHeightPx, _showMinimizeButton, _showMaximizeButton, _dpiScale))
                {
                    BeginWindowMoveCore();
                    return 0;
                }

                break;
            case WmRButtonUp:
                if (_useDuxelTitleBar
                    && IsDuxelCaptionDragClientPoint(hwnd, lParam, _duxelTitleBarHeightPx, _showMinimizeButton, _showMaximizeButton, _dpiScale))
                {
                    _inputBackend.CancelMouseButtons();
                    ShowWindowSystemMenu(hwnd, lParam);
                    return 0;
                }

                break;
            case WmLButtonDblClk:
                if (_useDuxelTitleBar
                    && _showMaximizeButton
                    && IsDuxelCaptionDragClientPoint(hwnd, lParam, _duxelTitleBarHeightPx, _showMinimizeButton, _showMaximizeButton, _dpiScale))
                {
                    _inputBackend.CancelMouseButtons();
                    ToggleMaximizeWindow();
                    _frameInvalidated?.Invoke();
                    return 0;
                }

                break;
            case WmEraseBkgnd:
                return 1;
            case WmPaint:
                Interlocked.Increment(ref _presentationInvalidationSequence);
                _ = BeginPaint(hwnd, out var ps);
                _ = EndPaint(hwnd, ref ps);
                _frameInvalidated?.Invoke();
                return 0;
            case WmEnterSizeMove:
                Volatile.Write(ref _sizeMoveActive, 1);
                _frameInvalidated?.Invoke();
                break;
            case WmExitSizeMove:
                Volatile.Write(ref _sizeMoveActive, 0);
                _inputBackend.CancelMouseButtons();
                _frameInvalidated?.Invoke();
                break;
            case WmSize:
                Interlocked.Increment(ref _presentationInvalidationSequence);
                // An iconic window can have a positive native extent but no drawable client surface.
                var minimized = wParam == SizeMinimized;
                Volatile.Write(ref _clientWidth, minimized ? 0 : unchecked((ushort)(nuint)lParam));
                Volatile.Write(ref _clientHeight, minimized ? 0 : unchecked((ushort)((nuint)lParam >> 16)));
                Interlocked.Increment(ref _interactiveResizeSequence);
                if (_trayIcon is not null)
                {
                    if (wParam == SizeMinimized && _trayIcon.HideWindowOnMinimize)
                    {
                        HideWindowToTray();
                        return 0;
                    }

                    if (wParam == SizeRestored)
                    {
                        _trayIcon.NotifyWindowRestored();
                    }
                }

                _frameInvalidated?.Invoke();
                // Preserve the accepted live-resize ordering: do not return the
                // committed size transaction before its new frame is submitted.
                // A nested WSI message is covered by the outer sequence wait.
                var ownsResizeWait = !_resizePresentationWaitActive;
                PresentCommittedResize();
                if (ownsResizeWait && IsInteractingResize && Volatile.Read(ref _windowShown) != 0)
                    ObserveResizeCommit(InteractiveResizeSequence, Volatile.Read(ref _presentedResizeSequence));
                break;

            case WmWindowPosChanging:
                _frameInvalidated?.Invoke();
                break;
            case WmWindowPosChanged:
                Interlocked.Increment(ref _presentationInvalidationSequence);
                UpdateHostVisibility(hwnd);
                UpdateWindowInsets(hwnd);
                RepositionOwnedPopups(hwnd);
                _frameInvalidated?.Invoke();
                break;
            case WmSizing:
                // WM_SIZING proposes an outer rectangle; WM_SIZE commits the
                // actual client extent used by layout and the Vulkan surface.
                _frameInvalidated?.Invoke();
                return 1;
            case WmNcMouseMove:
                _frameInvalidated?.Invoke();
                break;
            case WmCommand:
                if (_trayIcon?.HandleCommand(wParam) == true)
                {
                    return 0;
                }

                break;
            case WmSetCursor:
                if (((uint)(ulong)lParam & 0xFFFFu) == HtClient)
                {
                    if (_cursorHandles.TryGetValue(_currentCursor, out var cursorHandle) && cursorHandle != nint.Zero)
                    {
                        _ = SetCursor(cursorHandle);
                        return 1;
                    }
                }
                break;
            case WmGetMinMaxInfo:
                unsafe
                {
                    var handled = false;
                    var mmi = (MinMaxInfo*)lParam;
                    if (_titleBarMode is not DuxelTitleBarMode.System)
                    {
                        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
                        var monitorInfo = new MonitorInfo { cbSize = (uint)sizeof(MonitorInfo) };
                        if (monitor != nint.Zero && GetMonitorInfoW(monitor, ref monitorInfo))
                        {
                            mmi->ptMaxPosition.x = monitorInfo.rcWork.left - monitorInfo.rcMonitor.left;
                            mmi->ptMaxPosition.y = monitorInfo.rcWork.top - monitorInfo.rcMonitor.top;
                            mmi->ptMaxSize.x = monitorInfo.rcWork.right - monitorInfo.rcWork.left;
                            mmi->ptMaxSize.y = monitorInfo.rcWork.bottom - monitorInfo.rcWork.top;
                            handled = true;
                        }
                    }

                    if (_minTrackWidth > 0)
                    {
                        mmi->ptMinTrackSize.x = Math.Max(mmi->ptMinTrackSize.x, _minTrackWidth);
                        handled = true;
                    }

                    if (_minTrackHeight > 0)
                    {
                        mmi->ptMinTrackSize.y = Math.Max(mmi->ptMinTrackSize.y, _minTrackHeight);
                        handled = true;
                    }

                    if (handled)
                    {
                        return 0;
                    }
                }

                break;
            case WmDpiChanged:
                Interlocked.Increment(ref _presentationInvalidationSequence);
                {
                    var newDpi = (int)(wParam & 0xFFFF);
                    _dpiScale = newDpi > 0 ? newDpi / 96f : 1f;
                    _duxelTitleBarHeightPx = Math.Max(1, (int)MathF.Round(_duxelTitleBarHeight * _dpiScale));
                    RecalculateMinTrackSize();
                    unsafe
                    {
                        var suggestedRect = (Rect*)lParam;
                        _ = SetWindowPos(
                            hwnd,
                            nint.Zero,
                            suggestedRect->left,
                            suggestedRect->top,
                            suggestedRect->right - suggestedRect->left,
                            suggestedRect->bottom - suggestedRect->top,
                            0x0004 | 0x0010 | 0x0200); // SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOCOPYBITS
                    }
                    if (_titleBarMode is DuxelTitleBarMode.ExtendedContent)
                    {
                        ApplyExtendedContentFrame();
                    }
                    _frameInvalidated?.Invoke();
                    return 0;
                }
            case WmDisplayChange:
                Interlocked.Increment(ref _presentationInvalidationSequence);
                UpdateWindowInsets(hwnd);
                _frameInvalidated?.Invoke();
                break;
            case WmDwmCompositionChanged:
                Interlocked.Increment(ref _presentationInvalidationSequence);
                if (_titleBarMode is DuxelTitleBarMode.ExtendedContent)
                {
                    ApplyExtendedContentFrame();
                    _frameInvalidated?.Invoke();
                    return 0;
                }

                break;
            case WmNcMouseLeave:
                break;
            case WmMouseLeave:
                return 0;
            case WmDeviceChange when (uint)wParam == DeviceNodesChanged:
                _inputDevicesDirty = true;
                return 1;
            case WmSettingChange:
            case WmSysColorChange:
            case WmThemeChanged:
                var colorsChanged = RefreshColorSchemeFromSystem();
                var reducedMotion = WindowsSystemTheme.GetPrefersReducedMotion();
                var motionChanged = reducedMotion != _prefersReducedMotion;
                _prefersReducedMotion = reducedMotion;
                var duration = WindowsSystemTheme.GetMinimumNotificationDurationSeconds();
                var durationChanged = duration != _minimumNotificationDuration;
                _minimumNotificationDuration = duration;
                if (colorsChanged && (_followSystemTheme || _followSystemForcedColors))
                    ApplyCurrentSystemChrome();
                var screenReaderChanged = message == WmSettingChange && RefreshScreenReader();
                var windowInsetsChanged = message == WmSettingChange && UpdateWindowInsets(hwnd);
                if (colorsChanged || motionChanged || durationChanged || screenReaderChanged || windowInsetsChanged)
                    _frameInvalidated?.Invoke();
                break;
            case WmClose:
                if (_trayIcon?.TryHandleClose(HideWindowToTray) == true)
                {
                    return 0;
                }
                if (_canClose?.Invoke() == false)
                {
                    _frameInvalidated?.Invoke();
                    return 0;
                }

                _shouldClose = true;
                // The owner stops frame production before disposing the HWND and its UIA providers.
                _closeRequested = true;
                // Acknowledge accepted close immediately while keeping the HWND alive
                // until render, Vulkan surface and accessibility teardown complete.
                _ = ShowWindow(hwnd, 0);
                CancelInteractiveResizeWait();
                return 0;
            case WmDestroy:
                _accessibilityHost?.ReleaseWindowAssociation();
                _trayIcon?.Dispose();
                Volatile.Write(ref _sizeMoveActive, 0);
                _shouldClose = true;
                // The owner already stopped its loop before disposing the window.
                if (!_disposed)
                    PostQuitMessage(0);
                return 0;
        }

        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private static UiKey BrowserCommand(nint lParam) => ((lParam >> 16) & 0x0FFF) switch
    {
        1 => UiKey.BrowserBack,
        2 => UiKey.BrowserForward,
        _ => UiKey.None
    };
    private static bool IsKeyboardAppCommand(nint lParam) => ((lParam >> 16) & 0xF000) == 0;

    private static bool TryHitTestResizeBorder(nint hwnd, nint lParam, out nint hitTest)
    {
        hitTest = 0;
        if (!GetWindowRect(hwnd, out var rect))
        {
            return false;
        }

        var point = PointFromLParam(lParam);
        var borderX = GetResizeBorderWidth(hwnd);
        var borderY = GetResizeBorderHeight(hwnd);
        var left = point.x >= rect.left && point.x < rect.left + borderX;
        var right = point.x < rect.right && point.x >= rect.right - borderX;
        var top = point.y >= rect.top && point.y < rect.top + borderY;
        var bottom = point.y < rect.bottom && point.y >= rect.bottom - borderY;

        hitTest = (top, bottom, left, right) switch
        {
            (true, _, true, _) => HtTopLeft,
            (true, _, _, true) => HtTopRight,
            (_, true, true, _) => HtBottomLeft,
            (_, true, _, true) => HtBottomRight,
            (true, _, _, _) => HtTop,
            (_, true, _, _) => HtBottom,
            (_, _, true, _) => HtLeft,
            (_, _, _, true) => HtRight,
            _ => 0,
        };

        return hitTest != 0;
    }

    private static bool TryHitTestDuxelTitleBar(
        nint hwnd,
        nint lParam,
        int titleBarHeightPx,
        out nint hitTest)
    {
        hitTest = 0;
        if (!GetWindowRect(hwnd, out var rect))
        {
            return false;
        }

        var point = PointFromLParam(lParam);
        var x = point.x - rect.left;
        var y = point.y - rect.top;
        var width = rect.right - rect.left;
        if (x < 0 || y < 0 || x >= width || y >= titleBarHeightPx)
        {
            return false;
        }

        hitTest = HtClient;
        return true;
    }

    private static bool IsDuxelCaptionDragClientPoint(
        nint hwnd,
        nint lParam,
        int titleBarHeightPx,
        bool showMinimizeButton,
        bool showMaximizeButton,
        float dpiScale)
    {
        if (!GetClientRect(hwnd, out var rect))
        {
            return false;
        }

        var point = ClientPointFromLParam(lParam);
        var width = rect.right - rect.left;
        if (point.x < 0 || point.y < 0 || point.x >= width || point.y >= titleBarHeightPx)
        {
            return false;
        }

        var chromeButtonCount = 1 + (showMinimizeButton ? 1 : 0) + (showMaximizeButton ? 1 : 0);
        var buttonAreaWidth = (int)MathF.Ceiling(DuxelChromeButtonLogicalWidth * MathF.Max(1f, dpiScale) * chromeButtonCount);
        var buttonAreaLeft = Math.Max(0, width - buttonAreaWidth);
        return point.x < buttonAreaLeft;
    }

    private bool IsExtendedTitleBarDragPoint(nint hwnd, nint lParam)
    {
        var point = PointFromLParam(lParam);
        if (!ScreenToClient(hwnd, ref point))
        {
            throw new InvalidOperationException($"ScreenToClient failed: {Marshal.GetLastPInvokeError()}.");
        }

        var inverseScale = 1f / MathF.Max(1f, _dpiScale);
        var x = point.x * inverseScale;
        var y = point.y * inverseScale;

        lock (_titleBarDragRegionLock)
        {
            for (var i = 0; i < _titleBarDragRegionCount; i++)
            {
                var region = _titleBarDragRegions[i];
                if (x >= region.X
                    && y >= region.Y
                    && x < region.X + region.Width
                    && y < region.Y + region.Height)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static unsafe void ConstrainMaximizedClientRectToWorkArea(nint hwnd, nint lParam)
    {
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var monitorInfo = new MonitorInfo { cbSize = (uint)sizeof(MonitorInfo) };
        if (monitor == nint.Zero || !GetMonitorInfoW(monitor, ref monitorInfo))
        {
            throw new InvalidOperationException($"GetMonitorInfoW failed: {Marshal.GetLastPInvokeError()}.");
        }

        var parameters = (NcCalcSizeParams*)lParam;
        var proposed = parameters->rgrc0;
        var work = monitorInfo.rcWork;
        var coversWorkArea = proposed.left <= work.left
            && proposed.top <= work.top
            && proposed.right >= work.right
            && proposed.bottom >= work.bottom;
        if (coversWorkArea)
        {
            parameters->rgrc0 = work;
        }
    }

    private bool TryHitTestExtendedCaptionButtons(nint hwnd, nint lParam, out nint hitTest)
    {
        hitTest = 0;
        var point = PointFromLParam(lParam);
        if (!ScreenToClient(hwnd, ref point))
        {
            throw new InvalidOperationException($"ScreenToClient failed: {Marshal.GetLastPInvokeError()}.");
        }

        hitTest = CaptionButtonHitTest(point);
        return hitTest != 0;
    }

    private int CaptionButtonHitTest(Point point)
    {
        var clientWidth = Volatile.Read(ref _clientWidth);
        var buttonCount = 1 + (_showMinimizeButton ? 1 : 0) + (_showMaximizeButton ? 1 : 0);
        var buttonAreaWidth = Math.Max(
            1,
            (int)MathF.Ceiling(DuxelChromeButtonLogicalWidth * MathF.Max(1f, _dpiScale) * buttonCount));
        var buttonAreaLeft = Math.Max(0, clientWidth - buttonAreaWidth);
        if (point.x < buttonAreaLeft
            || point.x >= clientWidth
            || point.y < 0
            || point.y >= _duxelTitleBarHeightPx)
        {
            return 0;
        }

        var buttonIndex = Math.Min(
            buttonCount - 1,
            (point.x - buttonAreaLeft) * buttonCount / buttonAreaWidth);
        if (_showMinimizeButton && buttonIndex-- is 0)
        {
            return HtMinButton;
        }

        if (_showMaximizeButton && buttonIndex-- is 0)
        {
            return HtMaxButton;
        }

        return HtClose;
    }

    private static Point PointFromLParam(nint lParam)
    {
        var value = unchecked((int)lParam);
        return new Point
        {
            x = (short)(value & 0xFFFF),
            y = (short)((value >> 16) & 0xFFFF),
        };
    }

    private static Point ClientPointFromLParam(nint lParam)
    {
        var value = unchecked((int)lParam);
        return new Point
        {
            x = (short)(value & 0xFFFF),
            y = (short)((value >> 16) & 0xFFFF),
        };
    }

    private bool HandleExtendedCaptionButtonClick(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        if (message == WmNcLButtonDown && unchecked((int)wParam) is HtMinButton or HtMaxButton or HtClose)
        {
            if (!TryHitTestExtendedCaptionButtons(hwnd, lParam, out var hitTest))
                return false;

            // Native caption tracking uses the system title-bar height on release.
            // For extended content, both ends of the click use the drawn bounds.
            var button = (int)hitTest;
            SetCaptionButtonVisualState(button, button);
            _ = SetCapture(hwnd);
            return true;
        }

        var pressed = Volatile.Read(ref _captionButtonHits) >> 8;
        if (pressed == 0)
            return false;

        if (message == WmCancelMode)
        {
            SetCaptionButtonVisualState(0, 0);
            _ = ReleaseCapture();
            return false;
        }

        if (message is not (WmLButtonUp or WmNcLButtonUp))
            return false;

        var released = message == WmLButtonUp
            ? CaptionButtonHitTest(ClientPointFromLParam(lParam))
            : TryHitTestExtendedCaptionButtons(hwnd, lParam, out var hit) ? (int)hit : 0;
        SetCaptionButtonVisualState(released, 0);
        _ = ReleaseCapture();
        if (released == pressed)
        {
            switch (pressed)
            {
                case HtMinButton: MinimizeWindow(); break;
                case HtMaxButton: ToggleMaximizeWindow(); break;
                case HtClose: CloseWindow(); break;
            }
        }
        return true;
    }

    private void UpdateExtendedCaptionButtonVisualState(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        var hitTest = unchecked((int)wParam) is HtMinButton or HtMaxButton or HtClose ? (int)wParam : 0;
        var pressed = Volatile.Read(ref _captionButtonHits) >> 8;
        switch (message)
        {
            case WmNcMouseMove:
                SetCaptionButtonVisualState(hitTest, pressed);
                var tracking = new TrackMouseEventData
                {
                    cbSize = (uint)Marshal.SizeOf<TrackMouseEventData>(),
                    dwFlags = TmeLeave | TmeNonClient,
                    hwndTrack = hwnd,
                };
                _ = TrackMouseEventNative(ref tracking);
                break;
            case WmMouseMove:
                SetCaptionButtonVisualState(pressed != 0 ? CaptionButtonHitTest(ClientPointFromLParam(lParam)) : 0, pressed);
                break;
            case WmCaptureChanged when pressed != 0:
                SetCaptionButtonVisualState(lParam == 0 ? CaptionButtonAtCursor(hwnd) : 0, 0);
                break;
            case WmNcMouseLeave:
                SetCaptionButtonVisualState(pressed != 0 ? CaptionButtonAtCursor(hwnd) : 0, pressed);
                break;
            case WmCancelMode:
            case WmActivate when (wParam & 0xffff) == 0:
            case WmSize when wParam == SizeMinimized:
                SetCaptionButtonVisualState(0, 0);
                break;
        }
    }

    private int CaptionButtonAtCursor(nint hwnd) => GetCursorPos(out var point) && ScreenToClient(hwnd, ref point)
        ? CaptionButtonHitTest(point) : 0;

    private void SetCaptionButtonVisualState(int hoveredHitTest, int pressedHitTest)
    {
        var hits = hoveredHitTest | (pressedHitTest << 8);
        if (Interlocked.Exchange(ref _captionButtonHits, hits) != hits)
        {
            _frameInvalidated?.Invoke();
        }
    }

    private static UiCaptionButtonKind CaptionButtonKindFromHitTest(int hitTest) => hitTest switch
    {
        HtMinButton => UiCaptionButtonKind.Minimize,
        HtMaxButton => UiCaptionButtonKind.Maximize,
        HtClose => UiCaptionButtonKind.Close,
        _ => UiCaptionButtonKind.None,
    };

    private static void ShowWindowSystemMenu(nint hwnd, nint clientPointLParam)
    {
        var point = ClientPointFromLParam(clientPointLParam);
        if (!ClientToScreen(hwnd, ref point))
        {
            throw new InvalidOperationException($"ClientToScreen failed: {Marshal.GetLastPInvokeError()}.");
        }

        ShowWindowSystemMenuAtScreenPoint(hwnd, point);
    }

    private static void ShowWindowSystemMenuAtScreenPoint(nint hwnd, Point point)
    {
        var menu = GetSystemMenu(hwnd, false);
        if (menu == nint.Zero)
        {
            throw new InvalidOperationException($"GetSystemMenu failed: {Marshal.GetLastPInvokeError()}.");
        }

        _ = SetForegroundWindow(hwnd);
        var command = TrackPopupMenuEx(
            menu,
            TpmLeftAlign | TpmTopAlign | TpmRightButton | TpmReturnCmd,
            point.x,
            point.y,
            hwnd,
            nint.Zero);
        if (command != 0)
        {
            _ = SendMessageW(hwnd, WmSysCommand, command, nint.Zero);
        }
    }

    private static int GetResizeBorderWidth(nint hwnd)
    {
        const int smCxSizeFrame = 32;
        const int smCxPaddedBorder = 92;
        var dpi = Math.Max(96u, GetDpiForWindow(hwnd));
        return Math.Max(1, GetSystemMetricsForDpi(smCxSizeFrame, dpi) + GetSystemMetricsForDpi(smCxPaddedBorder, dpi));
    }

    private static int GetResizeBorderHeight(nint hwnd)
    {
        const int smCySizeFrame = 33;
        const int smCyPaddedBorder = 92;
        var dpi = Math.Max(96u, GetDpiForWindow(hwnd));
        return Math.Max(1, GetSystemMetricsForDpi(smCySizeFrame, dpi) + GetSystemMetricsForDpi(smCyPaddedBorder, dpi));
    }

    public void SetWindowColors(UiColor caption, UiColor text, UiColor border)
    {
        ThrowIfDisposed();
        if (!_integrateSystemChrome && _titleBarMode is DuxelTitleBarMode.System) return;
        var colors = (Caption : caption, Text : text, Border : border);
        if (_applicationChromeColors == colors) return;
        _applicationChromeColors = colors;
        ApplyCurrentSystemChrome();
    }

    private void ApplyCurrentSystemChrome()
    {
        if (_followSystemForcedColors && _forcedColors is { } palette)
        {
            ApplyIntegratedSystemChrome(_windowHandle, palette.Canvas, palette.CanvasText, palette.CanvasText);
            return;
        }
        if (_applicationChromeColors is { } application)
        {
            ApplyIntegratedSystemChrome(_windowHandle, application.Caption, application.Text, application.Border);
            return;
        }
        if (_followSystemTheme)
        {
            var theme = (_colorScheme is UiSystemColorScheme.Dark
                ? UiCompiledDesign.Windows11Dark : UiCompiledDesign.Windows11).Theme;
            ApplyIntegratedSystemChrome(_windowHandle, theme.TitleBgActive, theme.WindowTitleText, theme.Border);
            return;
        }

        ApplyIntegratedSystemChrome(_windowHandle, _chromeCaptionColor, _chromeTextColor, _chromeBorderColor);
    }

    private bool RefreshColorSchemeFromSystem()
    {
        var next = WindowsSystemTheme.GetAppColorScheme();
        var forcedColors = WindowsSystemTheme.GetForcedColors();
        if (next == _colorScheme && forcedColors == _forcedColors)
        {
            return false;
        }

        _colorScheme = next;
        _forcedColors = forcedColors;
        return true;
    }

    private static Dictionary<UiMouseCursor, nint> CreateCursorMap()
    {
        return new Dictionary<UiMouseCursor, nint>
        {
            [UiMouseCursor.Arrow] = LoadSystemCursor(IdcArrow),
            [UiMouseCursor.TextInput] = LoadSystemCursor(IdcIBeam),
            [UiMouseCursor.ResizeAll] = LoadSystemCursor(IdcSizeAll),
            [UiMouseCursor.ResizeNS] = LoadSystemCursor(IdcSizeNs),
            [UiMouseCursor.ResizeEW] = LoadSystemCursor(IdcSizeWe),
            [UiMouseCursor.ResizeNESW] = LoadSystemCursor(IdcSizeNesw),
            [UiMouseCursor.ResizeNWSE] = LoadSystemCursor(IdcSizeNwse),
            [UiMouseCursor.Hand] = LoadSystemCursor(IdcHand),
            [UiMouseCursor.NotAllowed] = LoadSystemCursor(IdcNo),
        };
    }

    private static nint LoadSystemCursor(int cursorId) => LoadCursorW(nint.Zero, (nint)cursorId);

    private sealed partial class WindowsInputBackend(UiKeyRepeatSettings keyRepeatSettings, bool orderedInput, Func<float> coordinateScale) : IInputBackend
    {
        private readonly List<UiKeyEvent> _keyEvents = [];
        private readonly List<UiCharEvent> _charEvents = [];
        private WindowsCharacterDecoder _characterDecoder;
        private nint _hwnd;
        private UiVector2 _mousePosition;
        private bool _trackingClientMouseLeave;
        private bool _windowInactive = true;
        private bool _leftDown;
        private bool _isTouchContact;
        private bool _rightDown;
        private bool _middleDown;
        private bool _leftPressedEvent;
        private bool _leftReleasedEvent;
        private bool _rightPressedEvent;
        private bool _rightReleasedEvent;
        private bool _middlePressedEvent;
        private bool _middleReleasedEvent;
        private float _wheel;
        private float _wheelHorizontal;
        private (UiKey Key, long Time)? _keyboardNavigation;
        private readonly HashSet<UiKey> _pairedNavigationKeys = [];

        public void SetWindowHandle(nint hwnd) => _hwnd = hwnd;

        public InputSnapshot Snapshot => new(
            _mousePosition,
            _leftDown,
            _rightDown,
            _middleDown,
            _leftPressedEvent,
            _leftReleasedEvent,
            _rightPressedEvent,
            _rightReleasedEvent,
            _middlePressedEvent,
            _middleReleasedEvent,
            _wheel,
            _wheelHorizontal,
            _keyEvents,
            _charEvents,
            keyRepeatSettings,
            GetModifiers()
        )
        {
            IsWindowInactive = _windowInactive,
            IsTouchContact = _isTouchContact || _nativeTouchReleased,
            OrderedInputs = orderedInput ? _orderedInputs : null
        };

        public void BeginFrame()
        {
            _orderedInputs.Clear();
            _nativeTouchReleased = false;
            _keyEvents.Clear();
            _charEvents.Clear();
            _leftPressedEvent = false;
            _leftReleasedEvent = false;
            _rightPressedEvent = false;
            _rightReleasedEvent = false;
            _middlePressedEvent = false;
            _middleReleasedEvent = false;
            _wheel = 0;
            _wheelHorizontal = 0;
        }

        public void ResetCharacterSequence()
        {
            _characterDecoder = _imeGlyphDecoder = default;
            _pendingCharacterDispatch = null;
        }

        public void CancelMouseButtons()
        {
            var hadButtons = _leftDown || _rightDown || _middleDown;
            _touchPointer = null;
            _nativeTouchReleased = false;
            _leftDown = false;
            _isTouchContact = false;
            _rightDown = false;
            _middleDown = false;
            _leftPressedEvent = false;
            _leftReleasedEvent = false;
            _rightPressedEvent = false;
            _rightReleasedEvent = false;
            _middlePressedEvent = false;
            _middleReleasedEvent = false;
            ReleaseCapture();
            if (orderedInput && hadButtons)
                _orderedInputs.Add(CurrentInput());
        }

        internal void HandlePopupPointerLeave()
        {
            if (!_leftDown && !_rightDown && !_middleDown && !_touchPointer.HasValue)
                HandleMessage(WmMouseMove, 0, 0, new(-1, -1));
        }

        public void HandleMessage(uint message, nuint wParam, nint lParam, UiVector2? ownerPoint = null)
        {
            if (_touchPointer.HasValue && message is WmMouseMove or WmLButtonDown or WmLButtonDblClk or WmLButtonUp)
                return;
            var previous = orderedInput ? CurrentInput() : default;
            var keyCount = _keyEvents.Count;
            var charCount = _charEvents.Count;
            var wheel = _wheel;
            var horizontal = _wheelHorizontal;
            // A wheel packet may arrive without a preceding move. It carries a signed screen point,
            // unless an owned popup has already mapped it into the owner's client coordinates.
            if (ownerPoint is null && message is WmMouseWheel or WmMouseHWheel or WmNcMouseMove)
            {
                var point = PointFromLParam(lParam);
                if (_hwnd == 0 || !ScreenToClient(_hwnd, ref point))
                    return;
                ownerPoint = new(point.x, point.y);
            }
            var messagePosition = ownerPoint ?? new(GetXFromLParam(lParam), GetYFromLParam(lParam));
            switch (message)
            {
                case WmSetCursor when wParam == (nuint)_hwnd && (lParam & 0xffff) == HtClient:
                    if (!_trackingClientMouseLeave)
                    {
                        var tracking = new TrackMouseEventData
                        {
                            cbSize = (uint)Marshal.SizeOf<TrackMouseEventData>(),
                            dwFlags = TmeLeave,
                            hwndTrack = _hwnd,
                        };
                        _trackingClientMouseLeave = TrackMouseEventNative(ref tracking);
                    }
                    break;
                case WmNcMouseMove:
                case WmMouseMove:
                    _mousePosition = messagePosition;
                    break;
                case WmMouseLeave:
                    _trackingClientMouseLeave = false;
                    // A captured drag continues to receive real coordinates outside the client area.
                    if (!_leftDown && !_rightDown && !_middleDown && !_touchPointer.HasValue)
                        _mousePosition = new(-1, -1);
                    break;
                case WmLButtonDown:
                case WmLButtonDblClk:
                    _mousePosition = messagePosition;
                    _nativeTouchReleased = false;
                    _isTouchContact = IsPromotedTouch(GetMessageExtraInfo());
                    SetMouseButton(UiMouseButton.Left, true);
                    break;
                case WmLButtonUp:
                    _mousePosition = messagePosition;
                    SetMouseButton(UiMouseButton.Left, false);
                    _nativeTouchReleased |= _isTouchContact;
                    _isTouchContact = false;
                    break;
                case WmRButtonDown:
                    _mousePosition = messagePosition;
                    SetMouseButton(UiMouseButton.Right, true);
                    break;
                case WmRButtonUp:
                    _mousePosition = messagePosition;
                    SetMouseButton(UiMouseButton.Right, false);
                    break;
                case WmMButtonDown:
                    _mousePosition = messagePosition;
                    SetMouseButton(UiMouseButton.Middle, true);
                    break;
                case WmMButtonUp:
                    _mousePosition = messagePosition;
                    SetMouseButton(UiMouseButton.Middle, false);
                    break;
                case WmMouseWheel:
                case WmMouseHWheel:
                    {
                        _mousePosition = messagePosition;
                        var delta = GetWheelDeltaFromWParam(wParam) / 120f;
                        if (message == WmMouseHWheel || IsKeyDown(VkShift))
                        {
                            _wheelHorizontal += delta;
                        }
                        else
                        {
                            _wheel += delta;
                        }
                        break;
                    }
                case WmKeyDown:
                case WmSysKeyDown:
                    {
                        var key = MapVirtualKey((int)wParam);
                        var precedingCommand = _keyboardNavigation;
                        _keyboardNavigation = null;
                        if (key is UiKey.BrowserBack or UiKey.BrowserForward)
                        {
                            // Keyboard app commands can precede the matching virtual key. Mouse
                            // commands are independent and must never suppress a keyboard event.
                            if (precedingCommand is { } received && received.Key == key &&
                                Environment.TickCount64 - received.Time <= 32)
                                _pairedNavigationKeys.Add(key);
                            if (_pairedNavigationKeys.Contains(key))
                                break;
                        }
                        if (key != UiKey.None)
                        {
                            _heldKeys.Add(key);
                            var modifiers = GetModifiers();
                            var repeats = WindowsInputRepetition.Count((nuint)lParam);
                            var held = ((nuint)lParam & 0x40000000u) != 0;
                            for (var i = 0; i < repeats; i++)
                                _keyEvents.Add(new UiKeyEvent(key, true, modifiers) { IsRepeat = held || i > 0 });
                        }
                        break;
                    }
                case WmKeyUp:
                case WmSysKeyUp:
                    {
                        var key = MapVirtualKey((int)wParam);
                        _keyboardNavigation = null;
                        if (_pairedNavigationKeys.Remove(key)) break;
                        if (key != UiKey.None)
                        {
                            _heldKeys.Remove(key);
                            _keyEvents.Add(new UiKeyEvent(key, false, GetModifiers()));
                        }
                        break;
                    }
                case WmAppCommand:
                    var navigation = BrowserCommand(lParam);
                    if (navigation == UiKey.None) break;
                    var keyboardCommand = IsKeyboardAppCommand(lParam);
                    if (keyboardCommand && (_pairedNavigationKeys.Contains(navigation) || _heldKeys.Contains(navigation)))
                        break;
                    _keyboardNavigation = keyboardCommand ? (navigation, Environment.TickCount64) : null;
                    var navigationModifiers = GetModifiers();
                    _keyEvents.Add(new(navigation, true, navigationModifiers));
                    _keyEvents.Add(new(navigation, false, navigationModifiers));
                    break;
                case WmChar:
                    if (_characterDecoder.TryDecode((uint)wParam, WindowsInputRepetition.Count((nuint)lParam), out var scalar, out var scalarRepeats))
                        for (var i = 0; i < scalarRepeats; i++)
                            _charEvents.Add(new UiCharEvent(scalar));
                    break;
                case 0x0006: // WM_ACTIVATE: low word is WA_INACTIVE, WA_ACTIVE or WA_CLICKACTIVE.
                    _windowInactive = (wParam & 0xffff) == 0;
                    break;
                case 0x0008: // WM_KILLFOCUS
                    if (_touchPointer is { } touch)
                        CancelTouchPointer(touch);
                    _keyboardNavigation = null;
                    _pairedNavigationKeys.Clear();
                    ReleaseHeldKeys();
                    _characterDecoder = default;
                    break;
                case 0x010D: // WM_IME_STARTCOMPOSITION
                case 0x010E: // WM_IME_ENDCOMPOSITION
                    _characterDecoder = default;
                    break;
            }
            if (orderedInput)
            {
                var next = CurrentInput() with
                {
                    IsTouchContact = _isTouchContact || previous.IsTouchContact && !_leftDown,
                    LeftMousePressed = !previous.LeftMouseDown && _leftDown,
                    LeftMouseReleased = previous.LeftMouseDown && !_leftDown,
                    RightMousePressed = !previous.RightMouseDown && _rightDown,
                    RightMouseReleased = previous.RightMouseDown && !_rightDown,
                    MiddleMousePressed = !previous.MiddleMouseDown && _middleDown,
                    MiddleMouseReleased = previous.MiddleMouseDown && !_middleDown,
                    MouseWheel = _wheel - wheel,
                    MouseWheelHorizontal = _wheelHorizontal - horizontal,
                    KeyEvents = CaptureEvents(_keyEvents, keyCount),
                    CharEvents = CaptureEvents(_charEvents, charCount),
                    Dispatch = message == WmChar ? _pendingCharacterDispatch : null
                };
                if (next.Dispatch is not null || next.MousePosition != previous.MousePosition
                    || next.LeftMouseDown != previous.LeftMouseDown || next.RightMouseDown != previous.RightMouseDown || next.MiddleMouseDown != previous.MiddleMouseDown
                    || next.KeyEvents.Count > 0 || next.CharEvents.Count > 0 || next.MouseWheel != 0 || next.MouseWheelHorizontal != 0)
                    _orderedInputs.Add(next);
                if (message == WmChar)
                    _pendingCharacterDispatch = null;
            }
        }

        private static float GetXFromLParam(nint lParam) => (short)((long)lParam & 0xFFFF);

        private static float GetYFromLParam(nint lParam) => (short)(((long)lParam >> 16) & 0xFFFF);

        private static int GetWheelDeltaFromWParam(nuint wParam) => (short)((ulong)wParam >> 16);

        private static KeyModifiers GetModifiers()
        {
            var modifiers = KeyModifiers.None;
            if (IsKeyDown(VkControl))
            {
                modifiers |= KeyModifiers.Ctrl;
            }

            if (IsKeyDown(VkShift))
            {
                modifiers |= KeyModifiers.Shift;
            }

            if (IsKeyDown(VkMenu))
            {
                modifiers |= KeyModifiers.Alt;
            }

            if (IsKeyDown(VkLWin) || IsKeyDown(VkRWin))
            {
                modifiers |= KeyModifiers.Super;
            }

            return modifiers;
        }

        private static bool IsKeyDown(int virtualKey)
        {
            var state = GetKeyState(virtualKey);
            return (state & 0x8000) != 0;
        }

        private void SetMouseButton(UiMouseButton button, bool isDown)
        {
            var wasAnyDown = _leftDown || _rightDown || _middleDown;

            switch (button)
            {
                case UiMouseButton.Left:
                    if (_leftDown != isDown)
                    {
                        if (isDown)
                        {
                            _leftPressedEvent = true;
                        }
                        else
                        {
                            _leftReleasedEvent = true;
                        }
                    }

                    _leftDown = isDown;
                    break;
                case UiMouseButton.Right:
                    if (_rightDown != isDown)
                    {
                        if (isDown)
                        {
                            _rightPressedEvent = true;
                        }
                        else
                        {
                            _rightReleasedEvent = true;
                        }
                    }

                    _rightDown = isDown;
                    break;
                case UiMouseButton.Middle:
                    if (_middleDown != isDown)
                    {
                        if (isDown)
                        {
                            _middlePressedEvent = true;
                        }
                        else
                        {
                            _middleReleasedEvent = true;
                        }
                    }

                    _middleDown = isDown;
                    break;
            }

            var isAnyDown = _leftDown || _rightDown || _middleDown;
            if (!wasAnyDown && isAnyDown)
            {
                SetCapture(_hwnd);
            }
            else if (wasAnyDown && !isAnyDown)
            {
                ReleaseCapture();
            }
        }

        private static UiKey MapVirtualKey(int virtualKey)
        {
            return virtualKey switch
            {
                VkTab => UiKey.Tab,
                VkLeft => UiKey.LeftArrow,
                VkRight => UiKey.RightArrow,
                VkUp => UiKey.UpArrow,
                VkDown => UiKey.DownArrow,
                VkPrior => UiKey.PageUp,
                VkNext => UiKey.PageDown,
                VkHome => UiKey.Home,
                VkEnd => UiKey.End,
                VkInsert => UiKey.Insert,
                VkDelete => UiKey.Delete,
                VkBack => UiKey.Backspace,
                VkSpace => UiKey.Space,
                VkReturn => UiKey.Enter,
                VkEscape => UiKey.Escape,
                VkApps => UiKey.ContextMenu,
                VkBrowserBack => UiKey.BrowserBack,
                VkBrowserForward => UiKey.BrowserForward,
                VkOemPeriod => UiKey.Period,
                >= VkA and <= VkZ => (UiKey)(UiKey.A + (virtualKey - VkA)),
                >= VkF1 and <= VkF12 => (UiKey)(UiKey.F1 + (virtualKey - VkF1)),
                _ => UiKey.None,
            };
        }
    }

    private sealed class WindowsVulkanSurfaceSource(nint instanceHandle, nint windowHandle) : IVulkanSurfaceSource
    {
        public bool SupportsBackgroundInitialization => true;

        public IReadOnlyList<string> RequiredInstanceExtensions => VulkanExtensions;

        public nuint CreateSurface(nuint instanceHandleValue)
        {
            unsafe
            {
                var createInfo = new VkWin32SurfaceCreateInfoKhr
                {
                    sType = VkStructureTypeWin32SurfaceCreateInfoKhr,
                    pNext = null,
                    flags = 0,
                    hinstance = instanceHandle,
                    hwnd = windowHandle,
                };

                var result = vkCreateWin32SurfaceKHR(instanceHandleValue, &createInfo, null, out var surface);
                if (result != VkSuccess)
                {
                    throw new InvalidOperationException($"vkCreateWin32SurfaceKHR failed: {result}");
                }

                return (nuint)surface;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int cxLeftWidth;
        public int cxRightWidth;
        public int cyTopHeight;
        public int cyBottomHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint hwnd;
        public uint message;
        public nuint wParam;
        public nint lParam;
        public uint time;
        public Point pt;
        public uint lPrivate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public Point ptReserved;
        public Point ptMaxSize;
        public Point ptMaxPosition;
        public Point ptMinTrackSize;
        public Point ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackMouseEventData
    {
        public uint cbSize;
        public uint dwFlags;
        public nint hwndTrack;
        public uint dwHoverTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NcCalcSizeParams
    {
        public Rect rgrc0;
        public Rect rgrc1;
        public Rect rgrc2;
        public nint lppos;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct CreateStructW
    {
        public nint lpCreateParams;
        public nint hInstance;
        public nint hMenu;
        public nint hwndParent;
        public int cy;
        public int cx;
        public int y;
        public int x;
        public int style;
        public nint lpszName;
        public nint lpszClass;
        public uint dwExStyle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WndClassExW
    {
        public uint cbSize;
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public nint lpszMenuName;
        public nint lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct VkWin32SurfaceCreateInfoKhr
    {
        public uint sType;
        public void* pNext;
        public uint flags;
        public nint hinstance;
        public nint hwnd;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WndProcDelegate(nint hwnd, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustWindowRectEx(ref Rect lpRect, uint dwStyle, [MarshalAs(UnmanagedType.Bool)] bool bMenu, uint dwExStyle);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint CreateWindowExW(
        uint dwExStyle,
        nint lpClassName,
        [MarshalAs(UnmanagedType.LPWStr)] string lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        nint hWndParent,
        nint hMenu,
        nint hInstance,
        nint lpParam);

    [LibraryImport("user32.dll")]
    private static partial nint DefWindowProcW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint hWnd);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint hIcon);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint DispatchMessageW(ref Msg lpMsg);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetClientRect(nint hWnd, out Rect lpRect);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint GetSystemMenu(nint hWnd, [MarshalAs(UnmanagedType.Bool)] bool bRevert);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint hWnd, out Rect lpRect);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint hwnd, uint dwFlags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(nint hMonitor, ref MonitorInfo lpmi);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point lpPoint);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint GetModuleHandleW(nint lpModuleName);

    [LibraryImport("user32.dll")]
    private static partial short GetKeyState(int nVirtKey);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int nIndex);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetricsForDpi(int nIndex, uint dpi);

    [LibraryImport("user32.dll", EntryPoint = "ScreenToClient", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ScreenToClient(nint hWnd, ref Point lpPoint);

    [LibraryImport("user32.dll", EntryPoint = "ClientToScreen", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ClientToScreen(nint hWnd, ref Point lpPoint);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint GetWindowLongPtrW(nint hWnd, int nIndex);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint LoadCursorW(nint hInstance, nint lpCursorName);

    [LibraryImport("user32.dll", EntryPoint = "LoadImageW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint LoadImageW(nint hInst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

    [LibraryImport("user32.dll", EntryPoint = "LoadImageW", SetLastError = true)]
    private static partial nint LoadImageResourceW(nint hInst, nint lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint CreateIconFromResourceEx(nint presbits, uint dwResSize, [MarshalAs(UnmanagedType.Bool)] bool fIcon, uint dwVer, int cxDesired, int cyDesired, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint MsgWaitForMultipleObjectsEx(uint nCount, nint pHandles, uint dwMilliseconds, uint dwWakeMask, uint dwFlags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessageW(out Msg lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial void PostQuitMessage(int nExitCode);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial ushort RegisterClassExW(ref WndClassExW lpwcx);

    [LibraryImport("user32.dll")]
    private static partial nint SetCursor(nint hCursor);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetWindowLongPtrW(nint hWnd, int nIndex, nint dwNewLong);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowTextW(nint hWnd, [MarshalAs(UnmanagedType.LPWStr)] string lpString);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseCapture();

    [LibraryImport("user32.dll")]
    private static partial nint SetCapture(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint hWnd);

    [LibraryImport("user32.dll")]
    private static partial nint SendMessageW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint TrackPopupMenuEx(nint hMenu, uint uFlags, int x, int y, nint hWnd, nint lptpm);

    [LibraryImport("user32.dll", EntryPoint = "TrackMouseEvent", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TrackMouseEventNative(ref TrackMouseEventData lpEventTrack);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint hWnd, uint nCmdShow);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(ref Msg lpMsg);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial ushort UnregisterClassW(nint lpClassName, nint hInstance);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    private static partial nint SetActiveWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint hWnd);


    [LibraryImport("user32.dll")]
    private static partial nint BeginPaint(nint hWnd, out PaintStruct lpPaint);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EndPaint(nint hWnd, ref PaintStruct lpPaint);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmFlush();

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(nint hwnd, int dwAttribute, out Rect pvAttribute, int cbAttribute);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmExtendFrameIntoClientArea(nint hwnd, ref Margins pMarInset);

    [LibraryImport("dwmapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DwmDefWindowProc(nint hwnd, uint msg, nuint wParam, nint lParam, out nint plResult);

    private static readonly nint DpiAwarenessContextPerMonitorAwareV2 = -4;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessDpiAwarenessContext(nint value);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForSystem();

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnableWindow(nint hWnd, [MarshalAs(UnmanagedType.Bool)] bool bEnable);

    [StructLayout(LayoutKind.Sequential)]
    private struct PaintStruct
    {
        public nint hdc;
        public int fErase;
        public Rect rcPaint;
        public int fRestore;
        public int fIncUpdate;
        private unsafe fixed byte rgbReserved[32];
    }

    [LibraryImport("vulkan-1")]
    private static unsafe partial int vkCreateWin32SurfaceKHR(nuint instance, VkWin32SurfaceCreateInfoKhr* pCreateInfo, void* pAllocator, out ulong pSurface);
}
