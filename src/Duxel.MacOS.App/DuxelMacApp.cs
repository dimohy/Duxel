using System.Runtime.CompilerServices;
using Duxel.App;
using Duxel.Core;

namespace Duxel.MacOS.App;

/// <summary>Opens a native AppKit window and runs Duxel's desktop session on Metal.</summary>
public static class DuxelMacApp
{
    [ModuleInitializer]
    internal static void RegisterPlatformRunner()
    {
        if (OperatingSystem.IsMacOS()) DuxelApp.RegisterRunner(Run);
    }

    /// <summary>Use the locally installed system UI fonts, with automatic Core Text fallback.</summary>
    public static DuxelFontOptions SystemFonts { get; } = new()
    {
        PrimaryFontPath = MacTextBackend.SystemFace, SecondaryFontPath = null,
        Typography = MacTextBackend.Fonts
    };

    /// <summary>Core Text contours and system fallback for SVG and other vector documents.</summary>
    public static IPlatformVectorTextBackend VectorText => MacTextBackend.Shared;

    public static void Run(IUiView root, string title = "Duxel", int width = 1280, int height = 720, bool vsync = true)
        => Run(DuxelApp.Options(root, title, width, height, vsync));

    public static void Run(DuxelAppOptions options) => Run(options, DuxelApp.PrimarySession);

    public static void Run(DuxelAppOptions options, DuxelAppSession session)
    {
        if (!OperatingSystem.IsMacOS()) throw new PlatformNotSupportedException("DuxelMacApp requires macOS.");
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(session);
        var window = options.Window;
        if (window.ExcludeFromCapture || window.UseDuxelTitleBar || !window.IntegrateSystemChrome
            || window.TitleBarMode is not (DuxelTitleBarMode.Default or DuxelTitleBarMode.System)
            || window.OwnerWindowHandle != 0 || window.CenterOnOwner || window.Tray.Enabled)
            throw new NotSupportedException("The AppKit host requires a standard, standalone system window.");
        var fonts = options.Font;
        var defaults = new DuxelFontOptions();
        if (fonts.PrimaryFontPath == defaults.PrimaryFontPath)
        {
            fonts = fonts with
            {
                PrimaryFontPath = SystemFonts.PrimaryFontPath,
                SecondaryFontPath = fonts.SecondaryFontPath == defaults.SecondaryFontPath ? null : fonts.SecondaryFontPath,
                Typography = fonts.Typography == defaults.Typography ? SystemFonts.Typography : fonts.Typography
            };
        }
        using var platform = new MacPlatformBackend(window, session.RequestFrame);
        window.WindowCreated?.Invoke(platform.Handle);
        session.RunWithPlatformRenderer(options with
        {
            Font = fonts, ImageDecoder = options.ImageDecoder ?? MacImageDecoder.Shared,
            Clipboard = options.ClipboardFactory is null ? options.Clipboard ?? platform : options.Clipboard
        }, platform);
    }
}
