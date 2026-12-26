using Duxel.Core;
using Duxel.Vulkan;

internal static class SpriteInstanceTests
{
    internal static void Run(VulkanRendererBackend renderer, Func<string, Action<UiImmediateContext>, byte[]> capture,
        Action<bool, string> check, UiTextureId white)
    {
        CheckBounds(check, white);
        var atlas = new UiTextureId(6834);
        bool create = true;
        UiSprite[] sprites =
        [
            new(new(10.125f, 12), new(124, 88), new(0, 0), new(1, 1), new(255, 206, 220)),
            new(new(63, 38.75f), new(160, 110), new(1, .75f), new(.25f, 0), new(255, 255, 255, 140))
        ];
        UiSpriteQuad skew = new(new(50, 8), new(137, 51), new(102, 121), new(15, 78),
            new(0, 1), new(1, 0), new(207, 198, 240, 222));

        void Paint(UiImmediateContext ui, bool instanced, bool retained)
        {
            if (!ui.IsPresentationPass) return;
            if (create)
            {
                ui.QueueTextureUpdate(new UiTextureUpdate(UiTextureUpdateKind.Create, atlas, UiTextureFormat.Rgba8Unorm,
                    2, 2, new byte[] { 234, 20, 10, 255, 20, 245, 0, 250, 0, 10, 230, 200, 255, 255, 0, 123 }));
                create = false;
            }
            var options = new UiLayerOptions(false, .89f, new(3, 5)) { ContentVersion = 7, FontAtlasIndependent = true };
            if (retained && ui.TryReplayLayer("sprite-instance-test", options)) return;
            if (retained) ui.BeginLayer("sprite-instance-test", options);
            var draw = ui.GetWindowDrawList();
            draw.PushClipRect(new(18, 17, 123, 85));
            draw.AddRectFilled(new(2, 3, 213, 130), new UiColor(19, 29, 40), white);
            if (instanced)
            {
                draw.AddSpriteInstances(atlas, []);
                draw.AddSpriteInstances(atlas, sprites);
                draw.AddSpriteQuadInstances(atlas, [skew]);
            }
            else
            {
                draw.AddSprites(atlas, sprites);
                draw.AddImageQuad(atlas, skew.A, skew.B, skew.C, skew.D, skew.UvMin,
                    new(skew.UvMax.X, skew.UvMin.Y), skew.UvMax, new(skew.UvMin.X, skew.UvMax.Y), skew.Tint);
            }
            draw.AddImage(white, new(38, 44), new(64, 52), default, new(1, 1), new(225, 90, 99, 112));
            if (instanced) draw.AddSpriteInstances(atlas, sprites.AsSpan(0, 1));
            else draw.AddSprites(atlas, sprites.AsSpan(0, 1));
            draw.PopClipRect();
            if (retained) ui.EndLayer();
        }

        foreach (int samples in new[] { 1, 4 })
        {
            renderer.SetMsaaSamples(samples);
            foreach (bool retained in new[] { false, true })
            {
                string name = $"sprites-{samples}-{retained}";
                if (retained) capture(name + "-reset", ui => ui.RemoveLayer("sprite-instance-test"));
                var reference = capture(name + "-reference", ui => Paint(ui, false, retained));
                var before = renderer.LastFrameMetrics.DynamicUploadBytes;
                if (retained) capture(name + "-clear", ui => ui.RemoveLayer("sprite-instance-test"));
                var result = capture(name + "-instanced", ui => Paint(ui, true, retained));
                var after = renderer.LastFrameMetrics;
                check(after.SpriteInstances == 4 && reference.AsSpan().SequenceEqual(result),
                    $"Sprite instances preserve transformed corners, UVs, alpha, clip and order at {samples}x retained={retained}");
                if (retained)
                {
                    var replay = capture(name + "-replay", ui => Paint(ui, true, true));
                    check(renderer.LastFrameMetrics.SpriteInstances == 4 && replay.AsSpan().SequenceEqual(reference),
                        $"Retained instances preserve all pixels at {samples}x");
                }
                else
                    check(before > after.DynamicUploadBytes, $"Sprite upload {before} -> {after.DynamicUploadBytes} bytes at {samples}x");
            }
        }
        CheckOrder(renderer, capture, check, white);
        renderer.SetMsaaSamples(1);
        capture("sprite-release", ui =>
        {
            ui.RemoveLayer("sprite-instance-test");
            if (ui.IsPresentationPass)
                ui.QueueTextureUpdate(new(UiTextureUpdateKind.Destroy, atlas, UiTextureFormat.Rgba8Unorm, 0, 0, default));
        });
    }

    // Some GPUs blend overlapping shapes that are neighbours in one draw in the wrong order.
    // Every pair has its own cell, so drawing all lower sprites first must give the same picture.
    private static void CheckOrder(VulkanRendererBackend renderer, Func<string, Action<UiImmediateContext>, byte[]> capture,
        Action<bool, string> check, UiTextureId white)
    {
        const int Columns = 60, Rows = 44, Cell = 5, Side = 3, Pairs = Columns * Rows;
        var neighbours = new UiSprite[2 * Pairs];
        var apart = new UiSprite[2 * Pairs];
        var random = new Random(3);
        for (int i = 0; i < Pairs; i++)
        {
            int x = Cell * (i % Columns), y = Cell * (i / Columns);
            neighbours[2 * i] = apart[i] = Square(x, y, new(255, 214, 138));
            neighbours[2 * i + 1] = apart[Pairs + i] =
                Square(x + random.Next(Cell - Side + 1), y + random.Next(Cell - Side + 1), new(200, 0, 60, 160));
        }
        static UiSprite Square(int x, int y, UiColor color) => new(new(x, y), new(x + Side, y + Side), default, new(1, 1), color);
        foreach (int samples in new[] { 1, 4 })
        {
            renderer.SetMsaaSamples(samples);
            byte[] Draw(string name, UiSprite[] sprites, bool instanced) => capture($"sprite-order-{samples}-{name}", ui =>
            {
                if (!ui.IsPresentationPass) return;
                var draw = ui.GetWindowDrawList();
                draw.AddRectFilled(new(0, 0, Cell * Columns, Cell * Rows), new UiColor(19, 29, 40), white);
                if (instanced) draw.AddSpriteInstances(white, sprites);
                else draw.AddSprites(white, sprites);
            });
            var reference = Draw("reference", apart, false);
            foreach (bool instanced in new[] { false, true })
            {
                var result = Draw(instanced ? "instanced" : "batched", neighbours, instanced);
                int different = 0;
                for (int i = 0; i < result.Length; i += 4)
                    if (!result.AsSpan(i, 4).SequenceEqual(reference.AsSpan(i, 4))) different++;
                check(different == 0, $"Overlapping sprites keep their order at {samples}x instanced={instanced} ({different} pixels differ)");
            }
        }
    }

    private static void CheckBounds(Action<bool, string> check, UiTextureId texture)
    {
        var builder = new UiDrawListBuilder(new(-100, -100, 200, 200));
        UiSprite[] sprites =
        [
            new(new(18, 15), new(1, 3), default, new(1, 1), new(255, 255, 255)),
            new(new(-5, 4), new(11, 30), default, new(1, 1), new(255, 255, 255))
        ];
        builder.AddSprites(texture, sprites);
        Expect(new(-5, 3, 23, 27), "batched, reversed coordinates");
        builder.AddSpriteInstances(texture, sprites);
        Expect(new(-5, 3, 23, 27), "instanced, reversed coordinates");
        builder.AddSpriteQuadInstances(texture, [new(new(5, -4), new(20, 6), new(5, 10), new(-10, 3),
            default, new(1, 1), new(255, 255, 255))]);
        Expect(new(-10, -4, 30, 14), "transformed, extrema at B and D");
        builder._ClearFreeMemory();

        void Expect(UiRect expected, string label)
        {
            var lists = builder.Build();
            try
            {
                check(lists.Count == 1 && lists[0].Commands.Count == 1 && lists[0].Commands[0].HasBounds &&
                    lists[0].Commands[0].Bounds == expected, "Sprite bounds: " + label);
            }
            finally
            {
                for (int i = 0; i < lists.Count; i++) lists[i].ReleasePooled();
                lists.Return();
            }
        }
    }
}
