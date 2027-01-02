using System.Diagnostics;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;
using Duxel.MacOS.App;

namespace Duxel.Gallery;

internal sealed partial class SurfaceSuspensionProbe(SurfaceSuspensionProbe.Event suspend, SurfaceSuspensionProbe.Event restore) : UiScreen
{
    internal enum Event { Poll, Blur, Focus, Minimize = 13, Restore, Hide, Show, Stage, Unstage }
    [LibraryImport("libDuxelMacTests.dylib", EntryPoint = "dx_test_game_input")]
    private static partial int Send(Event action, double x = 0, double y = 0);
    private int _frames, _hidden;

    public override void Render(UiImmediateContext ui)
    {
        if (ui.IsPresentationPass) Interlocked.Increment(ref _frames);
    }

    internal static int Run(Event suspend)
    {
        var screen = new SurfaceSuspensionProbe(suspend, suspend switch
        {
            Event.Minimize => Event.Restore,
            Event.Hide => Event.Show,
            Event.Stage => Event.Unstage,
            _ => throw new ArgumentOutOfRangeException(nameof(suspend))
        });
        var options = DuxelApp.Options(screen, "Suspend and restore", 480, 320);
        var probe = Task.Run(screen.Exercise);
        DuxelMacApp.Run(options with
        {
            Font = DuxelMacApp.SystemFonts,
            Frame = options.Frame with
            {
                IsAnimationActiveProvider = static () => true,
                SurfaceUnavailable = () => Interlocked.Increment(ref screen._hidden)
            }
        });
        probe.GetAwaiter().GetResult();
        string mode = suspend switch { Event.Minimize => "minimized", Event.Hide => "hidden", _ => "stage" };
        Console.WriteLine($"{mode} window passed (suspend, wake, restore, exit)");
        return 0;
    }

    private async Task Exercise()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        async Task Until(Func<bool> done)
        {
            while (!done()) await Task.Delay(15, deadline.Token);
        }
        async Task Window(Event action)
        {
            Send(action);
            await Until(() => Send(Event.Poll) != 0);
            int expected = action switch
            {
                Event.Minimize or Event.Hide or Event.Stage => 3,
                Event.Blur => 2,
                _ => 1
            };
            if (Send(Event.Poll) != expected)
                throw new InvalidOperationException($"AppKit failed to {action} the test window.");
        }

        try
        {
            await Until(() => Volatile.Read(ref _frames) >= 5);
            if (suspend == Event.Stage)
            {
                await Window(Event.Blur);
                int initial = Volatile.Read(ref _frames);
                await Until(() => Volatile.Read(ref _frames) > initial + 5);
                if (Volatile.Read(ref _hidden) != 0) throw new InvalidOperationException("Focus loss paused a visible window.");
                await Window(Event.Focus);
            }
            var elapsed = Stopwatch.StartNew();
            await Window(suspend);
            long actionMs = elapsed.ElapsedMilliseconds;
            await Until(() => Volatile.Read(ref _hidden) > 0 || elapsed.ElapsedMilliseconds >= 2500);
            Console.WriteLine($"AppKit {actionMs} ms, suspension {elapsed.ElapsedMilliseconds} ms");
            int frames = Volatile.Read(ref _frames), hidden = Volatile.Read(ref _hidden);
            await Task.Delay(600, deadline.Token);
            int extra = Volatile.Read(ref _frames) - frames;
            Console.WriteLine($"suspended callbacks={hidden} extraFrames={extra}");
            if (hidden == 0) throw new InvalidOperationException("No surface suspension callback.");
            if (extra != 0) throw new InvalidOperationException("The hidden surface is still rendering.");
            int before = Volatile.Read(ref _hidden);
            elapsed.Restart();
            DuxelApp.RequestFrame();
            await Until(() => Volatile.Read(ref _hidden) > before);
            Console.WriteLine($"Suspended request {elapsed.ElapsedMilliseconds} ms");
            elapsed.Restart();
            await Window(restore);
            frames = Volatile.Read(ref _frames);
            await Until(() => Volatile.Read(ref _frames) > frames + 2);
            Console.WriteLine($"Restored {elapsed.ElapsedMilliseconds} ms");
            before = Volatile.Read(ref _hidden);
            await Window(suspend);
            await Until(() => Volatile.Read(ref _hidden) > before);
        }
        finally { DuxelApp.Exit(); }
    }
}
