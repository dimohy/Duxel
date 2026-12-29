using System.Runtime.InteropServices;
using Duxel.Core;
using Duxel.Platform.Windows;

internal static partial class PresentationTestPlatform
{
    internal static IPlatformBackend Create() => Create(320, 240);

    internal static WindowsPlatformBackend Create(int width, int height, bool orderedInput = false)
        => new(CreateOptions(width, height, orderedInput));

    // Pixel samplers index readbacks using these dimensions, independent of monitor scale.
    internal static WindowsPlatformBackend CreatePixelSized(int width, int height, bool orderedInput = false)
    {
        var platform = WindowsPlatformBackend.CreatePixelSizedValidationWindow(CreateOptions(width, height, orderedInput));
        var actual = platform.FramebufferSize;
        if (actual == new PlatformSize(width, height))
            return platform;
        platform.Dispose();
        throw new InvalidOperationException($"Expected a {width}x{height} pixel framebuffer, got {actual.Width}x{actual.Height}.");
    }

    private static WindowsPlatformBackendOptions CreateOptions(int width, int height, bool orderedInput) => new()
    {
        Width = width,
        Height = height,
        Title = "Duxel owned presentation pixel fixture",
        VSync = false,
        EnableOrderedInput = orderedInput,
        KeyRepeatSettingsProvider = new WindowsKeyRepeatSettingsProvider(),
        TrayOptions = new()
    };

    internal static void ConfigureFonts(UiContext context, IPlatformBackend platform)
        => ConfigureFonts(context);

    internal static void ConfigureFonts(UiContext context) => ControlFontFixture.Configure(context);

    internal static nint WheelScreenPoint(nint window, UiVector2 client)
    {
        var point = new System.Drawing.Point((int)client.X, (int)client.Y);
        if (ClientToScreen(window, ref point) == 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
        return unchecked((nint)((uint)(ushort)point.X | ((uint)(ushort)point.Y << 16)));
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int ClientToScreen(nint window, ref System.Drawing.Point point);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowPos", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
}
