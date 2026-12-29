namespace Duxel.Core;

/// <summary>Submission and presentation operations used by the shared desktop event loop.</summary>
internal interface IDesktopRendererBackend : IRendererBackend
{
    UiTextureFeatures TextureFeatures { get; }
    UiRendererFrameMetrics LastFrameMetrics { get; }
    bool HasPendingPresentationWork { get; }
    bool FramePaced { set; }
    bool CanUseProjectedGlyphText(int samples);
    void SetClearColor(UiColor color);
    bool TryRenderAndCapture(UiDrawData data, out UiImageData image);
}
