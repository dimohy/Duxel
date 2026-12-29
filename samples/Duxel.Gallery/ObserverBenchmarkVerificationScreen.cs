using System.Diagnostics;
using System.Globalization;
using Duxel.App;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed partial class ObserverScreen
{
    internal void SelectGlassExample(string caption) =>
        _pages.OfType<GlassWidgetPage>().Single(page => page.Title == SelectedPage).SelectExample(caption);
    internal UiScrollView? ExampleScroll => _pageFrames[Array.FindIndex(_pages, page => page.Title == SelectedPage)]?.ExampleScroll;
}

// One workload on both desktop renderers. Count generated UI frames separately
// from submissions. A presentation sequence number is not a display timestamp.
internal sealed class ObserverBenchmarkVerificationScreen : UiScreen
{
    private readonly record struct Sample(long Tick, long Cost, UiRendererFrameMetrics Frame);
    private readonly ObserverScreen _observer;
    private readonly DuxelAppSession _session;
    private readonly string _output;
    private readonly string[] _work;
    private readonly List<Sample> _samples = new(16384);
    private readonly Stopwatch _timer = new();
    private const double Warmup = 1.5, Measure = 3;
    private int _scene, _transition;
    private bool _changing = true;
    private readonly bool _vsync = Environment.GetEnvironmentVariable("DUXEL_BENCH_VSYNC") == "1";

    internal ObserverBenchmarkVerificationScreen(ObserverScreen observer, DuxelAppSession session, string output, string[] work)
    {
        _observer = observer;
        _session = session;
        _output = Path.GetFullPath(output);
        _work = work;
        if (Directory.Exists(_output)) throw new IOException("Use a fresh benchmark directory.");
        foreach (string page in work)
            if (page is not ("scroll" or "theme" or "glass-on" or "glass-off") && !observer.PageTitles.Contains(page))
                throw new ArgumentException($"Unknown benchmark page '{page}'.");
        Directory.CreateDirectory(_output);
    }

    public override void Render(UiImmediateContext ui)
    {
        if (_scene >= _work.Length) return;
        string page = _work[_scene];
        if (_changing)
        {
            _observer.SelectedPage = page switch
            {
                "scroll" or "theme" => "Button",
                "glass-on" or "glass-off" => "Liquid Glass / Card",
                _ => page
            };
            // The first Card example uses a static wallpaper. The Frost tab
            // moves colored bands under the same lenses in either mode.
            if (page is "glass-on" or "glass-off") _observer.SelectGlassExample("Frost");
            _observer.NavigationScroll.Offset = default;
            ui.SetVSync(_vsync);
            ui.RequestTheme(UiCompiledDesign.Windows11Dark.Theme with { ReduceTransparency = page == "glass-off" });
            _changing = false;
            _transition = 0;
            _timer.Restart();
        }
        var elapsed = _timer.Elapsed.TotalSeconds;
        if (page == "scroll")
        {
            var menu = _observer.NavigationScroll;
            menu.Offset = new(0, (float)(Math.Min(850, menu.VerticalScrollRange) * (.5 - .5 * Math.Cos(elapsed * Math.PI * 2))));
        }
        if (page == "theme" && elapsed >= (_transition + 1) * .5)
            ui.RequestTheme((++_transition % 2 == 0 ? UiCompiledDesign.Windows11Dark : UiCompiledDesign.Windows11).Theme,
                new UiThemeTransition(new(1410, 25)));

        long start = Stopwatch.GetTimestamp();
        _observer.Render(ui);
        if (!ui.IsPresentationPass || elapsed < Warmup) return;
        if (page is "glass-on" or "glass-off" && (ui.SupportsBackdropFilters != (page == "glass-on") || ui.HostPrefersReducedMotion))
            throw new InvalidOperationException("Cannot measure the moving glass scene with these accessibility settings.");
        _samples.Add(new(start, Stopwatch.GetTimestamp() - start, ui.GetRendererFrameMetrics()));
        if (elapsed < Warmup + Measure) return;
        if (page == "scroll" && _observer.NavigationScroll.VerticalScrollRange < 100)
            throw new InvalidOperationException("The navigation pane has no scrollable content.");
        Save(page);
        _samples.Clear();
        _changing = true;
        if (++_scene == _work.Length) _session.Exit();
    }

    private void Save(string page)
    {
        if (_samples.Count < 3) throw new InvalidOperationException("Insufficient frames.");
        var first = _samples[0];
        var last = _samples[^1];
        if (last.Frame.PresentationSequence == 0 || last.Frame.VSyncEnabled != _vsync)
            throw new InvalidOperationException($"Unexpected presentation state for '{page}'.");
        // A static example would measure presentation reuse instead of the filter.
        if (page is "glass-on" or "glass-off" && _samples.Count(s => s.Frame.PresentationReused) > _samples.Count / 2)
            throw new InvalidOperationException("Most frames of the moving glass scene reused an earlier presentation.");
        double seconds = Stopwatch.GetElapsedTime(first.Tick, last.Tick).TotalSeconds;
        using var file = new StreamWriter(Path.Combine(_output, $"{_scene:D2}.csv"));
        file.WriteLine("page,timeMs,uiUs,sequence,frame,reused,draws,upload,gpuUs,vsync,width,height,msaa,pixels,displayed");
        foreach (var sample in _samples)
        {
            var f = sample.Frame;
            file.WriteLine(FormattableString.Invariant($"{page},{(sample.Tick-first.Tick)*1000d/Stopwatch.Frequency:F4},{sample.Cost*1e6/Stopwatch.Frequency:F2},{f.PresentationSequence},{f.DrawDataFrameId},{f.PresentationReused},{f.DrawCalls},{f.StagingUploadBytes+f.DynamicUploadBytes},{f.GpuRenderMicroseconds:F2},{f.VSyncEnabled},{f.FramebufferSize.Width},{f.FramebufferSize.Height},{f.MsaaSamples},{f.RepaintPixelCount},{f.DisplayedSequence}"));
        }
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"BENCH {page} {(_samples.Count-1)/seconds:F1} UI fps {(last.Frame.PresentationSequence-first.Frame.PresentationSequence)/seconds:F1} submits/s"));
    }

    internal void Complete()
    {
        if (_scene != _work.Length) throw new InvalidOperationException("The benchmark exited early.");
    }
}
