using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Duxel.Core;

[assembly: SupportedOSPlatform("browser")]

namespace Duxel.Browser;

/// <summary>The lifetime of one Duxel screen in a browser tab. The page owns the animation clock.</summary>
public static partial class BrowserApp
{
    private static readonly BrowserInput Input = new();
    private static UiContext? _context;
    private static UiScreen? _screen;
    private static double _previousTime = -1;
    private static bool _continuous;
    private static Func<bool>? _animate;
    private static float _fontSize;
    private static UiRelativePointer? _relative;

    public static UiTypographyFonts Typography { get; } = new("system", "system:600", "system:700")
    {
        Medium = "system:500", Monospace = "mono", Italic = "system:italic",
        SemiboldItalic = "system:600:italic", BoldItalic = "system:700:italic"
    };
    private static readonly BrowserText TextBackend = new();
    public static IPlatformVectorTextBackend Text => TextBackend;
    public static IUiImageDecoder Images { get; } = new BrowserImages();

    /// <summary>Set up the browser services after the loader mounts the app's data files.</summary>
    public static void Initialize()
    {
        InstallPlatformServices();
        TextBackend.FontsChanged();
    }

    private static void InstallPlatformServices()
    {
        IcuUnicode.Browser = new BrowserUnicode();
        UiLocalTime.BrowserOffsetMinutes = UtcOffsetMinutes;
        UiImageTexture.ImageDecoder = Images;
    }

    /// <summary>
    /// Request resources/NAME once, relative to the published site. Returns false while pending and schedules
    /// a frame on completion. Open successful downloads with OpenResource. Errors surface as IOException.
    /// </summary>
    public static bool RequestResource(string name)
    {
        var path = ResourcePath(name);
        if (File.Exists(path)) return true;
        if (FetchResource(name) < 0) throw new IOException($"Cannot download browser resource '{name}'.");
        return false;
    }

    [JSImport("fetchResource", "duxel")]
    private static partial int FetchResource(string name);

    /// <summary>Open a packaged or downloaded resource in this tab.</summary>
    public static Stream OpenResource(string name) => File.OpenRead(ResourcePath(name));

    private static string ResourcePath(string name)
    {
        if (string.IsNullOrEmpty(name) || name is "." or ".." || name.AsSpan().IndexOfAny('/', '\\', '\0') >= 0)
            throw new ArgumentException("Use a single resource name.", nameof(name));
        return "/.duxel/" + name;
    }

    /// <summary>Start a screen. Return from Main after this call. Use continuous rendering for simulations.</summary>
    public static void Run(UiScreen screen, bool continuous = false, Action<UiContext>? configure = null,
        float fontSize = 16, Func<bool>? animate = null, UiRelativePointer? relativePointer = null)
    {
        ArgumentNullException.ThrowIfNull(screen);
        if (_context is not null)
            throw new InvalidOperationException("The page already owns a Duxel screen.");
        InstallPlatformServices();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fontSize);
        if (!float.IsFinite(fontSize)) throw new ArgumentOutOfRangeException(nameof(fontSize));

        // Canvas supplies the rasters, but immediate-mode layout still needs the
        // base font's line box, including on empty lines. Measure at a large em
        // so that the browser's integer pixel rounding does not add up over rows.
        const float em = 2048;
        if (!TextBackend.TryGetFontMetrics(Typography.Regular, em, out var metrics))
            throw new InvalidOperationException("Could not measure the browser's default font.");
        var unit = fontSize / em;
        var atlas = new UiFontAtlas(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255],
            new Dictionary<int, UiGlyphInfo>(), new Dictionary<uint, float>(),
            metrics.Ascent * unit, -metrics.Descent * unit, metrics.LineGap * unit, -1);
        var context = new UiContext(atlas, new(1), new(2))
        {
            QueryTextureFeatures = static () => BrowserRenderer.Features
        };
        context.SetDesign(UiCompiledDesign.Windows11Dark);
        context.SetPlatformTextBackend((BrowserText)Text);
        context.SetDirectTextPrimaryFontPath(Typography.Regular);
        context.SetDirectTextEnabled(true);
        context.SetTypographyFonts(Typography);
        context.SetClipboard(Input);
        context.SetImeHandler(Input);
        context.SetRequestFrameCallback(RequestFrame);
        context.State.PendingBackdropFilters = [];
        configure?.Invoke(context);
        _screen = screen;
        _context = context;
        _continuous = continuous;
        _fontSize = fontSize;
        _animate = animate;
        _relative = relativePointer;
    }

    /// <returns>Milliseconds until the app wants its next frame, 0 to continue at once, or -1 to wait for an event.</returns>
    internal static double Frame(double time, double width, double height, double density, double idle,
        bool inactive, bool reduceMotion)
    {
        var context = _context ?? throw new InvalidOperationException("Call BrowserApp.Run from Main.");
        var size = new UiVector2((float)width, (float)height);
        var scale = (float)density;
        var delta = _previousTime < 0 ? 1f / 60 : (float)Math.Clamp((time - _previousTime) * .001, .0001, _continuous ? .25 : 60);
        _previousTime = time;
        context.SetContentScale(scale);
        context.SetDirectTextBaseFontSize(_fontSize * scale);
        var frame = new UiFrameInfo(delta, size, new(scale, scale))
        {
            InputDevices = UiInputDevices.Keyboard | UiInputDevices.Mouse, IsWindowInactive = inactive,
            SupportsBackdropFilters = true,
            IdleWaitSeconds = Math.Clamp(idle, 0, delta), PrefersReducedMotion = reduceMotion
        };
        Input.BeginFrame(context, frame, new(0, 0, size.X, size.Y));
        try { context.Render(_screen!); }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            throw;
        }
        using var draw = context.GetDrawData();
        var state = context.State;
        // Use exactly the integer pixel extent chosen for the HTML canvas.
        var pixels = new UiVector2(Math.Max(1, (float)Math.Floor(width * density + .5)),
            Math.Max(1, (float)Math.Floor(height * density + .5)));
        state.RendererFrameMetrics = BrowserRenderer.Draw(draw, context.GetStyle().WindowBg, state.VSync, pixels, state.GpuTimingRequested);
        if (state.PendingBackdropFilters is { Count: > 0 } pending)
            BrowserRenderer.PrepareFilters(pending);
        SetCursor((int)state.MouseCursor, Input.Editing && state.HasActiveTextInput(), state.VSync, state.TargetFrameRate);
        if (_continuous || _animate?.Invoke() == true) return 0;
        int wait = state.GetScheduledFrameWaitMilliseconds(state.TimeSeconds);
        // The rounding of the wait would add up over the frames of an animation.
        if (wait > 0 && state.NextScheduledFrameTimeSeconds is { } next) return Math.Min(wait, (next - state.TimeSeconds) * 1000);
        // Meshes that have left the picture must not stay on the GPU because nothing else happens.
        return wait < 0 ? BrowserRenderer.NextTrim() : wait;
    }

    internal static void Pointer(double x, double y, int buttons, double wheelX, double wheelY, int modifiers, bool touch)
        => Input.Pointer(new((float)x, (float)y), buttons, (float)wheelX, (float)wheelY, (KeyModifiers)modifiers, touch);

    internal static void CancelPointer() => Input.CancelPointer();

    internal static bool BeginRelative()
    {
        if (_relative is not { Enabled: true }) return false;
        _relative.Begin();
        return true;
    }

    internal static void MoveRelative(int x, int y) => _relative?.Move(x, y);

    internal static void EndRelative(bool cancelled) => _relative?.End(cancelled);

    internal static void Key(string code, bool down, int modifiers, bool repeat)
        => Input.Key(code, down, (KeyModifiers)modifiers, repeat);

    internal static void InsertText(string text, bool paste) => Input.Insert(text, paste);

    internal static void Compose(string text) => Input.Preedit = text.Length == 0 ? null : text;

    internal static void Blur() => Input.Blur();

    internal static void Close()
    {
        if (_screen is IDisposable disposable) disposable.Dispose();
        _context?.Dispose();
        _context = null;
        _screen = null;
        _relative = null;
    }

    [JSImport("utcOffsetMinutes", "duxel")]
    private static partial int UtcOffsetMinutes(double unixMilliseconds);

    [JSImport("requestFrame", "duxel")]
    public static partial void RequestFrame();

    [JSImport("setCursor", "duxel")]
    private static partial void SetCursor(int cursor, bool textInput, bool sync, int targetFrameRate);
}

internal sealed partial class BrowserImages : IUiImageDecoder
{
    internal static bool Supports(string path)
        => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".bmp" or ".gif" or ".jpg" or ".jpeg" or ".ico" or ".webp";

    public bool CanDecode(string path) => Supports(path) && Dimension(Path.GetFullPath(path), false) > 0;

    public UiImageData Decode(string path)
    {
        var key = Path.GetFullPath(path);
        int width = Dimension(key, false), height = Dimension(key, true);
        if (width <= 0 || height <= 0)
            throw new FileNotFoundException("Package the image under DuxelAssets/ before publishing.", path);
        return new(width, height, Pixels(key));
    }

    [JSImport("imageDimension", "duxel")]
    private static partial int Dimension(string path, bool height);

    [JSImport("imagePixels", "duxel")]
    private static partial byte[] Pixels(string path);
}
