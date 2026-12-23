using Duxel.Core;

/// <summary>Skipping repeated and invisible work must not change results.</summary>
internal static class OffscreenWorkTests
{
    internal static void Run(Action<bool, string> check)
    {
        VerifyClippedRectangles(check);
        VerifyCommandPlacement(check);
        VerifyTextHistory(check);
        VerifyMarkdownReuse(check);
    }

    private static T Draw<T>(UiContext context, Action<UiImmediateContext> render, Func<UiDrawData, T> read)
    {
        ControlFontFixture.Configure(context);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)), idle, new(0, 0, 640, 480), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            render(ui);
        }));
        using var drawing = context.GetDrawData();
        return read(drawing);
    }

    private static UiContext CreateContext()
        => new(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));

    private static void VerifyClippedRectangles(Action<bool, string> check)
    {
        using var context = CreateContext();
        var clip = new UiRect(100, 100, 200, 150);
        int Count(params UiRect[] rects) => Draw(context, ui =>
        {
            var list = ui.GetWindowDrawList();
            foreach (var rect in rects)
            {
                list.AddRectFilledRounded(rect, new UiColor(0xFF336699), ui.WhiteTextureId, 6, clip);
                list.AddRectFilledRounded(rect, new UiColor(0xFF336699), ui.WhiteTextureId, 0, clip);
            }
        }, drawing => drawing.DrawLists.Sum(list => list.RectFilledPrimitives?.Count ?? 0));
        var empty = Count();
        check(Count(new UiRect(120, 120, 40, 30)) == empty + 2, "rectangles inside the clip are drawn");
        foreach (var (rect, side) in new[]
        {
            (new UiRect(20, 120, 80, 30), "left"), (new UiRect(300, 120, 80, 30), "right"),
            (new UiRect(120, 20, 40, 80), "top"), (new UiRect(120, 250, 40, 80), "bottom")
        })
            check(Count(rect) == empty + 2, $"a rectangle that touches the {side} edge keeps its antialiased edge");
        foreach (var (rect, side) in new[]
        {
            (new UiRect(0, 120, 50, 30), "left of"), (new UiRect(340, 120, 80, 30), "right of"),
            (new UiRect(120, 0, 40, 50), "above"), (new UiRect(120, 300, 40, 80), "below")
        })
            check(Count(rect) == empty, $"a rectangle {side} the clip is not submitted");
        check(Count(new UiRect(50, 50, 400, 300)) == empty + 2, "a rectangle around the clip is drawn");

        // A glass surface can be outside the clip while the shadow that its filter draws is inside.
        var filter = new object();
        var filtered = Draw(context, ui =>
        {
            var list = ui.GetWindowDrawList();
            list.PushCommandUserData(filter);
            list.AddRectFilledRounded(new UiRect(120, 20, 40, 30), new UiColor(0xFF336699), ui.WhiteTextureId, 6, clip);
            list.AddRectFilledRounded(new UiRect(120, 20, 40, 30), new UiColor(0xFF336699), ui.WhiteTextureId, 0, clip);
            list.PopCommandUserData();
        }, drawing => drawing.DrawLists.Sum(list => list.RectFilledPrimitives?.Count ?? 0));
        check(filtered == empty + 2, "a filter keeps its command when only its fallback rectangle is outside the clip");
    }

    private static void VerifyCommandPlacement(Action<bool, string> check)
    {
        var state = new object();
        var command = new UiDrawCommand(new(1, 2, 3, 4), new(5), 6, 7, 8, null, state, new(9, 10),
            UiDrawCommandKind.RectFilledPrimitives, 0.5f, new(11, 12, 13, 14), true, 15, new UiTextureId(16))
        {
            OpaqueAnalyticRange = true,
            TintFromTextureAlpha = true,
            TextBrushTextureId = new UiTextureId(17)
        };
        var expected = command with { Translation = new(-3, 4.5f), Opacity = 0.25f };
        UiDrawCommand.SetPlacement(ref command, new(-3, 4.5f), 0.25f);
        check(command == expected && command.Translation == new UiVector2(-3, 4.5f) && command.Opacity == 0.25f,
            "moving and fading a command changes these two values only");
    }

    private static void VerifyTextHistory(Action<bool, string> check)
    {
        var random = new Random(7);
        var same = true;
        for (var run = 0; run < 60 && same; run++)
        {
            // A plain list of complete texts is the reference for every step.
            var text = Letters(random.Next(40));
            var history = new UiTextHistory(text);
            var states = new List<string> { text };
            var position = 0;
            for (var step = 0; step < 400 && same; step++)
            {
                var action = random.Next(10);
                if (action < 6)
                {
                    var next = action == 0 ? Letters(random.Next(700)) : Edit(states[position]);
                    var changed = next != states[position];
                    same &= history.Push(next) == changed;
                    if (!changed)
                        continue;
                    states.RemoveRange(position + 1, states.Count - position - 1);
                    states.Add(next);
                    position++;
                }
                else if (action < 8)
                {
                    same &= history.Undo(out var value) == position > 0;
                    position = Math.Max(0, position - 1);
                    same &= value == states[position];
                }
                else
                {
                    same &= history.Redo(out var value) == position < states.Count - 1;
                    position = Math.Min(states.Count - 1, position + 1);
                    same &= value == states[position];
                }
            }
            history.ReleasePooled();
        }
        check(same, "undo and redo restore the exact text after random edits");

        var document = new string('x', 200_000);
        var large = new UiTextHistory(document);
        var before = GC.GetTotalMemory(true);
        for (var index = 0; index < 100; index++)
        {
            document = document.Insert(100_000, "y");
            large.Push(document);
        }
        var held = GC.GetTotalMemory(true) - before;
        check(held < 4_000_000, $"100 edits of a long text do not keep 100 copies of it ({held:N0} bytes)");
        GC.KeepAlive(large);

        string Letters(int length) => string.Create(length, random, (span, source) =>
        {
            for (var index = 0; index < span.Length; index++)
                span[index] = "ab\n가\uD83D\uDE00"[source.Next(6)];
        });

        string Edit(string value)
        {
            var start = random.Next(value.Length + 1);
            var length = random.Next(Math.Min(6, value.Length - start + 1));
            return value[..start] + Letters(random.Next(4)) + value[(start + length)..];
        }
    }

    private static void VerifyMarkdownReuse(Action<bool, string> check)
    {
        const string source = "# Title *one*\n\nSome **bold** words, `code` and [a link](https://example.com).\n\n"
            + "- [x] done item\n- plain item\n\n> quoted text\n\n| A | B |\n| --- | --- |\n| one | two |\n";
        using var context = CreateContext();
        var viewer = new MarkdownViewerWidget("viewer") { Markdown = source, Height = 440 };
        int[] Frame(MarkdownViewerWidget widget) => Draw(context, widget.Render, drawing =>
        {
            var hash = new HashCode();
            var count = 0;
            foreach (var list in drawing.DrawLists)
            {
                if (list.RectFilledPrimitives is { } primitives)
                {
                    foreach (ref readonly var primitive in primitives.AsSpan())
                        hash.Add(primitive);
                }
                foreach (ref readonly var vertex in list.Vertices.AsSpan())
                    hash.Add(vertex);
                count += list.Commands.Count;
            }
            return new[] { hash.ToHashCode(), count };
        });
        Frame(viewer);
        Frame(viewer);
        var settled = Frame(viewer);
        check(settled[1] > 0 && Frame(viewer).SequenceEqual(settled), "a Markdown page looks the same in later frames");
        viewer.Markdown = "Other text";
        Frame(viewer);
        check(!Frame(viewer).SequenceEqual(settled), "a changed source replaces the reused words");
        viewer.Markdown = source;
        Frame(viewer);
        check(Frame(viewer).SequenceEqual(settled), "the first source draws the same page again");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
