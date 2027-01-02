using System.Diagnostics;
using System.Numerics;
using Duxel.Core;

internal static class MeshReflectionTests
{
    private const int Width = 840, Height = 600, W = 192, H = 112;
    private static readonly UiColor Sky = new(181, 215, 226);
    private static readonly UiTextureId Reflection = new(171);
    private static readonly Vector4 Lake = new(.06f, .36f, .46f, .89f);

    // The camera can see only part of the bridge. The mirror still needs every post.
    private static UiMeshInstance[] Shore(out int reflected)
    {
        var pieces = new List<UiMeshInstance>();
        Vector4 wood = new(.44f,.23f,.105f,1), pine = new(.07f,.29f,.23f,1), bank = new(.41f,.6f,.26f,1);
        Vector4 plaster = new(.97f,.78f,.51f,1), tile = new(.75f,.22f,.12f,1), light = new(1,.79f,.25f,1);
        void Box(Vector3 center, Vector3 size, Vector4 tint, float roll = 0, bool unlit = false)
        {
            var world = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationZ(roll) * Matrix4x4.CreateTranslation(center);
            pieces.Add(new(world, tint, Shader: unlit ? UiMeshShader.Unlit : UiMeshShader.Lit));
        }
        Box(new(0,.3f,-6.4f), new(14,.42f,1.12f), new(.21f,.44f,.34f,1));
        Box(new(4,0,-3.7f), new(3.42f,.37f,1.94f), bank);
        Box(new(-6,0,-2.9f), new(2.4f,.33f,1.9f), bank);
        // Cabin with a tiled gable, chimney and glowing panes.
        Box(new(2.26f,1.08f,-3.15f), new(1.14f,.75f,.89f), plaster);
        Box(new(2.26f,.87f,-2.24f), new(.225f,.52f,.04f), wood);
        Box(new(2.12f,.84f,-2.18f), new(.035f,.035f,.04f), light, unlit:true);
        Box(new(2.26f,.395f,-2.03f), new(.39f,.047f,.21f), wood);
        Box(new(2.96f,2.19f,-3.4f), new(.15f,.46f,.16f), wood);
        for (int side = -1; side <= 1; side += 2)
        {
            Box(new(2.26f+.62f*side,2.1f,-3.15f), new(.82f,.1f,1.14f), tile, -.54f*side);
            Box(new(2.26f+.70f*side,1.19f,-2.25f), new(.24f,.28f,.035f), wood);
            Box(new(2.26f+.70f*side,1.19f,-2.21f), new(.18f,.22f,.032f), light, unlit:true);
            Box(new(2.26f+.70f*side,1.19f,-2.16f), new(.018f,.22f,.015f), wood);
            Box(new(2.26f+.70f*side,1.19f,-2.16f), new(.18f,.016f,.015f), wood);
        }
        for (int i = 0; i < 5; i++)
            Box(new(2.26f,1.9f+.12f*i,-3.15f), new(1.03f-.2f*i,.07f,.89f), plaster);
        // Footbridge with open gaps under the deck and both handrails.
        Box(new(-1.98f,.48f,-1.55f), new(3.2f,.12f,.41f), new(.64f,.37f,.18f,1));
        for (int side = -1; side <= 1; side += 2)
        {
            float z = -1.55f + .36f*side;
            Box(new(-1.98f,.98f,z), new(3.2f,.048f,.048f), wood);
            for (int i = 0; i <= 7; i++)
                Box(new(-5.12f+.89f*i,.36f,z), new(.073f,.73f,.073f), wood);
        }
        foreach (float x in new[] { -7f, -5f, -4.2f, -2.5f, -.9f, -.3f, .5f, 3.92f, 4.6f, 6f })
        {
            var at = new Vector3(x, .18f, Math.Abs(x) < 3 ? -6.05f : -3.25f);
            float size = .87f + .28f * MathF.Sin(x * 4);
            Box(at + Vector3.UnitY*size, new(.11f,1.04f*size,.11f), wood);
            for (int i = 0; i < 3; i++)
            {
                float r = (.66f-.16f*i)*size;
                Box(at + new Vector3(0,(1.24f+.56f*i)*size,0), new(r,.37f*size,r), pine + new Vector4(.03f,.064f,.013f,0)*i);
            }
        }
        reflected = pieces.Count;
        // The bed blocks the lower halves of distant hills through transparent water.
        Box(new(0,-.63f,-1), new(15,.25f,10), new(.08f,.37f,.35f,1));
        for (int j = 0; j < 9; j++)
            Box(new(-16+4*j,-1.1f,-14), new(4,2.95f,1.4f), new(.32f,.52f,.53f,1), .55f+.31f*MathF.Sin(3*j));
        return pieces.ToArray();
    }

    internal static void Run(string output)
    {
        Directory.CreateDirectory(output);
        Run(output, 1);
        Run(output, 4);
    }

    private static void Run(string output, int samples)
    {
        var lake = new UiWaterReflection(W, H, 0, new(-10, -6), new(10, 6));
        var plain = new UiMeshGeometry(lake.Geometry.Vertices.ToArray().Select(v =>
            v with { UV = new(v.Position.X, v.Position.Z) }).ToArray(), lake.Geometry.Indices);
        var scenery = Shore(out int reflected);
        using var fixture = MeshSceneTests.CreateFixture(samples);
        var cube = MeshSceneTests.Cube;
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(.81f, (float)Width / Height, .1f, 55);
        var light = Vector3.Normalize(new Vector3(-.26f, .52f, -1));
        UiMeshView Camera(float x)
        {
            Vector3 eye = new(x, 2.42f, 6.72f);
            return new(Matrix4x4.CreateLookAt(eye, new(.26f + x*.43f, .67f, -2), Vector3.UnitY) * projection,
                eye, .87f, light, .73f, new(1,.94f,.82f), .042f, new(.71f,.84f,.89f), 5);
        }
        var view = Camera(0);
        var water = UiMeshInstance.ReflectiveWater(Lake, .6f, .13f);
        var pixels = new byte[W * H * 4];
        void Refresh(bool create, bool empty = false)
        {
            if (!lake.Begin(view.Eye)) throw new InvalidOperationException("Expected a visible reflection.");
            if (!empty)
                foreach (ref readonly var instance in scenery.AsSpan(0, reflected)) lake.Draw(cube, instance);
            lake.View.RgbaPixels.CopyTo(pixels);
            fixture.Context.QueueTextureUpdate(new(create ? UiTextureUpdateKind.Create : UiTextureUpdateKind.Update,
                Reflection, UiTextureFormat.Rgba8Unorm, W, H, pixels) { IsColorImage = true, PreserveColorChannels = true });
        }
        void Draw(UiImmediateContext ui, bool reflect)
        {
            if (!ui.IsPresentationPass) return;
            var rect = new UiRect(0, 0, Width, Height);
            ui.GetWindowDrawList().AddRectFilled(rect, Sky, ui.WhiteTextureId);
            var layer = new UiLayer3D(Matrix4x4.Identity) { Viewport = rect, DepthScopeId = 1 };
            if (!ui.BeginLayer("lake", new(false, 1, default) { Scene3D = layer })) throw new InvalidOperationException();
            ui.SubmitMesh(cube, view, scenery, ui.WhiteTextureId);
            if (reflect) ui.SubmitMesh(lake.Geometry, view, [water], Reflection);
            else ui.SubmitMesh(plain, view, [UiMeshInstance.Water(Matrix4x4.Identity, Lake, water.Roughness, water.Metallic)], ui.WhiteTextureId);
            ui.EndLayer();
        }
        Action<UiImmediateContext> on = ui => Draw(ui, true), off = ui => Draw(ui, false);
        fixture.Capture(off);
        var before = fixture.Renderer.CaptureSceneResources().Textures;
        int index = 0;
        // Reuse the centre view without sunlight. A clear mirror must still show the
        // same waves as plain water. Replay both cases on WebGL 2 and WebGPU.
        foreach (var (x, overcast, empty) in new[] {
            (0f, false, false), (-3.6f, false, false), (3.6f, false, false),
            (0f, true, true), (0f, true, false) })
        {
            view = Camera(x);
            if (overcast) view = view with { Intensity = 0 };
            var baseline = fixture.Capture(off);
            if (index == 0 && samples == 4) fixture.WriteCapturePng(Path.Combine(output, "sky.png"), baseline);
            Refresh(index == 0, empty);
            var color = fixture.Capture(on);
            var used = fixture.Renderer.CaptureSceneResources().Textures;
            if (used.PayloadBytes != before.PayloadBytes + (ulong)pixels.Length)
                throw new InvalidOperationException($"Reflection texture payload {before} -> {used}");
            string name = "lake-" + index++;
            if (samples == 4) fixture.WriteCapturePng(Path.Combine(output, name + ".png"), color);
            var reference = new UiOffscreenSurface(Width, Height);
            reference.Clear(Sky);
            reference.DrawMesh(cube, view, scenery);
            var image = new UiImageData(W, H, pixels);
            reference.DrawMesh(lake.Geometry, view, [water], texture: image);
            int changed = 0, wrong = 0;
            for (int i = 0; i < color.Length; i += 4)
            {
                int diff = 0, delta = 0;
                for (int c = i; c < i+3; c++)
                {
                    diff = Math.Max(diff, Math.Abs(color[c] - reference.RgbaPixels[c]));
                    delta = Math.Max(delta, Math.Abs(color[c] - baseline[c]));
                }
                if (diff > 3) wrong++;
                if (delta > 8) changed++;
            }
            Console.WriteLine($"REFLECT {name} msaa={samples} vsSingleSample={wrong} changed={changed} textureBytes={pixels.Length} cpuPlanes={W*H*8} gpuAllocation={used.AllocatedBytes-before.AllocatedBytes}");
            if (empty && changed != 0) throw new InvalidOperationException("An empty reflection changed the waves.");
            if (!empty && changed < 5000) throw new InvalidOperationException("Missing reflection.");
            // Check CPU parity at the same sample count. The 4x picture has partial coverage along edges.
            if (samples == 1)
            {
                if (wrong > Width*Height*.005) throw new InvalidOperationException("Reflection coverage.");
                continue;
            }
            if (Environment.GetEnvironmentVariable("DUXEL_MESH_REPLAY") == "1")
            {
                var saved = view;
                view = view with { ViewProjection = view.ViewProjection * Matrix4x4.CreateScale(1, -1, 1) };
                var lowerLeft = fixture.Capture(on);
                view = saved;
                BrowserMeshFixture.Write(output, name, Width, Height, Sky, default, color, lowerLeft, Reflection, image,
                    new UiMeshBatch(cube, view, scenery), new UiMeshBatch(lake.Geometry, view, [water], Reflection));
            }
        }
        if (samples == 1) return;
        // Alternate all three modes on the same view and change only the wave phase.
        view = Camera(0);
        Refresh(false);
        fixture.Capture(on);
        var host = new List<double>[] { [], [], [] };
        var device = new List<double>[] { [], [], [] };
        var updates = new List<double>();
        for (int round = -1; round < 6; round++)
        for (int arm = 0; arm < 3; arm++)
        {
            int mode = (round + arm + 3) % 3;
            for (int i = -6; i < 16; i++)
            {
                water = water with { Metallic = (i+6) / 24f };
                long start = Stopwatch.GetTimestamp();
                if (mode == 2) Refresh(false);
                double update = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
                if (!fixture.Submit(mode == 0 ? off : on)) throw new InvalidOperationException("No submission.");
                double elapsed = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
                if (i < 0 || round < 0) continue;
                var metrics = fixture.Renderer.LastFrameMetrics;
                var texture = fixture.Renderer.CaptureSceneResources().Textures;
                if (metrics.MeshDrawCalls != 2 || !(metrics.GpuRenderMicroseconds > 0) ||
                    texture.LastUploadBytes != (mode == 2 ? (ulong)pixels.Length : 0))
                    throw new InvalidOperationException($"Mode {mode}, draws {metrics.MeshDrawCalls}, GPU {metrics.GpuRenderMicroseconds}, texture {texture}");
                host[mode].Add(elapsed);
                device[mode].Add(metrics.GpuRenderMicroseconds);
                if (mode == 2) updates.Add(update);
            }
        }
        updates.Sort();
        Console.WriteLine(FormattableString.Invariant($"REFLECT rebuildUs={updates[47]:F2} rebuildP95={updates[91]:F2}"));
        foreach (int i in new[] { 0, 1, 2 })
        {
            var label = i == 0 ? "sky" : i == 1 ? "cached" : "rebuilt";
            host[i].Sort();
            device[i].Sort();
            Console.WriteLine(FormattableString.Invariant($"REFLECT {label} n={host[i].Count} hostUs={host[i][47]:F2} hostP95={host[i][91]:F2} gpuUs={device[i][47]:F2} gpuP95={device[i][91]:F2}"));
        }
    }
}
