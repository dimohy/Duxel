using Duxel.Core;

namespace Duxel.App;

/// <summary>How a desktop host creates its renderer and any renderer-owned popup surfaces.</summary>
internal interface IDesktopRendererSource
{
    bool SupportsBackgroundInitialization => false;
    bool ProjectedGlyphsRequested => false;
    IDesktopMenuPopups? CreateMenuPopups() => null;
    IDesktopRendererBackend CreateRenderer(DuxelAppOptions options, int samples, Action<string>? diagnostics);
}

internal interface IDesktopMenuPopups : IDisposable
{
    void DrainPlatformWork();
    void PrepareFrame(IDesktopRendererBackend renderer, ReadOnlySpan<UiOwnedMenuPopup> requests);
    bool TryPresent(ReadOnlySpan<UiOwnedMenuPopup> requests);
}

// A native control can run a nested pointer loop on the platform thread.
// Publish those ordered inputs as they occur, even while WaitEvents is active.
internal interface IDesktopControlTracking
{
    Action? PublishTrackingInput { set; }
}
