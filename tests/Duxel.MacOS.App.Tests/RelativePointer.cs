using System.Diagnostics;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;
using Duxel.MacOS.App;

namespace Duxel.Gallery;

// AppKit events stay in the test application. The second window takes focus
// during a drag so that cancellation runs even without a matching button-up.
internal sealed partial class RelativePointerProbe : UiScreen
{
    private enum Event { Poll, Blur, Focus, Press, Release, Move, Raw }
    [LibraryImport("libDuxelMacTests.dylib", EntryPoint = "dx_test_game_input")]
    private static partial int Send(Event action, double x = 0, double y = 0);

    private readonly UiRelativePointer _pointer = new() { Enabled = true };
    private readonly Stopwatch _timer = Stopwatch.StartNew();
    private int _step = -1;

    internal static int Run()
    {
        var screen = new RelativePointerProbe();
        var options = DuxelApp.Options(screen, "Relative pointer", 480, 320);
        DuxelMacApp.Run(options with
        {
            Font = DuxelMacApp.SystemFonts,
            Window = options.Window with { RelativePointer = screen._pointer },
            Frame = options.Frame with { IsAnimationActiveProvider = static () => true }
        });
        return screen._step == 10 ? 0 : 1;
    }

    public override void Render(UiImmediateContext ui)
    {
        if (!ui.IsPresentationPass) return;
        if (_timer.Elapsed > TimeSpan.FromSeconds(10))
            throw new TimeoutException($"No input at step {_step}, active={ui.IsHostWindowActive}, captured={_pointer.Captured}.");
        if (_step < 0) { Next(Event.Focus); return; }
        int status = Send(Event.Poll);
        if (status < 0) throw new InvalidOperationException($"AppKit rejected event {_step} ({status}).");
        if (status == 0) return;
        switch (_step)
        {
            case 0 when ui.IsHostWindowActive: Next(Event.Press); break;
            case 1 when _pointer.Captured: Next(Event.Move, 3.25, -1.5); break;
            // Core Graphics stores the unaccelerated fields as whole device counts.
            // AppKit's fallback above carries fractional motion.
            case 2 when Moved(3.25f, -1.5f): Next(Event.Raw, -8, 5); break;
            case 3 when Moved(-8, 5): Next(Event.Release); break;
            case 4 when !_pointer.Captured:
                CheckRelease(false);
                Next(Event.Press);
                break;
            case 5 when _pointer.Captured: Next(Event.Blur); break;
            case 6 when !ui.IsHostWindowActive && !_pointer.Captured:
                CheckRelease(true);
                Next(Event.Focus);
                break;
            case 7 when ui.IsHostWindowActive: Next(Event.Press); break;
            case 8 when _pointer.Captured:
                _pointer.Enabled = false;
                _step++;
                break;
            case 9 when !_pointer.Captured:
                CheckRelease(true);
                Console.WriteLine("relative pointer passed (motion, raw motion, release, focus, disable)");
                _step++;
                DuxelApp.Exit();
                break;
        }
    }

    private void Next(Event action, double x = 0, double y = 0)
    {
        _step++;
        Send(action, x, y);
    }

    private bool Moved(float x, float y)
    {
        var delta = _pointer.Read(out bool cancelled);
        if (!cancelled && delta == default) return false;
        if (cancelled || delta.X != x || delta.Y != y)
            throw new InvalidOperationException($"Expected ({x}, {y}), got {delta}, cancelled={cancelled}.");
        return true;
    }

    private void CheckRelease(bool expected)
    {
        if (_pointer.Read(out bool cancelled) != default || cancelled != expected ||
            _pointer.Read(out cancelled) != default || cancelled)
            throw new InvalidOperationException($"Incorrect release state at step {_step}.");
    }
}
