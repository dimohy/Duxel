using System.Numerics;
using Duxel.Core;
using static LightGridVillage;

/// <summary>Lamps, rooms and sky from a light grid. The Vulkan pictures have to agree with the CPU renderer.</summary>
internal static class MeshLightGridTests
{
    private static readonly UiTextureId FlatNormals = new(171), White = new(172), Leaves = new(173), Shaded = new(174);

    internal static void Run(string output)
    {
        Directory.CreateDirectory(output);
        foreach (int samples in new[] { 1, 4 })
        {
            using var fixture = CreateFixture(samples);
            Pictures(fixture, samples, output);
            if (samples == 1) continue;
            Variants(fixture, output);
            Layers(fixture);
            Uploads(fixture);
        }
        FramesInFlight();
        Memory();
    }

    private static PresentationReuseTests.Fixture CreateFixture(int samples)
    {
        var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.CreatePixelSized(Width, Height), samples, metrics: true);
        void Texture(UiTextureId id, Func<int, int, UiColor> pixel)
        {
            var pixels = new byte[8 * 8 * 4];
            for (int i = 0; i < 64; i++) BitConverter.TryWriteBytes(pixels.AsSpan(i * 4), pixel(i % 8, i / 8).Rgba);
            fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, id, UiTextureFormat.Rgba8Unorm, 8, 8, pixels));
        }
        Texture(FlatNormals, (_, _) => new(128, 128, 255));
        Texture(White, (_, _) => new(255, 255, 255));
        Texture(Leaves, (x, y) => new(255, 255, 255, (byte)((x ^ y) % 3 == 0 ? 0 : 255)));
        Texture(Shaded, (_, _) => new(128, 255, 255));
        return fixture;
    }

    private static byte[] Capture(PresentationReuseTests.Fixture fixture, Moment moment, UiLightGridView light,
        UiMeshMaterial? material = null, UiTextureId? texture = null, UiMeshPostEffects post = default, UiShadowMap shadow = default) => fixture.Capture(ui =>
    {
        if (!ui.IsPresentationPass) return;
        var area = new UiRect(0, 0, Width, Height);
        ui.GetWindowDrawList().AddRectFilled(area, Background, ui.WhiteTextureId);
        DrawLayer(ui, post.Enabled ? "post" : "scene", area, moment.View with { PostEffects = post, ShadowMap = shadow }, light, 1, material, texture);
    });

    private static void Pictures(PresentationReuseTests.Fixture fixture, int samples, string output)
    {
        using var grid = CreateGrid();
        UiCell3D far = new(4_000_000, -8_000, -2_000_004);
        using var moved = CreateGrid(far);
        foreach (var moment in Moments)
        {
            var light = moment.Light(grid);
            var gpu = Capture(fixture, moment, light);
            var cpu = Reference(moment, light);
            fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-{moment.Name}.png"), gpu);
            fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-{moment.Name}-cpu.png"), cpu);
            Compare($"{moment.Name}, {samples} samples: Vulkan and CPU", gpu, cpu, 3, samples == 1 ? .003 : .01);
            Compare($"{moment.Name}, {samples} samples: far from the origin", gpu, Capture(fixture, moment, moment.Light(moved, far)), 2, .0005);
            if (samples != 1) continue;
            double changed = Different(gpu, Capture(fixture, moment, default), 8);
            Check(moment.Name == "noon" ? changed < .02 : changed > .03, FormattableString.Invariant($"{moment.Name}: the grid changes {changed:P1} of the picture"));
        }

        // Open country without lamps is what every mesh sees without a grid.
        using var empty = new UiLightGrid(new(.5f, 64, 24, 64), new(2, 48, 12, 48));
        var dusk = Moments[1];
        var none = Capture(fixture, dusk, default);
        Compare($"{samples} samples: a grid without a window", none, Capture(fixture, dusk, new(empty)), 1, 0);
        var entered = new UiCellBox3D[3];
        for (int level = 0; level < 2; level++)
        {
            empty.Follow(level, default, entered);
            Compare($"{samples} samples: cells without a value", none, Capture(fixture, dusk, new(empty)), 1, 0);
            empty.Fill(level, entered[0], new(default, 1, default, 1));
            Compare($"{samples} samples: open country", none, Capture(fixture, dusk, new(empty)), 1, 0);
        }
    }

    private static void Variants(PresentationReuseTests.Fixture fixture, string output)
    {
        using var grid = CreateGrid();
        var moment = Moments[1];
        var light = moment.Light(grid);
        var plain = Capture(fixture, moment, light);
        // Flat maps are what a mesh without maps has.
        Compare("materials", plain, Capture(fixture, moment, light, new UiMeshMaterial(White, FlatNormals, White)), 3, .001);
        var shaded = Capture(fixture, moment, light, new UiMeshMaterial(White, FlatNormals, Shaded));
        Check(Different(plain, shaded, 6) > .1, "ambient occlusion darkens the sky and the lamps");
        var leaves = Capture(fixture, moment, light, texture: Leaves);
        fixture.WriteCapturePng(Path.Combine(output, "leaves.png"), leaves);
        Check(Different(leaves, Capture(fixture, moment, default, texture: Leaves), 6) > .05, "surfaces with holes read the grid");
        var post = new UiMeshPostEffects(.15f, .1f, .25f, .2f);
        var graded = Capture(fixture, moment, light, post: post);
        fixture.WriteCapturePng(Path.Combine(output, "post.png"), graded);
        Check(Different(graded, Capture(fixture, moment, default, post: post), 6) > .05, "offscreen layers read the grid");

        // No sun shines through the roof, even where the sun's map says so.
        var sun = Matrix4x4.CreateLookAt(new Vector3(.5f, 1, .7f) * 20, default, Vector3.UnitY) * Matrix4x4.CreateOrthographic(40, 40, 1, 60);
        var map = new UiShadowMap(sun, .8f, .002f, .03f, 2048);
        var noon = Moments[0];
        var lit = Capture(fixture, noon, noon.Light(grid), shadow: map);
        fixture.WriteCapturePng(Path.Combine(output, "shadow.png"), lit);
        double cast = Different(lit, Capture(fixture, noon, noon.Light(grid)), 6);
        Check(cast > .004, FormattableString.Invariant($"shadows of the sun still fall outside, on {cast:P1} of the picture"));
        // Away from the door, which lets some daylight in.
        var dark = noon with { Eye = new(-2.5f, 1.6f, -4), Target = new(-5, .5f, -4.3f) };
        Compare("a room without sky", Capture(fixture, dark, noon.Light(grid)), Capture(fixture, dark, noon.Light(grid), shadow: map), 1, .001);
    }

    private static void Layers(PresentationReuseTests.Fixture fixture)
    {
        using var first = CreateGrid();
        using var second = CreateGrid();
        second.Fill(0, second.Window(0), new(new(.2f, .9f, .3f), 1, Vector3.UnitY, .4f));
        var moment = Moments[1];
        var lights = new[] { moment.Light(first), moment.Light(first) with { Strength = .1f }, default, moment.Light(second) };
        var half = new UiVector2(Width / 2, Height / 2);
        var together = fixture.Capture(ui =>
        {
            if (!ui.IsPresentationPass) return;
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Background, ui.WhiteTextureId);
            for (int i = 0; i < 4; i++) DrawLayer(ui, "part" + i, new(i % 2 * half.X, i / 2 * half.Y, half.X, half.Y), moment.View, lights[i], i + 1);
        });
        for (int i = 0; i < 4; i++)
        {
            int part = i;
            var alone = fixture.Capture(ui =>
            {
                if (!ui.IsPresentationPass) return;
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Background, ui.WhiteTextureId);
                DrawLayer(ui, "alone", new(part % 2 * half.X, part / 2 * half.Y, half.X, half.Y), moment.View, lights[part]);
            });
            int wrong = 0;
            for (int y = part / 2 * Height / 2; y < (part / 2 + 1) * Height / 2; y++)
            for (int x = part % 2 * Width / 2; x < (part % 2 + 1) * Width / 2; x++)
                if (!together.AsSpan((y * Width + x) * 4, 4).SequenceEqual(alone.AsSpan((y * Width + x) * 4, 4))) wrong++;
            Check(wrong == 0, $"layer {part} with its own light looks the same next to others ({wrong} pixels differ)");
        }
        Check(!Quarter(together, 0).SequenceEqual(Quarter(together, 1)) && !Quarter(together, 0).SequenceEqual(Quarter(together, 2)) &&
            !Quarter(together, 0).SequenceEqual(Quarter(together, 3)), "the four layers differ");

        // The same batch in the first and the third layer, with another light in between.
        var floor = new UiMeshBatch(Pieces[0].Mesh, moment.View, Pieces[0].Instances, new UiTextureId(1));
        void Floors(UiImmediateContext ui, UiLightGridView last)
        {
            if (!ui.IsPresentationPass) return;
            for (int i = 0; i < 3; i++)
            {
                var area = new UiRect(i % 2 * half.X, i / 2 * half.Y, half.X, half.Y);
                var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = area, DepthScopeId = i + 1, LightGrid = i == 0 ? lights[0] : i == 1 ? lights[3] : last };
                if (!ui.BeginLayer("floor" + i, new(false, 1, default) { Scene3D = scene })) throw new InvalidOperationException("Expected a visible layer.");
                if (i == 1) ui.SubmitMesh(Pieces[0].Mesh, moment.View, Pieces[0].Instances, ui.WhiteTextureId, []);
                else ui.GetWindowDrawList().AddMesh(floor);
                ui.EndLayer();
            }
        }
        var floors = fixture.Capture(ui => Floors(ui, lights[0]));
        Check(Quarter(floors, 0).SequenceEqual(Quarter(floors, 2)) && !Quarter(floors, 0).SequenceEqual(Quarter(floors, 1)), "a batch may repeat in layers with the same light");

        static byte[] Quarter(byte[] pixels, int index) => [.. Enumerable.Range(0, Height / 2)
            .SelectMany(y => pixels.AsSpan(((index / 2 * Height / 2 + y) * Width + index % 2 * Width / 2) * 4, Width / 2 * 4).ToArray())];
    }

    private static void Uploads(PresentationReuseTests.Fixture fixture)
    {
        using var grid = new UiLightGrid();
        var entered = new UiCellBox3D[3];
        var moment = Moments[1];
        ulong Draw()
        {
            using var data = fixture.Build(ui =>
            {
                if (ui.IsPresentationPass) DrawLayer(ui, "scene", new(0, 0, Width, Height), moment.View, moment.Light(grid));
            });
            if (!fixture.RenderSubmit(data)) throw new InvalidOperationException("Expected a submission.");
            return fixture.Renderer.LastFrameMetrics.MeshLightUploadBytes;
        }
        const ulong cell = 14, all = 2 * 96 * 32 * 96 * cell;
        Check(Draw() == all, "the first frame copies both levels");
        long resting = 0, allocated = 0;
        for (int i = 0; i < 60; i++)
        {
            if (Draw() != 0) throw new InvalidOperationException("An unchanged grid was copied again.");
            if (i >= 30) resting += fixture.Renderer.LastFrameMetrics.RendererAllocatedBytes ?? 0;
        }
        fixture.Renderer.ValidationLoseLightCopies();
        Check(Draw() == all && Draw() == 0, "a frame that got lost is copied again");
        grid.Follow(0, default, entered);
        grid.Fill(0, entered[0], new(new(.5f), 1, default, 1));
        Check(Draw() == 96 * 32 * 96 * cell, "a new window copies its level");
        ulong most = 0;
        for (int i = 1; i <= 240; i++)
        {
            int count = grid.Follow(0, new(i, 0, 0), entered, 0);
            for (int k = 0; k < count; k++) grid.Fill(0, entered[k], new(new(.5f), 1, default, 1));
            most = Math.Max(most, Draw());
            if (i > 210) allocated += fixture.Renderer.LastFrameMetrics.RendererAllocatedBytes ?? 0;
        }
        Check(most == 4 * 32 * 96 * cell, $"a step copies one slab of {most} bytes");
        Check(allocated == resting, $"a moving grid takes no more managed memory than a resting one ({allocated} and {resting} bytes in 30 frames)");

        // Changed render targets take the whole renderer apart.
        fixture.Renderer.SetMsaaSamples(1);
        Check(Draw() == all && Draw() == 0, "a rebuilt renderer copies everything once");
        fixture.Renderer.SetMsaaSamples(4);
        Draw();
    }

    // Earlier frames still read the volumes while the next one changes them.
    private static void FramesInFlight()
    {
        using var fixture = CreateFixture(1);
        using var grid = new UiLightGrid(new(1, 64, 16, 64));
        var entered = new UiCellBox3D[3];
        grid.Follow(0, default, entered);
        var view = Moments[4].View with { Ambient = 0, Intensity = 0, FogDensity = 0 };
        void Draw(UiImmediateContext ui)
        {
            if (ui.IsPresentationPass) DrawLayer(ui, "scene", new(0, 0, Width, Height), view, new(grid) { Ceiling = 10, SkyColor = Vector3.Zero });
        }
        const int frames = 24;
        fixture.Capture(Draw);
        fixture.Renderer.BeginValidationCapture(700, 500, 1, 1, frames);
        for (int i = 0; i < frames; i++)
        {
            grid.Fill(0, grid.Window(0), new(new((i + 1f) / frames), 1, default, 1));
            if (!fixture.Submit(Draw)) throw new InvalidOperationException("The renderer rejected a queued frame.");
        }
        var captured = fixture.Renderer.EndValidationCapture();
        for (int i = 0; i < frames; i++)
        {
            float expected = .56f * (i + 1) / frames * 255 * .94f;
            Check(Math.Abs(captured[i][1] - expected) <= 2, $"frame {i} shows its own light, {captured[i][1]} instead of {expected:F1}");
        }
        for (int i = 1; i < frames; i++) if (captured[i][1] <= captured[i - 1][1]) throw new InvalidOperationException($"Frame {i} shows an older light.");
    }

    private static void Memory()
    {
        using var fixture = CreateFixture(1);
        var renderer = fixture.Renderer;
        var grid = CreateGrid();
        var moment = Moments[2];
        var picture = Capture(fixture, moment, moment.Light(grid));
        ulong all = renderer.LastFrameMetrics.MeshLightUploadBytes;
        Check(renderer.ValidationLightGrids == 1 && all == (64 * 24 * 64 + 48 * 12 * 48) * 14, "one grid is in memory");
        renderer.ValidationAgeMeshes(40_000);
        Check(Capture(fixture, moment, moment.Light(grid)).AsSpan().SequenceEqual(picture) && renderer.LastFrameMetrics.MeshLightUploadBytes == 0,
            "a pause of 40 seconds keeps the grid of the last frame");
        for (int i = 0; i < 4; i++)
        {
            renderer.ValidationAgeMeshes(9_000);
            Capture(fixture, moment, default);
        }
        Check(renderer.ValidationLightGrids == 0, "a grid leaves after thirty seconds without use");
        Check(Capture(fixture, moment, moment.Light(grid)).AsSpan().SequenceEqual(picture) && renderer.LastFrameMetrics.MeshLightUploadBytes == all,
            "a grid that has left is copied again");
        int slots = 0;
        for (int i = 0; i < 40; i++)
        {
            grid.Dispose();
            grid = CreateGrid();
            if (!Capture(fixture, moment, moment.Light(grid)).AsSpan().SequenceEqual(picture)) throw new InvalidOperationException("Another grid looks different.");
            if (i == 10) slots = renderer.ValidationTextureSlots;
        }
        Check(renderer.ValidationLightGrids <= 2 && renderer.ValidationTextureSlots == slots, "disposed grids give their texture slots back");

        // A game may leave a place, and with it the grid, while the frame that shows it still waits.
        using (var data = fixture.Build(ui =>
        {
            if (ui.IsPresentationPass) DrawLayer(ui, "scene", new(0, 0, Width, Height), moment.View, moment.Light(grid));
        }))
        {
            grid.Dispose();
            if (!fixture.RenderSubmit(data)) throw new InvalidOperationException("Expected a submission.");
            Check(renderer.LastFrameMetrics.MeshLightUploadBytes == 0, "a disposed grid draws its last frame without a new copy");
        }
        for (int i = 0; i < 2; i++)
        {
            // A fast GPU can finish both frames within one step of the clock.
            renderer.ValidationAgeMeshes(16);
            Capture(fixture, moment, default);
        }
        Check(renderer.ValidationLightGrids == 0, "a disposed grid leaves after its last frame");
    }

    /// <summary>GPU time of a full screen of lit pixels, with and without a grid. The clock of a GPU changes all the time,
    /// so the modes take turns every few frames and are only compared with their neighbors.</summary>
    internal static void RunBenchmark(string output)
    {
        const int width = 1920, height = 1080, warm = 5, frames = 6, cycles = 40;
        Directory.CreateDirectory(output);
        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.CreatePixelSized(width, height), msaaSamples: 4, metrics: true);
        using var still = CreateGrid();
        using var moving = CreateGrid();
        using var log = new StreamWriter(Path.Combine(output, "light-grid.tsv"));
        log.WriteLine("moment\tmode\tcycle\tgpu_us\thost_us\tlight_bytes");
        var entered = new UiCellBox3D[3];
        string[] modes = ["none", "equal", "still", "moving"];
        int step = 0;
        foreach (var moment in new[] { Moments[0], Moments[1], Moments[3] })
        {
            var gpu = new double[modes.Length, cycles];
            var host = new double[modes.Length, cycles];
            for (int cycle = -4; cycle < cycles; cycle++)
            for (int turn = 0; turn < modes.Length; turn++)
            {
                int choice = (cycle & 1) == 0 ? turn : modes.Length - 1 - turn;
                string mode = modes[choice];
                double gpuSum = 0, hostSum = 0;
                ulong bytes = 0;
                for (int i = -warm; i < frames; i++)
                {
                    if (mode == "moving")
                    {
                        // One cell to each side in turn. The new cells get their light, as when somebody walks.
                        int count = moving.Follow(0, new(-3 + step++ / 2 % 2, 2, 1), entered, 0);
                        for (int e = 0; e < count; e++) WriteLight(moving, 0, entered[e]);
                    }
                    var light = mode == "none" ? default : moment.Light(mode == "moving" ? moving : still);
                    // Equal strengths need no steady part.
                    if (mode == "equal") light = light with { SteadyStrength = light.Strength };
                    long start = System.Diagnostics.Stopwatch.GetTimestamp();
                    using var data = fixture.Build(ui =>
                    {
                        if (ui.IsPresentationPass) DrawLayer(ui, "scene", new(0, 0, width, height), moment.View, light);
                    });
                    if (!fixture.RenderSubmit(data)) throw new InvalidOperationException("Expected a submission.");
                    double us = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMicroseconds;
                    if (i < 0) continue;
                    // The GPU time is that of an earlier frame, but of the same mode after the first frames.
                    var metrics = fixture.Renderer.LastFrameMetrics;
                    if (!(metrics.GpuRenderMicroseconds > 0)) throw new InvalidOperationException("The adapter measures no GPU time.");
                    gpuSum += metrics.GpuRenderMicroseconds;
                    hostSum += us;
                    bytes += metrics.MeshLightUploadBytes;
                }
                if (cycle < 0) continue;
                gpu[choice, cycle] = gpuSum / frames;
                host[choice, cycle] = hostSum / frames;
                log.WriteLine(FormattableString.Invariant($"{moment.Name}\t{mode}\t{cycle}\t{gpuSum / frames:F2}\t{hostSum / frames:F2}\t{bytes / frames}"));
            }
            double Median(double[,] values, int mode, bool difference) => Enumerable.Range(0, cycles)
                .Select(cycle => values[mode, cycle] - (difference ? values[0, cycle] : 0)).Order().ElementAt(cycles / 2);
            for (int mode = 0; mode < modes.Length; mode++)
                Console.WriteLine(FormattableString.Invariant($"{moment.Name,-6} {modes[mode],-7} gpu {Median(gpu, mode, false):F0} us, {Median(gpu, mode, true):+0;-0;0} us, host {Median(host, mode, false):F0} us, {Median(host, mode, true):+0;-0;0} us"));
        }
    }

    private static double Different(byte[] first, byte[] second, int tolerance)
    {
        int count = 0;
        for (int i = 0; i < first.Length; i += 4)
            if (Math.Abs(first[i] - second[i]) > tolerance || Math.Abs(first[i + 1] - second[i + 1]) > tolerance || Math.Abs(first[i + 2] - second[i + 2]) > tolerance) count++;
        return count * 4.0 / first.Length;
    }

    /// <summary>Edges may lie one pixel apart, so a pixel has to agree with one of its neighbors.</summary>
    private static void Compare(string name, byte[] first, byte[] second, int tolerance, double share)
    {
        int wrong = 0, direct = 0;
        long sum = 0;
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            int best = int.MaxValue, i = (y * Width + x) * 4;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int j = (Math.Clamp(y + dy, 0, Height - 1) * Width + Math.Clamp(x + dx, 0, Width - 1)) * 4;
                int distance = Math.Max(Math.Abs(first[i] - second[j]), Math.Max(Math.Abs(first[i + 1] - second[j + 1]), Math.Abs(first[i + 2] - second[j + 2])));
                best = Math.Min(best, distance);
                if (dx != 0 || dy != 0) continue;
                if (distance > tolerance) direct++;
                sum += distance;
            }
            if (best > tolerance) wrong++;
        }
        double part = wrong / (double)(Width * Height);
        string result = FormattableString.Invariant($"{name}: {part:P3} beyond {tolerance}, {direct / (double)(Width * Height):P3} without neighbors, mean {sum / (double)(Width * Height):F3}");
        if (part > share) throw new InvalidOperationException("Different pictures, " + result);
        Console.WriteLine("PASS " + result);
    }

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException("Expected: " + reason);
        Console.WriteLine("PASS " + reason);
    }
}
