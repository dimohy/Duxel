using System.Reflection;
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
    public static IPlatformVectorTextBackend Text { get; } = new BrowserText();
    public static IUiImageDecoder Images { get; } = new BrowserImages();

    /// <summary>Mount embedded resources under DuxelAssets/ in the tab's virtual file system before opening a screen.</summary>
    public static async Task MountAssetsAsync(Assembly assembly)
    {
        IcuUnicode.Browser = new BrowserUnicode();
        const string prefix = "DuxelAssets/";
        var pending = new List<Task>();
        foreach (var name in assembly.GetManifestResourceNames())
        {
            var logical = name.Replace('\\', '/');
            if (!logical.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            var relative = logical[prefix.Length..];
            if (relative.Split('/').Any(part => part is "" or "." or ".."))
                throw new InvalidDataException($"Invalid browser resource path {relative}.");
            var path = Path.Combine(AppContext.BaseDirectory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var resource = assembly.GetManifestResourceStream(name)!;
            var bytes = new byte[checked((int)resource.Length)];
            resource.ReadExactly(bytes);
            File.WriteAllBytes(path, bytes);
            if (BrowserImages.Supports(path) || Path.GetExtension(path).ToLowerInvariant() is ".otf" or ".ttf" or ".woff2")
                pending.Add(LoadAsset(path, bytes));
            if (pending.Count >= 8)
            {
                await Task.WhenAll(pending);
                pending.Clear();
            }
        }
        await Task.WhenAll(pending);
        UiImageTexture.ImageDecoder = Images;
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

    [JSExport]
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
        SetCursor((int)state.MouseCursor, state.HasActiveTextInput(), state.VSync);
        return _continuous || _animate?.Invoke() == true ? 0 : state.GetScheduledFrameWaitMilliseconds(state.TimeSeconds);
    }

    [JSExport]
    internal static void Pointer(double x, double y, int buttons, double wheelX, double wheelY, int modifiers, bool touch)
        => Input.Pointer(new((float)x, (float)y), buttons, (float)wheelX, (float)wheelY, (KeyModifiers)modifiers, touch);

    [JSExport]
    internal static bool BeginRelative()
    {
        if (_relative is not { Enabled: true }) return false;
        _relative.Begin();
        return true;
    }

    [JSExport]
    internal static void MoveRelative(int x, int y) => _relative?.Move(x, y);

    [JSExport]
    internal static void EndRelative(bool cancelled) => _relative?.End(cancelled);

    [JSExport]
    internal static void Key(string code, bool down, int modifiers, bool repeat)
        => Input.Key(code, down, (KeyModifiers)modifiers, repeat);

    [JSExport]
    internal static void InsertText(string text, bool paste) => Input.Insert(text, paste);

    [JSExport]
    internal static void Compose(string text) => Input.Preedit = text.Length == 0 ? null : text;

    [JSExport]
    internal static void Blur() => Input.Blur();

    // A snapshot is built only on demand. Do not expose the contents of password fields.
    [JSExport]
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

    [JSExport]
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

    [JSImport("loadAsset", "duxel")]
    private static partial Task LoadAsset(string path, byte[] bytes);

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
            throw new FileNotFoundException("Embed the image under DuxelAssets/ before mounting it.", path);
        return new(width, height, Pixels(key));
    }

    [JSImport("imageDimension", "duxel")]
    private static partial int Dimension(string path, bool height);

    [JSImport("imagePixels", "duxel")]
    private static partial byte[] Pixels(string path);
}
