using System.Diagnostics;
using System.Numerics;
using Duxel.Core;

internal static class MeshPoseTests
{
    private const int Width = 840, Height = 600, Joints = 5;
    private static readonly UiColor Clear = new(152, 193, 207);

    // One reusable model. Head and eyes follow the same joint. Each pair of feet has a different phase.
    private static UiMeshGeometry Model()
    {
        var vertices = new List<UiMeshVertex>();
        var indices = new List<uint>();
        void Box(int joint, Vector3 p, Vector3 size, UiColor color)
        {
            uint first = (uint)vertices.Count;
            foreach (var vertex in MeshSceneTests.Cube.Vertices)
                vertices.Add(vertex with { Position = p + vertex.Position * size, Color = color, Joints = (uint)joint, Weights = Vector4.UnitX });
            foreach (var index in MeshSceneTests.Cube.Indices) indices.Add(index + first);
        }
        var fur = new UiColor(212, 125, 47);
        var tips = new UiColor(52, 35, 29);
        Box(0, new(0,.49f,0), new(.38f,.2f,.47f), fur);
        Box(1, new(0,.76f,.38f), new(.36f,.27f,.26f), fur);
        Box(1, new(0,.65f,.68f), new(.19f,.095f,.08f), new(247,230,186));
        Box(1, new(0,.71f,.77f), new(.07f,.05f,.035f), tips);
        Box(4, new(0,.64f,-.60f), new(.12f,.13f,.28f), new(228,148,58));
        Box(4, new(0,.64f,-.94f), new(.12f,.13f,.065f), new(247,230,186));
        foreach (int sign in new[] { -1, 1 })
        {
            Box(1, new(.23f*sign,1.08f,.32f), new(.082f,.12f,.09f), tips);
            Box(1, new(.21f*sign,.82f,.652f), new(.048f,.06f,.016f), tips);
            foreach (int side in new[] { -1, 1 })
            {
                int joint = sign == side ? 2 : 3;
                Box(joint, new(.24f*sign,.24f,.33f*side), new(.085f,.19f,.1f), fur);
                Box(joint, new(.24f*sign,.077f,.33f*side+.04f), new(.09f,.075f,.135f), tips);
            }
        }
        return new(vertices.ToArray(), indices.ToArray());
    }

    internal static void Run(string output)
    {
        Directory.CreateDirectory(output);
        var model = Model();
        using var fixture = MeshSceneTests.CreateFixture(4);
        foreach (int count in new[] { 1, 16, 64 })
        {
            int side = (int)Math.Sqrt(count);
            var positions = new UiMeshInstance[count];
            var combined = new UiMeshInstance[count];
            var joints = new Matrix4x4[count * Joints];
            var eye = new Vector3(3, 13, 18);
            var focus = new Vector3(0, .55f, 0);
            float extent = side * 2.14f;
            var camera = Matrix4x4.CreateLookAt(eye, focus, Vector3.UnitY) *
                Matrix4x4.CreateOrthographic(extent * Width / Height, extent, .1f, 60);
            var sun = Vector3.Normalize(new(-.7f,1,.45f));
            var shadows = Matrix4x4.CreateLookAt(sun * 25, default, Vector3.UnitY) *
                Matrix4x4.CreateOrthographic(2 * extent, 2 * extent, 1, 50);
            var view = new UiMeshView(camera, eye, .5f, sun, .85f, Vector3.One, 0, default, 0)
            {
                ShadowMap = new(shadows, .8f, .001f, .018f, 1024)
            };
            UiMeshInstance[] floor = [new(Matrix4x4.CreateScale(22, .05f, 22) * Matrix4x4.CreateTranslation(0, -.05f, 0),
                new(.36f, .58f, .36f, 1))];
            for (int i = 0; i < count; i++)
            {
                float phase = .41f + 2.4f * i;
                float stride = .15f * MathF.Sin(phase), lift = .085f * MathF.Cos(phase);
                float x = (i % side - (side - 1) * .5f) * 2.22f;
                if (side > 1) x += (i / side % 2 - .5f) * 1.07f;
                float z = (i / side - (side - 1) * .5f) * 2.85f;
                positions[i] = new(Matrix4x4.CreateTranslation(x, 0, z), Vector4.One);
                combined[i] = positions[i] with { JointOffset = Joints * i };
                int at = Joints * i;
                joints[at] = Matrix4x4.Identity;
                joints[at + 1] = Matrix4x4.CreateRotationY(stride * 1.5f) * Matrix4x4.CreateTranslation(0, lift, 0);
                joints[at + 2] = Matrix4x4.CreateTranslation(0, Math.Max(0,lift), stride);
                joints[at + 3] = Matrix4x4.CreateTranslation(0, Math.Max(0,-lift), -stride);
                joints[at + 4] = Matrix4x4.CreateRotationY(stride * 2);
            }
            void Draw(UiImmediateContext ui, bool batch)
            {
                if (!ui.IsPresentationPass) return;
                var area = new UiRect(0, 0, Width, Height);
                ui.GetWindowDrawList().AddRectFilled(area, Clear, ui.WhiteTextureId);
                var layer = new UiLayer3D(Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1 };
                if (!ui.BeginLayer("poses", new(false, 1, default) { Scene3D = layer })) throw new InvalidOperationException();
                ui.SubmitMesh(MeshSceneTests.Cube, view, floor, ui.WhiteTextureId);
                if (batch) ui.SubmitMesh(model, view, combined, ui.WhiteTextureId, joints);
                else for (int i = 0; i < count; i++)
                    ui.SubmitMesh(model, view, positions.AsSpan(i, 1), ui.WhiteTextureId, joints.AsSpan(i * Joints, Joints));
                ui.EndLayer();
            }
            Action<UiImmediateContext>[] modes = [ui => Draw(ui, false), ui => Draw(ui, true)];
            var separate = fixture.Capture(modes[0]);
            var packed = fixture.Capture(modes[1]);
            if (!separate.AsSpan().SequenceEqual(packed)) throw new InvalidOperationException("Different packed pose pixels.");
            fixture.WriteCapturePng(Path.Combine(output, $"poses-{count}.png"), packed);
            var lit = view;
            if (Environment.GetEnvironmentVariable("DUXEL_MESH_REPLAY") == "1")
            {
                // WebGL has a lower-left origin. Mirror the viewport before rasterization and reverse
                // the rows on readback to reproduce the orientation of its 4x coverage pattern.
                view = view with { ViewProjection = camera * Matrix4x4.CreateScale(1, -1, 1) };
                var lowerLeft = fixture.Capture(modes[0]);
                BrowserMeshFixture.Write(output, $"poses-{count}", Width, Height, Clear, default, separate, lowerLeft,
                    new UiMeshBatch(MeshSceneTests.Cube, lit, floor), new UiMeshBatch(model, lit, combined, joints: joints));
            }
            view = lit with { ShadowMap = default };
            var unshadowed = fixture.Capture(modes[1]);
            if (packed.AsSpan().SequenceEqual(unshadowed) || !unshadowed.AsSpan().SequenceEqual(fixture.Capture(modes[0])))
                throw new InvalidOperationException("Packed poses must cast matching, visible shadows.");
            view = lit;
            Console.WriteLine($"PASS {count} poses, eyes, feet and shadows pixel-identical");
            Measure(fixture, count, modes);
        }
    }

    private static void Measure(PresentationReuseTests.Fixture fixture, int count, Action<UiImmediateContext>[] modes)
    {
        List<double>[] host = [[], []], gpu = [[], []];
        ulong[] uploaded = [0, 0];
        for (int cycle = -1; cycle < 8; cycle++)
        for (int choice = 0; choice < 2; choice++)
        {
            int k = (cycle & 1) ^ choice;
            // More warm-up frames than slots, so delayed GPU samples belong to the selected mode.
            for (int i = -6; i < 12; i++)
            {
                long start = Stopwatch.GetTimestamp();
                if (!fixture.Submit(modes[k])) throw new InvalidOperationException("Expected a new submission.");
                double elapsed = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
                if (cycle < 0 || i < 0) continue;
                var stats = fixture.Renderer.LastFrameMetrics;
                int calls = 1 + (k == 0 ? count : 1);
                if (stats.MeshDrawCalls != calls || stats.ShadowDrawCalls != calls || !(stats.GpuRenderMicroseconds > 0))
                    throw new InvalidOperationException($"Unexpected stats {stats.MeshDrawCalls}/{stats.ShadowDrawCalls}, {stats.GpuRenderMicroseconds} us.");
                host[k].Add(elapsed);
                gpu[k].Add(stats.GpuRenderMicroseconds);
                uploaded[k] = stats.MeshInstanceUploadBytes;
            }
        }
        for (int k = 0; k < 2; k++)
        {
            host[k].Sort();
            gpu[k].Sort();
            int draws = k == 0 ? count : 1;
            Console.WriteLine(FormattableString.Invariant($"POSE {count} grouped={k} draws={draws} shadows={draws} jointBytes={count * Joints * 64} frameUpload={uploaded[k]} submitted={host[k].Count} hostUs={host[k][47]:F2} hostP95={host[k][91]:F2} gpuUs={gpu[k][47]:F2} gpuP95={gpu[k][91]:F2}"));
        }
    }
}
