using Duxel.Core;
using Duxel.Vulkan;

namespace Duxel.App;

internal sealed class VulkanRendererSource(IPlatformBackend platform, VulkanInstanceStartup? startup)
    : IDesktopRendererSource
{
    public bool SupportsBackgroundInitialization => platform.VulkanSurface?.SupportsBackgroundInitialization is true;
    public bool ProjectedGlyphsRequested { get; } = VulkanRendererBackend.ReadProjectedGlyphsRequested();

    public IDesktopMenuPopups? CreateMenuPopups()
        => platform is IPlatformOwnedPopupHost host && platform is IPlatformEventWakeBackend wake
            ? new DuxelOwnedMenuPopups(host, wake) : null;

    public IDesktopRendererBackend CreateRenderer(DuxelAppOptions options, int samples, Action<string>? diagnostics)
    {
        var renderer = options.Renderer;
        var settings = new VulkanRendererOptions(renderer.MinImageCount, options.Window.VSync, samples,
            renderer.FontLinearSampling, options.FontTextureId, options.WhiteTextureId, diagnostics,
            renderer.MaxFramesInFlight) { CollectFrameMetrics = renderer.CollectFrameMetrics };
        return new VulkanRendererBackend(platform, settings, startup, ProjectedGlyphsRequested);
    }
}
