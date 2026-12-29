#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using Duxel.LiquidGlass;
using System.Runtime.InteropServices;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    [LibraryImport("libDuxelMacTests.dylib", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void dx_motion_row(string? path, int x, int y, int width, int height);
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial int dx_motion_status();
    [LibraryImport("libDuxelMacTests.dylib")]
    private static partial int dx_motion_row_changes();

    private IEnumerable<int> WaitForRow(int target)
    {
        Begin("row recording " + target);
        while (dx_motion_status() is var status && status != target)
        {
            if (status < 0) throw new InvalidOperationException("Cannot sample the displayed Gallery row.");
            yield return 2;
        }
    }

    // The checkbox is 16 pt wide with a 6 pt gap. Include the last 2 pt
    // of the gap to catch text moving left. A mean over the row would hide
    // a one-frame substitution of a different font or baseline.
    private static int CheckCaption(string file, UiRect bounds)
    {
        using var stream = File.OpenRead(file);
        using var input = new BinaryReader(stream);
        byte[]? first = null;
        double last = 0;
        int frames = 0, previousScale = 0;
        while (stream.Position < stream.Length)
        {
            double time = input.ReadDouble();
            int row = input.ReadInt32(), w = input.ReadInt32(), h = input.ReadInt32(), scale = input.ReadInt32();
            if (!double.IsFinite(time) || time < last || row != 0 || scale is < 1 or > 2 ||
                frames > 0 && previousScale != scale ||
                w != (Math.Ceiling(bounds.Width)+6)*scale || h != (Math.Ceiling(bounds.Height)+6)*scale)
                throw new InvalidDataException("Invalid Gallery row recording.");
            last = time;
            previousScale = scale;
            byte[] pixels = new byte[checked(w*h*4)];
            stream.ReadExactly(pixels);
            first ??= pixels;
            int ink = 0;
            for (int y = 0; y < h; ++y)
                for (int x = (3+20)*scale; x < w; ++x)
                {
                    int offset = (y*w+x)*4;
                    if (!first.AsSpan(offset,3).SequenceEqual(pixels.AsSpan(offset,3)))
                        throw new InvalidDataException($"Caption changed at ({x},{y}) in frame {frames} of {file}.");
                    if (Math.Abs(first[offset+1]-first[1]) > 48) ink++;
                }
            if (ink < 20*scale*scale) throw new InvalidDataException("Missing checkbox label.");
            frames++;
        }
        // The stream writes the baseline and distinct changes only.
        if (frames < 9) throw new InvalidDataException("Missing displayed press or release.");
        return frames;
    }

    // Check each transition separately. A transient extra frame during
    // one release cannot stand in for a missed press on a later click.
    private IEnumerable<int> RecordedPointer(int kind, UiVector2 point, string action)
    {
        int before = dx_motion_row_changes();
        foreach (int wait in Pointer(kind,point)) yield return wait;
        Begin(action);
        int hold = kind == 1 ? 160 : 460;
        do
        {
            if (dx_motion_status() != 2 || _clock.ElapsedMilliseconds > 1000)
                throw new InvalidDataException($"Missing displayed {action} after frame {before}.");
            yield return 2;
        } while (_clock.ElapsedMilliseconds < hold || dx_motion_row_changes() <= before);
    }

    [LibraryImport("libDuxelMacTests.dylib", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int dx_test_caption_font(string? title);

    // Capture the actual composited window. Metal readback alone cannot see
    // the NSButton installed over the Metal surface in AppKit mode.
    private IEnumerable<IEnumerable<int>> Typography()
    {
        var previous = _observer.GlassRenderer;
        var shell = _observer.GalleryTheme;
        var widgets = _observer.WidgetTheme;
        var design = _ui.GetStyle(includeRequested: true);
        try
        {
            _observer.WidgetTheme = _observer.GalleryTheme = Widget.GetTheme("Liquid Glass");
            foreach (bool light in new[] { false, true })
            {
                _ui.RequestTheme((light ? UiCompiledDesign.Windows11 : UiCompiledDesign.Windows11Dark).Theme);
                foreach (var (page, resource, stem) in new[]
                {
                    ("Widget.Checkbox", "Play a sound", "checkbox"),
                    ("Liquid Glass / Checkbox", "Show file extensions", "files"),
                    (SharedWidgetsPage.PageTitle, "Play a sound", "shared"),
                    ("Widget.Button", "Apply", "button"),
                    ("Widget.RadioGroup", "List", "radio"),
                    ("Widget.Text", "Profile name", "text"),
                    ("Widget.Text", "Duxel", "binding"),
                    ("Widget.Select", "Once a day", "popup"),
                    ("Widget.Switch", "Allow notifications", "toggle"),
                    ("Widget.SegmentedControl", "List", "selected"),
                    ("Widget.SegmentedControl", "Grid", "segment"),
                    ("위젯 배치", "Widget transforms", "heading")
                })
                {
                    string caption = GalleryText.Get(resource);
                    yield return Page(page);
                    yield return Settle(480);
                    UiAccessibilityNode Caption(string key, string text) => key switch
                    {
                        "text" or "heading" or "binding" => Node(text, UiAccessibilityRole.Label),
                        "popup" => Node(GalleryText.Get("Frequency"), ComboBox),
                        "theme" => Node(GalleryText.Get("Toggle theme"), Switch),
                        "toggle" or "vsync" or "events" or "repaints" => Node(text, Switch),
                        "selected" or "segment" => Node(text, RadioButton),
                        _ => Node(text)
                    };
                    // The four toolbar switches share the Widget.Switch capture.
                    // Keep an independent ink box and font check for each label.
                    (string Key, string Text)[] labels = stem == "toggle"
                        ? [(stem, caption), ("vsync", "V-Sync"), ("events", GalleryText.Get("Event-driven mode")),
                           ("repaints", GalleryText.Get("Highlight repaints")), ("theme", GalleryText.Get("Light mode"))]
                        : [(stem, caption)];
                    var tone = light ? "light" : "dark";
                    var samples = labels.Select(item => (item.Key, item.Text, Original: Caption(item.Key, item.Text))).ToArray();
                    foreach (var (key, _, original) in samples)
                    {
                        var bounds = original.Bounds;
                        Console.WriteLine(FormattableString.Invariant(
                            $"TYPE {key} {tone} {bounds.X} {bounds.Y} {bounds.Width} {bounds.Height} {_ui.ContentScale}"));
                    }
                    foreach (var painter in new[] { GlassControlRenderer.Duxel, GlassControlRenderer.AppKit })
                    {
                        _observer.GlassRenderer = painter;
                        yield return Settle(430);
                        var id = $"{stem}-{tone}-{painter}";
                        foreach (var (key, text, original) in samples)
                        {
                            var check = $"{key}-{tone}-{painter}";
                            yield return Expect(check + " same layout and value", () =>
                            {
                                var actual = Caption(key, text);
                                return _ui.IsHostWindowActive && actual.Bounds == original.Bounds &&
                                    actual.Checked == original.Checked && actual.Selected == original.Selected &&
                                    actual.Value == original.Value;
                            });
                            dx_test_caption_font(text);
                            int expectedSize = painter == GlassControlRenderer.Duxel ? 0 : key == "heading" ? 1600 : 1300;
                            yield return Expect(check + " native title", () => dx_test_caption_font(null) == expectedSize);
                        }
                        yield return WindowShot(id);
                    }
                }
            }
        }
        finally
        {
            _observer.GlassRenderer = previous;
            _observer.WidgetTheme = widgets;
            _observer.GalleryTheme = shell;
            _ui.RequestTheme(design);
        }
    }

    private IEnumerable<IEnumerable<int>> Captions()
    {
        _observer.WidgetTheme = _observer.GalleryTheme = Widget.GetTheme("Liquid Glass");
        foreach (var (page, label, stem) in new[]
        {
            ("Widget.Checkbox", "알림음 재생", "widget"),
            ("Liquid Glass / Checkbox", "파일 확장자 보기", "glass"),
            ("Liquid Glass / Checkbox", "이 기기 기억하기", "top")
        })
        {
            yield return Page(page);
            yield return Settle(630);
            var node = Node(label, Checkbox);
            var bounds = node.Bounds;
            var file = Path.Combine(_output, stem + ".bin");
            Console.WriteLine($"CAPTION {page} {label} bounds {bounds} scale {_ui.ContentScale}");
            dx_motion_row(file,(int)MathF.Floor(bounds.X)-3,(int)MathF.Floor(bounds.Y)-3,
                (int)MathF.Ceiling(bounds.Width)+6,(int)MathF.Ceiling(bounds.Height)+6);
            yield return WaitForRow(2);
            yield return Settle(120);
            var value = node.Checked;
            foreach (bool onLabel in new[] { true, true, false, false })
            {
                float x = onLabel ? bounds.Width*.68f : 8;
                var point = new UiVector2(bounds.X+x,Point(bounds).Y);
                var part = stem + (onLabel ? " label" : " mark");
                yield return Pointer(0, point);
                yield return RecordedPointer(1,point,part+" press");
                yield return RecordedPointer(2,point,part+" release");
                value = !value;
                yield return Expect(part+" toggles", () =>
                    Node(label,Checkbox).Checked == value && Node(label,Checkbox).Bounds == bounds);
            }
            dx_motion_row(null,0,0,0,0);
            yield return WaitForRow(1);
            int frames = CheckCaption(file, bounds);
            Passed($"{label} stayed still through {frames} distinct frames");
        }
    }
}
#endif
