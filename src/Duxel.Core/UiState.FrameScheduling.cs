namespace Duxel.Core;

public sealed partial class UiState
{
    /// <summary>Earliest absolute UI-clock deadline declared by this frame. Null waits for external work.</summary>
    public double? NextScheduledFrameTimeSeconds
    {
        get; private set;
    }

    internal void ScheduleFrameAt(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds) || timeSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(timeSeconds));
        if (NextScheduledFrameTimeSeconds is not { } previous || timeSeconds < previous)
            NextScheduledFrameTimeSeconds = timeSeconds;
    }
    /// <summary>Returns 0 when due, a rounded-up timeout, or -1 when no deadline is scheduled.</summary>
    public int GetScheduledFrameWaitMilliseconds(double nowSeconds)
        => (int)Math.Ceiling(GetFrameDelayMilliseconds(nowSeconds));

    // The browser schedules fractional animation intervals and wakes for renderer maintenance too.
    // Round only at the boundary of a host that requires an integer timeout.
    internal double GetFrameDelayMilliseconds(double nowSeconds, double maintenance = Timeout.Infinite)
    {
        if (!double.IsFinite(nowSeconds) || nowSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(nowSeconds));
        double wait = maintenance;
        var diagnostics = RendererFrameMetrics;
        if (diagnostics.RepaintHighlightActive)
        {
            var highlight = Math.Clamp(Math.Ceiling((diagnostics.RepaintHighlightDeadlineTicks - System.Diagnostics.Stopwatch.GetTimestamp()) * 1000d
                / System.Diagnostics.Stopwatch.Frequency), 0, int.MaxValue);
            wait = wait < 0 ? highlight : Math.Min(wait, highlight);
        }
        if (NextScheduledFrameTimeSeconds is not { } deadline) return wait;
        var scheduled = Math.Clamp((deadline - nowSeconds) * 1000, 0, int.MaxValue);
        return wait < 0 ? scheduled : Math.Min(wait, scheduled);
    }
    internal void ClearScheduledFrame() => NextScheduledFrameTimeSeconds = null;
}

public readonly partial struct UiControlContext
{
    public void RequestFrameAt(double timeSeconds) => _ui.RequestFrameAt(timeSeconds);
}
public sealed partial class UiImmediateContext
{
    /// <summary>Declares a future frame without marking a continuous animation or allocating a timer.</summary>
    public void RequestFrameAt(double timeSeconds)
    {
        EnsureNotMeasuring();
        _state.ScheduleFrameAt(timeSeconds);
        TrackLayerFrameDeadline(timeSeconds);
    }
}
