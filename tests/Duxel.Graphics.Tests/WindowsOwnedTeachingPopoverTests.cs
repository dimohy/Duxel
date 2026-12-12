using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Duxel.App;
using Duxel.Core;
using Duxel.Platform.Windows;

internal static partial class WindowsOwnedPopupCaptureTests
{
    internal static void TeachingPopover()
    {
        var session = new DuxelAppSession();
        using var platform = new WindowsPlatformBackend(new()
        {
            Width = 420, Height = 320, CenterOnScreen = true, VSync = false,
            Title = "Duxel teaching popover test", TrayOptions = new(),
            FrameInvalidated = session.RequestFrame, KeyRepeatSettingsProvider = new WindowsKeyRepeatSettingsProvider()
        });
        var completed = 0;
        using var guide = Fluent.TeachingPopover("Guide", new UiTeachingStep[]
        {
            new("First", "Advance to the next step."), new("Last", "Finish this guide.")
        }, new(DoneLabel: "Finish", Popover: new UiPopoverOptions(Width: 234, MotionEnabled: false, WithArrow: true,
            Positioning: new() { Position = UiPopupPosition.After }) { Viewport = UiPopoverViewport.WorkArea }),
            () => completed++);
        var screen = new TeachingScreen(session, platform, guide, () => completed);
        session.RunCore(new()
        {
            Screen = screen, Design = UiCompiledDesign.Windows11Dark,
            Window = new() { Width = 420, Height = 320, UseDuxelTitleBar = false, VSync = false },
            Frame = new() { EnableIdleFrameSkip = false, UseEventDrivenPlatformLoop = true }
        }, platform);
        if (!screen.Finished || completed != 1)
            throw new InvalidOperationException("Teaching popover did not complete exactly once.");
        Console.WriteLine("PASS Windows displayed an owned popover outside the parent, advanced and closed it.");
    }

    private sealed class TeachingScreen(DuxelAppSession session, WindowsPlatformBackend platform,
        UiWidget guide, Func<int> completed) : UiScreen
    {
        private int _phase;
        private int _frames;
        private readonly Stopwatch _elapsed = Stopwatch.StartNew();
        internal bool Finished { get; private set; }

        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.SetCursorScreenPos(new(Math.Max(4, ui.GetContentRegionAvail().X - 86), 110));
            guide.Render(ui);
            ui.RequestFrameAt(ui.GetTime());
            if (Finished || ++_frames < 3) return;

            var owner = platform.WindowHandle;
            var popups = OwnedWindows(owner).Where(w => IsWindowVisible(w) != 0 &&
                (GetWindowLongW(w, -20) & 0x20) == 0).ToArray(); // Exclude click-through shadows.
            var tree = platform.AccessibilityTree;
            var nodes = tree.CaptureSnapshot().Elements;
            if (_elapsed.Elapsed.TotalSeconds > 12 || _frames > 750)
                throw new InvalidOperationException($"No progress at step {_phase}, visible windows: {popups.Length}, " +
                    string.Join(", ", nodes.Select(e => $"{e.Node.Role}={e.Node.Name} ({e.Node.Offscreen})")));

            if (_phase == 3)
            {
                if (completed() != 1 || popups.Length != 0 ||
                    nodes.Any(e => !e.Node.Offscreen && e.Node.Name == "Finish")) return;
                Finished = true;
                session.Exit();
                return;
            }

            var label = _phase switch { 0 => "Guide", 1 => "Next", _ => "Finish" };
            var item = nodes.SingleOrDefault(e => e.Node.Name == label && e.Node.Role == UiAccessibilityRole.Button && !e.Node.Offscreen);
            if (item.Node.Id is null) return;
            if (_phase != 0)
            {
                if (popups.Length == 0) return;
                var parent = Bounds(owner);
                var panel = Bounds(popups.Single());
                if (panel.Right <= parent.Right && panel.Left >= parent.Left &&
                    panel.Top >= parent.Top && panel.Bottom <= parent.Bottom)
                    throw new InvalidOperationException("The owned popup must extend beyond the window frame.");
                Console.WriteLine($"PASS {label} owner=({parent.Left},{parent.Top})..({parent.Right},{parent.Bottom}) " +
                    $"popup=({panel.Left},{panel.Top})..({panel.Right},{panel.Bottom})");
            }
            if (tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false)
                != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Cannot invoke " + label);
            _phase++;
        }
    }

    private static NativeRect Bounds(nint window) =>
        GetWindowRect(window, out var bounds) != 0 ? bounds : throw new Win32Exception();

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { internal int Left, Top, Right, Bottom; }

    [LibraryImport("user32.dll")] private static partial int IsWindowVisible(nint window);
    [LibraryImport("user32.dll")] private static partial int GetWindowLongW(nint window, int index);
    [LibraryImport("user32.dll", SetLastError = true)] private static partial int GetWindowRect(nint window, out NativeRect rect);
}
