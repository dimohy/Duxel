#if DUXEL_GALLERY_VERIFICATION
using System.Diagnostics;
using System.Text.Json;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    private readonly IEnumerator<int> _script;
    private UiImmediateContext _ui = null!;
    private int _frames;
    private string _action = "startup";
    private string[] Pages(string[] pages)
    {
        var all = _observer.PageTitles.ToArray();
        foreach (var page in pages)
            if (!all.Contains(page)) throw new ArgumentException($"Unknown Gallery page '{page}'.");
        return pages.Length == 0 ? all : pages;
    }

    private void Tick(UiImmediateContext ui)
    {
        _ui = ui;
        _repairSamples?.Add((Stopwatch.GetTimestamp(), ui.GetRendererFrameMetrics()));
        if (_finished) return;
        if (_clock.Elapsed.TotalSeconds > 5)
        {
            WriteTree(Path.Combine(_output, "failure.json"));
            throw new TimeoutException($"{_observer.SelectedPage} / {_action} timed out at {ui.GetMousePos()}.");
        }
        if (_frames > 0) _frames--;
        else if (_script.MoveNext())
            _frames = Math.Max(0, _script.Current - 1);
        else
        {
            _finished = true;
            _session.Exit();
            return;
        }
        ui.RequestFrameAt(ui.GetTime() + (WaitingForInput ? 3 : .015));
    }

    private IEnumerable<UiAccessibilityNode> Controls() => _ui.AccessibilityTree!.CaptureSnapshot().Elements
        .Select(static e => e.Node).Where(static n => !n.Offscreen && n.Bounds.Width > 0 && n.Bounds.Height > 0);

    private void WriteTree(string path)
    {
        var visible = Controls().Select(n => new { Role = n.Role.ToString(), n.Name, n.Bounds.X, n.Bounds.Y,
            n.Bounds.Width, n.Bounds.Height, n.Enabled, n.Focused, Value = n.IsPassword ? null : n.Value,
            n.Selected, n.Checked, n.Range, n.ClickablePoint });
        File.WriteAllText(path, JsonSerializer.Serialize(visible));
    }

    private IEnumerable<int> Inspect(string[] pages)
    {
        int count = 0;
        foreach (var page in Pages(pages))
        {
            _action = "inspect " + page;
            _clock.Restart();
            _observer.SelectedPage = page;
            yield return 5;
            if (_observer.SelectedPage != page) throw new InvalidOperationException($"Could not open '{page}'.");
            var file = $"{++count:D3}.json";
            WriteTree(Path.Combine(_output, file));
            File.AppendAllText(Path.Combine(_output, "index.tsv"), file+"\t"+page+"\n");
        }
        Console.WriteLine($"PASS {count} Gallery control trees.");
    }

    private IEnumerable<int> Panels(string[] pages)
    {
        int count = 0, sources = 0;
        foreach (var page in Pages(pages))
        {
            Begin(page);
            foreach (int wait in Page(page)) yield return wait;
            var buttons = Controls().Where(n => n is { Role: UiAccessibilityRole.Button, Enabled: true })
                .Select(n => n.Name).ToHashSet();
            if (buttons.Contains("페이지 전체 C# 복사"))
            {
                _clipboard = "";
                foreach (int wait in Click("페이지 전체 C# 복사")) yield return wait;
                Begin("copy C# on " + page);
                while (string.IsNullOrWhiteSpace(_clipboard)) yield return 1;
                File.AppendAllText(Path.Combine(_output,"sources.tsv"), $"{page}\t{_clipboard.Length}\n");
                sources++;
            }
            foreach (var name in new[] { "API 레퍼런스", "YAML 편집" })
            {
                if (!buttons.Contains(name)) continue;
                foreach (int wait in Click(name)) yield return wait;
                Begin("open " + name);
                do { yield return 1; } while (!Controls().Any(n => n.Name == "예제로 돌아가기"));
                if (name == "YAML 편집" && !Controls().Any(n => n.Role == UiAccessibilityRole.Edit && !n.ReadOnly))
                    throw new InvalidOperationException("Missing YAML editor on " + page);
                if (name == "YAML 편집")
                {
                    _clipboard = "";
                    foreach (int wait in Click("YAML 복사")) yield return wait;
                    Begin("copy YAML on " + page);
                    while (!_clipboard.Contains("schema:", StringComparison.Ordinal)) yield return 1;
                }
                foreach (int wait in Click("예제로 돌아가기")) yield return wait;
                Begin("return from " + name);
                do { yield return 1; } while (!Controls().Any(n => n.Name == name && n.Role == UiAccessibilityRole.Button)
                    || Controls().Any(n => n.Name == "예제로 돌아가기"));
                if (_observer.SelectedPage != page) throw new InvalidOperationException("Lost route after " + name);
                Passed(name);
            }
            File.AppendAllText(Path.Combine(_output, "pages.txt"), page+"\n");
            count++;
        }
        Console.WriteLine($"PASS {count} pages, {_checks} panels opened and closed, {sources} C# examples copied.");
    }
}
#endif
