#if DUXEL_GALLERY_VERIFICATION
using Duxel.Core;
using static Duxel.Core.UiAccessibilityRole;

namespace Duxel.Gallery;

internal sealed partial class MacInputProbe
{
    private static string Field(string text) => text.Replace('\t',' ').Replace('\n',' ').Replace('\r',' ');

    private IEnumerable<int> OpenVariant(string page, UiAccessibilityNode tab, float offset)
    {
        _fresh?.Dispose();
        _fresh = RouteLinks(new ObserverScreen(_services, _session));
        foreach (int wait in Page(page)) yield return wait;
        if (tab.Id is not null)
        {
            var entry = Controls().Where(n => n.Role == Tab && n.Name == tab.Name && n.Enabled)
                .OrderBy(n => Math.Abs(n.Bounds.Y-tab.Bounds.Y) + Math.Abs(n.Bounds.X-tab.Bounds.X)).FirstOrDefault();
            if (entry.Id is null) throw new InvalidOperationException($"Lost tab '{tab.Name}' on '{page}'.");
            foreach (int wait in Press(entry.ClickablePoint ?? Point(entry.Bounds))) yield return wait;
            yield return 6;
            string target = entry.Name;
            if (entry.Expansion == UiAccessibilityExpansionState.Collapsed)
            {
                if (!Controls().Any(n => n.Id == entry.Id && n.Expansion == UiAccessibilityExpansionState.Expanded))
                    throw new InvalidOperationException($"Tab menu '{target}' did not open on '{page}'.");
                var choices = Controls().Where(n => n.Role == MenuItem && !n.Offscreen).ToArray();
                var choice = choices.First(n => n.Enabled);
                target = choice.Name;
                foreach (int wait in Press(choice.ClickablePoint ?? Point(choice.Bounds))) yield return wait;
                yield return 6;
                if (!Controls().Any(n => n.Id == entry.Id && n.Expansion == UiAccessibilityExpansionState.Collapsed))
                    throw new InvalidOperationException($"Tab menu stayed open on '{page}'.");
                Console.WriteLine($"TAB MENU {page}: {choices.Length} items, selected {target}");
            }
            if (!Controls().Any(n => n.Role == Tab && n.Name == target && n.Selected == true))
                throw new InvalidOperationException($"Tab '{target}' did not become selected on '{page}'.");
        }
        if (offset > 0 && _observer.ExampleScroll is { } body)
        {
            body.Offset = new(0,offset);
            yield return 5;
        }
    }

    // The first viewport of each page is covered by --exercise-pages. Walk
    // previously hidden example tabs and the remainder of the document here.
    private IEnumerable<int> Variants(string[] pages)
    {
        using var log = new StreamWriter(Path.Combine(_output, "variants.tsv")) { AutoFlush = true };
        log.WriteLine("page\tvariant\tscroll\trole\tname\taction\tresult\tobservation");
        int count = 0, sections = 0, missing = 0;
        foreach (string page in Pages(pages))
        {
            if (page is "파일 대화 상자" or "공휴일 제공자") continue;
            foreach (var wait in Page(page)) yield return wait;
            var pixels = _ui.GetRendererFrameMetrics().FramebufferSize;
            float width = pixels.Width / _ui.ContentScale, height = pixels.Height / _ui.ContentScale;
            bool Eligible(UiAccessibilityNode n) => IsSample(n, width, height) && n.Role != Tab;
            var tabs = Controls().Where(n => n.Role == Tab && n.Selected != true && IsSample(n,width,height)).ToArray();
            foreach (var tab in tabs.Prepend(default))
            {
                string caption = tab.Name is null ? "" : Field(tab.Name);
                if (tab.Id is not null)
                {
                    foreach (int wait in OpenVariant(page,tab,0)) yield return wait;
                    string result = tab.Expansion is null ? "selected" : "expanded, picked and closed";
                    File.AppendAllText(Path.Combine(_output,"tabs.tsv"), $"{page}\t{caption}\t{result}\n");
                    sections++;
                }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                float range = _observer.ExampleScroll?.VerticalScrollRange ?? 0;
                float stride = Math.Max(100,height-280);
                bool edited = false;
                for (float offset = 0;; offset = Math.Min(range,offset+stride))
                {
                    Begin($"variant {page} {caption} {offset}");
                    if (offset > 0 && edited)
                    {
                        foreach (int wait in OpenVariant(page,tab,offset)) yield return wait;
                        edited = false;
                    }
                    else if (offset > 0 && _observer.ExampleScroll is { } scroll)
                    {
                        scroll.Offset = new(0,offset);
                        yield return 5;
                    }
                    var batch = Controls().Where(n => Eligible(n) && seen.Add(n.Id)).ToArray();
                    if (offset > 0 || tab.Id is not null)
                    foreach (var target in batch)
                    {
                        var tree = Controls().ToArray();
                        var live = tree.FirstOrDefault(n => n.Id == target.Id && n.Role == target.Role && Eligible(n));
                        if (live.Id is null || _observer.SelectedPage != page)
                        {
                            foreach (int wait in OpenVariant(page,tab,offset)) yield return wait;
                            tree = Controls().ToArray();
                            live = tree.Where(n => n.Role == target.Role && n.Name == target.Name && Eligible(n))
                                .OrderBy(n => Math.Abs(n.Bounds.X-target.Bounds.X)+Math.Abs(n.Bounds.Y-target.Bounds.Y)).FirstOrDefault();
                        }
                        string prefix = $"{page}\t{caption}\t{offset}\t{target.Role}\t{Field(target.Name)}";
                        if (live.Id is null) { log.WriteLine(prefix+"\tskip\tno longer visible\t"); missing++; continue; }
                        foreach (int wait in ExerciseControl(log,prefix,live,tree)) yield return wait;
                        edited = true;
                        count++;
                    }
                    if (offset >= range) break;
                }
            }
            File.AppendAllText(Path.Combine(_output,"routes.txt"),page+"\n");
        }
        if (missing != 0) throw new InvalidOperationException($"{missing} controls no longer visible after reset.");
        Console.WriteLine($"PASS {sections} tab probes, {count} additional input sequences.");
    }
}
#endif
