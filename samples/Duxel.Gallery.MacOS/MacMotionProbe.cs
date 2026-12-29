#if DUXEL_GALLERY_VERIFICATION
using System.Diagnostics;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;
using Duxel.LiquidGlass;
using Duxel.MacOS.App;

namespace Duxel.Gallery;

// The left column uses the public widgets. Motion.m adds an independent
// column of AppKit controls to the very same window, display and clock.
internal sealed partial class MacMotionProbe : UiScreen, IDisposable
{
    [LibraryImport("libDuxelMacTests.dylib", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void dx_motion_begin(string folder, int dark);
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial int dx_motion_status();

    private readonly Stopwatch _elapsed = new(), _active = new();
    private readonly UiState<bool> _toggle = new(false), _sound = new(false);
    private readonly UiState<string?> _mode = new(null), _unit = new("day");
    private readonly UiState<float> _level = new(25);
    private int _clicks;
    private readonly UiWidget[] _controls;
    private readonly string _folder;
    private readonly bool _dark;
    private bool _started, _done, _sawToggle, _sawCheck;

    private MacMotionProbe(string path, string scheme)
    {
        _folder = Path.GetFullPath(path);
        _dark = scheme switch { "dark" => true, "light" => false, _ => throw new ArgumentException("Expected light or dark.") };
        if (Directory.Exists(_folder)) throw new IOException("Use a fresh motion directory.");
        Directory.CreateDirectory(_folder);
        _controls =
        [
            Glass.Switch("", _toggle.Binding, new(AccessibleName: "알림")),
            Widget.Checkbox("알림 허용", _sound.Binding),
            Glass.RadioGroup("모드", _mode.Binding, [new("light", "라이트 모드")], width: 0),
            Widget.Button("취소", Click),
            Widget.Button("확인", Click, UiButtonRole.Primary),
            Glass.Button("더 보기", Click, new() { Style = GlassButtonStyle.Glass }),
            Widget.SegmentedControl("보기", _unit.Binding, [new("day","일"), new("week","주"), new("month","월")], 264),
            Widget.Slider("크기", _level.Binding, width: 264)
        ];
    }

    private void Click() => _clicks++;

    internal static void Run(string folder, string scheme)
    {
        using var probe = new MacMotionProbe(folder, scheme);
        var options = DuxelApp.Options(probe, "Duxel · AppKit", 640, 400, vsync: false);
        var renderer = Environment.GetEnvironmentVariable("DUXEL_VERIFY_APPKIT") == "1"
            ? GlassControlRenderer.AppKit : GlassControlRenderer.Duxel;
        var design = (probe._dark ? GlassTheme.Dark : GlassTheme.Light) with { ControlRenderer = renderer };
        Console.WriteLine($"renderer={renderer}");
        DuxelMacApp.Run(options with
        {
            Design = design.Compile(),
            Font = DuxelMacApp.SystemFonts with { FastStartup = false },
            Window = options.Window with { MinWidth = 0, MinHeight = 0 },
            Frame = options.Frame with { IsAnimationActiveProvider = static () => true }
        });
        if (!probe._done) throw new InvalidOperationException("The paired motion run ended early.");
    }

    public override void Render(UiImmediateContext ui)
    {
        if (!_elapsed.IsRunning) _elapsed.Start();
        ui.EnableRootViewportContentLayout(contentPadding: 0);
        for (int i = 0; i < _controls.Length; i++)
        {
            ui.SetCursorScreenPos(new(24, 20 + 48 * i));
            ui.PushID(i);
            try { _controls[i].Render(ui); }
            finally { ui.PopID(); }
        }
        if (!ui.IsPresentationPass || _done) return;
        _sawToggle |= _toggle.Value;
        _sawCheck |= _sound.Value;
        if (!ui.IsHostWindowActive) _active.Reset();
        else if (!_active.IsRunning) _active.Start();
        if (!_started && _active.ElapsedMilliseconds > 800)
        {
            Console.WriteLine($"host reducedMotion={ui.HostPrefersReducedMotion} backdrop={ui.SupportsBackdropFilters}");
            dx_motion_begin(_folder, _dark ? 1 : 0);
            _started = true;
        }
        if (_started && dx_motion_status() is var status && status != 0)
        {
            if (status < 0) throw new InvalidOperationException("AppKit motion capture failed.");
            Console.WriteLine($"switch={_sawToggle}->{_toggle.Value} check={_sawCheck}->{_sound.Value} radio={_mode.Value} clicks={_clicks} unit={_unit.Value} level={_level.Value}");
            if (!_sawToggle || _toggle.Value || !_sawCheck || _sound.Value || _mode.Value != "light" ||
                _clicks != 3 || _unit.Value != "month" || Math.Abs(_level.Value - 68) > .5f)
                throw new InvalidOperationException("A control did not respond to the motion sequence.");
            _done = true;
            DuxelApp.Exit();
        }
        if (_elapsed.Elapsed.TotalSeconds > 50) throw new TimeoutException("No complete paired motion sequence.");
    }

    public void Dispose()
    {
        foreach (var control in _controls) control.Dispose();
    }
}
#endif
