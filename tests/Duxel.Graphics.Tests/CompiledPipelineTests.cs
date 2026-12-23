using System.Diagnostics;
using System.Numerics;
using Duxel.Core;

/// <summary>Compiled 3D layers create only the pipelines they draw with and keep the pixels of the direct path.</summary>
internal static class CompiledPipelineTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (var samples in new[] { 1, 4 })
            CreatesPipelinesOnFirstUse(samples, check);
    }

    private static void CreatesPipelinesOnFirstUse(int samples, Action<bool, string> check)
    {
        const string compiledVariable = "DUXEL_VK_COMPILED_LAYERS";
        var previous = Environment.GetEnvironmentVariable(compiledVariable);
        Environment.SetEnvironmentVariable(compiledVariable, "0");
        PresentationReuseTests.Fixture direct;
        try
        {
            direct = new(2, false, msaaSamples: samples, metrics: true);
        }
        finally
        {
            Environment.SetEnvironmentVariable(compiledVariable, null);
        }
        using var reference = direct;
        using var fixture = new PresentationReuseTests.Fixture(2, false, msaaSamples: samples, metrics: true);
        Environment.SetEnvironmentVariable(compiledVariable, previous);
        var renderer = fixture.Renderer;

        void Layers(UiImmediateContext ui, bool retained, bool writeDepth, Func<int, UiLayer3D> place)
        {
            for (var layer = 0; layer < 3; layer++)
            {
                if (ui.BeginLayer($"compiled-{writeDepth}-{layer}", new(retained, 1, default) { Scene3D = place(layer) with { WriteDepth = writeDepth } }))
                    ui.GetWindowDrawList().AddRectFilledRounded(new(30 + layer * 50, 30 + layer * 20, 120, 90),
                        new((byte)(80 + layer * 60), (byte)(220 - layer * 70), 90), ui.WhiteTextureId, 12, new(0, 0, 320, 240));
                ui.EndLayer();
            }
        }

        void Step(string name, bool compiled, int expectedPipelines, Action<UiImmediateContext> draw)
        {
            // The first frame builds the layers. Later frames draw their stored content.
            for (var frame = 0; frame < 3; frame++)
            {
                using var data = fixture.Build(draw);
                var start = Stopwatch.GetTimestamp();
                var pixels = fixture.Render(data);
                var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (!pixels.AsSpan().SequenceEqual(reference.Capture(draw)))
                    check(false, $"{samples}x {name}: frame {frame} matches the direct path");
                if (frame < 2)
                    Console.WriteLine($"{samples}x {name}: frame {frame} {elapsed:F2} ms, pipelines {renderer.ValidationCompiledPipelineCount}");
            }
            check((renderer.LastFrameMetrics.CompiledLayerDraws > 0) == compiled, $"{samples}x {name}: uses the expected drawing path");
            check(renderer.ValidationCompiledPipelineCount == expectedPipelines,
                $"{samples}x {name}: {renderer.ValidationCompiledPipelineCount} compiled pipelines exist, expected {expectedPipelines}");
        }

        UiLayer3D SharedCamera(int layer) => new(Matrix4x4.CreateRotationZ(.1f)) { PlaneModel = new(new(layer * 4, 0), .2f + layer * .1f) };
        UiLayer3D SharedBasis(int layer) => new(Matrix4x4.CreateTranslation(0, 0, .2f + layer * .1f));
        UiLayer3D Separate(int layer) => new(Matrix4x4.CreateRotationZ(layer * .1f) * Matrix4x4.CreateTranslation(0, 0, .2f + layer * .1f));

        Step("changing layers", false, 0, ui => Layers(ui, false, true, SharedCamera));
        Step("shared camera", true, 1, ui => Layers(ui, true, true, SharedCamera));
        Step("shared camera without depth writes", true, 2, ui => Layers(ui, true, false, SharedCamera));
        Step("shared basis", true, 3, ui => Layers(ui, true, true, SharedBasis));
        Step("separate transforms", true, 4, ui => Layers(ui, true, true, Separate));
        Step("shared camera again", true, 4, ui => Layers(ui, true, true, SharedCamera));
    }
}
