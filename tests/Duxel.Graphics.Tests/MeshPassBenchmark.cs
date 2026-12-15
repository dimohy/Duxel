using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using Duxel.Core;

// A moving field of resident meshes. Keep the number of draws, rendered pixels
// and render passes fixed when comparing changes to Vulkan command recording.
internal static class MeshPassBenchmark
{
    private const int Columns = 28, Rows = 20, Count = Columns * Rows;

    internal static void Run(string output, bool vsync)
    {
        Directory.CreateDirectory(output);
        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(840, 600));
        if (vsync) fixture.Renderer.SetVSync(true);
        var geometry = Enumerable.Range(0, Count).Select(_ => Quad()).ToArray();
        var viewport = new UiRect(0, 0, 840, 600);
        var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = viewport, DepthScopeId = 1 };
        using var log = new StreamWriter(Path.Combine(output, "frames.tsv"));
        log.WriteLine("mode\tframe\tbuild_us\tsubmit_us\tmeshes\tshadows\tpost\tpresent");
        foreach (string mode in new[] { "plain", "shadow", "post", "plain-again" })
        {
            bool shadow = mode is "shadow" or "post", post = mode == "post";
            var view = new UiMeshView(Matrix4x4.Identity, new(0, 0, 3), .5f, Vector3.UnitZ, .5f, Vector3.One, 0, default, 0)
            {
                ShadowMap = shadow ? new(Matrix4x4.Identity, .45f, .005f, 0, 512) : default,
                PostEffects = post ? new(.2f, .1f, .3f, 0) : default
            };
            float delta = 0;
            void Draw(UiImmediateContext ui)
            {
                if (!ui.IsPresentationPass) return;
                ui.GetWindowDrawList().AddRectFilled(viewport, new UiColor(13, 22, 39), ui.WhiteTextureId);
                if (!ui.BeginLayer("tiles", new(false, 1, default) { Scene3D = scene }))
                    throw new InvalidOperationException("The mesh viewport must be visible.");
                try
                {
                    Span<UiMeshInstance> one = stackalloc UiMeshInstance[1];
                    for (int i = 0; i < Count; i++)
                    {
                        float x = ((i % Columns) + .5f + delta) * (2f / Columns) - 1;
                        float y = ((i / Columns) + .5f) * (2f / Rows) - 1;
                        var color = (i & 1) == 0 ? new Vector4(.9f, .35f, .2f, 1) : new Vector4(.2f, .8f, .6f, 1);
                        one[0] = new(Matrix4x4.CreateTranslation(x, y, .45f), color);
                        ui.SubmitMesh(geometry[i], view, one);
                    }
                }
                finally { ui.EndLayer(); }
                ui.GetWindowDrawList().AddRectFilled(new(15, 17, 68, 22), new UiColor(245, 240, 227), ui.WhiteTextureId);
            }
            var times = new double[360];
            for (int i = -100; i < times.Length; i++)
            {
                delta = (i & 1) == 0 ? .05f : -.05f;
                long start = Stopwatch.GetTimestamp();
                using var data = fixture.Build(Draw);
                long built = Stopwatch.GetTimestamp();
                if (!fixture.RenderSubmit(data)) throw new InvalidOperationException("Expected a Vulkan submission.");
                long submitted = Stopwatch.GetTimestamp();
                if (i < 0) continue;
                var m = fixture.Renderer.LastFrameMetrics;
                if (m.VSyncEnabled != vsync || m.MeshDrawCalls != Count || m.ShadowDrawCalls != (shadow ? Count : 0) ||
                    m.MeshPostPasses != (post ? 1 : 0) || m.MeshGeometryUploadBytes != 0)
                    throw new InvalidOperationException($"Unexpected mesh or upload count for {mode}: {m}.");
                times[i] = Stopwatch.GetElapsedTime(built, submitted).TotalMicroseconds;
                log.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{mode}\t{i}\t{Stopwatch.GetElapsedTime(start, built).TotalMicroseconds:F2}\t{times[i]:F2}\t{m.MeshDrawCalls}\t{m.ShadowDrawCalls}\t{m.MeshPostPasses}\t{m.PresentationSequence}"));
            }
            var capture = fixture.Capture(Draw);
            fixture.WriteCapturePng(Path.Combine(output, mode + ".png"), capture);
            Array.Sort(times);
            Console.WriteLine(FormattableString.Invariant($"{mode} median={times[times.Length / 2]:F1}us p95={times[(int)(.95 * times.Length)]:F1}us sha256={Convert.ToHexString(SHA256.HashData(capture))}"));
        }
    }

    private static UiMeshGeometry Quad()
    {
        UiMeshVertex Corner(int x, int y) => new(new(.76f * x / Columns, .76f * y / Rows, 0),
            Vector3.UnitZ, default, new(255, 255, 255));
        return new([Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1)], [0u, 1, 2, 2, 3, 0]);
    }
}
