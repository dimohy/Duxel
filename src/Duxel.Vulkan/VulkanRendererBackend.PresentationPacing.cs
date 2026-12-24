using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    // At this age, every supported display has refreshed. A frame after an idle period starts at once.
    private const double RefreshWaitExpirySeconds = .1;
    private const double DefaultRefreshIntervalSeconds = 1d / 60;

    // Time of the frame that used the current refresh, or zero when the next frame can start at once.
    private long _refreshUsedAt;
    private bool _refreshWaitUnavailable;

    /// <summary>The caller has already left out a refresh since the previous frame.</summary>
    internal bool FramePaced { private get; set; }

    partial void OverrideValidationRefreshWait(ref bool? refreshed);

    /// <param name="previousRefreshAt">Time of the refresh used by the previous frame.</param>
    /// <param name="refreshAt">Time of the refresh this frame can use.</param>
    private bool TryWaitForRefresh(long previousRefreshAt, out long refreshAt)
    {
        refreshAt = 0;
        bool? refreshed = null;
        OverrideValidationRefreshWait(ref refreshed);
        refreshed ??= (_platform as IPlatformVerticalBlankWaiter)?.TryWaitForVerticalBlank();
        if (refreshed is { } result)
        {
            refreshAt = System.Diagnostics.Stopwatch.GetTimestamp();
            return result;
        }

        // Without a display clock, follow a fixed schedule. Sleeping only whole milliseconds and
        // counting from the schedule keeps the rate even though each sleep is slightly off.
        var interval = (_platform as IPlatformRefreshIntervalProvider)?.RefreshIntervalSeconds ?? DefaultRefreshIntervalSeconds;
        var remaining = interval - System.Diagnostics.Stopwatch.GetElapsedTime(previousRefreshAt).TotalSeconds;
        if (remaining >= .001)
            Thread.Sleep((int)(remaining * 1000));
        refreshAt = previousRefreshAt + (long)(interval * System.Diagnostics.Stopwatch.Frequency);
        if (System.Diagnostics.Stopwatch.GetElapsedTime(refreshAt).TotalSeconds >= interval)
            refreshAt = System.Diagnostics.Stopwatch.GetTimestamp();
        return true;
    }

    private bool TryPaceFrame()
    {
        // Without a display clock, FIFO already paces the frames.
        if (_refreshUsedAt == 0 || _refreshWaitUnavailable)
        {
            _refreshUsedAt = 0;
            return true;
        }

        if (FramePaced || System.Diagnostics.Stopwatch.GetElapsedTime(_refreshUsedAt).TotalSeconds >= RefreshWaitExpirySeconds ||
            TryWaitForRefresh(_refreshUsedAt, out _))
        {
            _refreshUsedAt = 0;
            return true;
        }

        // A disconnected or unavailable display clock cannot pace MAILBOX.
        // Recreate with FIFO so VSync remains active.
        _refreshWaitUnavailable = true;
        _swapchainRecreationPending = true;
        return false;
    }

    private bool TryPaceReusedFrame(out long refreshAt)
    {
        refreshAt = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!FramePaced && (_refreshWaitUnavailable ||
            !TryWaitForRefresh(Math.Max(_refreshUsedAt, _presentationTimestampTicks), out refreshAt)))
            return false;

        _refreshUsedAt = 0;
        return true;
    }
}
