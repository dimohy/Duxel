#if DUXEL_GALLERY_VERIFICATION
using Stopwatch = System.Diagnostics.Stopwatch;
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    private List<(long Tick, UiRendererFrameMetrics Frame)>? _repairSamples;

    // Sample the production presentation path. A capture would request its
    // own full pass, hiding VSync and damage behaviour in the live window.
    private IEnumerable<IEnumerable<int>> Repaints()
    {
        _observer.FreezeDiagnosticsForMeasurement();
        _observer.WidgetTheme = _observer.GalleryTheme = Widget.GetTheme("Liquid Glass");
        yield return Page("Widget.Switch");
        yield return Expect("active gallery", () => _ui.IsHostWindowActive && Controls().Any(n => n.Role == Switch));
        using var report = new StreamWriter(Path.Combine(_output, "repaints.csv"));
        report.WriteLine("page,vsync,highlight,ms,regions,pixels,x,y,width,height,outline,reused,draws,screenW,screenH,frame");
        List<string> failures = [];
        foreach (var outlines in new[] { false, true })
        {
            var diagnostic = GalleryText.Get("Highlight repaints");
            if (Node(diagnostic, Switch).Checked != outlines) yield return Click(diagnostic, Switch);
            yield return Expect("outline setting " + outlines, () => Node(diagnostic, Switch).Checked == outlines);
            foreach (var vsync in new[] { false, true })
            {
                _ui.SetVSync(vsync);
                yield return Expect("VSync " + vsync, () => _ui.GetRendererFrameMetrics().VSyncEnabled == vsync);
                foreach (var (page, name, role) in new[]
                {
                    ("Widget.Switch", "Allow notifications", Switch),
                    ("Widget.Checkbox", "Play a sound", Checkbox),
                    ("Widget.RadioGroup", "Grid", RadioButton),
                    ("Widget.Slider", "Notification volume", Slider),
                    ("Widget.SegmentedControl", "Grid", RadioButton)
                })
                {
                    yield return Page(page);
                    float scale = _ui.ContentScale;
                    if (role == Checkbox && !outlines)
                    {
                        var menu = _observer.NavigationScroll;
                        float offset = menu.Offset.Y;
                        menu.Offset = new(0,offset > 24 ? offset-24 : offset+24);
                        // Sample the exit after the scroll itself, before the
                        // next press. A fading overlay should repair only its thumb.
                        yield return Settle(240);
                        var fade = _repairSamples = new(512);
                        yield return Settle(500);
                        _repairSamples = null;
                        long fadePeak = fade.Count == 0 ? 0 : fade.Max(x => x.Frame.RepaintPixelCount);
                        string testFade = $"navigation fade, VSync={vsync}, peak={fadePeak}";
                        if (menu.Offset.Y == offset || fadePeak <= 0 || fadePeak > 3000*scale*scale ||
                            fade.Any(x => x.Frame.RepaintBounds.Height > 150*scale) || fade[^1].Frame.RepaintPixelCount != 0)
                            failures.Add(testFade);
                        else Passed(testFade);
                    }
                    else yield return Settle(750);
                    var label = GalleryText.Get(name);
                    if (role == RadioButton && Node(label,role).Selected == true) label = GalleryText.Get("List");
                    var node = Node(label, role);
                    float contentX = role == RadioButton ? Node(GalleryText.Get("List"),role).Bounds.X : node.Bounds.X;
                    var point = role switch
                    {
                        Slider => Point(node.Bounds,.35f),
                        RadioButton => Point(node.Bounds),
                        _ => new UiVector2(node.Bounds.X + 9, Point(node.Bounds).Y)
                    };
                    var frames = _repairSamples = new(1024);
                    // Let the switch and slider reach their enlarged glass state.
                    // A one-frame tap can complete before the pickup delay.
                    yield return Press(point, role == Slider ? Point(node.Bounds, node.Range?.Value > 70 ? .28f : .77f) : null,
                        holdMs: role is Slider or Switch ? 180 : 0);
                    // The last scene repair also starts a 200 ms diagnostic.
                    // Include its expiry and another display interval.
                    yield return Settle(1200);
                    _repairSamples = null;
                    var result = Node(label, role);
                    bool changed = role switch
                    {
                        Slider => result.Range?.Value != node.Range?.Value,
                        RadioButton => result.Selected == true && node.Selected != true,
                        _ => result.Checked != node.Checked
                    };
                    if (!changed) throw new InvalidOperationException($"No value change on {page}.");
                    if (frames.Count == 0) throw new InvalidOperationException($"No renderer samples on {page}.");
                    foreach (var (tick, frame) in frames)
                    {
                        var r = frame.RepaintBounds;
                        var size = frame.FramebufferSize;
                        double ms = (tick - frames[0].Tick) * 1000d / Stopwatch.Frequency;
                        report.WriteLine(FormattableString.Invariant($"{page},{vsync},{outlines},{ms:F3},{frame.RepaintRegionCount},{frame.RepaintPixelCount},{r.X},{r.Y},{r.Width},{r.Height},{frame.RepaintHighlightActive},{frame.PresentationReused},{frame.DrawCalls},{size.Width},{size.Height},{frame.DrawDataFrameId}"));
                    }
                    report.Flush();
                    var peak = frames.Max(s => s.Frame.RepaintPixelCount);
                    var last = frames[^1].Frame;
                    string test = $"{page}, VSync={vsync}, highlight={outlines}, peak={peak}, settled={last.RepaintPixelCount}";
                    // The demo lives in a single row. A thin but window-high
                    // repair or a detached sidebar update must fail even if
                    // the total pixel count would be below the area threshold.
                    bool reuseExpected = outlines && !vsync && Environment.GetEnvironmentVariable("DUXEL_METAL_PRESENT_REUSE") != "0";
                    if (peak == 0 || peak > (long)last.FramebufferSize.Width * last.FramebufferSize.Height / 20 ||
                        role == Checkbox && peak > 600*scale*scale ||
                        page == "Widget.RadioGroup" && peak > 1200*scale*scale ||
                        reuseExpected && !frames.Any(s => s.Frame.RepaintHighlightActive && s.Frame.PresentationReused) ||
                        frames.Any(s => s.Frame.RepaintBounds.Height > 150*scale || s.Frame.RepaintPixelCount > 0 &&
                            s.Frame.RepaintBounds.X < (contentX - 32)*scale) ||
                        frames.Any(s => s.Frame.RepaintHighlightActive) != outlines ||
                        last.RepaintHighlightActive || last.RepaintPixelCount != 0)
                        failures.Add(test);
                    else Passed(test);
                }
            }
        }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join("\n", failures));
    }
}
#endif
