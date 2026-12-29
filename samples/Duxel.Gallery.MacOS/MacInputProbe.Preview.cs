#if DUXEL_GALLERY_VERIFICATION
using Stopwatch = System.Diagnostics.Stopwatch;
using Duxel.App;
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    // Only the Gallery framebuffer is captured, never the desktop. Store
    // monotonic timestamps because synchronous readback can miss a deadline.
    private readonly Stopwatch _recording = new();
    private int _requested, _captured;
    private double _nextCapture;

    private void RecordFrame()
    {
        double now = _recording.Elapsed.TotalMilliseconds;
        if (now < _nextCapture || Capture.Pending) return;
        string name = $"frame-{_requested:D4}.png";
        if (!Capture.Request(image =>
        {
            DuxelFrameCapture.SavePng(Path.Combine(_output, name),image);
            File.AppendAllText(Path.Combine(_output, "frames.tsv"),
                FormattableString.Invariant($"{name}\t{now:F3}\n"));
            Interlocked.Increment(ref _captured);
        })) return;
        _requested++;
        _nextCapture = (Math.Floor(now * .03) + 1) / .03;
    }

    private IEnumerable<IEnumerable<int>> SidebarPreview()
    {
        var shell = _observer.GalleryTheme;
        var widgets = _observer.WidgetTheme;
        try
        {
            _observer.GalleryTheme = _observer.WidgetTheme = Widget.GetTheme("Liquid Glass");
            yield return Page("Widget.Text");
            var menu = _observer.NavigationScroll;
            var point = Point(Node(GalleryText.Get("Gallery navigation"), Pane).Bounds);
            yield return Wheel(point, 0, 1000);
            yield return Settle(350);
            _recording.Restart();
            yield return Settle(700);
            foreach (int direction in new[] { -1, 1 })
            {
                // Feed the same precision path as the sidebar test. The
                // readback affects frame pacing, so this is not a benchmark.
                for (int step = 0; step < 26; step++)
                {
                    var distance = 26 * MathF.Sin(MathF.PI * (step + .5f) / 26);
                    dx_test_wheel(point.X, point.Y, 0, direction * distance / 8, 8, 1);
                    yield return Settle(34);
                }
                yield return Expect(direction < 0 ? "scroll down" : "scroll to top",
                    () => direction < 0 ? menu.Offset.Y > 900 : menu.Offset.Y < .01f);
                yield return Settle(480);
            }
            yield return Click("표시 이름", Edit);
            yield return Expect("focused field", () => Node("표시 이름", Edit).Focused);
            yield return Settle(980);
            yield return Key(0, "a", 1);
            yield return Settle(250);
            foreach (var text in new[] { "서", "울" })
            {
                yield return Key(-1, text);
                yield return Settle(300);
            }
            yield return Expect("Korean text", () => Node("표시 이름", Edit).Value == "서울");
            yield return Settle(740);
            yield return Click("갤러리 메뉴 검색", SearchBox);
            yield return Expect("blurred field", () => !Node("표시 이름", Edit).Focused);
            yield return Settle(920);
        }
        finally
        {
            _recording.Stop();
            _observer.GalleryTheme = shell;
            _observer.WidgetTheme = widgets;
        }
        yield return Expect("sidebar captured", () => _requested > 0 && _requested == _captured);
    }

    private IEnumerable<IEnumerable<int>> Preview()
    {
        yield return Page("macOS / Appearance");
        yield return Click("라이트 모드",Checkbox);
        yield return Settle(360);
        _recording.Restart();
        yield return Settle(1050);
        foreach (string name in new[] { "보라색", "다크 모드" })
        {
            yield return Click(name,Checkbox);
            yield return Expect(name, () => Node(name,Checkbox).Checked == true);
            yield return Settle(820);
        }
        yield return Click("조절…");
        yield return Settle(500);
        var rail = Node("색상 강도", Slider).Bounds;
        yield return Press(Point(rail,.6f),Point(rail,.9f));
        yield return Settle(430);
        yield return Click("적용");
        yield return Expect("tint", () => Label("90%"));
        yield return Settle(800);
        yield return Page("Liquid Glass / Card");
        yield return Settle(2350);
        yield return Page("GPU particle simulation");
        yield return Click("입자 가득 채우기");
        yield return Click("연속 재생", Switch);
        yield return Expect("GPU animation", () => _ui.GetRendererFrameMetrics().GpuParticleCount == 512);
        yield return Settle(1050);
        var area = Node("GPU 입자 시뮬레이션 미리 보기", Pane).Bounds;
        yield return Press(Point(area,.85f),Point(area,.54f));
        yield return Settle(1080);
        yield return Page("Windpost 3D");
        yield return Expect("3D scene", () => _ui.GetRendererFrameMetrics().MeshInstances > 0);
        yield return Settle(2800);
        _recording.Stop();
        yield return Expect("preview captured", () => _requested > 0 && _requested == _captured);
    }
}
#endif
