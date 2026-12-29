using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private float WindowPadding = 8f;
    private float ItemSpacingX = 8f;
    private float ItemSpacingY = 4f;
    private float RowSpacing = 4f;
    private float ButtonPaddingX = 4f;
    private float ButtonPaddingY = 4f;
    private float CheckboxSpacing = 4f;
    private float InputWidth = 220f;
    private float SliderWidth = 220f;
    private float TreeIndent = 16f;
    private float ScrollbarSize = 14f;
    private float _pushedFontSize;
    private const int TabSpaces = 4;
    private static readonly string TabSpacesString = new(' ', TabSpaces);
    private const float WindowMinWidth = 240f;
    private const float WindowMinHeight = 140f;
    private const float ResizeGripSize = 12f;

    private readonly UiState _state;
    private UiFontAtlas _fontAtlas = null!;
    private UiTextSettings _textSettings;
    private float _lineHeight;
    private readonly UiTextureId _baseFontTexture;
    private UiTextureId _fontTexture;
    private readonly UiTextureId _whiteTexture;
    private UiTheme _theme;
    private UiDesignTokens _designTokens;
    private UiRect _clipRect;
    private float _viewportTopInset;
    private UiVector2 _mousePosition;
    private bool _leftMouseDown;
    private bool _rightMouseDown;
    private bool _leftMousePressed;
    private bool _leftMouseReleased;
    private bool _rightMousePressed;
    private bool _rightMouseReleased;
    private float _mouseWheel;
    private float _mouseWheelHorizontal;
    private IReadOnlyList<UiKeyEvent> _keyEvents = Array.Empty<UiKeyEvent>();
    private IReadOnlyList<UiCharEvent> _charEvents = Array.Empty<UiCharEvent>();
    private IUiClipboard? _clipboard;
    private UiVector2 _displaySize;
    private float _keyRepeatDelaySeconds;
    private float _keyRepeatRateSeconds;
    private IUiImeHandler? _imeHandler;
    private Action<UiTextureUpdate>? _queueTextureUpdate;
    private readonly Action? _requestFrame;
    internal Action? FrameRequestCallback => _requestFrame;
    internal bool UseR8ParagraphCoverage { get; init; }
    internal Func<UiTextureFeatures>? QueryTextureFeatures { get; init; }
    public UiTextureFeatures TextureFeatures => QueryTextureFeatures?.Invoke() ?? default;
    private Func<float, UiFontResource?>? _resolveFontResource;
    private string? _directTextPrimaryFontPath;
    private string? _directTextSecondaryFontPath;
    private IPlatformTextBackend? _platformTextBackend;
    private IPlatformTextToneBackend? _textToneBackend;
    private IWindowTitleBarPlatform? _windowTitleBar;

    /// <summary>Whether the native host window is configured for exclusion from operating-system capture.</summary>
    public bool IsWindowCaptureExcluded { get; internal set; }
    private UiImageTexture? _windowIcon;
    private float _directTextBaseFontSize;
    private bool _directTextEnabled;
    private bool _directTextFallbackEnabled;
    private float _contentScale = 1f;
    public float ContentScale => _contentScale;
    /// <summary>The text scale applied separately from the window content scale.</summary>
    public float TextScale => _textSettings.Scale;
    /// <summary>The host's current light or dark preference, even while an app overrides its theme.</summary>
    public UiSystemColorScheme? SystemColorScheme { get; internal set; }
    public UiSystemAppearance SystemAppearance { get; internal set; }
    public UiInputDevices InputDevices { get; internal set; }
    /// <summary>Physical framebuffer pixels per layout unit on the currently rendered surface.</summary>
    public UiVector2 DisplayFramebufferScale => _displayFramebufferScale;
    private readonly Dictionary<DirectTextCacheKey, DirectTextCacheEntry> _directTextCache = new();
    private readonly HashSet<DirectTextCacheKey> _directTextPaintedKeys = new();
    private bool _directTextCacheAllRetained;
    private ulong _directTextCacheRetentionRevision;
    private int _directTextPaintFrame;
    // Evict layout-only entries before resident textures, oldest first within each group.
    private readonly record struct DirectTextEviction(DirectTextCacheKey Key, (bool Resident, int Frame) Priority)
        : IComparable<DirectTextEviction>
    {
        public int CompareTo(DirectTextEviction other) => Priority.CompareTo(other.Priority);
    }
    private DirectTextCacheKey _lastDirectTextCacheKey;
    private DirectTextCacheEntry _lastDirectTextCacheEntry;
    private bool _lastDirectTextCacheValid;
    private nuint _nextOwnedTextureId = 2_100_000_000;
    private const int DirectTextCacheMaxEntries = 512;
    // A visible source line can contain several colored paragraph runs. Keep
    // neighboring lines resident for reverse scrolling under the same byte limit.
    private const int DirectTextCacheMaxEntriesWithParagraphs = 1536;
    // The byte budget counts RGBA payload of idle dedicated textures.
    private const long DirectTextCacheMaxIdleTextureBytes = 16 * 1024 * 1024;
    private const int DirectTextCacheMaxIdleFrames = 600;
    private const double DirectTextDocumentMaxIdleSeconds = 10;
    private bool _retainCodeLineNumbers;
    private const int ShortDirectTextCacheMaxIdleFrames = 24;
    private bool _useShortDirectTextCache;
    private const int DirectTextAtlasPageSize = 1024;
    private const int DirectTextAtlasPadding = 1;
    private const int CodeTextAtlasHeight = 512;
    private static readonly bool? DirectTextAtlasOverride = ReadDirectTextAtlasOverride();
    private readonly List<DirectTextAtlasPage> _directTextAtlasPages = [];

    private readonly UiDrawListBuilder _baseBuilder;
    private readonly UiPresentationLayers _presentationLayers = new();
    private UiDrawListBuilder _overlayBuilder => ActivePresentationLayers.Get(0);

    private readonly UiDrawListSharedData _drawListSharedData = new(null!, UiTextSettings.Default, 0f);
    private UiDrawListBuilder _builder;
    private readonly Stack<UiDrawListBuilder> _builderStack = new();
    private readonly Stack<UiRect> _clipStack = new();
    private bool _popupHitResolved;
    private bool _mouseOverPopup;
    private int _hoveredPopupTier;
    private UiStateStorage _stateStorage = new();
    private readonly Stack<UiFontState> _fontStack = new();
    private readonly Stack<float> _fontSizeStack = new();
    private readonly Stack<UiLayoutState> _layouts = new();
    private UiLayoutState _windowRootLayout;
    private readonly Stack<UiWindowState> _windowStateStack = new();
    private readonly Stack<float> _indentStack = new();
    private readonly Stack<UiListBoxState> _listBoxStack = new();
    private readonly Stack<UiChildState> _childStack = new();
    private readonly Stack<UiMenuState> _menuStack = new();
    private readonly Stack<UiPopupState> _popupStack = new();
    private readonly Stack<UiRect> _comboStack = new();
    private readonly Stack<UiWindowCanvasState> _windowCanvasStack = new();
    private readonly Stack<float> _itemWidthStack = new();
    private readonly Stack<UiItemFlags> _itemFlagStack = new();
    private List<UiRect> _openMenuPopupRects = [];
    private List<UiRect> _openMenuButtonRects = [];
    private List<UiRect> _prevMenuPopupRects = [];
    private List<UiRect> _prevMenuButtonRects = [];
    private int _popupTierDepth;
    private UiItemFlags _currentItemFlags;
    private readonly Stack<StyleColorEntry> _styleColorStack = new();
    private readonly Stack<StyleVarEntry> _styleVarStack = new();
    private readonly Stack<float> _textWrapStack = new();
    private readonly Stack<string> _idStack = new();
    private string _idPrefix = string.Empty;
    private readonly Stack<bool> _disabledStack = new();
    private readonly Stack<UiTheme> _themeStack = new();
    private readonly Stack<bool> _windowOverlayStack = new();
    private readonly Stack<(string? Primary, string? Secondary)> _directTextFontPathStack = new();
    private float _nextItemWidth;
    private string? _currentTabBarId;
    private string? _currentTabBarActiveKey;
    private readonly Stack<UiTabBarLayoutState> _tabBarLayouts = new();
    private bool _inMenuBar;
    private float _mainMenuBarHeight;
    private float _frameMainMenuBarHeight;
    private UiVector2 _mainMenuBarSavedCursor;
    private bool _tooltipActive;
    private float _tooltipPadding;
    private UiVector2 _tooltipOrigin;
    private float _tooltipMaxRight;
    private bool _columnsActive;
    private int _columnsCount;
    private int _columnsIndex;
    private float _columnsStartX;
    private float _columnsStartY;
    private float _columnsWidth;
    private float _columnsMaxY;
    private float[] _columnYs = [];
    private float[] _columnWidths = [];
    private bool _tableActive;
    private int _tableColumns;
    private int _tableColumn;
    private float _tableStartX;
    private float _tableRowY;
    private float _tableRowMaxY;
    private float _tableColumnWidth;
    private float _tableAvailableWidth;
    private readonly List<string> _tableColumnLabels = [];
    private int _tableSetupIndex;
    private int _tableRowIndex;
    private bool _tableRowStarted;
    private float[] _tableColumnWidths = [];
    private float[] _tableColumnAlign = [];
    private float _tableCellPaddingY;
    private float _tableCellContentOffsetY;
    private string? _tableId;
    private UiTableFlags _tableFlags;
    private float _tableStartY;
    private UiRect _tableRect;

    private readonly record struct UiFontState(UiFontAtlas FontAtlas, float LineHeight, UiTextureId FontTexture);
    private readonly record struct UiFontSizeState(float PreviousPushedSize, UiFontAtlas FontAtlas, float LineHeight, UiTextureId FontTexture);
    private bool _directTextRightToLeft;
    internal readonly record struct DirectTextCacheKey(string FontPath, string? SecondaryFontPath, string Text, float FontSize, long BackendGeneration)
    {
        internal bool ShortLived { get; init; }
        internal bool RightToLeft { get; init; }
        internal byte RasterTone { get; init; }
        internal ushort InkCoverage { get; init; }
        internal float LetterSpacing { get; init; }
        internal float? ShadowSigma { get; init; }
        internal int MaxIdleFrames => ShortLived ? ShortDirectTextCacheMaxIdleFrames : DirectTextCacheMaxIdleFrames;

        private object? ParagraphIdentity { get; init; }
        internal PlatformTextParagraphRun? ParagraphRun
        {
            get => ParagraphIdentity as PlatformTextParagraphRun;
            init => ParagraphIdentity = value;
        }
        internal WholeParagraphMaskKey? WholeParagraph
        {
            get => ParagraphIdentity as WholeParagraphMaskKey;
            init => ParagraphIdentity = value;
        }
        public bool Equals(DirectTextCacheKey other) => FontPath == other.FontPath && SecondaryFontPath == other.SecondaryFontPath
            && Text == other.Text && FontSize == other.FontSize && BackendGeneration == other.BackendGeneration
            && ShortLived == other.ShortLived && RightToLeft == other.RightToLeft && LetterSpacing == other.LetterSpacing
            && RasterTone == other.RasterTone && InkCoverage == other.InkCoverage && ShadowSigma == other.ShadowSigma
            && (ReferenceEquals(ParagraphIdentity, other.ParagraphIdentity)
                || ParagraphRun is { } run && other.ParagraphRun is { } otherRun && run.RasterEquals(otherRun)
                || WholeParagraph is { } paragraph && other.WholeParagraph is { } otherParagraph
                    && paragraph.RasterEquals(otherParagraph));
        public override int GetHashCode() => ParagraphRun is { } run
            // The immutable raster hash already includes the font path and size.
            ? HashCode.Combine(run.RasterHash, BackendGeneration, ShortLived, ShadowSigma, RasterTone)
            // An app uses few font files, so hashing their long paths would add cost without spreading the keys.
            : HashCode.Combine(Text, FontSize, BackendGeneration,
                WholeParagraph?.RasterHash ?? 0, ShortLived, HashCode.Combine(RightToLeft, LetterSpacing, ShadowSigma, RasterTone, InkCoverage));
    }
    private long _directTextBackendGeneration;
    private ulong _directTextBackendRevision;
    private readonly record struct DirectTextCacheEntry(
        UiTextureId? TextureId,
        int Width,
        int Height,
        float Advance,
        float Baseline,
        float FontAscent,
        int LastUsedFrame,
        ReadOnlyMemory<byte> PendingPixels,
        int AtlasPageIndex = -1,
        float U0 = 0f,
        float V0 = 0f,
        float U1 = 1f,
        float V1 = 1f,
        System.Buffers.IMemoryOwner<byte>? PixelOwner = null,
        bool HasRasterPixels = true,
        float OriginX = 0,
        UiVector2 ParagraphOrigin = default,
        PlatformShapedGlyphRun? ShapedGlyphs = null,
        UiTextureFormat TextureFormat = UiTextureFormat.Rgba8Unorm,
        double KeepAliveUntilSeconds = 0,
        UiTextBaselines LineBaselines = default,
        UiSvgRaster? CaptionMask = null,
        (int Top, int Bottom) InkTrim = default);
    private readonly record struct UiWindowCanvasState(UiDrawListBuilder DrawList, UiVector2 Origin, UiRect Rect, bool HasClipRect);
    private readonly record struct StyleColorEntry(UiStyleColor Color, UiColor Previous);
    private readonly record struct StyleVarEntry(UiStyleVar Var, float PrevX, float PrevY, bool IsVector);
    private sealed class DirectTextAtlasPage(UiTextureId textureId, int width, int height)
    {
        public UiTextureId TextureId { get; } = textureId;
        public int Width { get; } = width;
        public int Height { get; } = height;
        private byte[]? _pixels;
        public byte[] Pixels => _pixels ??= new byte[Width * Height * 4];
        public int CursorX;
        public int CursorY;
        public int RowHeight;
        public int LiveEntryCount;
        public bool TextureCreated;

        public void Reset()
        {
            if (_pixels is not null) Array.Clear(_pixels);
            CursorX = 0;
            CursorY = 0;
            RowHeight = 0;
        }
    }

    private static bool? ReadDirectTextAtlasOverride()
    {
        var raw = Environment.GetEnvironmentVariable("DUXEL_DIRECT_TEXT_PAGE");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = raw.Trim();
        return string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "on", StringComparison.OrdinalIgnoreCase);
    }
    private readonly record struct UiWindowState(
        UiRect WindowRect,
        bool HasWindowRect,
        string? CurrentWindowId,
        UiVector2 WindowContentStart,
        UiVector2 WindowContentMax,
        bool WindowAppearing,
        bool WindowCollapsed,
        float WindowScrollX,
        float WindowScrollY,
        bool ColumnsActive,
        int ColumnsCount,
        int ColumnsIndex,
        float ColumnsStartX,
        float ColumnsStartY,
        float ColumnsWidth,
        float ColumnsMaxY,
        float[] ColumnYs,
        float[] ColumnWidths,
        bool TableActive,
        int TableColumns,
        int TableColumn,
        float TableStartX,
        float TableRowY,
        float TableRowMaxY,
        float TableColumnWidth,
        string[] TableColumnLabels,
        int TableSetupIndex,
        int TableRowIndex,
        float[] TableColumnWidths,
        float[] TableColumnAlign,
        string? TableId,
        UiTableFlags TableFlags,
        float TableStartY,
        UiRect TableRect,
        bool InMenuBar
    )
    {
        public bool AutoHeight
        {
            get; init;
        }
    }

    private UiVector2 _lastItemPos;
    private UiVector2 _lastItemSize;
    private UiItemVerticalAlign _nextItemVerticalAlign;
    private bool _hasNextItemVerticalAlign;
    private string? _lastItemId;
    private bool _lastItemEdited;
    private bool _lastItemToggledOpen;
    private bool _lastItemToggledSelection;
    private long _lastItemSelectionUserData;
    private bool _hasLastItemSelectionUserData;
    private readonly Stack<UiFontSizeState> _fontSizeStateStack = new();
    private UiItemFlags _lastItemFlags;
    private UiRect _windowRect;
    private bool _hasWindowRect;
    private string? _currentWindowId;
    private UiVector2 _windowContentStart;
    private UiVector2 _windowContentMax;
    private float _windowContentPadding;
    private bool _windowAppearing;
    private bool _windowCollapsed;
    private float _windowScrollX;
    private float _windowScrollY;
    private UiVector2 _nextWindowPos;
    private bool _hasNextWindowPos;
    private UiVector2 _nextWindowSize;
    private bool _hasNextWindowSize;
    private UiVector2 _nextWindowContentSize;
    private bool _hasNextWindowContentSize;
    private UiVector2 _nextWindowMinSize;
    private UiVector2 _nextWindowMaxSize;
    private bool _hasNextWindowSizeConstraints;
    private bool _nextWindowOpen = true;
    private bool _hasNextWindowOpen;
    private bool _nextWindowCollapsed;
    private bool _hasNextWindowCollapsed;
    private bool _hasNextWindowFocus;
    private bool _nextWindowTopMost;
    private bool _hasNextWindowTopMost;
    private float _nextWindowScrollX;
    private float _nextWindowScrollY;
    private bool _hasNextWindowScrollX;
    private bool _hasNextWindowScrollY;
    private float _nextWindowBgAlpha;
    private bool _hasNextWindowBgAlpha;
    private UiKey _nextItemShortcutKey;
    private KeyModifiers _nextItemShortcutModifiers;
    private bool _nextItemShortcutRepeat;
    private bool _hasNextItemShortcut;
    private bool _hasNextItemAllowOverlap;
    private long _nextItemSelectionUserData;
    private bool _hasNextItemSelectionUserData;
    private bool _hasNextItemOpen;
    private bool _nextItemOpen;
    private string? _nextItemStorageId;

    private bool _multiSelectActive;
    private UiMultiSelectFlags _multiSelectFlags;
    private int _multiSelectSelectionSize;
    private int _multiSelectItemsCount;

    private bool _dragDropActive;
    private bool _dragDropWithinSource;
    private bool _dragDropWithinTarget;
    private UiDragDropFlags _dragDropSourceFlags;
    private UiDragDropFlags _dragDropAcceptFlags;
    private string? _dragDropSourceId;
    private string? _dragDropTargetId;
    private int _dragDropMouseButton = (int)UiMouseButton.Left;
    private int _dragDropSourceFrame;
    private int _dragDropAcceptFrame;
    private UiRect _dragDropTargetRect;
    private UiRect _dragDropTargetClipRect;
    private UiVector2 _dragDropSourceItemPos;
    private UiVector2 _dragDropSourceItemSize;
    private string? _dragDropSourceItemId;
    private UiItemFlags _dragDropSourceItemFlags;
    private bool _dragDropPayloadSet;
    private readonly UiDragDropPayload _dragDropPayload = new();
    private byte[]? _dragDropPayloadBuffer;

    private string? _lineInfoCacheValue;
    private string[]? _lineInfoCacheLines;
    private int[]? _lineInfoCacheStarts;

    public UiImmediateContext(
        UiState state,
        UiFontAtlas fontAtlas,
        UiTextSettings textSettings,
        float lineHeight,
        UiTextureId fontTexture,
        UiTextureId whiteTexture,
        UiTheme theme,
        UiStyle style,
        UiDesignTokens designTokens,
        UiRect clipRect,
        UiVector2 mousePosition,
        bool leftMouseDown,
        bool rightMouseDown,
        bool leftMousePressed,
        bool leftMouseReleased,
        bool rightMousePressed,
        bool rightMouseReleased,
        float mouseWheel,
        float mouseWheelHorizontal,
        IReadOnlyList<UiKeyEvent> keyEvents,
        IReadOnlyList<UiCharEvent> charEvents,
        IUiClipboard? clipboard,
        UiVector2 displaySize,
        UiKeyRepeatSettings keyRepeatSettings,
        IUiImeHandler? imeHandler,
        int reserveVertices,
        int reserveIndices,
        int reserveCommands,
        Action? requestFrame = null,
        Action<UiTextureUpdate>? queueTextureUpdate = null,
        Func<float, UiFontResource?>? resolveFontResource = null,
        string? directTextPrimaryFontPath = null,
        string? directTextSecondaryFontPath = null,
        bool directTextEnabled = false,
        bool directTextFallbackEnabled = false,
        IPlatformTextBackend? platformTextBackend = null
    )
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(fontAtlas);
        ArgumentNullException.ThrowIfNull(style);

        _state = state;
        _requestFrame = requestFrame;
        _baseFontTexture = fontTexture;
        _fontTexture = fontTexture;
        _whiteTexture = whiteTexture;
        _resolveFontResource = resolveFontResource;
        _directTextPrimaryFontPath = directTextPrimaryFontPath;

        _baseBuilder = new UiDrawListBuilder(clipRect);
        _presentationLayers.Reset(clipRect, _whiteTexture, GetDrawListSharedData(), LayerCache.Lifetime);
        _baseBuilder._SetDrawListSharedData(GetDrawListSharedData());
        _builder = _baseBuilder;

        ReinitializeFrame(
            state,
            fontAtlas,
            textSettings,
            lineHeight,
            theme,
            style,
            designTokens,
            clipRect,
            mousePosition,
            leftMouseDown,
            rightMouseDown,
            leftMousePressed,
            leftMouseReleased,
            rightMousePressed,
            rightMouseReleased,
            mouseWheel,
            mouseWheelHorizontal,
            keyEvents,
            charEvents,
            clipboard,
            displaySize,
            keyRepeatSettings,
            imeHandler,
            reserveVertices,
            reserveIndices,
            reserveCommands,
            queueTextureUpdate,
            resolveFontResource,
            directTextPrimaryFontPath,
            directTextSecondaryFontPath,
            directTextEnabled,
            directTextFallbackEnabled,
            platformTextBackend);
    }

    public void ReinitializeFrame(
        UiState state,
        UiFontAtlas fontAtlas,
        UiTextSettings textSettings,
        float lineHeight,
        UiTheme theme,
        UiStyle style,
        UiDesignTokens designTokens,
        UiRect clipRect,
        UiVector2 mousePosition,
        bool leftMouseDown,
        bool rightMouseDown,
        bool leftMousePressed,
        bool leftMouseReleased,
        bool rightMousePressed,
        bool rightMouseReleased,
        float mouseWheel,
        float mouseWheelHorizontal,
        IReadOnlyList<UiKeyEvent> keyEvents,
        IReadOnlyList<UiCharEvent> charEvents,
        IUiClipboard? clipboard,
        UiVector2 displaySize,
        UiKeyRepeatSettings keyRepeatSettings,
        IUiImeHandler? imeHandler,
        int reserveVertices,
        int reserveIndices,
        int reserveCommands,
        Action<UiTextureUpdate>? queueTextureUpdate = null,
        Func<float, UiFontResource?>? resolveFontResource = null,
        string? directTextPrimaryFontPath = null,
        string? directTextSecondaryFontPath = null,
        bool directTextEnabled = false,
        bool directTextFallbackEnabled = false,
        IPlatformTextBackend? platformTextBackend = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(fontAtlas);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(keyEvents);
        ArgumentNullException.ThrowIfNull(charEvents);

        if (!ReferenceEquals(_state, state))
        {
            throw new InvalidOperationException("UiImmediateContext cannot be reused across different UiState instances.");
        }

        var atlasChanged = !ReferenceEquals(_fontAtlas, fontAtlas);
        var textScaleChanged = _textSettings.Scale != textSettings.Scale
            || _textSettings.LineHeightScale != textSettings.LineHeightScale;
        if (atlasChanged || textScaleChanged)
        {
            InvalidateLayoutMeasurementResources();
            if (textScaleChanged)
                MarkAllLayersDirty();
            else
                MarkFontAtlasLayersDirty();
        }
        _fontAtlas = fontAtlas;
        _textSettings = textSettings;
        _lineHeight = lineHeight;
        if (_layerCacheStore is not null && (_theme.FluentColorScheme != theme.FluentColorScheme
            || _theme.ForcedColors != theme.ForcedColors))
            MarkAllLayersDirty();
        _theme = theme;
        _designTokens = designTokens;
        _viewportTopInset = 0f;
        WindowPadding = style.WindowPadding.X;
        ItemSpacingX = style.ItemSpacing.X;
        ItemSpacingY = style.ItemSpacing.Y;
        ButtonPaddingX = style.ButtonPadding.X;
        ButtonPaddingY = style.ButtonPadding.Y;
        RowSpacing = style.RowSpacing;
        CheckboxSpacing = style.CheckboxSpacing;
        InputWidth = style.InputWidth;
        SliderWidth = style.SliderWidth;
        TreeIndent = style.TreeIndent;
        ScrollbarSize = style.ScrollbarSize;
        _clipRect = clipRect;
        _mousePosition = mousePosition;
        ScreenDragPointer = mousePosition;
        _leftMouseDown = leftMouseDown;
        _rightMouseDown = rightMouseDown;
        _leftMousePressed = leftMousePressed;
        _leftMouseReleased = leftMouseReleased;
        _state.UpdateTextDragPointer(leftMouseDown, leftMousePressed, leftMouseReleased);
        _rightMousePressed = rightMousePressed;
        _rightMouseReleased = rightMouseReleased;

        _mouseWheel = mouseWheel;
        _verticalWheelRouted = false;
        _mouseWheelHorizontal = mouseWheelHorizontal;

        _keyEvents = keyEvents;
        _charEvents = charEvents;
        _clipboard = clipboard;
        _displaySize = displaySize;
        _keyRepeatDelaySeconds = (float)keyRepeatSettings.InitialDelaySeconds;
        _keyRepeatRateSeconds = (float)keyRepeatSettings.RepeatIntervalSeconds;
        _imeHandler = imeHandler;
        _queueTextureUpdate = queueTextureUpdate;
        _resolveFontResource = resolveFontResource;
        _directTextPrimaryFontPath = directTextPrimaryFontPath;
        _directTextSecondaryFontPath = directTextSecondaryFontPath;
        _directTextEnabled = directTextEnabled;
        _directTextFallbackEnabled = directTextFallbackEnabled;
        var textRevision = (platformTextBackend as IPlatformTextLayoutBackend)?.TextLayoutVersion ?? 0;
        if (!ReferenceEquals(_platformTextBackend, platformTextBackend) || _directTextBackendRevision != textRevision)
        {
            _directTextBackendGeneration++;
            _lastDirectTextCacheValid = false;
            if (_layerCacheStore is not null)
                MarkAllLayersDirty();
        }
        _platformTextBackend = platformTextBackend;
        _textToneBackend = platformTextBackend as IPlatformTextToneBackend;
        _directTextBackendRevision = textRevision;
        _fontTexture = _baseFontTexture;
        TrimDirectTextCache();
        _directTextPaintedKeys.Clear();
        _directTextPaintFrame = _state.FrameCount;

        var sharedData = GetDrawListSharedData();
        FlushPendingPaintGroupDestroys();
        _baseBuilder._SetDrawListSharedData(sharedData);


        ResetTransientState(clipRect, reserveVertices, reserveIndices, reserveCommands);
        UpdateMouseClickState();
    }

    private void ResetTransientState(UiRect clipRect, int reserveVertices, int reserveIndices, int reserveCommands)
    {
        ReleasePendingFrameSceneLeases();
        _baseBuilder._SetClipRect(clipRect);

        _baseBuilder._ResetForNewFrame();

        _baseBuilder.PushTexture(_whiteTexture);

        _presentationLayers.Reset(clipRect, _whiteTexture, GetDrawListSharedData(), LayerCache.Lifetime);
        if (reserveVertices > 0 || reserveIndices > 0 || reserveCommands > 0)
        {
            _baseBuilder.Reserve(reserveVertices, reserveIndices, reserveCommands);
        }

        _builder = _baseBuilder;
        _builderStack.Clear();
        _widgetPopupScopes?.Clear();
        _widgetScreenTransformDepth = 0;
        _screenPortalLayerDepth = 0;
        _nextPopupPosition = null;
        _popupHitResolved = false;
        PruneResolvedIdentifiers();
        _clipStack.Clear();
        _clipStack.Push(clipRect);

        _stateStorage.Clear();
        _fontStack.Clear();
        _fontSizeStateStack.Clear();
        _fontSizeStack.Clear();
        _pushedFontSize = 0f;
        _layouts.Clear();
        _itemGroups.Clear();
        _windowStateStack.Clear();
        _indentStack.Clear();
        _listBoxStack.Clear();
        _childStack.Clear();
        _menuStack.Clear();
        _popupStack.Clear();
        _comboStack.Clear();
        _itemWidthStack.Clear();
        _itemFlagStack.Clear();
        (_prevMenuPopupRects, _openMenuPopupRects) = (_openMenuPopupRects, _prevMenuPopupRects);
        _openMenuPopupRects.Clear();
        (_prevMenuButtonRects, _openMenuButtonRects) = (_openMenuButtonRects, _prevMenuButtonRects);
        _openMenuButtonRects.Clear();
        _styleColorStack.Clear();
        _styleVarStack.Clear();
        _textWrapStack.Clear();
        _idStack.Clear();
        _disabledStack.Clear();
        _themeStack.Clear();
        _windowOverlayStack.Clear();
        _directTextFontPathStack.Clear();

        _popupTierDepth = 0;
        _currentItemFlags = UiItemFlags.None;
        _idPrefix = string.Empty;
        _nextItemWidth = 0f;
        _currentTabBarId = null;
        _currentTabBarActiveKey = null;
        _tabBarLayouts.Clear();
        _inMenuBar = false;
        _mainMenuBarHeight = _frameMainMenuBarHeight;
        _frameMainMenuBarHeight = 0f;
        _mainMenuBarSavedCursor = default;
        _tooltipActive = false;
        _tooltipPadding = 0f;
        _tooltipOrigin = default;
        _tooltipMaxRight = 0f;

        _columnsActive = false;
        _columnsCount = 0;
        _columnsIndex = 0;
        _columnsStartX = 0f;
        _columnsStartY = 0f;
        _columnsWidth = 0f;
        _columnsMaxY = 0f;

        _tableActive = false;
        _tableColumns = 0;
        _tableColumn = 0;
        _tableStartX = 0f;
        _tableRowY = 0f;
        _tableRowMaxY = 0f;
        _tableColumnWidth = 0f;
        _tableAvailableWidth = 0f;
        _tableColumnLabels.Clear();
        _tableSetupIndex = 0;
        _tableRowIndex = 0;
        _tableRowStarted = false;
        _tableCellPaddingY = 0f;
        _tableCellContentOffsetY = 0f;
        _tableId = null;
        _tableFlags = UiTableFlags.None;
        _tableStartY = 0f;
        _tableRect = default;

        _lastItemPos = default;
        _lastItemSize = default;
        _nextItemVerticalAlign = UiItemVerticalAlign.Top;
        _hasNextItemVerticalAlign = false;
        _lastItemId = null;
        _lastItemEdited = false;
        _lastItemToggledOpen = false;
        _lastItemToggledSelection = false;
        _lastItemSelectionUserData = 0;
        _hasLastItemSelectionUserData = false;
        _lastItemFlags = UiItemFlags.None;

        _windowRect = default;
        _hasWindowRect = false;
        _currentWindowId = null;
        _windowContentStart = default;
        _windowContentMax = default;
        _windowAppearing = false;
        _windowCollapsed = false;
        _windowScrollX = 0f;
        _windowScrollY = 0f;
        _nextWindowPos = default;
        _hasNextWindowPos = false;
        _nextWindowSize = default;
        _hasNextWindowSize = false;
        _nextWindowContentSize = default;
        _hasNextWindowContentSize = false;
        _nextWindowMinSize = default;
        _nextWindowMaxSize = default;
        _hasNextWindowSizeConstraints = false;
        _nextWindowOpen = true;
        _hasNextWindowOpen = false;
        _nextWindowCollapsed = false;
        _hasNextWindowCollapsed = false;
        _hasNextWindowFocus = false;
        _nextWindowTopMost = false;
        _hasNextWindowTopMost = false;
        _nextWindowScrollX = 0f;
        _nextWindowScrollY = 0f;
        _hasNextWindowScrollX = false;
        _hasNextWindowScrollY = false;
        _nextWindowBgAlpha = 0f;
        _hasNextWindowBgAlpha = false;

        _nextItemShortcutKey = UiKey.None;
        _nextItemShortcutModifiers = KeyModifiers.None;
        _nextItemShortcutRepeat = false;
        _hasNextItemShortcut = false;
        _hasNextItemAllowOverlap = false;
        _nextItemSelectionUserData = 0;
        _hasNextItemSelectionUserData = false;
        _hasNextItemOpen = false;
        _nextItemOpen = false;
        _nextItemStorageId = null;

        _multiSelectActive = false;
        _multiSelectFlags = UiMultiSelectFlags.None;
        _multiSelectSelectionSize = 0;
        _multiSelectItemsCount = 0;

        _dragDropActive = false;
        _dragDropWithinSource = false;
        _dragDropWithinTarget = false;
        _dragDropSourceFlags = UiDragDropFlags.None;
        _dragDropAcceptFlags = UiDragDropFlags.None;
        _dragDropSourceId = null;
        _dragDropTargetId = null;
        _dragDropMouseButton = (int)UiMouseButton.Left;
        _dragDropSourceFrame = 0;
        _dragDropAcceptFrame = 0;
        _dragDropTargetRect = default;
        _dragDropTargetClipRect = default;
        _dragDropSourceItemPos = default;
        _dragDropSourceItemSize = default;
        _dragDropSourceItemId = null;
        _dragDropSourceItemFlags = UiItemFlags.None;
        _dragDropPayloadSet = false;
        _dragDropPayload.DataType = string.Empty;
        _dragDropPayload.Data = ReadOnlyMemory<byte>.Empty;
        _dragDropPayload.Preview = false;
        _dragDropPayload.Delivery = false;
        _dragDropPayload.SourceId = null;
        _dragDropPayload.DataFrameCount = -1;

        var start = new UiVector2(clipRect.X + WindowPadding, clipRect.Y + WindowPadding);
        var rootLayout = new UiLayoutState(start, false, 0f, start.X);
        _layouts.Push(rootLayout);
        _windowRootLayout = rootLayout;
    }

    public void QueueTextureUpdate(UiTextureUpdate update)
    {
        TextureContentRevision++;
        RecordTextureContentChange(TextureContentVersions, update, TextureContentRevision);
        _queueTextureUpdate?.Invoke(update);
    }

    public void SetDirectTextBaseFontSize(float size)
    {
        _directTextBaseFontSize = size;
    }

    public void SetDirectTextEnabled(bool enabled)
    {
        _directTextEnabled = enabled;
    }

    public bool GetDirectTextEnabled() => _directTextEnabled;

    public void SetDirectTextFallbackEnabled(bool enabled)
    {
        _directTextFallbackEnabled = enabled;
    }

    public bool GetDirectTextFallbackEnabled() => _directTextFallbackEnabled;

    public void SetContentScale(float scale)
    {
        if (!float.IsFinite(scale) || scale <= 0f)
            throw new ArgumentOutOfRangeException(nameof(scale));
        _contentScale = scale;
    }

    public void PushDirectTextFontPaths(string? primaryFontPath, string? secondaryFontPath = null)
    {
        _directTextFontPathStack.Push((_directTextPrimaryFontPath, _directTextSecondaryFontPath));
        _directTextPrimaryFontPath = string.IsNullOrWhiteSpace(primaryFontPath) ? _directTextPrimaryFontPath : primaryFontPath;
        _directTextSecondaryFontPath = string.IsNullOrWhiteSpace(secondaryFontPath) ? _directTextSecondaryFontPath : secondaryFontPath;
    }

    public void PopDirectTextFontPaths()
    {
        if (_directTextFontPathStack.Count is 0)
        {
            return;
        }

        var previous = _directTextFontPathStack.Pop();
        _directTextPrimaryFontPath = previous.Primary;
        _directTextSecondaryFontPath = previous.Secondary;
    }

    // A full scan finds the first frame and time at which an entry can become stale, and the dedicated texture bytes.
    // Using an entry only delays its deadline. StoreDirectTextEntry adds new entries, and removals leave the values too cautious.
    private bool _directTextTrimScanned;
    private int _directTextTrimFrame;
    private double _directTextTrimTime;
    private long _directTextTrimTextureBytes;

    private void NoteDirectTextDeadline(in DirectTextCacheKey key, in DirectTextCacheEntry entry)
    {
        if (entry.KeepAliveUntilSeconds > 0)
            _directTextTrimTime = Math.Min(_directTextTrimTime, entry.KeepAliveUntilSeconds);
        else
            _directTextTrimFrame = Math.Min(_directTextTrimFrame, entry.LastUsedFrame + key.MaxIdleFrames);
    }

    private void TrimDirectTextCache()
    {
        var count = _directTextCache.Count;
        if (count == 0)
        {
            return;
        }

        var revision = _layerCacheStore?.TextRetentionRevision ?? 0;
        if (_directTextCacheAllRetained && _directTextCacheRetentionRevision == revision)
            return;

        var retained = _layerCacheStore?.RetainedTextKeys;
        if (retained?.Count == 0)
            retained = null;
        var currentFrame = _state.FrameCount;
        var currentTime = _state.TimeSeconds;
        var entryLimit = DirectTextCacheMaxEntriesWithParagraphs;
        SelectValidationDirectTextCacheLimit(ref entryLimit);
        // Nothing can be stale or over a budget yet, so a scan would remove nothing.
        if (_directTextTrimScanned && _directTextCacheRetentionRevision == revision
            && count <= Math.Min(entryLimit, DirectTextCacheMaxEntries)
            && _directTextTrimTextureBytes <= DirectTextCacheMaxIdleTextureBytes
            && currentFrame <= _directTextTrimFrame && currentTime <= _directTextTrimTime)
            return;
        _directTextTrimScanned = true;
        _directTextTrimFrame = int.MaxValue;
        _directTextTrimTime = double.PositiveInfinity;
        _directTextTrimTextureBytes = 0;
        var eligibleCount = 0;
        var layerUnretainedCount = 0;
        var staleCount = 0;
        var nonParagraphCount = count;
        var activeLayoutCount = 0;
        long idleTextureBytes = 0;
        var oldest = default(DirectTextEviction);
        var second = default(DirectTextEviction);
        foreach (var (key, entry) in _directTextCache)
        {
            _directTextTrimTextureBytes += GetDedicatedTextTexturePayloadBytes(entry);
            if (key.ParagraphRun is not null)
                nonParagraphCount--;
            if (retained?.ContainsKey(key) ?? false)
                continue;
            layerUnretainedCount++;
            // A stale entry that is still in use keeps its past deadline, so the next frame scans again.
            NoteDirectTextDeadline(key, entry);
            if (IsActiveLayout(key, entry))
            {
                activeLayoutCount++;
                continue;
            }
            if (IsPainted(key, entry))
                continue;
            eligibleCount++;
            idleTextureBytes += GetDedicatedTextTexturePayloadBytes(entry);
            if (IsStale(key, entry))
            {
                staleCount++;
                continue;
            }

            // A changing counter usually replaces one or two entries. Find that
            // prefix of the eviction order while accounting for the working set.
            if (count > DirectTextCacheMaxEntries)
            {
                int candidates = eligibleCount - staleCount;
                var priority = (entry.TextureId.HasValue, entry.LastUsedFrame);
                if (candidates == 1 || priority.CompareTo(oldest.Priority) < 0)
                {
                    second = oldest;
                    oldest = new(key, priority);
                }
                else if (candidates == 2 || priority.CompareTo(second.Priority) < 0)
                    second = new(key, priority);
            }
        }
        // Counts alone cannot prove this: retained layout keys may live outside this cache.
        _directTextCacheAllRetained = layerUnretainedCount == 0;
        _directTextCacheRetentionRevision = revision;
        if (_directTextCacheAllRetained)
            return;

        if (staleCount > 0)
        {
            var staleBuffer = ArrayPool<DirectTextCacheKey>.Shared.Rent(staleCount);
            try
            {
                var staleIndex = 0;

                foreach (var (key, entry) in _directTextCache)
                {
                    if (IsStale(key, entry)
                        && !(retained?.ContainsKey(key) ?? false)
                        && !IsActive(key, entry))
                    {
                        staleBuffer[staleIndex++] = key;
                    }
                }

                for (var i = 0; i < staleCount; i++)
                {
                    var key = staleBuffer[i];
                    idleTextureBytes -= GetDedicatedTextTexturePayloadBytes(_directTextCache[key]);
                    if (key.ParagraphRun is null)
                        nonParagraphCount--;
                    RemoveDirectTextCacheEntry(key);
                }
            }
            finally { ArrayPool<DirectTextCacheKey>.Shared.Return(staleBuffer, clearArray: true); }
        }

        // A fast render loop should not evict recently viewed source lines in less than a second.
        bool IsStale(in DirectTextCacheKey key, in DirectTextCacheEntry entry) => entry.KeepAliveUntilSeconds > 0
            ? currentTime > entry.KeepAliveUntilSeconds
            : currentFrame - entry.LastUsedFrame > key.MaxIdleFrames;

        var overflow = _directTextCache.Count - activeLayoutCount - entryLimit;
        var nonParagraphOverflow = nonParagraphCount - activeLayoutCount - DirectTextCacheMaxEntries;
        var textureOverflow = idleTextureBytes - DirectTextCacheMaxIdleTextureBytes;
        var remainingEligible = eligibleCount - staleCount;
        if (!OverBudget() || remainingEligible == 0)
            return;

        if (count > DirectTextCacheMaxEntries)
        {
            EvictIfNeeded(oldest.Key);
            if (!OverBudget() || remainingEligible == 1)
                return;
            EvictIfNeeded(second.Key);
            if (!OverBudget() || remainingEligible == 2)
                return;
        }

        // Bulk pressure can involve separate paragraph, entry and byte limits.
        var pool = ArrayPool<DirectTextEviction>.Shared;
        var lruBuffer = pool.Rent(remainingEligible);
        try
        {
            var lruCount = 0;

            foreach (var (key, entry) in _directTextCache)
            {
                if (retained?.ContainsKey(key) ?? false)
                    continue;
                if (IsActive(key, entry))
                    continue;
                lruBuffer[lruCount++] = new(key, (entry.TextureId.HasValue, entry.LastUsedFrame));
            }

            Array.Sort(lruBuffer, 0, lruCount);
            for (var i = 0; i < lruCount && OverBudget(); i++)
                EvictIfNeeded(lruBuffer[i].Key);
        }
        finally { pool.Return(lruBuffer, clearArray: true); }

        bool OverBudget() => overflow > 0 || nonParagraphOverflow > 0 || textureOverflow > 0;
        void EvictIfNeeded(in DirectTextCacheKey key)
        {
            var nonParagraph = key.ParagraphRun is null;
            var textureBytes = GetDedicatedTextTexturePayloadBytes(_directTextCache[key]);
            if (overflow <= 0 && (nonParagraphOverflow <= 0 || !nonParagraph) && (textureOverflow <= 0 || textureBytes == 0))
                return;

            RemoveDirectTextCacheEntry(key);
            overflow--;
            if (nonParagraph)
                nonParagraphOverflow--;
            textureOverflow -= textureBytes;
        }

        // Drawing always touches its entry. Only entries used during the last
        // paint can be in the set, even if the host skipped intermediate frames.
        bool IsPainted(in DirectTextCacheKey key, in DirectTextCacheEntry entry)
            => entry.LastUsedFrame == _directTextPaintFrame && _directTextPaintedKeys.Contains(key);

        // Repeated measurement can cover an entire document while painting only its viewport.
        // Keep last frame's layout-only results to avoid shaping the same hidden text every frame.
        bool IsActiveLayout(in DirectTextCacheKey key, in DirectTextCacheEntry entry)
            => key.ParagraphRun is null && !key.ShortLived && !entry.HasRasterPixels && entry.LastUsedFrame >= currentFrame - 1;
        bool IsActive(in DirectTextCacheKey key, in DirectTextCacheEntry entry)
            => IsPainted(key, entry) || IsActiveLayout(key, entry);
    }

    // Atlas entries share their page; removing a single entry does not reclaim a dedicated image.
    private static long GetDedicatedTextTexturePayloadBytes(in DirectTextCacheEntry entry)
        => entry.TextureId.HasValue && entry.AtlasPageIndex < 0 ? (long)entry.Width * entry.Height * 4 : 0;

    private void RemoveDirectTextCacheEntry(DirectTextCacheKey key)
    {
        if (!_directTextCache.Remove(key, out var entry))
        {
            return;
        }

        _directTextCacheAllRetained = false;

        entry.PixelOwner?.Dispose();
        ObserveValidationParagraphEviction(in key, in entry);

        if (_lastDirectTextCacheValid && _lastDirectTextCacheKey.Equals(key))
        {
            _lastDirectTextCacheValid = false;
        }

        if (entry.TextureId is not { } texId)
        {
            return;
        }

        if (entry.AtlasPageIndex >= 0 && entry.AtlasPageIndex < _directTextAtlasPages.Count)
        {
            var page = _directTextAtlasPages[entry.AtlasPageIndex];
            if (page.LiveEntryCount > 0)
            {
                page.LiveEntryCount--;
                if (page.LiveEntryCount == 0)
                {
                    if (DirectTextAtlasOverride is null)
                    {
                        QueueTextureUpdate(new(UiTextureUpdateKind.Destroy, page.TextureId, entry.TextureFormat,
                            page.Width, page.Height, ReadOnlyMemory<byte>.Empty));
                        // A later upload starts a new image lifetime, even in the same frame.
                        _directTextAtlasPages[entry.AtlasPageIndex] = new(AllocateOwnedTextureId(), page.Width, page.Height);
                    }
                    else
                        page.Reset();
                }
            }

            return;
        }

        if (ReleaseSharedParagraphTexture(texId))
            return;

        QueueTextureUpdate(new UiTextureUpdate(
            UiTextureUpdateKind.Destroy,
            texId,
            entry.TextureFormat,
            entry.Width,
            entry.Height,
            ReadOnlyMemory<byte>.Empty));
    }

    partial void ObserveValidationParagraphEviction(in DirectTextCacheKey key, in DirectTextCacheEntry entry);
    partial void SelectValidationDirectTextCacheLimit(ref int entryLimit);

    private bool TryAllocateDirectTextAtlasRegion(DirectTextAtlasPage page, int width, int height, out int x, out int y)
    {
        x = 0;
        y = 0;
        if (width <= 0 || height <= 0 || width > page.Width || height > page.Height)
        {
            return false;
        }

        var newRow = page.CursorX + width > page.Width;
        x = newRow ? 0 : page.CursorX;
        y = newRow ? page.CursorY + page.RowHeight + DirectTextAtlasPadding : page.CursorY;
        if (y + height > page.Height)
            return false;

        page.CursorX = x + width + DirectTextAtlasPadding;
        page.CursorY = y;
        page.RowHeight = newRow ? height : Math.Max(page.RowHeight, height);
        return true;
    }

    private DirectTextAtlasPage CreateDirectTextAtlasPage(int width, int height)
    {
        var page = new DirectTextAtlasPage(AllocateOwnedTextureId(), width, height);
        _directTextAtlasPages.Add(page);
        return page;
    }

    private bool TryPlaceDirectTextInAtlas(DirectTextCacheEntry entry, bool codeRun, out DirectTextCacheEntry placed)
    {
        placed = entry;
        if (!(DirectTextAtlasOverride ?? codeRun) || entry.TextureFormat != UiTextureFormat.Rgba8Unorm)
        {
            return false;
        }

        var pageHeight = DirectTextAtlasOverride == true ? DirectTextAtlasPageSize : CodeTextAtlasHeight;
        if (entry.PendingPixels.IsEmpty
            || entry.Width <= 0
            || entry.Height <= 0
            || entry.Width + DirectTextAtlasPadding * 2 > DirectTextAtlasPageSize
            || entry.Height + DirectTextAtlasPadding * 2 > pageHeight)
        {
            return false;
        }

        var atlasRegionWidth = entry.Width + DirectTextAtlasPadding * 2;
        var atlasRegionHeight = entry.Height + DirectTextAtlasPadding * 2;
        DirectTextAtlasPage? page = null;
        var pageIndex = -1;
        var x = 0;
        var y = 0;
        for (var i = 0; i < _directTextAtlasPages.Count; i++)
        {
            var candidate = _directTextAtlasPages[i];
            if (TryAllocateDirectTextAtlasRegion(candidate, atlasRegionWidth, atlasRegionHeight, out x, out y))
            {
                page = candidate;
                pageIndex = i;
                break;
            }
        }

        if (page is null)
        {
            // Churning documents can keep some old cells alive. Bound the default page
            // allocation and let the ordinary texture cache own any overflow.
            if (DirectTextAtlasOverride is null && _directTextAtlasPages.Count != 0)
                return false;
            page = CreateDirectTextAtlasPage(DirectTextAtlasPageSize, pageHeight);
            pageIndex = _directTextAtlasPages.Count - 1;
            if (!TryAllocateDirectTextAtlasRegion(page, atlasRegionWidth, atlasRegionHeight, out x, out y))
            {
                return false;
            }
        }

        var innerX = x + DirectTextAtlasPadding;
        var innerY = y + DirectTextAtlasPadding;
        // The queued upload owns its padded texels; future page writes cannot change it.
        var uploadRegion = new byte[atlasRegionWidth * atlasRegionHeight * 4];
        CopyDirectTextBitmapToAtlas(entry.PendingPixels.Span, entry.Width, entry.Height, uploadRegion,
            atlasRegionWidth, DirectTextAtlasPadding, DirectTextAtlasPadding, DirectTextAtlasPadding);
        var updateKind = page.TextureCreated ? UiTextureUpdateKind.Update : UiTextureUpdateKind.Create;
        QueueTextureUpdate(new UiTextureUpdate(
            updateKind,
            page.TextureId,
            UiTextureFormat.Rgba8Unorm,
            page.Width,
            page.Height,
            uploadRegion,
            x,
            y,
            atlasRegionWidth,
            atlasRegionHeight));
        page.TextureCreated = true;

        page.LiveEntryCount++;
        placed = entry with
        {
            TextureId = page.TextureId,
            PendingPixels = ReadOnlyMemory<byte>.Empty,
            PixelOwner = null,
            AtlasPageIndex = pageIndex,
            U0 = (float)innerX / page.Width,
            V0 = (float)innerY / page.Height,
            U1 = (float)(innerX + entry.Width) / page.Width,
            V1 = (float)(innerY + entry.Height) / page.Height,
        };
        entry.PixelOwner?.Dispose();
        return true;
    }

    private static void CopyDirectTextBitmapToAtlas(
        ReadOnlySpan<byte> source,
        int sourceWidth,
        int sourceHeight,
        byte[] destination,
        int destinationWidth,
        int destinationX,
        int destinationY,
        int borderPadding)
    {
        var sourceStride = sourceWidth * 4;
        var destinationStride = destinationWidth * 4;
        for (var row = 0; row < sourceHeight; row++)
        {
            var sourceRow = source.Slice(row * sourceStride, sourceStride);
            var destinationOffset = ((destinationY + row) * destinationStride) + (destinationX * 4);
            sourceRow.CopyTo(destination.AsSpan(destinationOffset, sourceStride));
        }

        if (borderPadding <= 0)
        {
            return;
        }

        var leftX = destinationX - borderPadding;
        var rightX = destinationX + sourceWidth;
        var rowCopyWidth = (sourceWidth + borderPadding * 2) * 4;
        for (var row = 0; row < sourceHeight; row++)
        {
            var rowOffset = (destinationY + row) * destinationStride;
            var firstPixelOffset = rowOffset + destinationX * 4;
            var lastPixelOffset = firstPixelOffset + (sourceWidth - 1) * 4;
            for (var pad = 1; pad <= borderPadding; pad++)
            {
                destination.AsSpan(firstPixelOffset, 4).CopyTo(destination.AsSpan(rowOffset + (destinationX - pad) * 4, 4));
                destination.AsSpan(lastPixelOffset, 4).CopyTo(destination.AsSpan(rowOffset + (rightX + pad - 1) * 4, 4));
            }
        }

        var firstInnerRowOffset = destinationY * destinationStride + leftX * 4;
        var lastInnerRowOffset = (destinationY + sourceHeight - 1) * destinationStride + leftX * 4;
        for (var pad = 1; pad <= borderPadding; pad++)
        {
            destination
                .AsSpan(firstInnerRowOffset, rowCopyWidth)
                .CopyTo(destination.AsSpan((destinationY - pad) * destinationStride + leftX * 4, rowCopyWidth));
            destination
                .AsSpan(lastInnerRowOffset, rowCopyWidth)
                .CopyTo(destination.AsSpan((destinationY + sourceHeight + pad - 1) * destinationStride + leftX * 4, rowCopyWidth));
        }
    }

    private static ReadOnlyMemory<byte> CreateDirectTextAtlasUploadRegion(
        byte[] source,
        int sourceWidth,
        int x,
        int y,
        int width,
        int height)
    {
        var upload = new byte[width * height * 4];
        var sourceStride = sourceWidth * 4;
        var uploadStride = width * 4;
        for (var row = 0; row < height; row++)
        {
            source
                .AsSpan(((y + row) * sourceStride) + x * 4, uploadStride)
                .CopyTo(upload.AsSpan(row * uploadStride, uploadStride));
        }

        return upload;
    }

    private bool TryMeasureDirectText(string text, UiTextSettings settings, out UiVector2 measured, bool includeBaselineOffset = false)
    {
        measured = default;
        if (!ShouldUseDirectTextForText(text, settings))
        {
            return false;
        }

        if (string.IsNullOrEmpty(text))
        {
            measured = new UiVector2(0f, _lineHeight * settings.LineHeightScale);
            return true;
        }

        var fontSize = ResolveDirectTextFontSize(settings);
        var sizeQuarter = (int)MathF.Round(fontSize * 4f);

        if (IsVectorTextLayer())
        {
            measured = MeasureVectorText(GetVectorTextMesh(text, sizeQuarter, fontSize,
                outlineOnly: CanUseProjectedGlyphs(_builder)), settings);
            return true;
        }

        if (!TryGetOrCreateDirectText(text, fontSize, out var entry))
        {
            return false;
        }

        var inverseScale = 1f / _contentScale;
        var rasterHeight = (float)entry.Height;
        // A text widget clips at its allocation, so account for where painting places
        // the bitmap relative to the logical origin and for snapping of that origin.
        if (includeBaselineOffset && entry.Height > 0)
            rasterHeight += MathF.Max(0, entry.FontAscent - entry.Baseline + (settings.PixelSnap ? 0.5f : 0));
        measured = new(entry.Advance * inverseScale, MathF.Max(rasterHeight * inverseScale, _lineHeight * settings.LineHeightScale));
        return true;
    }

    private bool TryGetOrCreateDirectText(string text, float fontSize, out DirectTextCacheEntry entry)
        => TryGetOrCreateDirectText(CreateDirectTextCacheKey(text, fontSize) with { ShortLived = _useShortDirectTextCache }, out entry);

    private bool TryGetOrCreateDirectText(in DirectTextCacheKey key, out DirectTextCacheEntry entry)
    {
        TrackLayerTextDependency(key);
        _capturingPaintGroup?.PendingTextKeys.Add(key);
        if (_lastDirectTextCacheValid && _lastDirectTextCacheKey.Equals(key))
        {
            entry = _lastDirectTextCacheEntry;
            if (entry.LastUsedFrame == _state.FrameCount)
            {
                return true;
            }

            ref var lastCachedEntry = ref CollectionsMarshal.GetValueRefOrNullRef(_directTextCache, key);
            if (!Unsafe.IsNullRef(ref lastCachedEntry))
            {
                lastCachedEntry = TouchDirectTextEntry(lastCachedEntry);
                entry = lastCachedEntry;
                _lastDirectTextCacheEntry = entry;
                return true;
            }

            _lastDirectTextCacheValid = false;
        }

        ref var cachedEntry = ref CollectionsMarshal.GetValueRefOrNullRef(_directTextCache, key);
        if (!Unsafe.IsNullRef(ref cachedEntry))
        {
            cachedEntry = TouchDirectTextEntry(cachedEntry);
            entry = cachedEntry;
            _lastDirectTextCacheKey = key;
            _lastDirectTextCacheEntry = entry;
            _lastDirectTextCacheValid = true;
            return true;
        }

        entry = default;
        if (_platformTextBackend is IPlatformTextLayoutBackend layoutBackend)
        {
            var layout = default(PlatformTextLayoutResult);
            var request = new PlatformTextMeasureRequest(key.FontPath, key.SecondaryFontPath, key.Text, key.FontSize)
            {
                RightToLeft = key.RightToLeft, LetterSpacing = key.LetterSpacing,
            };
            var retained = _identityWidget?.TryGetTextLayout(_platformTextBackend, _directTextBackendRevision, request, out layout) ?? false;
            if (!retained)
            {
                ShareParagraphFonts();
                if (!layoutBackend.TryLayout(request, out layout))
                    return false;
            }
            var layoutAdvance = ValidateDirectTextAdvance(layout.Advance);
            if (!retained)
                _identityWidget?.RememberTextLayout(_platformTextBackend, _directTextBackendRevision, request, layout);
            entry = new(null, layout.Width, layout.Height, layoutAdvance, layout.Baseline, layout.FontAscent,
                _state.FrameCount, ReadOnlyMemory<byte>.Empty, HasRasterPixels: false, OriginX: layout.OriginX,
                LineBaselines: layout.LineBaselines);
            StoreDirectTextEntry(key, entry, retainInContext: !retained);
            return true;
        }
        if (!TryRasterizeDirectText(key, out var result))
        {
            return false;
        }

        var transferred = false;
        try
        {
            var advance = ValidateDirectTextAdvance(result.Advance);
            entry = new DirectTextCacheEntry(null, result.Width, result.Height, advance, result.Baseline, result.FontAscent,
                _state.FrameCount, result.RgbaPixels, PixelOwner: result.PixelOwner, OriginX: result.OriginX,
                LineBaselines: result.LineBaselines);
            StoreDirectTextEntry(key, entry);
            transferred = true;
            return true;
        }
        finally
        {
            if (!transferred)
                result.PixelOwner?.Dispose();
        }
    }

    private DirectTextCacheEntry EnsureDirectTextTexture(DirectTextCacheKey key, DirectTextCacheEntry entry, bool codeRun = false)
    {
        if (entry.TextureId is not null || entry.Width <= 0 || entry.Height <= 0 || entry.PendingPixels.IsEmpty)
        {
            return entry;
        }

        if (TryPlaceDirectTextInAtlas(entry, codeRun, out var atlasEntry))
        {
            StoreDirectTextEntry(key, atlasEntry);
            return atlasEntry;
        }

        if (key.ParagraphRun is not null && entry.TextureFormat == UiTextureFormat.Rgba8Unorm)
        {
            entry = EnsureSharedParagraphTexture(entry);
            StoreDirectTextEntry(key, entry);
            return entry;
        }

        var textureId = AllocateOwnedTextureId();
        QueueTextureUpdate(new UiTextureUpdate(
            UiTextureUpdateKind.Create,
            textureId,
            entry.TextureFormat,
            entry.Width,
            entry.Height,
            entry.PendingPixels)
        {
            PixelOwner = entry.PixelOwner
        });

        entry = entry with
        {
            TextureId = textureId,
            PendingPixels = ReadOnlyMemory<byte>.Empty,
            PixelOwner = null,
            AtlasPageIndex = -1,
            U0 = 0f,
            V0 = 0f,
            U1 = 1f,
            V1 = 1f,
        };
        StoreDirectTextEntry(key, entry);
        return entry;
    }

    internal void ReleaseDirectTextPixelOwners()
    {
        _directTextAtlasPages.Clear();
        _shapedGlyphAtlas = null;
        _shapedGlyphColumnHeights = null;
        _shapedGlyphs?.Clear();
        foreach (var entry in _directTextCache.Values)
            entry.PixelOwner?.Dispose();
        _sharedParagraphTextures?.Clear();
        _sharedParagraphTextureIds?.Clear();
        _sharedParagraphTextureBytes = 0;
        _directTextCache.Clear();
        _directTextPaintedKeys.Clear();
        _directTextCacheAllRetained = false;
        _directTextTrimScanned = false;
        _lastDirectTextCacheEntry = default;
        _lastDirectTextCacheValid = false;
    }

    private UiVector2 MeasureTextInternal(string text, UiTextSettings settings, float lineHeightOverride, bool includeBaselineOffset = false)
    {
        var effectiveSettings = GetEffectiveTextSettings(settings, lineHeightOverride);
        if (TryMeasureDirectText(text, effectiveSettings, out var measured, includeBaselineOffset))
        {
            // PushFontSize stores physical pixels for rasterization. Direct text
            // measurements and the layout constraints are in logical units.
            var logicalSize = _pushedFontSize > 0f
                ? _pushedFontSize / _contentScale
                : lineHeightOverride * effectiveSettings.Scale;
            var minLineHeight = logicalSize * effectiveSettings.LineHeightScale;
            if (measured.Y < minLineHeight)
            {
                measured = new UiVector2(measured.X, minLineHeight);
            }

            return measured;
        }

        if (_controlLetterSpacing != 0)
            throw new InvalidOperationException("Letter-spaced text requires native text measurement.");
        return MeasureAtlasText(text, effectiveSettings, lineHeightOverride);
    }

    private UiVector2 MeasureAtlasText(string text, UiTextSettings settings, float lineHeightOverride)
    {
        var lineHeight = lineHeightOverride * settings.LineHeightScale;
        var minLineHeight = lineHeight * settings.Scale;
        if (string.IsNullOrEmpty(text))
        {
            return new UiVector2(0f, minLineHeight);
        }

        var measured = UiTextBuilder.MeasureText(_fontAtlas, text, settings, lineHeight);
        return measured.Y < minLineHeight
            ? new UiVector2(measured.X, minLineHeight)
            : measured;
    }

    private UiTextSettings GetEffectiveTextSettings(UiTextSettings settings, float lineHeight)
    {
        var baseFontSize = lineHeight * settings.Scale;
        if (baseFontSize <= 0f)
        {
            return settings;
        }

        var effectiveScale = GetFontSize() / lineHeight;
        if (MathF.Abs(effectiveScale - settings.Scale) <= 0.000001f)
        {
            return settings;
        }

        return new UiTextSettings(
            effectiveScale,
            settings.LineHeightScale,
            settings.PixelSnap,
            settings.UseBaseline,
            settings.UseFallbackGlyph,
            settings.MissingGlyphObserver);
    }

    private float GetEffectiveFontScale(UiTextSettings settings, float lineHeight)
    {
        var baseFontSize = lineHeight * settings.Scale;
        return baseFontSize > 0f
            ? GetFontSize() / baseFontSize
            : 1f;
    }

    private bool TryRenderDirectText(
        UiDrawListBuilder drawList,
        string text,
        UiVector2 position,
        UiColor color,
        UiRect clipRect,
        UiTextSettings settings,
        out UiVector2 size,
        UiTextGeometricTransform? geometry = null,
        UiTextShadow? shadow = null,
        UiTextDrawStyle? drawStyle = null,
        UiTextBrush? brush = null,
        bool centered = false,
        float inkGain = 1)
    {
        size = default;
        // Painting is handled without rasterization; input layout was measured independently.
        if (!drawList.IsPresentationPass)
            return true;
        if (geometry is { ScaleX: 0 })
            return true;
        if (string.IsNullOrEmpty(text) || !ShouldUseDirectTextForText(text, settings))
        {
            return false;
        }

        var fontSize = ResolveDirectTextFontSize(settings);
        var sizeQuarter = (int)MathF.Round(fontSize * 4f);
        color = brush?.ResolveColor(color) ?? color;

        if (IsVectorTextLayer() && (brush?.UsesMask != true || drawStyle is { IsStroke: true }))
        {
            if (drawStyle is not { IsStroke: true } && shadow is { IsVisible: true } vectorShadow)
            {
                var shadowSource = CreateDirectTextCacheKey(text, fontSize) with { ShortLived = _useShortDirectTextCache };
                PaintTextShadow(drawList, shadowSource, vectorShadow, position, clipRect, geometry, null);
            }
            if (drawStyle is not { IsStroke: true } && geometry is null &&
                TryRenderProjectedGlyphs(drawList, text, sizeQuarter, fontSize, position, color, clipRect, settings, out size))
                return true;
            var mesh = GetVectorTextMesh(text, sizeQuarter, fontSize, TrackProjectedText(drawList));
            size = MeasureVectorText(mesh, settings);
            if (geometry is not null)
                size = size with { X = size.X * geometry.AdvanceScale };
            if (drawStyle is { IsStroke: true } vectorStroke)
                PaintDirectTextStroke(drawList, text, fontSize, sizeQuarter, mesh.Baseline, position, color, clipRect, vectorStroke, geometry,
                    ResolveTextBrush(brush, position, size, clipRect), shadow);
            else
                RenderVectorText(drawList, mesh, position, color, clipRect, geometry, geometry is not null);
            return true;
        }

        var renderKey = DirectTextPaintKey(text, fontSize, color,
            geometry is null && shadow is null && brush is null && drawStyle is null,
            inkGain, centered && settings.PixelSnap ? position.X : null);
        bool bakeInk = renderKey.InkCoverage != 0;
        if (!TryGetOrCreateDirectText(renderKey, out var entry))
        {
            return false;
        }

        var logicalScale = 1f / _contentScale;
        size = new(entry.Advance * logicalScale * (geometry?.AdvanceScale ?? 1),
            MathF.Max(entry.Height * logicalScale, _lineHeight * settings.LineHeightScale));
        if (brush?.UsesMask == true && IsVectorTextLayer())
        {
            var mesh = GetVectorTextMesh(text, sizeQuarter, fontSize, TrackProjectedText(drawList));
            size = MeasureVectorText(mesh, settings);
            size = size with { X = size.X * (geometry?.AdvanceScale ?? 1) };
            position = position with { Y = position.Y + (mesh.Baseline - entry.FontAscent) * logicalScale };
        }
        var gradient = ResolveTextBrush(brush, position, size, clipRect);

        if (drawStyle is { IsStroke: true } rasterStroke)
        {
            PaintDirectTextStroke(drawList, text, fontSize, sizeQuarter, entry.FontAscent, position, color, clipRect, rasterStroke,
                geometry, gradient, shadow);
            return true;
        }

        if (shadow is { IsVisible: true } rasterShadow)
        {
            entry = EnsureDirectTextPixels(renderKey, entry);
            PaintTextShadow(drawList, renderKey, rasterShadow, position, clipRect, geometry, null);
        }
        // Clip check: skip GPU texture creation and rendering if entirely outside clipRect
        // Baseline-align: use font ascent to position all words with baselines at the same Y
        var yOffset = (entry.FontAscent - entry.Baseline) * logicalScale;
        var rasterOrigin = RasterTextOrigin(position.X + entry.OriginX * logicalScale, position.Y + yOffset, settings.PixelSnap);
        if (drawList.SystemControl is { Part: UiSystemControl.Drawing, CaptionScale: not 1 } caption && geometry is null)
        {
            // Scale cached coverage around its control, after baseline snapping.
            var pivot = caption.Bounds;
            float cx = pivot.X + pivot.Width * .5f, cy = pivot.Y + pivot.Height * .5f;
            rasterOrigin = new(cx + (rasterOrigin.X-cx)*caption.CaptionScale, cy + (rasterOrigin.Y-cy)*caption.CaptionScale);
            logicalScale *= caption.CaptionScale;
        }
        var rasterX = rasterOrigin.X;
        if (geometry is null && (rasterX + entry.Width * logicalScale <= clipRect.X
            || rasterX >= clipRect.X + clipRect.Width
            || rasterOrigin.Y + entry.Height * logicalScale <= clipRect.Y
            || rasterOrigin.Y >= clipRect.Y + clipRect.Height))
        {
            return true;
        }

        if (bakeInk) color = new(color.Rgba | 0xff000000u);
        if (drawList.SystemControl is null && !bakeInk && gradient is null && geometry is null && TryDrawShapedGlyphs(drawList, renderKey, entry, rasterOrigin, color, clipRect))
        {
            _directTextPaintedKeys.Add(renderKey);
            return true;
        }
        entry = EnsureDirectTextPixels(renderKey, entry);
        if (drawList.SystemControl is { Part: UiSystemControl.Drawing } visual &&
            gradient is null && geometry is null && shadow is null && drawStyle is null)
            entry = AddCaptionLayer(visual, renderKey, entry, rasterOrigin, logicalScale, color, clipRect);
        entry = EnsureDirectTextTexture(renderKey, entry, codeRun: _retainCodeLineNumbers);

        if (entry.TextureId is { } texId && entry.Width > 0 && entry.Height > 0)
        {
            if (_retainCodeLineNumbers && !renderKey.ShortLived && entry.KeepAliveUntilSeconds == 0)
                StoreDirectTextEntry(renderKey, entry with { KeepAliveUntilSeconds = _state.TimeSeconds + DirectTextDocumentMaxIdleSeconds });
            _directTextPaintedKeys.Add(renderKey);
            if (geometry is not null)
            {
                var baseline = RasterTextOrigin(position.X, position.Y + entry.FontAscent * logicalScale, settings.PixelSnap);
                var a = new UiVector2(entry.OriginX * logicalScale, -entry.Baseline * logicalScale);
                var b = new UiVector2(a.X + entry.Width * logicalScale, a.Y + entry.Height * logicalScale);
                drawList.AddGeometricTextImage(texId, baseline, a, b,
                    new(entry.U0, entry.V0), new(entry.U1, entry.V1), color, clipRect, geometry, gradient);
                return true;
            }
            drawList.AddTextImage(
                texId,
                rasterOrigin,
                new UiVector2(rasterX + entry.Width * logicalScale, rasterOrigin.Y + entry.Height * logicalScale),
                new UiVector2(entry.U0, entry.V0),
                new UiVector2(entry.U1, entry.V1),
                color,
                clipRect, gradient);
        }

        return true;
    }

    private DirectTextCacheEntry TouchDirectTextEntry(in DirectTextCacheEntry entry) => entry with
    {
        LastUsedFrame = _state.FrameCount,
        KeepAliveUntilSeconds = entry.KeepAliveUntilSeconds > 0
            ? _state.TimeSeconds + DirectTextDocumentMaxIdleSeconds : 0
    };

    // A label's ink bounds and its pixels must come from the same mask,
    // including the foreground-dependent variants used by Canvas and Core Text.
    private DirectTextCacheKey DirectTextPaintKey(string text, float fontSize, UiColor color,
        bool plain, float inkGain = 1, float? centeredX = null)
    {
        var opacity = (byte)(color.Rgba >> 24);
        bool bakeInk = plain && opacity > 0 && (opacity < 255 || inkGain != 1) &&
            _controlTypographyHeight > 0 && _controlTextMotion is null && _textToneBackend is IPlatformControlInkBackend;
        return CreateDirectTextCacheKey(text, fontSize) with
        {
            ShortLived = _useShortDirectTextCache,
            InkCoverage = bakeInk ? (ushort)Math.Clamp(MathF.Round(opacity * inkGain), 1, 510) : (ushort)0,
            RasterTone = centeredX is { } x && _textToneBackend is { } masks
                ? masks.GetRasterVariant(color, x * _contentScale - MathF.Round(x * _contentScale))
                : _textToneBackend?.GetRasterTone(color) ?? 0
        };
    }

    private DirectTextCacheKey CreateDirectTextCacheKey(string text, float fontSize) =>
        new(_directTextPrimaryFontPath!, _directTextSecondaryFontPath, text, fontSize, _directTextBackendGeneration)
        {
            RightToLeft = _directTextRightToLeft || _controlLetterSpacing != 0 && RightToLeft,
            LetterSpacing = _controlLetterSpacing,
        };

    private bool ShouldUseDirectTextForText(string text, UiTextSettings settings)
    {
        if (!HasDirectTextBackend())
        {
            return false;
        }

        if (_directTextEnabled)
        {
            return true;
        }

        return _directTextFallbackEnabled && TextHasMissingAtlasGlyph(text, settings);
    }

    private bool HasDirectTextBackend() =>
        _platformTextBackend is not null && !string.IsNullOrWhiteSpace(_directTextPrimaryFontPath);

    private bool TextHasMissingAtlasGlyph(string text, UiTextSettings settings)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var span = text.AsSpan();
        var index = 0;
        while (index < span.Length)
        {
            int codepoint;
            var c = span[index];
            if (char.IsHighSurrogate(c) && index + 1 < span.Length && char.IsLowSurrogate(span[index + 1]))
            {
                codepoint = char.ConvertToUtf32(c, span[index + 1]);
                index += 2;
            }
            else
            {
                codepoint = c;
                index++;
            }

            if (codepoint == '\n')
            {
                continue;
            }

            if (!_fontAtlas.TryGetGlyph(codepoint, out _))
            {
                settings.MissingGlyphObserver?.Invoke(codepoint);
                return true;
            }
        }

        return false;
    }


    private void AddTextInternal(
        UiDrawListBuilder drawList,
        string text,
        UiVector2 position,
        UiColor color,
        UiRect clipRect,
        UiTextSettings settings,
        float lineHeight)
    {
        if (!drawList.IsPresentationPass)
            return;
        var effectiveSettings = GetEffectiveTextSettings(settings, lineHeight);
        if (TryRenderDirectText(drawList, text, position, color, clipRect, effectiveSettings, out _))
        {
            return;
        }

        drawList.AddText(
            _fontAtlas,
            text,
            position,
            color,
            _fontTexture,
            clipRect,
            effectiveSettings,
            lineHeight * effectiveSettings.LineHeightScale);
    }

    private void AddTextMultilineInternal(
        UiDrawListBuilder drawList,
        string text,
        UiVector2 position,
        UiColor color,
        UiRect clipRect,
        UiTextSettings settings,
        float lineHeight,
        float renderLineHeight,
        UiRect inputRect)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var span = text.AsSpan();
        var lineStart = 0;
        var lineIndex = 0;
        while (lineStart <= span.Length)
        {
            var lineEnd = span[lineStart..].IndexOf('\n');
            var lineLength = lineEnd >= 0 ? lineEnd : span.Length - lineStart;
            var lineY = position.Y + lineIndex * lineHeight;

            // Skip lines outside visible area
            if (lineY + lineHeight > inputRect.Y && lineY < inputRect.Y + inputRect.Height)
            {
                if (lineLength > 0)
                {
                    var lineText = text.Substring(lineStart, lineLength);
                    var linePos = new UiVector2(position.X, lineY);
                    AddTextInternal(drawList, lineText, linePos, color, clipRect, settings, renderLineHeight);
                }
            }

            if (lineEnd < 0)
            {
                break;
            }

            lineStart += lineLength + 1;
            lineIndex++;
        }
    }

    public UiPooledList<UiDrawList> BuildDrawLists() => BuildDrawLists(null);

    internal UiPooledList<UiDrawList> BuildDrawLists(UiThemeRevealFrame? reveal)
    {
        var lists = _presentationLayers.Build(_baseBuilder, reveal);
        if (_presentationLayers.HasResidentFrame)
            _pendingLayerFrameLease ??= LayerCache.Lifetime.Acquire();
        return lists;
    }

    internal void ReleasePresentationResources()
    {
        DiscardUnpublishedDrawing();
        _baseBuilder._ClearFreeMemory();
        EndControlInteractions(clearAll: true);
        ReleaseTooltipTargets();
        _fluentMenuShadow?.Dispose();
        _presentationLayers.Release();
        ReleaseInputSlotResources();
    }

    public UiOverlayLayerMetrics GetOverlayLayerMetrics() => _presentationLayers.Metrics;
    private UiVector2 AdvanceCursor(UiVector2 size)
    {
        EnsureNotMeasuring();
        var current = _layouts.Pop();
        var cursor = current.Cursor;
        if (_hasNextItemVerticalAlign)
        {
            var deltaY = MathF.Max(0f, _lastItemSize.Y - size.Y);
            cursor = _nextItemVerticalAlign switch
            {
                UiItemVerticalAlign.Center or UiItemVerticalAlign.InkCenter =>
                    new UiVector2(cursor.X, _lastItemPos.Y + (deltaY * 0.5f)),
                UiItemVerticalAlign.Bottom => new UiVector2(cursor.X, _lastItemPos.Y + deltaY),
                _ => cursor,
            };

            _hasNextItemVerticalAlign = false;
            _nextItemVerticalAlign = UiItemVerticalAlign.Top;
        }
        if (_columnsActive && !current.IsRow)
        {
            var columnX = GetColumnsColumnX(_columnsIndex);
            var columnY = _columnYs[_columnsIndex];
            cursor = new UiVector2(columnX, columnY);
        }
        if (_tableActive && !current.IsRow)
        {
            var columnX = GetTableColumnX(_tableColumn);
            cursor = new UiVector2(columnX, _tableRowY + _tableCellPaddingY + _tableCellContentOffsetY);
        }

        var continuingSameLine = !current.IsRow
            && current.RowMaxHeight > 0f
            && MathF.Abs(cursor.Y - _lastItemPos.Y) <= 0.01f;

        UiVector2 next;
        if (current.IsRow)
        {
            if (current.WrapWidth > 0 && current.RowMaxHeight > 0 &&
                cursor.X - current.LineStartX + size.X > current.WrapWidth)
            {
                cursor = new(current.LineStartX, cursor.Y + current.RowMaxHeight + RowSpacing);
                current = current with { RowMaxHeight = 0 };
            }
            next = new UiVector2(cursor.X + size.X + ItemSpacingX, cursor.Y);
            current = current with
            {
                Cursor = next,
                RowMaxHeight = MathF.Max(current.RowMaxHeight, size.Y)
            };
        }
        else
        {
            var lineMaxHeight = continuingSameLine
                ? MathF.Max(current.RowMaxHeight, size.Y)
                : size.Y;
            next = new UiVector2(current.LineStartX, cursor.Y + lineMaxHeight + ItemSpacingY);
            current = current with
            {
                Cursor = next,
                RowMaxHeight = continuingSameLine ? lineMaxHeight : 0f
            };
            if (_columnsActive)
            {
                var nextY = cursor.Y + lineMaxHeight + ItemSpacingY;
                _columnYs[_columnsIndex] = nextY;
                _columnsMaxY = MathF.Max(_columnsMaxY, nextY);
                current = current with
                {
                    Cursor = new UiVector2(current.Cursor.X, nextY)
                };
            }
            if (_tableActive)
            {
                var nextY = cursor.Y + lineMaxHeight + MathF.Max(ItemSpacingY, _tableCellPaddingY);
                _tableRowMaxY = MathF.Max(_tableRowMaxY, nextY);
                current = current with
                {
                    Cursor = new UiVector2(current.LineStartX, _tableRowMaxY)
                };
            }
        }

        _layouts.Push(current);
        if (_itemGroups.TryPeek(out var group) && group.Depth == _layouts.Count)
        {
            _itemGroups.Pop();
            _itemGroups.Push(group with { Max = new(MathF.Max(group.Max.X, cursor.X + size.X),
                MathF.Max(group.Max.Y, cursor.Y + size.Y)) });
        }
        _lastItemPos = cursor;
        _lastItemSize = size;
        if (HasCurrentChild)
        {
            var child = _childStack.Pop();
            var contentMaxX = cursor.X + size.X + child.ScrollX;
            if (contentMaxX > child.ContentMaxX)
            {
                child = child with
                {
                    ContentMaxX = contentMaxX
                };
            }
            _childStack.Push(child);
        }
        if (_tooltipActive)
        {
            _tooltipMaxRight = MathF.Max(_tooltipMaxRight, cursor.X + size.X);
        }
        if (_hasWindowRect && !HasCurrentChild && _listBoxStack.Count == 0)
        {
            var unscrolledMax = new UiVector2(
                cursor.X + size.X + _windowScrollX,
                cursor.Y + size.Y + _windowScrollY
            );
            _windowContentMax = new UiVector2(
                MathF.Max(_windowContentMax.X, unscrolledMax.X),
                MathF.Max(_windowContentMax.Y, unscrolledMax.Y)
            );
        }
        return cursor;
    }

    private float GetTableColumnWidth(int index)
    {
        if ((uint)index < (uint)_tableColumnWidths.Length)
        {
            var width = _tableColumnWidths[index];
            if (width > 0f)
            {
                return width;
            }
        }

        var fluidColumns = 0;
        var fixedWidth = 0f;
        for (var i = 0; i < _tableColumns; i++)
        {
            var width = (uint)i < (uint)_tableColumnWidths.Length ? _tableColumnWidths[i] : 0f;
            if (width > 0f)
            {
                fixedWidth += width;
            }
            else
            {
                fluidColumns++;
            }
        }

        if (fluidColumns <= 0)
        {
            return _tableColumnWidth;
        }

        var spacing = ItemSpacingX * Math.Max(0, _tableColumns - 1);
        var availableWidth = _tableAvailableWidth > 0f
            ? _tableAvailableWidth
            : fixedWidth + (_tableColumnWidth * fluidColumns) + spacing;
        var fluidWidth = (availableWidth - fixedWidth - spacing) / fluidColumns;
        return MathF.Max(1f, fluidWidth);
    }

    private float GetTableColumnX(int index)
    {
        var x = _tableStartX;
        for (var i = 0; i < index; i++)
        {
            x += GetTableColumnWidth(i) + ItemSpacingX;
        }

        return x;
    }

    private float GetColumnsColumnWidth(int index)
    {
        if ((uint)index < (uint)_columnWidths.Length)
        {
            var width = _columnWidths[index];
            if (width > 0f)
            {
                return width;
            }
        }

        return _columnsWidth;
    }

    private float GetColumnsColumnX(int index)
    {
        var x = _columnsStartX;
        for (var i = 0; i < index; i++)
        {
            x += GetColumnsColumnWidth(i) + ItemSpacingX;
        }

        return x;
    }

    private float GetTableTotalWidth()
    {
        if (_tableColumns <= 0)
        {
            return 0f;
        }

        var width = 0f;
        for (var i = 0; i < _tableColumns; i++)
        {
            width += GetTableColumnWidth(i);
            if (i < _tableColumns - 1)
            {
                width += ItemSpacingX;
            }
        }

        return width;
    }

    private float ResolveItemWidth(float defaultWidth)
    {
        if (_nextItemWidth > 0f)
        {
            var width = _nextItemWidth;
            _nextItemWidth = 0f;
            return width;
        }

        return _itemWidthStack.Count > 0 ? _itemWidthStack.Peek() : defaultWidth;
    }

    private void PushIndent()
    {
        PushIndent(TreeIndent);
    }

    private void PushIndent(float width)
    {
        var current = _layouts.Pop();
        current = current with
        {
            Cursor = new UiVector2(current.Cursor.X + width, current.Cursor.Y),
            LineStartX = current.LineStartX + width
        };
        _layouts.Push(current);
        _indentStack.Push(width);
    }

    private void PopIndent()
    {
        if (_indentStack.Count == 0)
        {
            return;
        }

        var width = _indentStack.Pop();
        var current = _layouts.Pop();
        current = current with
        {
            Cursor = new UiVector2(current.Cursor.X - width, current.Cursor.Y),
            LineStartX = current.LineStartX - width
        };
        _layouts.Push(current);
    }

    private void PushListBoxLayout(string id, UiRect listRect, float scrollY)
    {
        PushClipRect(listRect, true);
        var cursor = new UiVector2(listRect.X + 2f, listRect.Y + 2f - scrollY);
        _layouts.Push(new UiLayoutState(cursor, false, 0f, listRect.X + 2f));
        _listBoxStack.Push(new UiListBoxState(id, listRect, scrollY));
    }

    private void PopListBoxLayout()
    {
        if (_listBoxStack.Count == 0)
        {
            return;
        }

        var cursorY = _layouts.Peek().Cursor.Y;
        _layouts.Pop();

        var state = _listBoxStack.Pop();

        // Clamp scroll to actual content height
        var contentHeight = cursorY - state.Rect.Y - 2f + state.ScrollY;
        if (contentHeight > 0f)
        {
            contentHeight = MathF.Max(0f, contentHeight - ItemSpacingY);
        }
        var visibleHeight = state.Rect.Height - 4f;
        var maxScroll = MathF.Max(0f, contentHeight - visibleHeight);
        var clampedScrollY = Math.Clamp(state.ScrollY, 0f, maxScroll);

        // Render scrollbar before PopClipRect (respects parent clip)
        if (maxScroll > 0f)
        {
            var trackRect = new UiRect(
                state.Rect.X + state.Rect.Width - ScrollbarSize,
                state.Rect.Y,
                ScrollbarSize,
                state.Rect.Height
            );
            clampedScrollY = RenderScrollbarV($"{state.Id}##lbscroll", trackRect, clampedScrollY, maxScroll, contentHeight, CurrentClipRect);
        }

        PopClipRect();
        _state.SetScrollY(state.Id, clampedScrollY);
        _state.SetScrollY($"{state.Id}##maxScroll", maxScroll);

        if (MathF.Abs(clampedScrollY - state.ScrollY) > 0.001f)
        {
            _requestFrame?.Invoke();
        }
    }

    private bool IsHovering(UiRect rect)
    {
        var pos = _mousePosition;
        return pos.X >= rect.X && pos.X <= rect.X + rect.Width && pos.Y >= rect.Y && pos.Y <= rect.Y + rect.Height;
    }

    private bool IsMouseOverAnyOpenMenuPopup()
    {
        for (var i = 0; i < _openMenuPopupRects.Count; i++)
        {
            if (IsScreenHovering(_openMenuPopupRects[i]))
                return true;
        }
        for (var i = 0; i < _prevMenuPopupRects.Count; i++)
        {
            if (IsScreenHovering(_prevMenuPopupRects[i]))
                return true;
        }
        return false;
    }

    private bool IsMouseOverAnyOpenMenuButton()
    {
        for (var i = 0; i < _openMenuButtonRects.Count; i++)
        {
            if (IsScreenHovering(_openMenuButtonRects[i]))
                return true;
        }
        for (var i = 0; i < _prevMenuButtonRects.Count; i++)
        {
            if (IsScreenHovering(_prevMenuButtonRects[i]))
                return true;
        }
        return false;
    }

    private bool IsMouseOverAnyBlockingPopup()
    {
        GetHoveredPopupTier();
        return _mouseOverPopup;
    }

    private bool IsMouseOverHigherTierPopup(int currentTier)
        => GetHoveredPopupTier() > currentTier;

    internal int GetHoveredPopupTier()
    {
        if (_popupHitResolved)
            return _hoveredPopupTier;
        _popupHitResolved = true;
        _mouseOverPopup = false;
        _hoveredPopupTier = int.MinValue;
        var rects = _state.PreviousPopupBlockingRects;
        if (rects.Count == 0)
            return _hoveredPopupTier;
        var screenPoint = WidgetScreenPoint(_mousePosition);
        _hoveredPopupTier = ScreenReaderModalMenuTier(screenPoint);
        _mouseOverPopup = _hoveredPopupTier != int.MinValue;
        for (var i = 0; i < rects.Count; i++)
        {
            if (_state.PreviousPopupContains(i, screenPoint))
            {
                _mouseOverPopup = true;
                _hoveredPopupTier = Math.Max(_hoveredPopupTier, rects[i].Tier);
            }
        }
        return _hoveredPopupTier;
    }

    public float GetTextLineHeight() => MeasureTextInternal("Hg", _textSettings, _lineHeight).Y;

    public float GetTextLineHeightWithSpacing() => GetTextLineHeight() + ItemSpacingY;

    public float GetFrameHeight() => GetTextLineHeight() + (ButtonPaddingY * 2f);

    public float GetFrameHeightWithSpacing() => GetFrameHeight() + ItemSpacingY;

    private UiRect CurrentClipRect => _clipStack.Count > 0 ? _clipStack.Peek() : _clipRect;

    private UiRect ResolveItemClipRect()
    {
        var clip = CurrentClipRect;
        if (!_tableActive || _tableColumns <= 0)
        {
            return clip;
        }

        var cellX = GetTableColumnX(_tableColumn);
        var cellWidth = GetTableColumnWidth(_tableColumn);
        var rowHeight = MathF.Max(GetFrameHeight(), _tableRowMaxY - _tableRowY);
        var cellRect = new UiRect(cellX, _tableRowY, cellWidth, rowHeight);
        return IntersectRect(clip, cellRect);
    }

    private void UpdateMouseClickState()
    {
        if (!_leftMousePressed)
        {
            return;
        }

        const float doubleClickMaxDistance = 6f;
        const double doubleClickTimeSeconds = 0.3;

        var now = _state.InputTimeSeconds;
        var elapsed = now - _state.LastClickTime;
        var dx = _mousePosition.X - _state.LastClickPos.X;
        var dy = _mousePosition.Y - _state.LastClickPos.Y;
        var distanceSq = (dx * dx) + (dy * dy);
        var withinDistance = distanceSq <= (doubleClickMaxDistance * doubleClickMaxDistance);
        var withinTime = elapsed >= 0 && elapsed <= doubleClickTimeSeconds;
        var count = withinTime && withinDistance ? _state.LastClickCount + 1 : 1;
        _state.SetLastClick(now, _mousePosition, count);
    }

    private static UiColor ApplyAlpha(UiColor color, float alpha)
    {
        var clamped = Math.Clamp(alpha, 0f, 1f);
        var rgba = color.Rgba;
        var baseAlpha = (byte)(rgba >> 24);
        var finalAlpha = (byte)Math.Clamp(baseAlpha * clamped, 0f, 255f);
        var rgb = rgba & 0x00FFFFFFu;
        return new UiColor((uint)(finalAlpha << 24) | rgb);
    }

    public void PushClipRect(UiRect rect, bool intersect)
    {
        var next = rect;
        if (intersect && _clipStack.Count > 0)
        {
            next = IntersectRect(CurrentClipRect, rect);
        }

        _clipStack.Push(next);
        _builder.PushClipRect(next, false);
    }

    public void PopClipRect()
    {
        if (_clipStack.Count > 1)
        {
            _clipStack.Pop();
            _builder.PopClipRect();
        }
    }

    private void PushOverlay()
    {
        _builderStack.Push(_builder);
        _builder = _overlayBuilder;
    }

    private void PopOverlay()
    {
        _builder.FlushCurrentDrawList();
        if (_builderStack.Count > 0)
        {
            _builder = _builderStack.Pop();
        }
        else
        {
            _builder = _baseBuilder;
        }
    }

    private void PushPopup(int paintOffset = 0)
    {
        var coordinates = BeginWidgetScreenSpace();
        if (coordinates.IsActive)
            (_widgetPopupScopes ??= []).Push((_popupTierDepth, coordinates));
        _builderStack.Push(_builder);
        _builder = GetOrCreatePopupBuilder(_popupTierDepth + paintOffset);
        _popupTierDepth++;
    }

    private void PopPopup()
    {
        _builder.FlushCurrentDrawList();
        _popupTierDepth--;
        if (_builderStack.Count > 0)
        {
            _builder = _builderStack.Pop();
        }
        else
        {
            _builder = _baseBuilder;
        }
        if (_widgetPopupScopes is { Count: > 0 } scopes && scopes.Peek().Tier == _popupTierDepth)
            scopes.Pop().Scope.Dispose();
    }

    private const int CaptionButtonLayerCount = 3;

    private UiDrawListBuilder GetOrCreatePopupBuilder(int depth) =>
        ActivePresentationLayers.Get(Math.Max(0, depth - (_ownedSurfaceCapture?.Tier ?? 0)) + 1 + CaptionButtonLayerCount);

    private void AddRectFilled(UiRect rect, UiColor color, UiTextureId textureId) =>
        _builder.AddRectFilled(rect, color, textureId, CurrentClipRect);

    private void AddRectFilledRounded(UiRect rect, UiColor color, UiTextureId textureId, float rounding)
    {
        _builder.AddRectFilledRounded(rect, color, textureId, rounding, CurrentClipRect);
    }

    private UiRect AddDesignedFrame(UiRect rect, UiColor fillColor, UiColor borderColor, float radius, float borderWidth)
    {
        var thickness = MathF.Max(0f, borderWidth);
        if (thickness > 0f)
        {
            _builder.AddRectFilledRounded(
                rect,
                fillColor,
                borderColor,
                _whiteTexture,
                radius,
                thickness,
                CurrentClipRect);
        }
        else
        {
            AddRectFilledRounded(rect, fillColor, _whiteTexture, radius);
        }

        return thickness > 0f
            ? new UiRect(
                rect.X + thickness,
                rect.Y + thickness,
                MathF.Max(0f, rect.Width - (thickness * 2f)),
                MathF.Max(0f, rect.Height - (thickness * 2f)))
            : rect;
    }

    private void AddFocusRing(UiRect rect, UiColor color, float radius)
    {
        var thickness = _designTokens.FocusRingThickness;
        if (thickness <= 0f)
        {
            return;
        }

        var ringRect = new UiRect(
            rect.X - thickness,
            rect.Y - thickness,
            rect.Width + (thickness * 2f),
            rect.Height + (thickness * 2f));
        AddDesignedFrame(ringRect, new UiColor(0x00FFFFFF), color, radius + thickness, thickness);
    }

    private void AddCircleFilled(UiVector2 center, float radius, UiColor color, UiTextureId textureId, int segments = 12) =>
        _builder.AddCircleFilled(center, radius, color, textureId, CurrentClipRect, segments);

    internal static string GetDisplayLabel(string label)
    {
        if (string.IsNullOrEmpty(label))
        {
            return string.Empty;
        }

        var index = label.IndexOf("##", StringComparison.Ordinal);
        return index >= 0 ? label[..index] : label;
    }

    private string ResolveId(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return string.Empty;
        }

        if (id == UiControlWidget.PrimaryControlId && _identityWidget?.ResolvePrimaryInputId(_idPrefix) is { } primary)
            return primary;
        return string.IsNullOrEmpty(_idPrefix) ? id : ResolveCachedIdentifier(_idPrefix, id, true);
    }

    public void PushID(string id)
    {
        id ??= string.Empty;
        _idStack.Push(_idPrefix);
        if (!string.IsNullOrEmpty(id))
        {
            _idPrefix = ResolveId(id);
        }
    }

    public void PushID(int id) => PushID(id.ToString(CultureInfo.InvariantCulture));

    public void PushID(nint id) => PushID(id.ToString(CultureInfo.InvariantCulture));

    public void PopID()
    {
        if (_idStack.Count == 0)
        {
            return;
        }

        _idPrefix = _idStack.Pop();
    }

    public string GetID(string id) => ResolveId(id ?? string.Empty);

    public string GetID(int id) => ResolveId(id.ToString(CultureInfo.InvariantCulture));

    public string GetID(nint id) => ResolveId(id.ToString(CultureInfo.InvariantCulture));

    public void PushFont(UiFontAtlas font)
    {
        ArgumentNullException.ThrowIfNull(font);
        _fontStack.Push(new UiFontState(_fontAtlas, _lineHeight, _fontTexture));
        _fontAtlas = font;
        _lineHeight = font.LineHeight;
    }

    public void PopFont()
    {
        if (_fontStack.Count == 0)
        {
            return;
        }

        var state = _fontStack.Pop();
        _fontAtlas = state.FontAtlas;
        _lineHeight = state.LineHeight;
        _fontTexture = state.FontTexture;
    }

    public UiFontAtlas GetFont() => _fontAtlas;

    public float GetFontSize()
    {
        if (_pushedFontSize > 0f)
        {
            return _pushedFontSize;
        }

        return _lineHeight * _textSettings.Scale;
    }

    public void PushFontSize(float fontSize)
    {
        _fontSizeStateStack.Push(new UiFontSizeState(_pushedFontSize, _fontAtlas, _lineHeight, _fontTexture));
        _fontSizeStack.Push(GetFontSize());
        var requestedSize = MathF.Max(1f, fontSize * _contentScale);
        _pushedFontSize = requestedSize;

        if (_resolveFontResource is null)
        {
            return;
        }

        var fontResource = _resolveFontResource(requestedSize);
        if (fontResource is null)
        {
            return;
        }

        _fontAtlas = fontResource.Value.FontAtlas;
        _lineHeight = _fontAtlas.LineHeight;
        _fontTexture = fontResource.Value.TextureId;
    }

    public void PopFontSize()
    {
        if (_fontSizeStack.Count == 0)
        {
            return;
        }

        _ = _fontSizeStack.Pop();
        if (_fontSizeStateStack.Count == 0)
        {
            return;
        }

        var previous = _fontSizeStateStack.Pop();
        _pushedFontSize = previous.PreviousPushedSize;
        _fontAtlas = previous.FontAtlas;
        _lineHeight = previous.LineHeight;
        _fontTexture = previous.FontTexture;
    }

    public bool GetFontBaked() => _fontAtlas.Glyphs.Count > 0;

    public UiVector2 GetFontTexUvWhitePixel() => _fontAtlas.GetWhitePixelUv();

    public void PushStyleColor(UiStyleColor color, UiColor value)
    {
        var previous = GetStyleColor(color);
        _styleColorStack.Push(new StyleColorEntry(color, previous));
        SetStyleColor(color, value);
    }

    public void PushStyleColor(UiStyleColor color, UiVector4 value)
    {
        PushStyleColor(color, Ui.ColorConvertFloat4ToU32(value));
    }

    public void PopStyleColor(int count = 1)
    {
        if (count <= 0)
        {
            return;
        }

        while (count-- > 0 && _styleColorStack.Count > 0)
        {
            var entry = _styleColorStack.Pop();
            SetStyleColor(entry.Color, entry.Previous);
        }
    }

    public void PushStyleVar(UiStyleVar styleVar, float value)
    {
        if (styleVar == UiStyleVar.WindowPadding || styleVar == UiStyleVar.ItemSpacing || styleVar == UiStyleVar.FramePadding)
        {
            PushStyleVar(styleVar, new UiVector2(value, value));
            return;
        }

        var previous = GetStyleVarFloat(styleVar);
        _styleVarStack.Push(new StyleVarEntry(styleVar, previous, 0f, false));
        SetStyleVar(styleVar, value);
    }

    public void PushStyleVar(UiStyleVar styleVar, UiVector2 value)
    {
        var previous = GetStyleVarVector(styleVar);
        _styleVarStack.Push(new StyleVarEntry(styleVar, previous.X, previous.Y, true));
        SetStyleVar(styleVar, value);
    }

    public void PushStyleVarX(UiStyleVar styleVar, float value)
    {
        var current = GetStyleVarVector(styleVar);
        PushStyleVar(styleVar, new UiVector2(value, current.Y));
    }

    public void PushStyleVarY(UiStyleVar styleVar, float value)
    {
        var current = GetStyleVarVector(styleVar);
        PushStyleVar(styleVar, new UiVector2(current.X, value));
    }

    public void PopStyleVar(int count = 1)
    {
        if (count <= 0)
        {
            return;
        }

        while (count-- > 0 && _styleVarStack.Count > 0)
        {
            var entry = _styleVarStack.Pop();
            if (entry.IsVector)
            {
                SetStyleVar(entry.Var, new UiVector2(entry.PrevX, entry.PrevY));
            }
            else
            {
                SetStyleVar(entry.Var, entry.PrevX);
            }
        }
    }

    public void PushItemFlag(UiItemFlags flags, bool enabled)
    {
        _itemFlagStack.Push(_currentItemFlags);
        if (enabled)
        {
            _currentItemFlags |= flags;
        }
        else
        {
            _currentItemFlags &= ~flags;
        }
    }

    public void PopItemFlag()
    {
        if (_itemFlagStack.Count == 0)
        {
            return;
        }

        _currentItemFlags = _itemFlagStack.Pop();
    }

    public void BeginDisabled(bool disabled = true)
    {
        _disabledStack.Push(disabled);
        if (!disabled)
        {
            return;
        }

        _themeStack.Push(_theme);
        PushItemFlag(UiItemFlags.Disabled, true);
        _theme = ApplyThemeAlpha(_theme, 0.5f);
    }

    public void EndDisabled()
    {
        if (_disabledStack.Count == 0)
        {
            return;
        }

        var applied = _disabledStack.Pop();
        if (!applied)
        {
            return;
        }

        PopItemFlag();
        if (_themeStack.Count > 0)
        {
            _theme = _themeStack.Pop();
        }
    }

    public void PushTextWrapPos(float wrapPosX = 0f)
    {
        _textWrapStack.Push(wrapPosX);
    }

    public void PopTextWrapPos()
    {
        if (_textWrapStack.Count == 0)
        {
            return;
        }

        _textWrapStack.Pop();
    }

    internal static UiRect IntersectRect(UiRect a, UiRect b)
    {
        var left = MathF.Max(a.X, b.X);
        var top = MathF.Max(a.Y, b.Y);
        var right = MathF.Min(a.X + a.Width, b.X + b.Width);
        var bottom = MathF.Min(a.Y + a.Height, b.Y + b.Height);
        var width = MathF.Max(0f, right - left);
        var height = MathF.Max(0f, bottom - top);
        return new UiRect(left, top, width, height);
    }

    private UiColor GetStyleColor(UiStyleColor color) => _theme[color];

    public string GetStyleColorName(UiStyleColor color) => color.ToString();

    public UiColor GetColorU32(UiStyleColor color) => GetStyleColor(color);

    /// <summary>Returns the scoped theme, or the latest queued theme when requested by a settings control.</summary>
    public UiTheme GetStyle(bool includeRequested = false) => includeRequested ? _state.RequestedTheme ?? _theme : _theme;

    public UiColor GetColorU32(UiVector4 color) => Ui.ColorConvertFloat4ToU32(color);

    public UiVector4 GetStyleColorVec4(UiStyleColor color) => Ui.ColorConvertU32ToFloat4(GetStyleColor(color));

    public UiDesignTokens GetDesignTokens() => _designTokens;

    public float GetDesignToken(UiDesignToken token)
        => token switch
        {
            UiDesignToken.WindowCornerRadius => _designTokens.WindowCornerRadius,
            UiDesignToken.ControlCornerRadius => _designTokens.ControlCornerRadius,
            UiDesignToken.ControlBorderWidth => _designTokens.ControlBorderWidth,
            UiDesignToken.ControlPressedOffsetY => _designTokens.ControlPressedOffsetY,
            UiDesignToken.InputCornerRadius => _designTokens.InputCornerRadius,
            UiDesignToken.ToggleCornerRadius => _designTokens.ToggleCornerRadius,
            UiDesignToken.ProgressCornerRadius => _designTokens.ProgressCornerRadius,
            UiDesignToken.FocusRingThickness => _designTokens.FocusRingThickness,
            _ => throw new ArgumentOutOfRangeException(nameof(token), token, null),
        };

    private static UiTheme ApplyThemeAlpha(UiTheme theme, float alpha)
    {
        for (var i = 0; i < UiThemeColors.StyleColorCount; i++)
        {
            var color = (UiStyleColor)i;
            theme[color] = ApplyAlpha(theme[color], alpha);
        }

        return theme;
    }

    private void SetStyleColor(UiStyleColor color, UiColor value)
    {
        _theme[color] = value;
    }

    public void RequestTheme(UiTheme theme) => RequestTheme(theme, default);

    /// <summary>Applies the theme on the next frame and optionally reveals it from a window-client point.</summary>
    public void RequestTheme(UiTheme theme, UiThemeTransition transition)
    {
        _state.RequestTheme(theme, transition);
        _requestFrame?.Invoke();
    }

    public double GetTime() => _state.TimeSeconds;

    public int GetFrameCount() => _state.FrameCount;

    public UiViewport GetMainViewport()
    {
        var inset = Math.Clamp(_viewportTopInset, 0f, MathF.Max(0f, _displaySize.Y));
        var pos = new UiVector2(0f, inset);
        var size = new UiVector2(_displaySize.X, MathF.Max(0f, _displaySize.Y - inset));
        var workPos = new UiVector2(0f, inset + _mainMenuBarHeight);
        var workSize = new UiVector2(_displaySize.X, MathF.Max(0f, _displaySize.Y - inset - _mainMenuBarHeight));
        return new UiViewport(pos, size, workPos, workSize);
    }

    public void SetViewportTopInset(float topInset)
    {
        _viewportTopInset = MathF.Max(0f, topInset);
    }

    public bool TryGetCaptionButtonBounds(out UiRect bounds)
    {
        if (_windowTitleBar is null)
        {
            bounds = default;
            return false;
        }

        return _windowTitleBar.TryGetCaptionButtonBounds(out bounds);
    }

    public bool TryGetWindowIcon(out UiImageTexture windowIcon)
    {
        windowIcon = _windowIcon!;
        return windowIcon is not null;
    }

    public void SetTitleBarDragRegions(ReadOnlySpan<UiRect> regions)
    {
        if (_windowTitleBar is null)
        {
            throw new InvalidOperationException("Title-bar drag regions require a platform title-bar implementation.");
        }

        for (var i = 0; i < regions.Length; i++)
        {
            var region = regions[i];
            if (!float.IsFinite(region.X)
                || !float.IsFinite(region.Y)
                || !float.IsFinite(region.Width)
                || !float.IsFinite(region.Height)
                || region.Width <= 0f
                || region.Height <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(regions), "Title-bar drag regions must contain finite coordinates and positive dimensions.");
            }
        }

        _windowTitleBar.SetTitleBarDragRegions(regions);
    }

    internal void SetWindowTitleBarPlatform(IWindowTitleBarPlatform? windowTitleBar)
    {
        _windowTitleBar = windowTitleBar;
    }

    internal void SetWindowIcon(UiImageTexture? windowIcon)
    {
        _windowIcon = windowIcon;
    }

    public float GetMainMenuBarHeight() => _mainMenuBarHeight;

    public UiTextureId WhiteTextureId => _whiteTexture;

    public UiTextureId FontTextureId => _fontTexture;

    public bool GetVSync() => _state.VSync;

    public void SetVSync(bool enable) => _state.VSync = enable;

    public int GetTargetFrameRate() => _state.TargetFrameRate;

    /// <inheritdoc cref="UiState.TargetFrameRate"/>
    public void SetTargetFrameRate(int framesPerSecond) => _state.TargetFrameRate = framesPerSecond;

    public int GetMsaaSamples() => _state.MsaaSamples;

    public void SetMsaaSamples(int samples) => _state.MsaaSamples = samples;

    public float GetNewFrameTimeMs() => _state.NewFrameTimeMs;
    public float GetRenderTimeMs() => _state.RenderTimeMs;
    public float GetSubmitTimeMs() => _state.SubmitTimeMs;

    public UiDrawListBuilder GetBackgroundDrawList() => _ownedSurfaceCapture?.Paint.Binding.Builder ?? _baseBuilder;

    public UiDrawListBuilder GetForegroundDrawList() => _overlayBuilder;

    // Each caption button has its own retained damage boundary, below popups.
    internal UiDrawListBuilder GetCaptionButtonDrawList(int index) => ActivePresentationLayers.Get(index + 1);

    public UiDrawListSharedData GetDrawListSharedData()
    {
        var fontScale = GetEffectiveFontScale(_textSettings, _lineHeight);
        var scaledSettings = new UiTextSettings(
            _textSettings.Scale * fontScale,
            _textSettings.LineHeightScale,
            _textSettings.PixelSnap,
            _textSettings.UseBaseline,
            _textSettings.UseFallbackGlyph,
            _textSettings.MissingGlyphObserver
        );
        _drawListSharedData.FontAtlas = _fontAtlas;
        _drawListSharedData.TextSettings = scaledSettings;
        _drawListSharedData.LineHeight = _lineHeight;
        _drawListSharedData.FontTexture = _fontTexture;
        _drawListSharedData.WhiteTexture = _whiteTexture;
        return _drawListSharedData;
    }

    public void SetStateStorage(UiStateStorage storage)
    {
        _stateStorage = storage ?? new UiStateStorage();
    }

    public UiStateStorage GetStateStorage() => _stateStorage;

    private UiVector2 GetStyleVarVector(UiStyleVar styleVar) => styleVar switch
    {
        UiStyleVar.WindowPadding => new UiVector2(WindowPadding, WindowPadding),
        UiStyleVar.ItemSpacing => new UiVector2(ItemSpacingX, ItemSpacingY),
        UiStyleVar.FramePadding => new UiVector2(ButtonPaddingX, ButtonPaddingY),
        _ => default,
    };

    private float GetStyleVarFloat(UiStyleVar styleVar) => styleVar switch
    {
        UiStyleVar.IndentSpacing => TreeIndent,
        _ => 0f,
    };

    private void SetStyleVar(UiStyleVar styleVar, UiVector2 value)
    {
        switch (styleVar)
        {
            case UiStyleVar.WindowPadding:
                WindowPadding = MathF.Max(0f, (value.X + value.Y) * 0.5f);
                break;
            case UiStyleVar.ItemSpacing:
                ItemSpacingX = MathF.Max(0f, value.X);
                ItemSpacingY = MathF.Max(0f, value.Y);
                break;
            case UiStyleVar.FramePadding:
                ButtonPaddingX = MathF.Max(0f, value.X);
                ButtonPaddingY = MathF.Max(0f, value.Y);
                break;
        }
    }

    private void SetStyleVar(UiStyleVar styleVar, float value)
    {
        if (styleVar == UiStyleVar.IndentSpacing)
        {
            TreeIndent = MathF.Max(0f, value);
        }
    }

    private float GetWrapWidth(UiVector2 cursor)
    {
        if (_textWrapStack.Count == 0)
        {
            return 0f;
        }

        var wrapPos = _textWrapStack.Peek();
        float wrapX;
        if (wrapPos > 0f)
        {
            wrapX = _windowRect.X + wrapPos;
        }
        else if (HasCurrentChild)
        {
            var childRect = _childStack.Peek().Rect;
            wrapX = childRect.X + childRect.Width - 2f;
        }
        else
        {
            if (!_hasWindowRect)
            {
                return 0f;
            }

            wrapX = _windowRect.X + _windowRect.Width - WindowPadding;
        }

        return MathF.Max(0f, wrapX - cursor.X);
    }

    private UiRect ClampRectToDisplay(UiRect rect)
    {
        var maxX = MathF.Max(0f, _displaySize.X - rect.Width);
        var maxY = MathF.Max(0f, _displaySize.Y - rect.Height);
        var x = Math.Clamp(rect.X, 0f, maxX);
        var y = Math.Clamp(rect.Y, 0f, maxY);
        return new UiRect(x, y, rect.Width, rect.Height);
    }

    private UiRect ClampPopupToWindow(UiRect rect)
    {
        if (!_hasWindowRect)
        {
            return rect;
        }
        var titleBarHeight = _lineHeight + (WindowPadding * 2f);
        var contentTop = _windowRect.Y + titleBarHeight;
        var contentBottom = _windowRect.Y + _windowRect.Height;
        var contentLeft = _windowRect.X;
        var contentRight = _windowRect.X + _windowRect.Width;

        var y = rect.Y;
        var height = rect.Height;
        if (y + height > contentBottom)
        {
            height = MathF.Max(0f, contentBottom - y);
        }
        if (y < contentTop)
        {
            height = MathF.Max(0f, height - (contentTop - y));
            y = contentTop;
        }
        var x = Math.Clamp(rect.X, contentLeft, MathF.Max(contentLeft, contentRight - rect.Width));
        return new UiRect(x, y, rect.Width, height);
    }

    internal bool IsPointerOverPassiveControl(string id, UiRect bounds)
        => ItemHoverable(ResolveId(id), bounds, setHovered: false);

    private bool ItemHoverable(string id, UiRect rect, bool allowDisabled = false, bool setHovered = true, UiRect? pointerClip = null)
    {
        if (_layoutPointerBlocked)
            return false;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        if (!allowDisabled && (_currentItemFlags & UiItemFlags.Disabled) != 0)
        {
            return false;
        }

        if (_popupTierDepth == 0 && IsMouseOverAnyOpenMenuPopup())
        {
            return false;
        }

        // Block input for items when mouse is over a higher-tier popup
        if (IsMouseOverHigherTierPopup(_popupTierDepth))
        {
            return false;
        }

        if (_hasWindowRect && _currentWindowId is not null && IsHovering(_windowRect) && !IsWindowTopmostAtMouse(_currentWindowId, _windowRect))
        {
            return false;
        }

        var clip = pointerClip ?? CurrentClipRect;
        if (_mousePosition.X < clip.X || _mousePosition.X > clip.X + clip.Width || _mousePosition.Y < clip.Y || _mousePosition.Y > clip.Y + clip.Height)
        {
            return false;
        }

        var clipped = IntersectRect(clip, rect);
        if (clipped.Width <= 0f || clipped.Height <= 0f)
        {
            return false;
        }

        var hovered = IsHovering(rect);
        if (hovered && setHovered)
        {
            _state.SetHoveredId(id);
        }

        return hovered;
    }

    private interface IButtonActivationPolicy
    {
        static abstract bool OnPress
        {
            get;
        }
    }
    private readonly struct ReleaseActivation : IButtonActivationPolicy
    {
        public static bool OnPress => false;
    }
    private readonly struct PressActivation : IButtonActivationPolicy
    {
        public static bool OnPress => true;
    }

    private bool ButtonBehavior(string id, UiRect rect, out bool hovered, out bool held)
        => ButtonBehavior<ReleaseActivation>(id, rect, out hovered, out held);

    private bool ButtonBehavior(string id, UiRect rect, out bool hovered, out bool held, UiButtonActivation activation, bool allowHit = true)
    {
        return activation switch
        {
            UiButtonActivation.Release => ButtonBehavior<ReleaseActivation>(id, rect, out hovered, out held, allowHit),
            UiButtonActivation.Press => ButtonBehavior<PressActivation>(id, rect, out hovered, out held, allowHit),
            _ => throw new ArgumentOutOfRangeException(nameof(activation)),
        };
    }

    private bool ButtonBehavior<TActivation>(string id, UiRect rect, out bool hovered, out bool held, bool allowHit = true)
        where TActivation : struct, IButtonActivationPolicy
    {
        var resolvedId = ResolveId(id);
        if ((_currentItemFlags & UiItemFlags.Disabled) != 0)
        {
            hovered = false;
            held = false;
            _lastItemId = resolvedId;
            _lastItemFlags = _currentItemFlags;
            if (_hasNextItemAllowOverlap)
            {
                _lastItemFlags |= UiItemFlags.AllowOverlap;
            }
            _hasNextItemAllowOverlap = false;
            _lastItemEdited = false;
            _lastItemToggledOpen = false;
            _lastItemToggledSelection = false;
            if (_hasNextItemSelectionUserData)
            {
                _lastItemSelectionUserData = _nextItemSelectionUserData;
                _hasLastItemSelectionUserData = true;
                _hasNextItemSelectionUserData = false;
            }
            else
            {
                _hasLastItemSelectionUserData = false;
            }
            return false;
        }
        var target = allowHit ? DirectContactPointerBounds(rect) : null;
        var pointerBounds = target?.Bounds ?? rect;
        hovered = allowHit && ItemHoverable(resolvedId, pointerBounds, pointerClip: target?.Clip);
        if (hovered)
            ClaimFocusGroupPointer(pointerBounds, target?.Clip);
        _lastItemId = resolvedId;
        _lastItemFlags = _currentItemFlags;
        if (_hasNextItemAllowOverlap)
        {
            _lastItemFlags |= UiItemFlags.AllowOverlap;
        }
        _hasNextItemAllowOverlap = false;
        _lastItemToggledSelection = false;
        if (_hasNextItemSelectionUserData)
        {
            _lastItemSelectionUserData = _nextItemSelectionUserData;
            _hasLastItemSelectionUserData = true;
            _hasNextItemSelectionUserData = false;
        }
        else
        {
            _hasLastItemSelectionUserData = false;
        }

        var shortcutPressed = false;
        if (_hasNextItemShortcut)
        {
            shortcutPressed = IsKeyChordPressed(_nextItemShortcutKey, _nextItemShortcutModifiers, _nextItemShortcutRepeat);
            _hasNextItemShortcut = false;
        }

        if (hovered && _leftMousePressed)
        {
            _state.ActiveId = resolvedId;
        }

        held = _state.ActiveId == resolvedId && _leftMouseDown;
        var pressed = TActivation.OnPress && hovered && _leftMousePressed;
        if (_state.ActiveId == resolvedId && !_leftMouseDown)
        {
            // A short click can deliver both pointer edges in one frame.
            pressed |= !TActivation.OnPress && hovered && !DirectContactCancelled;
            _state.ActiveId = null;
        }

        if (shortcutPressed)
        {
            pressed = true;
        }

        _lastItemEdited = pressed;
        _lastItemToggledOpen = false;

        if (pressed)
        {
            _requestFrame?.Invoke();
        }

        return pressed;
    }

    private int ClampCaret(string value, int caretIndex)
    {
        if (caretIndex < 0)
        {
            return 0;
        }

        if (caretIndex > value.Length)
        {
            return value.Length;
        }

        return caretIndex;
    }

    private int GetCaretIndexFromMouse(string value, float textStartX)
    {
        if (string.IsNullOrEmpty(value))
        {
            return 0;
        }

        var localX = MathF.Max(0f, _mousePosition.X - textStartX);
        return GetCaretIndexFromText(value.AsSpan(), localX);
    }

    private float MeasureTextWidth(string value, int length)
    {
        if (length <= 0 || string.IsNullOrEmpty(value))
        {
            return 0f;
        }

        var safeLength = Math.Min(length, value.Length);
        return MeasureTextWidthSpan(value.AsSpan(0, safeLength));
    }

    private float MeasureTextWidthSpan(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return 0f;
        }

        var line = text;
        var newlineIndex = line.IndexOf('\n');
        if (newlineIndex >= 0)
        {
            line = line[..newlineIndex];
        }

        if (line.IsEmpty)
        {
            return 0f;
        }

        var measured = MeasureTextInternal(line.ToString(), _textSettings, _lineHeight);
        return measured.X * (_editorTextGeometry?.AdvanceScale ?? 1);
    }

    private float MeasureMaxLineWidth(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return 0f;
        }

        var max = 0f;
        var span = value.AsSpan();
        var start = 0;
        for (var i = 0; i <= span.Length; i++)
        {
            if (i != span.Length && span[i] != '\n')
            {
                continue;
            }

            var width = MeasureTextWidthSpan(span.Slice(start, i - start));
            if (width > max)
            {
                max = width;
            }

            start = i + 1;
        }

        return max;
    }

    private static string SanitizeText(string text, bool multiline, UiTextEditBuffer? target = null, bool preserveLineBreaks = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        if (target?.ValidatesUnnormalizedInput == true)
            return text;

        if (preserveLineBreaks || target?.PreserveLineBreaks == true)
            return text.Replace("\t", TabSpacesString, StringComparison.Ordinal);

        if (multiline)
        {
            if (text.AsSpan().IndexOfAny('\r', '\t') < 0)
            {
                return text;
            }

            return text
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\r", "\n", StringComparison.Ordinal)
                .Replace("\t", TabSpacesString, StringComparison.Ordinal);
        }

        if (text.AsSpan().IndexOfAny('\r', '\n', '\t') < 0)
        {
            return text;
        }

        return text
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal)
            .Replace("\t", TabSpacesString, StringComparison.Ordinal);
    }

    private (string[] Lines, int[] Starts) GetLineInfo(string value)
    {
        if (ReferenceEquals(value, _lineInfoCacheValue) && _lineInfoCacheLines is not null && _lineInfoCacheStarts is not null)
        {
            return (_lineInfoCacheLines, _lineInfoCacheStarts);
        }

        var lines = value.Split('\n');
        var starts = new int[lines.Length];
        var index = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            starts[i] = index;
            index += lines[i].Length + 1;
        }

        _lineInfoCacheValue = value;
        _lineInfoCacheLines = lines;
        _lineInfoCacheStarts = starts;
        return (lines, starts);
    }

    private int GetCaretIndexFromMouseMultiline(string value, float textStartX, float textStartY, float lineHeight)
    {
        var (lines, starts) = GetLineInfo(value);
        var localY = _mousePosition.Y - textStartY;
        var lineIndex = Math.Clamp((int)MathF.Floor(localY / lineHeight), 0, lines.Length - 1);
        var lineText = lines[lineIndex];
        var localX = MathF.Max(0f, _mousePosition.X - textStartX);
        return starts[lineIndex] + GetCaretIndexFromText(lineText.AsSpan(), localX);
    }

    private int GetCaretIndexFromText(ReadOnlySpan<char> text, float localX)
    {
        if (text.IsEmpty)
        {
            return 0;
        }

        var index = 0;
        while (index < text.Length)
        {
            var start = index;
            var status = Rune.DecodeFromUtf16(text[start..], out var rune, out var consumed);
            if (status != OperationStatus.Done)
            {
                rune = Rune.ReplacementChar;
                consumed = Math.Max(consumed, 1);
            }

            if (rune.Value == '\n')
            {
                return start;
            }

            var next = start + consumed;
            var width = MeasureTextWidthSpan(text[..next]);
            if (width >= localX)
            {
                var prevWidth = MeasureTextWidthSpan(text[..start]);
                var charMid = prevWidth + (width - prevWidth) * 0.5f;
                return localX >= charMid ? next : start;
            }

            index = next;
        }

        return text.Length;
    }

    private int GetLineStartIndex(string value, int caretIndex)
    {
        if (caretIndex <= 0)
        {
            return 0;
        }

        var index = Math.Min(caretIndex, value.Length);
        for (var i = index - 1; i >= 0; i--)
        {
            if (value[i] == '\n')
            {
                return i + 1;
            }
        }

        return 0;
    }

    private static bool IsHangulCodepoint(int codepoint)
    {
        return (codepoint >= 0xAC00 && codepoint <= 0xD7A3)
            || (codepoint >= 0x1100 && codepoint <= 0x11FF)
            || (codepoint >= 0x3130 && codepoint <= 0x318F);
    }

    private int GetLineEndIndex(string value, int caretIndex)
    {
        if (caretIndex >= value.Length)
        {
            return value.Length;
        }

        for (var i = caretIndex; i < value.Length; i++)
        {
            if (value[i] == '\n')
            {
                return i;
            }
        }

        return value.Length;
    }

    private int MoveCaretVertical(string value, int caretIndex, int lineDelta)
    {
        var (lines, starts) = GetLineInfo(value);
        var lineIndex = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var lineStart = starts[i];
            var lineEnd = lineStart + lines[i].Length;
            if (caretIndex <= lineEnd || i == lines.Length - 1)
            {
                lineIndex = i;
                break;
            }
        }

        var column = Math.Max(0, caretIndex - starts[lineIndex]);
        var nextLine = Math.Clamp(lineIndex + lineDelta, 0, lines.Length - 1);
        var nextColumn = Math.Min(column, lines[nextLine].Length);
        return starts[nextLine] + nextColumn;
    }

    private float EnsureCaretVisibleMultiline(string value, int caretIndex, float scrollY, float viewHeight, float lineHeight)
    {
        var (lines, starts) = GetLineInfo(value);
        var lineIndex = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var lineStart = starts[i];
            var lineEnd = lineStart + lines[i].Length;
            if (caretIndex <= lineEnd || i == lines.Length - 1)
            {
                lineIndex = i;
                break;
            }
        }

        var caretY = lineIndex * lineHeight;
        var caretBottom = caretY + lineHeight;
        if (caretY < scrollY)
        {
            return caretY;
        }

        if (caretBottom > scrollY + viewHeight)
        {
            return caretBottom - viewHeight;
        }

        return scrollY;
    }

    private (float X, float Y) GetCaretPositionMultiline(string value, int caretIndex, float textStartX, float textStartY, float lineHeight)
    {
        var (lines, starts) = GetLineInfo(value);
        var lineIndex = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var lineStart = starts[i];
            var lineEnd = lineStart + lines[i].Length;
            if (caretIndex <= lineEnd || i == lines.Length - 1)
            {
                lineIndex = i;
                break;
            }
        }

        var column = Math.Max(0, caretIndex - starts[lineIndex]);
        var x = textStartX + MeasureTextWidth(lines[lineIndex], column);
        var y = textStartY + (lineIndex * lineHeight);
        return (x, y);
    }

    private float EnsureCaretVisibleHorizontal(string value, int caretIndex, float scrollX, float viewWidth)
    {
        var (caretX, _) = GetCaretPositionMultiline(value, caretIndex, 0f, 0f, _lineHeight);
        if (caretX < scrollX)
        {
            return caretX;
        }

        if (caretX > scrollX + viewWidth)
        {
            return caretX - viewWidth;
        }

        return scrollX;
    }

    private void DrawSelectionMultiline(string value, UiTextSelection selection, float textStartX, float textStartY, float lineHeight, UiRect inputRect, UiColor? color = null)
    {
        if (!selection.HasSelection)
        {
            return;
        }

        var (start, end) = GetSelectionRange(selection);
        var (lines, starts) = GetLineInfo(value);
        for (var i = 0; i < lines.Length; i++)
        {
            var lineStart = starts[i];
            var lineEnd = lineStart + lines[i].Length;
            if (end < lineStart || start > lineEnd)
            {
                continue;
            }

            var selStart = Math.Max(start, lineStart);
            var selEnd = Math.Min(end, lineEnd);
            var startX = textStartX + MeasureTextWidth(lines[i], selStart - lineStart);
            var endX = textStartX + MeasureTextWidth(lines[i], selEnd - lineStart);
            if (end > lineEnd)
            {
                endX = textStartX + MeasureTextWidth(lines[i], lines[i].Length);
            }

            var y = textStartY + (i * lineHeight);
            var rect = new UiRect(startX, y + 2f, MathF.Max(0f, endX - startX), lineHeight - 4f);
            if (rect.Width > 0f && rect.Y >= inputRect.Y && rect.Y <= inputRect.Y + inputRect.Height)
            {
                _builder.AddRectFilled(rect, color ?? _theme.InputSelectionBg, _whiteTexture, IntersectRect(CurrentClipRect, inputRect));
            }
        }
    }

    private UiTextSelection ClampSelection(UiTextSelection selection, int length, int caretIndex)
    {
        var start = Math.Clamp(selection.Start, 0, length);
        var end = Math.Clamp(selection.End, 0, length);
        if (start == end && caretIndex != start)
        {
            start = caretIndex;
            end = caretIndex;
        }

        return new UiTextSelection(start, end);
    }

    private (int Start, int End) GetSelectionRange(UiTextSelection selection)
    {
        return selection.Start <= selection.End
            ? (selection.Start, selection.End)
            : (selection.End, selection.Start);
    }

    private static bool IsWordChar(char c) => c is (>= '0' and <= '9') or (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or '_'
        || c > 127 && (char.IsLetterOrDigit(c) || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark);
    private static bool IsPunctuationChar(char c) => !IsWordChar(c) && !char.IsWhiteSpace(c);

    private int FindWordBoundaryLeft(string value, int caretIndex)
    {
        if (caretIndex <= 0 || string.IsNullOrEmpty(value))
        {
            return 0;
        }

        var i = Math.Min(caretIndex - 1, value.Length - 1);
        while (i > 0 && char.IsWhiteSpace(value[i]))
        {
            i--;
        }

        if (i <= 0)
        {
            return 0;
        }

        if (IsWordChar(value[i]))
        {
            while (i > 0 && IsWordChar(value[i - 1]))
            {
                i--;
            }

            return i;
        }

        while (i > 0 && IsPunctuationChar(value[i - 1]))
        {
            i--;
        }

        return i;
    }

    private int FindWordBoundaryRight(string value, int caretIndex)
    {
        if (caretIndex >= value.Length || string.IsNullOrEmpty(value))
        {
            return value.Length;
        }

        var i = caretIndex;
        while (i < value.Length && char.IsWhiteSpace(value[i]))
        {
            i++;
        }

        if (i >= value.Length)
        {
            return value.Length;
        }

        if (IsWordChar(value[i]))
        {
            while (i < value.Length && IsWordChar(value[i]))
            {
                i++;
            }

            return i;
        }

        while (i < value.Length && IsPunctuationChar(value[i]))
        {
            i++;
        }

        return i;
    }

    private void SelectWordAt(string value, ref int caretIndex, ref UiTextSelection selection)
    {
        if (string.IsNullOrEmpty(value))
        {
            selection = new UiTextSelection(caretIndex, caretIndex);
            return;
        }

        var index = Math.Clamp(caretIndex, 0, value.Length - 1);
        if (IsWordChar(value[index]))
        {
            var start = index;
            while (start > 0 && IsWordChar(value[start - 1]))
            {
                start--;
            }

            var end = index + 1;
            while (end < value.Length && IsWordChar(value[end]))
            {
                end++;
            }

            selection = new UiTextSelection(start, end);
            caretIndex = end;
            return;
        }

        if (IsPunctuationChar(value[index]))
        {
            var start = index;
            while (start > 0 && IsPunctuationChar(value[start - 1]))
            {
                start--;
            }

            var end = index + 1;
            while (end < value.Length && IsPunctuationChar(value[end]))
            {
                end++;
            }

            selection = new UiTextSelection(start, end);
            caretIndex = end;
            return;
        }

        selection = new UiTextSelection(caretIndex, caretIndex);
    }

    private void ApplyCaretMove(ref int caretIndex, ref UiTextSelection selection, int next, bool shift)
    {
        if (shift)
        {
            if (!selection.HasSelection)
            {
                selection = new UiTextSelection(caretIndex, caretIndex);
            }

            selection = selection with
            {
                End = next
            };
        }
        else
        {
            selection = new UiTextSelection(next, next);
        }

        caretIndex = next;
    }

    private bool DeleteSelection(ref string value, ref int caretIndex, ref UiTextSelection selection)
    {
        if (!selection.HasSelection)
        {
            return false;
        }

        var (start, end) = GetSelectionRange(selection);
        value = ReplaceRange(value, start, end - start, string.Empty);
        caretIndex = start;
        selection = new UiTextSelection(start, start);
        return true;
    }

    private bool DeleteSelection(ref UiTextEditBuffer buffer, ref string text, ref int caretIndex, ref UiTextSelection selection)
    {
        if (!selection.HasSelection)
        {
            return false;
        }

        var (start, end) = GetSelectionRange(selection);
        return ApplyUserTextChange(buffer, ref text, ref caretIndex, ref selection, start, end, string.Empty);
    }

    private bool InsertText(ref string value, ref int caretIndex, ref UiTextSelection selection, string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var (start, end) = GetSelectionRange(selection);
        var selectionLength = selection.HasSelection ? end - start : 0;
        var allowed = Math.Max(0, maxLength - (value.Length - selectionLength));
        if (allowed <= 0)
        {
            return false;
        }

        if (text.Length > allowed)
        {
            text = text[..GetTextElementPrefixLength(text, allowed)];
            if (text.Length == 0)
                return false;
        }

        var insertPos = selection.HasSelection ? start : caretIndex;
        value = ReplaceRange(value, insertPos, selectionLength, text);
        caretIndex = insertPos + text.Length;
        selection = new UiTextSelection(caretIndex, caretIndex);
        return true;
    }

    private bool InsertText(ref UiTextEditBuffer buffer, ref string text, ref int caretIndex, ref UiTextSelection selection, string insert, int maxLength)
    {
        if (string.IsNullOrEmpty(insert))
        {
            return false;
        }

        var (start, end) = GetSelectionRange(selection);
        var selectionLength = selection.HasSelection ? end - start : 0;
        var insertPos = selection.HasSelection ? start : caretIndex;
        if (buffer.HasInputTransformation)
            return ApplyUserTextChange(buffer, ref text, ref caretIndex, ref selection, insertPos, insertPos + selectionLength, insert);
        var allowed = Math.Max(0, maxLength - (text.Length - selectionLength));
        if (allowed <= 0)
        {
            return false;
        }

        if (insert.Length > allowed)
        {
            insert = insert[..GetTextElementPrefixLength(insert, allowed, buffer.SeparatesCrLf)];
            if (insert.Length == 0)
                return false;
        }

        return ApplyUserTextChange(buffer, ref text, ref caretIndex, ref selection, insertPos, insertPos + selectionLength, insert);
    }

    private static bool ApplyUserTextChange(UiTextEditBuffer buffer, ref string text, ref int caretIndex,
        ref UiTextSelection selection, int start, int end, string replacement, IUiClipboard? cut = null, bool displayClipboard = false)
    {
        if (buffer.HasInputTransformation)
        {
            if (buffer.TransformInput(text, selection, start, end, replacement) is not { } edit)
                return false;
            cut?.SetText(ClipboardText(buffer, text, start, end, displayClipboard));
            buffer.Sync(edit.Text);
            text = edit.Text;
            selection = edit.Selection;
            caretIndex = selection.End;
            return true;
        }
        cut?.SetText(ClipboardText(buffer, text, start, end, displayClipboard));
        buffer.Replace(start, end - start, replacement);
        text = buffer.Text;
        caretIndex = start + replacement.Length;
        selection = new UiTextSelection(caretIndex, caretIndex);
        return true;
    }

    private static string ClipboardText(UiTextEditBuffer buffer, string text, int start, int end, bool display)
    {
        if (!display || buffer.GetDisplayProjection(text) is not { } projection)
            return text[start..end];
        var range = projection.Display(new UiTextSelection(start, end));
        return projection.PublishedText[range.Start..range.End];
    }

    private static int GetTextElementPrefixLength(string text, int maximum, bool separateCrLf = false)
    {
        var length = 0;
        while (length < text.Length)
        {
            var elementLength = separateCrLf && text[length] == '\r' ? 1 : StringInfo.GetNextTextElementLength(text.AsSpan(length));
            if (elementLength > maximum - length)
                break;
            length += elementLength;
        }
        return length;
    }

    private static string ReplaceRange(string value, int start, int length, string insert)
    {
        var newLength = value.Length - length + insert.Length;
        return string.Create(newLength, (value, start, length, insert), static (span, state) =>
        {
            var (source, s, len, ins) = state;
            source.AsSpan(0, s).CopyTo(span);
            ins.AsSpan().CopyTo(span[s..]);
            source.AsSpan(s + len).CopyTo(span[(s + ins.Length)..]);
        });
    }

    private int GetShiftLineDownTarget(string value, int caretIndex)
    {
        var (lines, starts) = GetLineInfo(value);
        var lineIndex = FindLineIndex(lines, starts, caretIndex);
        if (lineIndex >= lines.Length - 1)
        {
            return value.Length;
        }

        return MoveCaretVertical(value, caretIndex, 1);
    }

    private int GetShiftLineUpTarget(string value, int caretIndex)
    {
        var (lines, starts) = GetLineInfo(value);
        var lineIndex = FindLineIndex(lines, starts, caretIndex);
        if (lineIndex <= 0)
        {
            return 0;
        }

        return MoveCaretVertical(value, caretIndex, -1);
    }

    private static int FindLineIndex(string[] lines, int[] starts, int caretIndex)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            var lineEnd = starts[i] + lines[i].Length;
            if (caretIndex <= lineEnd || i == lines.Length - 1)
            {
                return i;
            }
        }

        return 0;
    }

    private static bool IsRepeatableKey(UiKey key)
    {
        return key is UiKey.Backspace or UiKey.Delete or UiKey.LeftArrow or UiKey.RightArrow or UiKey.UpArrow or UiKey.DownArrow or UiKey.Home or UiKey.End or UiKey.PageUp or UiKey.PageDown;
    }

    private bool IsCaretBlinkOn()
    {
        const double blinkIntervalSeconds = 0.5;
        var elapsed = _state.TimeSeconds - _state.CaretBlinkStartSeconds;
        if (elapsed <= 0)
        {
            return true;
        }
        return ((int)Math.Floor(elapsed / blinkIntervalSeconds) & 1) == 0;
    }

    private void GetImeFontMetrics(string value, int caretIndex, out float pixelHeight, out float pixelWidth)
    {
        _ = value;
        _ = caretIndex;

        pixelHeight = MathF.Max(1f, GetFontSize());
        pixelWidth = 0f;
    }

    private void ResetCaretBlink()
    {
        _state.ResetCaretBlink();
    }

    private bool HasKeyDownEventThisFrame(UiKey key, bool includeRepeats = true)
    {
        foreach (var keyEvent in _keyEvents)
        {
            if (keyEvent.IsDown && keyEvent.Key == key && (includeRepeats || !keyEvent.IsRepeat))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsRepeatTriggered(UiKey key)
    {
        if (_state.KeyRepeatSource == UiKeyRepeatSource.Platform)
            return false;
        if (HasKeyDownEventThisFrame(key))
        {
            if (!_state.HasRepeatTime(key))
                _state.SetRepeatTime(key, _state.InputTimeSeconds + _keyRepeatDelaySeconds);
            return false;
        }

        if (!_state.IsKeyDown(key))
        {
            _state.ClearRepeatTime(key);
            return false;
        }

        var now = _state.InputTimeSeconds;
        if (!_state.TryGetRepeatTime(key, out var nextTime))
        {
            _state.SetRepeatTime(key, now + _keyRepeatDelaySeconds);
            return false;
        }

        if (now >= nextTime)
        {
            _state.SetRepeatTime(key, now + _keyRepeatRateSeconds);
            return true;
        }

        return false;
    }

    private bool HandleRepeatSingleLine(UiTextEditBuffer buffer, ref string text, ref int caretIndex,
        ref UiTextSelection selection, bool readOnly = false) =>
        HandleRepeatSingleLine(buffer, ref text, ref caretIndex, ref selection, out _, readOnly);

    private bool HandleRepeatSingleLine(UiTextEditBuffer buffer, ref string text, ref int caretIndex,
        ref UiTextSelection selection, out bool navigated, bool readOnly = false)
    {
        navigated = false;
        var changed = false;
        var ctrl = (_state.Modifiers & KeyModifiers.Ctrl) != 0;
        var shift = (_state.Modifiers & KeyModifiers.Shift) != 0;

        if (!readOnly && IsRepeatTriggered(UiKey.Backspace))
        {
            if (selection.HasSelection)
            {
                changed |= DeleteSelection(ref buffer, ref text, ref caretIndex, ref selection);
            }
            else if (caretIndex > 0)
            {
                var previous = ctrl ? buffer.SnapTextElement(FindWordBoundaryLeft(text, caretIndex))
                    : buffer.PreviousTextElement(caretIndex);
                changed |= ApplyUserTextChange(buffer, ref text, ref caretIndex, ref selection, previous, caretIndex, string.Empty);
            }
        }

        NormalizeSingleLineElements(buffer, ref caretIndex, ref selection, forward: changed);
        if (!readOnly && IsRepeatTriggered(UiKey.Delete))
        {
            if (selection.HasSelection)
            {
                changed |= DeleteSelection(ref buffer, ref text, ref caretIndex, ref selection);
            }
            else if (caretIndex < text.Length)
            {
                var next = ctrl ? buffer.SnapTextElement(FindWordBoundaryRight(text, caretIndex), forward: true)
                    : buffer.NextTextElement(caretIndex);
                changed |= ApplyUserTextChange(buffer, ref text, ref caretIndex, ref selection, caretIndex, next, string.Empty);
            }
        }

        NormalizeSingleLineElements(buffer, ref caretIndex, ref selection, forward: changed);
        if (IsRepeatTriggered(UiKey.LeftArrow))
        {
            navigated = true;
            var next = MoveSingleLineHorizontal(buffer, text, caretIndex, selection, ctrl, shift, right: false);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.RightArrow))
        {
            navigated = true;
            var next = MoveSingleLineHorizontal(buffer, text, caretIndex, selection, ctrl, shift, right: true);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.Home))
        {
            navigated = true;
            buffer.SingleLine.ClearAffinity();
            var next = ctrl ? 0 : buffer.SnapTextElement(GetLineStartIndex(text, caretIndex));
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.End))
        {
            navigated = true;
            MoveSingleLineEnd(buffer, text, ref caretIndex, ref selection, ctrl, shift);
        }

        return changed;
    }

    private bool HandleRepeatMultiline(UiTextEditBuffer buffer, ref string text, ref int caretIndex,
        ref UiTextSelection selection, float inputHeight, float lineHeight, out bool navigated,
        UiVisualTextLines? visual = null, bool readOnly = false)
    {
        navigated = false;
        NormalizeMultilineElements(buffer, ref caretIndex, ref selection, visual);
        var changed = false;
        var ctrl = (_state.Modifiers & KeyModifiers.Ctrl) != 0;
        var shift = (_state.Modifiers & KeyModifiers.Shift) != 0;

        if (!readOnly && IsRepeatTriggered(UiKey.Backspace))
        {
            if (selection.HasSelection)
            {
                changed |= DeleteSelection(ref buffer, ref text, ref caretIndex, ref selection);
            }
            else if (caretIndex > 0)
            {
                var previous = ctrl ? buffer.SnapTextElement(FindWordBoundaryLeft(text, caretIndex))
                    : visual?.Previous(caretIndex) ?? buffer.PreviousTextElement(caretIndex);
                changed |= ApplyUserTextChange(buffer, ref text, ref caretIndex, ref selection, previous, caretIndex, string.Empty);
            }
        }

        NormalizeMultilineElements(buffer, ref caretIndex, ref selection, visual, forward: changed);
        if (!readOnly && IsRepeatTriggered(UiKey.Delete))
        {
            if (selection.HasSelection)
            {
                changed |= DeleteSelection(ref buffer, ref text, ref caretIndex, ref selection);
            }
            else if (caretIndex < text.Length)
            {
                var next = ctrl ? buffer.SnapTextElement(FindWordBoundaryRight(text, caretIndex), forward: true)
                    : visual?.Next(caretIndex) ?? buffer.NextTextElement(caretIndex);
                changed |= ApplyUserTextChange(buffer, ref text, ref caretIndex, ref selection, caretIndex, next, string.Empty);
            }
        }

        NormalizeMultilineElements(buffer, ref caretIndex, ref selection, visual, forward: changed);
        if (IsRepeatTriggered(UiKey.LeftArrow))
        {
            navigated = true;
            var next = MoveMultilineHorizontal(buffer, text, caretIndex, selection, visual, ctrl, shift, right: false);
            next = visual is not null ? visual.Snap(next) : buffer.SnapTextElement(next);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.RightArrow))
        {
            navigated = true;
            var next = MoveMultilineHorizontal(buffer, text, caretIndex, selection, visual, ctrl, shift, right: true);
            next = visual is not null ? visual.SnapUp(next) : buffer.SnapTextElement(next, forward: true);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.UpArrow))
        {
            navigated = true;
            var next = visual is not null ? visual.MoveVertical(caretIndex, -1)
                : shift ? GetShiftLineUpTarget(text, caretIndex) : MoveCaretVertical(text, caretIndex, -1);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.DownArrow))
        {
            navigated = true;
            var next = visual is not null ? visual.MoveVertical(caretIndex, 1, extendSelection: shift)
                : shift ? GetShiftLineDownTarget(text, caretIndex) : MoveCaretVertical(text, caretIndex, 1);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.Home))
        {
            navigated = true;
            if (ctrl)
                visual?.ClearAffinity();
            var next = ctrl ? 0 : visual?.Home(caretIndex) ?? GetLineStartIndex(text, caretIndex);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.End))
        {
            navigated = true;
            if (ctrl)
                visual?.ClearAffinity();
            var next = ctrl ? text.Length : visual?.End(caretIndex) ?? GetLineEndIndex(text, caretIndex);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.PageUp))
        {
            navigated = true;
            var visibleLines = Math.Max(1, (int)MathF.Floor((inputHeight - 8f) / lineHeight));
            var next = visual?.MoveVertical(caretIndex, -visibleLines) ?? MoveCaretVertical(text, caretIndex, -visibleLines);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        if (IsRepeatTriggered(UiKey.PageDown))
        {
            navigated = true;
            var visibleLines = Math.Max(1, (int)MathF.Floor((inputHeight - 8f) / lineHeight));
            var next = visual?.MoveVertical(caretIndex, visibleLines) ?? MoveCaretVertical(text, caretIndex, visibleLines);
            ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        }

        return changed;
    }

    private IUiClipboard GetClipboardOrThrow()
    {
        return _clipboard ?? throw new InvalidOperationException("Clipboard is not configured.");
    }

    private readonly record struct UiLayoutState(UiVector2 Cursor, bool IsRow, float RowMaxHeight, float LineStartX, float WrapWidth = 0);
    private readonly record struct UiListBoxState(string Id, UiRect Rect, float ScrollY);
    private bool HasCurrentChild => _childStack.Count > 0 &&
        string.Equals(_childStack.Peek().WindowId, _currentWindowId, StringComparison.Ordinal);
    private readonly record struct UiChildState(
        string Id,
        string? WindowId,
        UiRect Rect,
        UiVector2 Cursor,
        float ScrollY,
        float ScrollX,
        float ContentMaxX,
        UiVector2 LastItemPos,
        UiVector2 LastItemSize,
        string? LastItemId,
        UiItemFlags LastItemFlags,
        bool ColumnsActive,
        int ColumnsCount,
        int ColumnsIndex,
        float ColumnsStartX,
        float ColumnsStartY,
        float ColumnsWidth,
        float ColumnsMaxY,
        float[] ColumnYs,
        float[] ColumnWidths,
        string AccessibilityParent,
        string AccessibilityLabel,
        UiRect EnclosingClip,
        bool CoalesceDocumentScrollInputs)
    {
        internal ulong TextDragScrollRevision { get; init; }
        internal bool HorizontalScroll { get; init; }
        internal float ContentRightInset { get; init; }
    }
    private readonly record struct UiMenuState(
        string Id,
        string MenuSetKey,
        string SubmenuSetKey,
        UiRect ButtonRect,
        UiRect PopupRect,
        UiVector2 StartPos,
        float MinContentWidth,
        float MaxContentWidth
    );
    private readonly record struct UiPopupState(string Id, UiRect Rect, int Tier);
}
