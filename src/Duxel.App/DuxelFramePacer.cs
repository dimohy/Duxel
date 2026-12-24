using Duxel.Core;

namespace Duxel.App;

/// <summary>Spaces frames evenly when the app asks for fewer of them than the display shows, or when the display
/// lets it draw more.</summary>
internal sealed class DuxelFramePacer(IPlatformBackend platform, TimeProvider? timeProvider = null)
{
    private const double LongestSleepSeconds = .05, ResizePauseSeconds = .25;
    private const int QueuedFrames = 4;
    private readonly TimeProvider _clock = timeProvider ?? TimeProvider.System;
    private long _frameAt, _scheduledAt, _resizes, _resizedAt;
    private double _shift;
    private int _early;
    private bool _waited;

    /// <summary>The app has waited for the time of this frame, so the renderer does not have to wait for the display.</summary>
    public bool Paced { get; private set; }

    /// <summary>Wait for a while, or return false when the next frame can start. Call it before reading the input.</summary>
    public bool Wait(UiState state)
    {
        Paced = false;
        _scheduledAt = 0;
        int target = state.TargetFrameRate;
        double? known = (platform as IPlatformRefreshIntervalProvider)?.RefreshIntervalSeconds;
        long resizes = platform.InteractiveResizeSequence;
        if (resizes != _resizes) (_resizes, _resizedAt) = (resizes, _clock.GetTimestamp());
        // The edge of a window has to follow the pointer. Moving the whole window changes its size at most once.
        bool resizing = platform.IsInteractingResize && _resizedAt != 0 && _clock.GetElapsedTime(_resizedAt).TotalSeconds < ResizePauseSeconds;
        if (_frameAt == 0 || resizing || (target == 0 && !(state.VSync && known > 0))) return false;
        double interval = known ?? 1d / Math.Max(60, target);
        int refreshes = state.RefreshesPerFrame(interval);
        // Without V-Sync, the target can be higher than the refresh rate.
        bool free = !state.VSync && target * interval > 1.02;
        double frame = free ? 1d / target : refreshes * interval;
        double elapsed = _clock.GetElapsedTime(_frameAt).TotalSeconds, left = frame + _shift - elapsed;
        var display = free ? null : platform as IPlatformVerticalBlankWaiter;
        if (state.VSync && refreshes == 1)
        {
            if (display is not null) return false;
            // Presenting waits for the display once its queue is full. Some X servers never wait, for example in WSL.
            if (!_waited && (left <= interval / 2 || _early < QueuedFrames))
            {
                _early = left <= interval / 2 ? 0 : _early + 1;
                return false;
            }
        }
        // Only the first refresh after a picture is sure to come soon. A display with a variable rate waits for the next picture.
        if (left > 0 && !_waited && display?.TryWaitForVerticalBlank() == true)
        {
            // Move the schedule in small steps until frames start together with a refresh.
            double refresh = _clock.GetElapsedTime(_frameAt).TotalSeconds / interval;
            _shift = Math.Clamp((refresh - Math.Round(refresh)) * interval * .1, -frame * .01, frame * .01);
            return _waited = true;
        }
        if (TrySleep(left)) return _waited = true;
        // Sleeps end a little late, so the next frame counts from the schedule.
        if (left > -interval / 2) _scheduledAt = _frameAt + (long)((frame + _shift) * _clock.TimestampFrequency);
        Paced = _waited;
        return false;
    }

    /// <summary>The app builds a frame now.</summary>
    public void Begin()
    {
        _frameAt = _scheduledAt != 0 ? _scheduledAt : _clock.GetTimestamp();
        _shift = 0;
        _waited = false;
    }

    private bool TrySleep(double seconds)
    {
        if (seconds < .0005) return false;
        seconds = Math.Min(seconds, LongestSleepSeconds);
        if ((platform as IPlatformFrameTimer)?.TryWait(null, TimeSpan.FromSeconds(seconds)) == true) return true;
        if (seconds < .001) return false;
        Thread.Sleep((int)(seconds * 1000));
        return true;
    }
}
