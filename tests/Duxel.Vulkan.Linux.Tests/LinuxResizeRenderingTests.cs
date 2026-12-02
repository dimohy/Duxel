using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Duxel.Core;
using Duxel.Platform.Linux;

internal static partial class LinuxResizeRenderingTests
{
    internal static void Run(string output, int slots)
    {
        Directory.CreateDirectory(output);
        using var hashes = File.CreateText(Path.Combine(output, "frames.sha256"));
        var display = X11Native.XOpenDisplay(0);
        if (display == 0)
            throw new InvalidOperationException("Could not open X11 for the owned resize test.");
        try
        {
            var platform = (LinuxX11PlatformBackend)PresentationTestPlatform.Create();
            using var fixture = new PresentationReuseTests.Fixture(slots, reuse: false, platform);
            foreach (var samples in new[] { 1, 4 })
            {
                fixture.Renderer.SetMsaaSamples(samples);
                foreach (var (width, height) in new[] { (320, 240), (390, 280), (260, 200) })
                {
                    ResizeWindow(display, platform, width, height);
                    var pixels = fixture.Capture(Draw);
                    if (fixture.LastCaptureSize != (width, height)
                        || (fixture.Renderer.ValidationMsaaTarget.Bytes != 0) != (samples > 1)
                        || pixels.AsSpan(0, 4).SequenceEqual(pixels.AsSpan((width * 40 + 40) * 4, 4)))
                        throw new InvalidOperationException($"Unexpected Vulkan output at {width}x{height} with {samples}x MSAA.");
                    hashes.WriteLine($"{samples}x {width}x{height} {Convert.ToHexString(SHA256.HashData(pixels))}");
                }
            }
        }
        finally
        {
            X11Native.XCloseDisplay(display);
        }
    }

    private static void ResizeWindow(nint display, LinuxX11PlatformBackend platform, int width, int height)
    {
        XResizeWindow(display, platform.WindowHandle, (uint)width, (uint)height);
        XSync(display, 0);
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(3))
        {
            platform.PollEvents();
            var size = platform.FramebufferSize;
            if (size.Width == width && size.Height == height)
                return;
            Thread.Sleep(10);
        }
        throw new TimeoutException($"The owned X11 window did not resize to {width}x{height}.");
    }

    private static void Draw(UiImmediateContext ui)
    {
        ui.GetForegroundDrawList().AddRectFilled(new(20, 20, 80, 80), new(220, 100, 40), ui.WhiteTextureId);
    }

    [LibraryImport("libX11.so.6")] private static partial int XResizeWindow(nint display, nuint window, uint width, uint height);
    [LibraryImport("libX11.so.6")] private static partial int XSync(nint display, int discard);
}
