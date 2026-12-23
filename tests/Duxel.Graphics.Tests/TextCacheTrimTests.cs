using Duxel.Core;

/// <summary>Skipping cache scans must not delay or advance the removal of unused text.</summary>
internal static class TextCacheTrimTests
{
    internal static void Run(Action<bool, string> check)
    {
        VerifyFrameDeadlines(check);
        VerifyTimeDeadlines(check);
    }

    private static Func<Action<UiImmediateContext>, float, int> Host(UiContext context)
    {
        ControlFontFixture.Configure(context);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        return (render, seconds) =>
        {
            var entries = 0;
            context.NewFrame(new(seconds, new(640, 480), new(1, 1)), idle, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                // The cache was trimmed just before this frame started drawing.
                entries = ui.DirectTextCacheOccupancy.Entries;
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                render(ui);
            }));
            using var drawing = context.GetDrawData();
            return entries;
        };
    }

    private static void VerifyFrameDeadlines(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        var frame = Host(context);
        void Steady(UiImmediateContext ui) => ui.Text("shown in every frame");
        frame(Steady, 1f / 60);
        var steady = frame(Steady, 1f / 60);
        // One text starts its deadline before a scan was skipped and the other one after it.
        var counts = new List<int>();
        for (var index = 0; index < 760; index++)
        {
            var number = index;
            counts.Add(frame(ui =>
            {
                Steady(ui);
                if (number is 0 or 100)
                    ui.Text($"shown once in frame {number}");
                if (number == 50)
                    ui.TextWithShortCache("short text shown once");
            }, 1f / 60));
        }
        int Added(int index) => counts[index] - steady;
        var first = Added(1);
        var shortText = Added(51) - first;
        check(steady > 0 && first > 0 && shortText > 0, "each new text adds cache entries");
        check(Added(74) == first + shortText && Added(75) == first, "short text leaves the cache 25 frames after its last use");
        check(Added(600) == 2 * first && Added(601) == first, "unused text leaves the cache 601 frames after its last use");
        check(Added(700) == first && Added(701) == 0, "text added while scans were skipped leaves the cache after the same number of frames");
        check(counts[^1] == steady, "text that is still shown stays in the cache");
    }

    private static void VerifyTimeDeadlines(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        var frame = Host(context);
        var code = "var first = 1;\nvar second = \"two\";";
        using var editor = Dux.CodeEditor("editor", Dux.Bind(() => code, next => code = next), new(UiCodeLanguage.CSharp) { Width = 400, Height = 200 });
        static void Steady(UiImmediateContext ui) => ui.Text("shown in every frame");
        for (var index = 0; index < 3; index++)
            frame(ui =>
            {
                Steady(ui);
                editor.Render(ui);
            }, 1f / 60);
        var shown = frame(Steady, 1);
        var kept = shown;
        for (var second = 2; second <= 9; second++)
            kept = frame(Steady, 1);
        frame(Steady, 1);
        var expired = frame(Steady, 1);
        check(kept == shown && expired < shown, "code text stays for ten seconds after its last use and then leaves the cache");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
