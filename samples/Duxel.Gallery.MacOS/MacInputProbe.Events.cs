#if DUXEL_GALLERY_VERIFICATION
using Duxel.App;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    [LibraryImport("libDuxelMacTests.dylib", EntryPoint = "dx_test_deactivate")]
    internal static partial void Deactivate();
    [LibraryImport("libDuxelMacTests.dylib", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void dx_test_key(int key, string payload, int modifiers);
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial void dx_test_resize(int width, int height);
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial void dx_test_history(int button);
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial void dx_test_wheel(float x, float y, float dx, float dy, int count, int precise);
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial int dx_test_cancel_panel(int kind);

    private int _checks;
    private volatile string? _written;
    private readonly HashSet<string> _shotNames = new(StringComparer.OrdinalIgnoreCase);

    private void Begin(string action)
    {
        _action = action;
        _clock.Restart();
    }

    private void Passed(string message)
    {
        string line = $"{++_checks}\t{_observer.SelectedPage}\t{message}";
        Console.WriteLine("PASS " + line);
        File.AppendAllText(Path.Combine(_output, "passed.tsv"), line + "\n");
    }

    private UiAccessibilityNode Node(string name, UiAccessibilityRole? role = null)
    {
        foreach (var n in Controls())
            if (n.Name == name && n.Enabled && (role is null || role == n.Role)) return n;
        WriteTree(Path.Combine(_output, "failure.json"));
        throw new InvalidOperationException($"No enabled {role} '{name}' on {_observer.SelectedPage}.");
    }

    private bool Label(string contains) => Controls().Any(n => n.Role == UiAccessibilityRole.Label && n.Name.Contains(contains));
    private static UiVector2 Point(UiRect rect, float x = .5f, float y = .5f) =>
        new(rect.X + rect.Width*x, rect.Y + rect.Height*y);

    private IEnumerable<int> Page(string page)
    {
        Begin(page);
        _observer.SelectedPage = page;
        yield return 6;
        if (_observer.SelectedPage != page) throw new InvalidOperationException($"Could not select {page}.");
    }

    private IEnumerable<int> Expect(string message, Func<bool> predicate)
    {
        Begin(message);
        do { yield return 1; } while (!predicate());
        Passed(message);
    }

    private IEnumerable<int> Shot(string stem)
    {
        string name = stem;
        for (int copy = 2; !_shotNames.Add(name); copy++) name = $"{stem}-{copy}";
        Begin("capture " + name);
        _written = null;
        if (!Capture.Request(image =>
        {
            DuxelFrameCapture.SavePng(Path.Combine(_output, name+".png"), image);
            _written = name;
        })) throw new InvalidOperationException("Capture already pending.");
        do { yield return 1; } while (_written != name);
    }

    private IEnumerable<int> WindowShot(string name)
    {
        // Wait until a normal presentation has replaced any readback frame.
        Begin("window capture " + name);
        do { yield return 2; } while (_clock.ElapsedMilliseconds < 150);
        string path = Path.Combine(_output, name + ".png");
        while (!CaptureWindow(path, catalog: false)) yield return 2;
    }

    private IEnumerable<int> Settle(int milliseconds)
    {
        Begin("settling transition");
        do { yield return 2; } while (_clock.ElapsedMilliseconds < milliseconds);
    }

    private (int Kind, UiVector2 Point)? _pendingPointer;

    // A down or up can be followed by a tracking-area move in the same AppKit batch.
    // Observe the ordered events before controls handle them. Advance the script only
    // when the final pass has presented the resulting state.
    private void ObservePointer(UiImmediateContext ui)
    {
        if (_pendingPointer is not { } pending) return;
        var pos = ui.GetMousePos();
        if (Math.Abs(pos.X - pending.Point.X) >= 1 || Math.Abs(pos.Y - pending.Point.Y) >= 1) return;
        if (pending.Kind switch
        {
            0 => !ui.IsMouseDown(0),
            1 => ui.IsMouseClicked(0),
            2 => ui.IsMouseReleased(0),
            3 => ui.IsMouseDown(0),
            _ => throw new ArgumentOutOfRangeException(nameof(pending.Kind))
        }) _pendingPointer = null;
    }

    private IEnumerable<int> Pointer(int kind, UiVector2 point)
    {
        Begin($"pointer {kind} at {point}");
        _pendingPointer = (kind, point);
        dx_test_pointer(kind, point.X, point.Y);
        do { yield return 1; }
        while (_pendingPointer is not null || _ui.IsMouseDown(0) != (kind is 1 or 3));
    }

    private IEnumerable<int> Press(UiVector2 point, UiVector2? target = null, int holdMs = 0)
    {
        foreach (int wait in Pointer(0, point)) yield return wait;
        foreach (int wait in Pointer(1, point)) yield return wait;
        if (holdMs > 0)
            foreach (int wait in Settle(holdMs)) yield return wait;
        if (target is { } end)
        {
            for (int i = 1; i <= 6; i++)
            {
                var next = new UiVector2(point.X+(end.X-point.X)*i/6, point.Y+(end.Y-point.Y)*i/6);
                foreach (int wait in Pointer(3, next)) yield return wait;
            }
        }
        foreach (int wait in Pointer(2, target ?? point)) yield return wait;
        yield return 3;
    }

    private IEnumerable<int> Click(string name, UiAccessibilityRole role = UiAccessibilityRole.Button)
    {
        var node = Node(name, role);
        return Press(node.ClickablePoint ?? Point(node.Bounds));
    }

    private IEnumerable<int> Key(int code, string text, int mods = 0)
    {
        Begin($"key {code}");
        dx_test_key(code, text, mods);
        do { yield return 2; } while (_clock.ElapsedMilliseconds < 30);
    }

    private IEnumerable<int> Wheel(float delta) => Wheel(new(115, 342), 0, delta);

    private IEnumerable<int> Wheel(UiVector2 point, float dx, float dy)
    {
        Begin("scroll " + point);
        dx_test_wheel(point.X, point.Y, dx, dy, 1, 0);
        do { yield return 2; } while (_clock.ElapsedMilliseconds < 60);
    }

    private IEnumerable<int> Resize(int width, int height)
    {
        Begin($"window {width}x{height}");
        dx_test_resize(width, height);
        // AppKit can resize the Metal layer before the UI receives the new bounds.
        // Wait for both sizes, then let the accessibility snapshot finish publishing.
        for (;;)
        {
            yield return 1;
            var viewport = _ui.GetMainViewport();
            var pixels = new PlatformSize((int)MathF.Round(width * _ui.ContentScale),
                (int)MathF.Round(height * _ui.ContentScale));
            if (viewport.Pos.X + viewport.Size.X == width && viewport.Pos.Y + viewport.Size.Y == height &&
                _ui.GetRendererFrameMetrics().FramebufferSize == pixels) break;
        }
        yield return 1;
        Passed(_action);
    }
}
#endif
