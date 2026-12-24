using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Duxel.App;
using Duxel.Core;
using Duxel.Platform.Windows;

internal static class FramePacingTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (var (display, target, refreshes) in new[]
        {
            (60d, 0, 1), (60, 60, 1), (59.94, 60, 1), (75, 60, 1), (60, 30, 2), (120, 60, 2), (144, 60, 2), (165, 60, 2),
            (240, 60, 4), (144, 30, 4), (60, 240, 1), (144, 1, 144)
        })
            check(new UiState { TargetFrameRate = target }.RefreshesPerFrame(1 / display) == refreshes,
                $"{display} Hz with a target of {target} draws at every refresh number {refreshes}");
        DisplaySleep(check);
        // Other programs that keep every core busy must not take refreshes away from this test.
        using (var process = Process.GetCurrentProcess()) process.PriorityClass = ProcessPriorityClass.High;
        foreach (bool pipeline in new[] { false, true }) Session(pipeline, check);
    }

    private static void DisplaySleep(Action<bool, string> check)
    {
        const double refresh = 1d / 144;
        var detector = new DisplaySleepDetector();
        double now = 1;
        bool Wait(double work, double wait)
        {
            double start = now + work;
            now = start + wait;
            return detector.Detect((long)(start * Stopwatch.Frequency), (long)(now * Stopwatch.Frequency), refresh);
        }
        bool asleep = false;
        // A frame that almost fills each refresh, a thread that wakes up late, then short frames
        for (int i = 0; i < 100; i++) asleep |= Wait(refresh - .0002, .0002);
        for (int i = 0; i < 100; i++) asleep |= Wait(refresh * (i % 2 == 0 ? 1.8 : .1), .0001);
        for (int i = 0; i < 100; i++) asleep |= Wait(.001, refresh - .001);
        check(!asleep, "frames of any length wait for a display that is on");
        int free = 0;
        while (free < 100 && !Wait(.001, 0)) free++;
        check(free == 3, "a display that answers at once is noticed after three frames");
        for (int i = 0; i < 100; i++) asleep |= !Wait(refresh + .002, 0);
        check(!asleep, "it stays noticed while the app waits by itself");
        check(!Wait(.001, refresh - .001) && !Wait(.001, 0), "the display's clock counts again as soon as it runs");
    }

    private static void Session(bool pipeline, Action<bool, string> check)
    {
        var session = new DuxelAppSession();
        using var platform = new WindowsPlatformBackend(new()
        {
            Width = 640,
            Height = 480,
            Title = "Duxel frame pacing",
            UseDuxelTitleBar = false,
            VSync = true,
            KeyRepeatSettingsProvider = new WindowsKeyRepeatSettingsProvider(),
            TrayOptions = new(),
            FrameInvalidated = session.RequestFrame
        });
        double display = 1 / (((IPlatformRefreshIntervalProvider)platform).RefreshIntervalSeconds ?? 1d / 60);
        var screen = new AnimatedScreen { Target = 30 };
        ExceptionDispatchInfo? failure = null;
        var controller = new Thread(() =>
        {
            try
            {
                var clock = Stopwatch.StartNew();
                while (screen.Count < 5)
                {
                    if (clock.Elapsed.TotalSeconds > 20) throw new TimeoutException("first frames");
                    Thread.Sleep(10);
                }
                // The first target comes from the window options.
                foreach (var (target, still) in new[] { (30, false), (0, false), (60, false), (30, true), (15, false), (0, false) })
                {
                    screen.Still = still;
                    screen.Target = target;
                    session.RequestFrame();
                    Thread.Sleep(300);
                    double expected = display / new UiState { TargetFrameRate = target }.RefreshesPerFrame(1 / display), best = 0;
                    string name = $"target {target}{(still ? " with an unchanged picture" : "")}{(pipeline ? " with the render pipeline" : "")}";
                    for (int attempt = 0; attempt < 3 && best < expected * .9; attempt++)
                    {
                        screen.Restart();
                        Thread.Sleep(1200);
                        var (rate, even) = screen.Measure();
                        Console.WriteLine($"{name}: {rate:F1} of {expected:F1} frames per second on a {display:F0} Hz display, {even:P0} evenly spaced");
                        check(rate < expected * 1.06, name + " draws no additional frames");
                        best = Math.Max(best, rate);
                    }
                    check(best > expected * .8, name + " keeps its rate");
                }
                // Widgets ask for their next frame 1/60 s ahead. A wait that ends at a tick of the system clock gives 32 frames.
                screen.Widget = true;
                session.RequestFrame();
                Thread.Sleep(300);
                double animated = 0;
                for (int attempt = 0; attempt < 3 && animated < 50; attempt++)
                {
                    screen.Restart();
                    Thread.Sleep(1200);
                    animated = Math.Max(animated, screen.Measure().Rate);
                    Console.WriteLine($"widget animation{(pipeline ? " with the render pipeline" : "")}: {animated:F1} frames per second");
                }
                check(animated is >= 50 and <= 64, $"a widget animation runs at its normal rate{(pipeline ? " with the render pipeline" : "")}");
            }
            catch (Exception error) { failure = ExceptionDispatchInfo.Capture(error); }
            finally { session.Exit(); }
        })
        {
            IsBackground = true,
            Name = "FramePacingController"
        };
        controller.Start();
        session.RunCore(new()
        {
            Screen = screen,
            Window = new() { Width = 640, Height = 480, UseDuxelTitleBar = false, TargetFrameRate = 30 },
            Font = new() { FastStartup = false, SecondaryFontPath = null },
            Frame = new() { EnableRenderPipeline = pipeline }
        }, platform);
        controller.Join();
        failure?.Throw();
    }

    private sealed class AnimatedScreen : UiScreen
    {
        private readonly List<long> _times = [];
        private int _frames;
        internal volatile int Target;
        internal volatile bool Still, Widget;

        internal int Count { get { lock (_times) return _frames; } }

        internal void Restart() { lock (_times) _times.Clear(); }

        /// <summary>Mean rate and the share of frames within a quarter of the median distance.</summary>
        internal (double Rate, double Even) Measure()
        {
            lock (_times)
            {
                if (_times.Count < 3) return (0, 0);
                var gaps = _times.Zip(_times.Skip(1), (a, b) => Stopwatch.GetElapsedTime(a, b).TotalSeconds).Order().ToArray();
                double median = gaps[gaps.Length / 2];
                return (gaps.Length / gaps.Sum(), gaps.Count(gap => Math.Abs(gap - median) < median / 4) / (double)gaps.Length);
            }
        }

        public override void Render(UiImmediateContext ui)
        {
            lock (_times)
            {
                _times.Add(Stopwatch.GetTimestamp());
                _frames++;
            }
            if (ui.GetTargetFrameRate() != Target) ui.SetTargetFrameRate(Target);
            float x = Still ? 20 : 20 + (float)(ui.GetTime() * 300 % 400);
            var bounds = new UiRect(x, 60, 80, 50);
            ui.GetWindowDrawList().AddRectFilled(bounds, new(40, 160, 240), ui.WhiteTextureId, bounds);
            if (Widget) new UiControlContext(ui).RequestAnimation();
            else ui.RequestFrameAt(ui.GetTime());
        }
    }
}
