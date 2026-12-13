using Duxel.Core;

namespace Duxel.Vulkan;

public readonly record struct VulkanRendererOptions(
    int MinImageCount,
    bool EnableVSync = true,
    int MsaaSamples = 4,
    bool FontLinearSampling = false,
    UiTextureId FontTextureId = default,
    UiTextureId WhiteTextureId = default,
    Action<string>? DiagnosticsLog = null,
    int MaxFramesInFlight = 2
)
{
    /// <summary>Expose profiling counters and available GPU timings without enabling verbose profile logs.</summary>
    public bool CollectFrameMetrics { get; init; }
}
