using Duxel.Core;

namespace Duxel.App;

/// <summary>Single pending request for the application's own framebuffer. Captures synchronize with the GPU.</summary>
public sealed class DuxelFrameCapture
{
    private Action<UiImageData>? _pending;
    public bool Pending => Volatile.Read(ref _pending) != null;

    /// <summary>Queue a capture. The callback runs on the submission thread. Request a frame if your app is idle.</summary>
    public bool Request(Action<UiImageData> receive)
    {
        ArgumentNullException.ThrowIfNull(receive);
        return Interlocked.CompareExchange(ref _pending, receive, null) == null;
    }

    internal void Complete(UiImageData image) => Interlocked.Exchange(ref _pending, null)?.Invoke(image);
}
