#if DUXEL_GALLERY_VERIFICATION
using System.Diagnostics;
using Duxel.App;
using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

// Match the point coordinates in tests/Duxel.MacOS.App.Tests/SampleControls.swift.
// This draws the public widgets with their own intrinsic sizes and production renderer.
internal sealed class MacStyleProbe : UiScreen, IDisposable
{
    private readonly List<(int X, int Y, UiWidget Part, bool Disabled)> _parts = [];
    private readonly DuxelFrameCapture _capture = new();
    private readonly string _path;
    private readonly Stopwatch _elapsed = new();
    private readonly Action? _onShown;
    private readonly Func<string, bool>? _captureWindow;
    private bool _requested;
    private volatile bool _saved;

    internal static void Run(string path, string scheme, Action<DuxelAppOptions> run, Action? onShown = null,
        Func<string, bool>? captureWindow = null)
    {
        using var probe = new MacStyleProbe(path, onShown, captureWindow);
        var design = scheme switch
        {
            "light" => GlassTheme.Light,
            "dark" => GlassTheme.Dark,
            _ => throw new ArgumentException("Specify light or dark.", nameof(scheme))
        };
        if (Environment.GetEnvironmentVariable("DUXEL_VERIFY_APPKIT") == "1")
            design = design with { ControlRenderer = GlassControlRenderer.AppKit };
        Console.WriteLine($"renderer={design.ControlRenderer}");
        var options = DuxelApp.Options(probe, "Duxel · Liquid Glass", 810, 568);
        run(options with
        {
            Design = design.Compile(),
            Window = options.Window with { MinWidth = 0, MinHeight = 0 },
            Frame = options.Frame with { Capture = probe._capture, IsAnimationActiveProvider = static () => true }
        });
        if (!probe._saved) throw new InvalidOperationException("No style capture was produced.");
    }

    private MacStyleProbe(string path, Action? onShown, Func<string, bool>? captureWindow)
    {
        _captureWindow = captureWindow;
        _onShown = onShown;
        _path = Path.GetFullPath(path);
        if (File.Exists(_path)) throw new IOException($"Use a new output file: {_path}");
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        for (int col = 0; col < 2; ++col)
        {
            int x = 24 + col * 403;
            void Add(int left, int top, UiWidget control, bool interactive = true) =>
                _parts.Add((x + left, top, control, interactive && col != 0));

            Add(2,18,Glass.Text(col == 0 ? "버튼과 선택" : "컨트롤 상태", emphasized: true), false);
            Add(0,54,Widget.Button("취소"));
            Add(86,54,Widget.Button("확인", role: UiButtonRole.Primary));
            Add(174,54,Widget.Button("조절…"));
            Add(274,49,Glass.Button("더 보기", static () => { }, new() { Style = GlassButtonStyle.Glass }));
            for (int row = 0; row < 2; ++row)
            {
                int y = 100 + row * 36;
                Add(0,y,Widget.Checkbox("알림 허용", new UiState<bool>(row == 0).Binding));
                Add(153,y,Glass.Switch("", new UiState<bool>(row == 0).Binding, new(AccessibleName: "알림")));
                Add(251,y,Glass.RadioGroup("색상", new UiState<string?>(row == 0 ? "mode" : null).Binding,
                    [new("mode", row == 0 ? "라이트 모드" : "다크 모드")], width: 0));
            }
            Add(0,181,Widget.Slider("레벨", new UiState<float>(43).Binding, width: 343));
            Add(0,225,Widget.SegmentedControl("위치", new UiState<string?>("view").Binding,
                [new("general","일반"),new("view","화면 모드"),new("sidebar","사이드바")],344));
            Add(0,271,Glass.SearchBox("검색",new UiState<string>("").Binding,213));
            Add(225,271,Widget.Select("모드",new UiState<string?>("auto").Binding,
                [new("auto","자동"),new("day","라이트 모드"),new("night","다크 모드")],118));
            Add(0,314,Widget.TextField("이름", new UiState<string>("화면 모드 설정").Binding, width: 343));
            Add(0,360,Glass.Group(Dux.SizedBox(width: 320, height: 81)),false);
            Add(16,373,Widget.Text("강조 색상"),false);
            Add(13,405,Glass.Divider(318),false);
            Add(16,424,Widget.Text("투명도 줄이기"),false);
            Add(291,423,Glass.Switch("",new UiState<bool>(true).Binding,new(AccessibleName: "투명도 줄이기")));
            Add(0,485,Glass.ComboBox("화면 모드",new UiState<string>("자동").Binding,new UiState<string?>("auto").Binding,
                [new("auto","자동"),new("day","라이트 모드"),new("night","다크 모드")],213));
            Add(225,485,Glass.Stepper("복사본",new UiState<int>(12).Binding,width:118));
            float progress = col == 0 ? .43f : .72f;
            Add(0,524,Widget.ProgressBar("진행률", () => progress, width:343),false);
        }
    }

    public override void Render(UiImmediateContext ui)
    {
        if (!_elapsed.IsRunning)
        {
            _elapsed.Start();
            _onShown?.Invoke();
        }
        ui.EnableRootViewportContentLayout(contentPadding: 0);
        bool save = ui.IsPresentationPass && !_requested && _elapsed.ElapsedMilliseconds >= 700;
        for (int i = 0; i < _parts.Count; ++i)
        {
            var (x, y, part, disabled) = _parts[i];
            ui.SetCursorScreenPos(new(x,y));
            ui.PushID(i);
            ui.BeginDisabled(disabled);
            try
            {
                part.Render(ui);
                if (save)
                {
                    var size = ui.GetItemRectSize();
                    Console.WriteLine(FormattableString.Invariant($"view\t{i}\t{x},{y},{size.X},{size.Y}"));
                }
            }
            finally { ui.EndDisabled(); ui.PopID(); }
        }
        if (save)
        {
            Console.WriteLine($"Host active={ui.IsHostWindowActive}");
            _requested = true;
            if (_captureWindow is null && !_capture.Request(image =>
            {
                DuxelFrameCapture.SavePng(_path, image);
                _saved = true;
                DuxelApp.Exit();
            })) throw new InvalidOperationException("Unexpected pending capture.");
        }
        if (_requested && !_saved && _captureWindow?.Invoke(_path) == true)
        {
            _saved = true;
            DuxelApp.Exit();
        }
        if (_elapsed.Elapsed.TotalSeconds > 10) throw new TimeoutException("Frame capture did not complete.");
        DuxelApp.RequestFrame();
    }

    public void Dispose()
    {
        foreach (var part in _parts) part.Part.Dispose();
    }
}
#endif
