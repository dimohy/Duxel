using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Duxel.Core;

[assembly: SupportedOSPlatform("browser")]

namespace Duxel.Browser;

/// <summary>The lifetime of one Duxel screen in a browser tab. The page owns the animation clock.</summary>
public static partial class BrowserApp
{
    private static readonly BrowserInput Input = new();
    private static UiContext? _context;
    private static UiScreen? _screen;
    private static UiAccessibilityTree? _tree;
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
        IcuUnicode.Browser = new BrowserUnicode();
        TextBackend.FontsChanged();
        UiImageTexture.ImageDecoder = Images;
    }

    /// <summary>Open a named resource packaged at build time, without loading an assembly.</summary>
    public static Stream OpenResource(string name)
    {
        if (string.IsNullOrEmpty(name) || name is "." or ".." || name.AsSpan().IndexOfAny('/', '\\', '\0') >= 0)
            throw new ArgumentException("Use a single resource name.", nameof(name));
        return File.OpenRead("/.duxel/" + name);
    }

    /// <summary>Start a screen. Return from Main after this call. Use continuous rendering for simulations.</summary>
    public static void Run(UiScreen screen, bool continuous = false, Action<UiContext>? configure = null,
        float fontSize = 16, Func<bool>? animate = null, UiRelativePointer? relativePointer = null)
    {
        ArgumentNullException.ThrowIfNull(screen);
        if (_context is not null)
            throw new InvalidOperationException("The page already owns a Duxel screen.");
        UiImageTexture.ImageDecoder = Images;
        var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        context.SetDesign(UiCompiledDesign.Windows11Dark);
        IcuUnicode.Browser = new BrowserUnicode();
        context.SetPlatformTextBackend((BrowserText)Text);
        context.SetDirectTextPrimaryFontPath(Typography.Regular);
        context.SetDirectTextEnabled(true);
        context.SetTypographyFonts(Typography);
        context.SetClipboard(Input);
        context.SetImeHandler(Input);
        context.SetRequestFrameCallback(RequestFrame);
        _tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(_tree);
        configure?.Invoke(context);
        _screen = screen;
        _context = context;
        _continuous = continuous;
        _fontSize = fontSize;
        _animate = animate;
        _relative = relativePointer;
    }

    internal static int Frame(double time, double width, double height, double density, double idle,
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
        state.RendererFrameMetrics = BrowserRenderer.Draw(draw, context.GetStyle().WindowBg, state.VSync);
        SetCursor((int)state.MouseCursor, Input.Editing && state.HasActiveTextInput(), state.VSync);
        return _continuous || _animate?.Invoke() == true ? 0 : state.GetScheduledFrameWaitMilliseconds(state.TimeSeconds);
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

    // A snapshot is built only on demand. Do not expose the contents of password fields.
    internal static string Semantics()
    {
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartArray();
            foreach (var element in _tree!.CaptureSnapshot().Elements)
            {
                var node = element.Node;
                if (node.Offscreen) continue;
                json.WriteStartObject();
                json.WriteString("role", node.Role.ToString());
                json.WriteString("name", node.Name);
                if (!node.IsPassword) json.WriteString("value", node.Value);
                json.WriteBoolean("focus", node.Focused);
                json.WriteBoolean("enabled", node.Enabled);
                if (node.Scroll is { } scroll)
                {
                    json.WriteNumber("scrollX", scroll.Offset.X);
                    json.WriteNumber("scrollY", scroll.Offset.Y);
                }
                if (!node.IsPassword && node.TextInfo is { } text)
                {
                    json.WriteNumber("anchor", text.AnchorUtf16);
                    json.WriteNumber("caret", text.CaretUtf16);
                    json.WriteBoolean("readOnly", node.ReadOnly);
                }
                json.WriteNumber("x", node.Bounds.X);
                json.WriteNumber("y", node.Bounds.Y);
                json.WriteNumber("w", node.Bounds.Width);
                json.WriteNumber("h", node.Bounds.Height);
                json.WriteEndObject();
            }
            json.WriteEndArray();
        }
        return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
    }

    internal static void Close()
    {
        if (_screen is IDisposable disposable) disposable.Dispose();
        _context?.Dispose();
        _tree?.Dispose();
        _context = null;
        _screen = null;
        _tree = null;
        _relative = null;
    }

    [JSImport("requestFrame", "duxel")]
    public static partial void RequestFrame();

    [JSImport("setCursor", "duxel")]
    private static partial void SetCursor(int cursor, bool textInput, bool sync);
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
