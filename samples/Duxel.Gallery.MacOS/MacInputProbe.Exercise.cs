#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    // This is an input/crash sweep, not a claim that every click changes a
    // value. The explicit scenarios test those postconditions separately.
    // The sidebar and toolbar change size with the host, theme and text scale.
    private bool InPage(UiAccessibilityNode node) =>
        node.Bounds.X >= _observer.PageOrigin.X && node.Bounds.Y >= _observer.PageOrigin.Y;

    private bool IsSample(UiAccessibilityNode node, float width, float height)
    {
        if (node is not { Enabled: true, Offscreen: false } || node.IsPassword || node.Modal ||
            !node.SupportsInvoke && node.Role is not (Button or Tab or RadioButton or Checkbox or Switch or Slider
                or ComboBox or Option or SpinButton or TreeItem or TreeGridRow or ListItem or Edit or SearchBox
                or Accordion or GridCell or Row))
            return false;
        // "Downloaded only" and "Share pressed state" are local controls.
        // Use capabilities rather than excluding controls by a word in their label.
        if (node.Role == Edit && node.ReadOnly ||
            node.Name is "페이지 전체 C# 복사" or "YAML 편집" or "API 레퍼런스" or "예제로 돌아가기") return false;
        var point = node.ClickablePoint ?? Point(node.Bounds);
        return InPage(node) && point.X < width-8 && point.Y < height-10;
    }

    private static bool Popup(UiAccessibilityNode n) =>
        n.Modal || n.Role is Menu or MenuItem or Dialog or ListBox;

    private IEnumerable<int> Exercise(string[] pages)
    {
        int completed = 0, pressed = 0, restored = 0;
        string log = Path.Combine(_output, "events.tsv");
        using var records = new StreamWriter(log) { AutoFlush = true };
        records.WriteLine("page\trole\tname\taction\tresult\tobservation");
        foreach (string page in Pages(pages))
        {
            foreach (int wait in Page(page)) yield return wait;
            float scale = _ui.ContentScale;
            var display = _ui.GetRendererFrameMetrics().FramebufferSize;
            float width = display.Width/scale, height = display.Height/scale;
            bool Eligible(UiAccessibilityNode n) => IsSample(n, width, height);
            // File panels are verified with an explicit, process-local cancel.
            // Network-backed calendar requests are outside this local sweep.
            var initial = page is "파일 대화 상자" or "공휴일 제공자" ? [] :
                Controls().Where(Eligible).OrderBy(n => n.Role is Tab or ComboBox ? 2 : n.Role == Button ? 1 : 0)
                    .ThenBy(n => n.Bounds.Y).ThenBy(n => n.Bounds.X).ToArray();
            int count = 0;
            foreach (var target in initial)
            {
                var name = target.Name.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
                string prefix = $"{page}\t{target.Role}\t{name}";
                // Re-resolve after every edit: a control may have moved,
                // changed its caption, closed a popup or left the viewport.
                var tree = Controls().ToArray();
                var live = tree.FirstOrDefault(n => n.Id == target.Id && n.Role == target.Role && Eligible(n));
                if (live.Id is null || _observer.SelectedPage != page)
                {
                    // Reset only after a previous gesture hid a target. Scope
                    // identities can be different on a newly constructed page.
                    _fresh?.Dispose();
                    _fresh = RouteLinks(new ObserverScreen(_services, _session));
                    foreach (int wait in Page(page)) yield return wait;
                    tree = Controls().ToArray();
                    live = tree.Where(n => n.Name == target.Name && n.Role == target.Role && Eligible(n))
                        .OrderBy(n => MathF.Abs(n.Bounds.X-target.Bounds.X)+MathF.Abs(n.Bounds.Y-target.Bounds.Y)).FirstOrDefault();
                    if (live.Id is null)
                    {
                        records.WriteLine(prefix+"\tskip\tno longer visible\t");
                        continue;
                    }
                    restored++;
                }
                foreach (int wait in ExerciseControl(records, prefix, live, tree)) yield return wait;
                pressed++;
                count++;
            }
            File.AppendAllText(Path.Combine(_output,"pages.tsv"), $"{page}\t{count}\t{initial.Length}\n");
            if (count != initial.Length)
                throw new InvalidOperationException($"Lost {initial.Length - count} controls on '{page}' after reset.");
            completed++;
        }
        Console.WriteLine($"PASS {completed} pages, {pressed} local pointer sequences ({restored} after resetting a sample).");
    }
    private IEnumerable<int> ExerciseControl(StreamWriter records, string prefix, UiAccessibilityNode live, UiAccessibilityNode[] tree)
    {
        var point = live.ClickablePoint ?? Point(live.Bounds);
        UiVector2? end = null;
        if (live is { Role: Slider, Range: { } range })
        {
            float value = range.Value > (range.Minimum+range.Maximum)/2 ? .3f : .7f;
            end = range.Vertical ? Point(live.Bounds,.5f,value) : Point(live.Bounds,value);
        }
        _link = null;
        Console.WriteLine($"EXERCISE {prefix}");
        foreach (int wait in Press(point,end)) yield return wait;
        var after = Controls().ToArray();
        var changed = after.FirstOrDefault(n => n.Id==live.Id && n.Role==live.Role);
        string result = changed.Id is null ? "removed" :
            live.ToggleState != changed.ToggleState || live.Selected != changed.Selected || live.Range != changed.Range
            || live.Value != changed.Value || live.Name != changed.Name ? "changed" :
            changed.Focused && !live.Focused ? "focused" : "delivered";
        int popupDelta = after.Count(Popup) - tree.Count(Popup);
        if (live.Role == Link && live.Name == GalleryText.Get("Live link") &&
            _link?.AbsoluteUri != "https://github.com/dimohy/Duxel")
            throw new InvalidOperationException("The typography link did not request the expected URL.");
        string observation = _link is not null ? "link requested" : popupDelta > 0 ? "popup opened" : popupDelta < 0 ? "popup closed" :
            changed.Id is null ? "" :
            changed.Expansion != live.Expansion ? "expansion" :
            changed.Busy != live.Busy ? "busy" :
            changed.Enabled != live.Enabled ? "enabled" :
            result == "delivered" && after.Any(n => n.Focused && n.Id != live.Id &&
                !tree.Any(b => b.Focused && b.Id == n.Id)) ? "focus moved" : "";
        records.WriteLine(prefix+"\t"+(end is null ? "click" : "drag")+"\t"+result+"\t"+observation);
        if (popupDelta > 0)
            foreach (int wait in Key(53,"\u001b")) yield return wait;
    }
}
#endif
