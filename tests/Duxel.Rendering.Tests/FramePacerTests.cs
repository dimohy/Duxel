using System.Diagnostics;
using Duxel.App;
using Duxel.Core;

internal static class FramePacerTests
{
    private const double Interval = 1d / 60;

    internal static void Run()
    {
        // A display that never makes the app wait. The first frames only fill the queue.
        var (seconds, waited) = Measure(new UiState { VSync = true }, 24, 0);
        Check(waited >= 18 && seconds >= 18 * Interval, $"The app follows a display that does not hold it back, {waited} of 24 frames waited.");
        (_, waited) = Measure(new UiState { VSync = true }, 24, Interval);
        Check(waited == 0, "The app leaves the timing to a display that holds it back.");
        (_, waited) = Measure(new UiState { VSync = false }, 200, 0);
        Check(waited == 0, "Without V-Sync the app draws as fast as it can.");
        (seconds, _) = Measure(new UiState { VSync = false, TargetFrameRate = 30 }, 10, 0);
        Check(seconds >= 17 * Interval, "Half the refresh rate skips every other refresh.");
        (_, waited) = Measure(new UiState { VSync = true, TargetFrameRate = 30 }, 24, 0, new Display { RefreshIntervalSeconds = Interval, IsInteractingResize = true, SizeChanges = long.MaxValue });
        Check(waited == 0, "The edge of a window follows the pointer without a pause.");
        (_, waited) = Measure(new UiState { VSync = false, TargetFrameRate = 30 }, 10, 0, new SimulatedDisplay(60, 60) { IsInteractingResize = true });
        Check(waited == 9, "The target also counts while the user moves the window.");
        // Dragging a maximized window gives it its own size back.
        (_, waited) = Measure(new UiState { VSync = false, TargetFrameRate = 30 }, 18, .05, new Display { RefreshIntervalSeconds = Interval, IsInteractingResize = true, SizeChanges = 1 });
        Check(waited == 0, "A frame that takes longer than the target does not wait.");
        (_, waited) = Measure(new UiState { VSync = false, TargetFrameRate = 10 }, 9, .05, new SimulatedDisplay(60, 60) { IsInteractingResize = true, SizeChanges = 1 });
        Check(waited is 3 or 4, $"The target counts again soon after the size has changed, but {waited} of 9 frames waited.");
        (_, waited) = Measure(new UiState { VSync = true }, 200, 0, new Display());
        Check(waited == 0, "Without a target, a display with an unknown refresh rate does not slow the app down.");

        foreach (var (rate, target, work, refreshes) in new[]
        {
            (144, 60, .001, 2), (144, 60, .003, 2), (144, 60, .009, 2), (144, 60, .011, 2), (144, 60, .013, 2), (144, 60, .016, 3),
            (144, 30, .012, 4), (240, 60, .003, 4), (240, 60, .015, 4), (165, 60, .006, 2),
            (60, 30, .003, 2), (60, 30, .0267, 2), (60, 30, .04, 3), (60, 60, .003, 1), (60, 0, .012, 1), (59.94, 30, .003, 2), (59.94, 15, .03, 4)
        })
        {
            // Windows reports whole numbers for some displays.
            var (least, most, _) = Simulate(new(rate, Math.Round(rate)), new UiState { VSync = true, TargetFrameRate = target }, work);
            Check(least == refreshes && most == refreshes,
                $"{rate} Hz with a target of {target} and {work * 1000} ms of work shows every picture for {refreshes} refreshes, not for {least} to {most}.");
        }
        foreach (var (rate, target, expected) in new[] { (60, 60, 60), (75, 60, 75), (100, 60, 100), (60, 144, 144), (60, 30, 30), (144, 60, 72) })
        {
            var (_, _, measured) = Simulate(new(rate, rate), new UiState { VSync = false, TargetFrameRate = target }, .001);
            Check(Math.Abs(measured / expected - 1) < .01, $"{rate} Hz without V-Sync and a target of {target} draws {expected} frames per second, not {measured:F1}.");
        }
        foreach (int rate in new[] { 144, 240 })
            foreach (double work in new[] { .001, .003, .005 })
            {
                double expected = rate == 144 ? 72 : 60;
                var (_, _, measured) = Simulate(new(rate, rate, 1d / 48), new UiState { VSync = true, TargetFrameRate = 60 }, work);
                Check(measured > expected * .98 && measured < expected * 1.02,
                    $"A variable display of {rate} Hz with {work * 1000} ms of work draws {expected} frames per second, not {measured:F1}.");
            }
    }

    /// <summary>Draw frames that each hold the app back for the given time, and count those that the pacer delayed.</summary>
    private static (double Seconds, int Waited) Measure(UiState state, int frames, double present, Display? display = null)
    {
        var clock = (display as SimulatedDisplay)?.Clock;
        var pacer = new DuxelFramePacer(display ?? new Display { RefreshIntervalSeconds = Interval }, clock);
        long start = Stopwatch.GetTimestamp();
        int waited = 0;
        for (int i = 0; i < frames; i++)
        {
            bool wait = false;
            while (pacer.Wait(state)) wait = true;
            if (wait) waited++;
            pacer.Begin();
            if (clock != null) clock.Now += present;
            else if (present > 0) Thread.Sleep((int)Math.Ceiling(present * 1000));
        }
        return (Stopwatch.GetElapsedTime(start).TotalSeconds, waited);
    }

    /// <summary>Draw frames without real waiting. Returns for how many refreshes the pictures stay, and the frames per second.</summary>
    private static (int Least, int Most, double Rate) Simulate(SimulatedDisplay display, UiState state, double work)
    {
        const int frames = 500, first = 100;
        var pacer = new DuxelFramePacer(display, display.Clock);
        var shown = new double[frames];
        for (int i = 0; i < frames; i++)
        {
            while (pacer.Wait(state))
            {
            }
            pacer.Begin();
            display.Clock.Now += .0005;
            // The renderer waits itself when the pacer did not.
            if (state.VSync && !pacer.Paced) display.TryWaitForVerticalBlank();
            display.Clock.Now += work;
            shown[i] = display.Show();
        }
        var steps = Enumerable.Range(first, frames - first).Select(i => (int)Math.Round((shown[i] - shown[i - 1]) / display.Interval)).ToArray();
        return (steps.Min(), steps.Max(), (frames - first) / (shown[^1] - shown[first - 1]));
    }

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    private class Display : IPlatformBackend, IPlatformRefreshIntervalProvider
    {
        public double? RefreshIntervalSeconds { get; init; }
        public bool IsInteractingResize { get; init; }
        /// <summary>How often the size still changes, each time the app asks.</summary>
        public long SizeChanges { get; init; }
        private long _changed;
        public long InteractiveResizeSequence => _changed < SizeChanges ? ++_changed : _changed;
        public PlatformSize WindowSize => default;
        public PlatformSize FramebufferSize => default;
        public bool ShouldClose => false;
        public double TimeSeconds => 0;
        public IInputBackend Input => throw new NotSupportedException();
        public IVulkanSurfaceSource? VulkanSurface => null;
        public IPlatformTextBackend? TextBackend => null;
        public void PollEvents() { }
        public void WaitEvents(int timeoutMilliseconds) { }
        public void SetMouseCursor(UiMouseCursor cursor) { }
        public void Dispose() { }
    }

    private sealed class SimulatedClock : TimeProvider
    {
        public double Now = 1;
        public override long TimestampFrequency => 10_000_000;
        public override long GetTimestamp() => (long)(Now * TimestampFrequency);
    }

    /// <summary>A display with a fixed rate, or a variable one that repeats the last picture only after the longest interval.</summary>
    private sealed class SimulatedDisplay : Display, IPlatformVerticalBlankWaiter, IPlatformFrameTimer
    {
        public readonly SimulatedClock Clock = new();
        public readonly double Interval;
        private readonly double _longest;
        private double _scan;

        public SimulatedDisplay(double rate, double reported, double longest = 0)
        {
            (Interval, _longest, _scan) = (1 / rate, longest, Clock.Now);
            RefreshIntervalSeconds = 1 / reported;
        }

        public bool TryWaitForVerticalBlank()
        {
            double blank;
            if (_longest == 0) blank = (Math.Floor(Clock.Now / Interval) + 1) * Interval;
            else
            {
                while (_scan + .95 * Interval <= Clock.Now) _scan += _longest;
                blank = _scan + .95 * Interval;
            }
            Clock.Now = blank + .00005;
            return true;
        }

        public bool TryWait(WaitHandle? signal, TimeSpan time)
        {
            Clock.Now += time.TotalSeconds + .0002;
            return true;
        }

        /// <summary>When the picture that is ready now begins to appear.</summary>
        public double Show()
        {
            if (_longest == 0) return Math.Ceiling(Clock.Now / Interval) * Interval;
            while (_scan + _longest <= Clock.Now) _scan += _longest;
            return _scan = Math.Max(Clock.Now, _scan + Interval);
        }
    }
}
