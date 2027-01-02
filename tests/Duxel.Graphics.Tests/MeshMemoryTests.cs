using System.Numerics;
using Duxel.Core;
using Duxel.Vulkan;
using System.Diagnostics;
using static MeshSceneTests;

/// <summary>Checks how long meshes stay in GPU memory after they leave the picture.</summary>
internal static class MeshMemoryTests
{
    internal static void Run()
    {
        SceneChanges();
        var everything = new Settings(Parts.All);
        var blocks = new Settings(Parts.Blocks);
        byte[] expected;
        using (var fixture = CreateFixture(1))
        {
            var renderer = fixture.Renderer;
            (int Count, long Bytes, ulong Uploaded) Draw(Settings settings, long wait = 16)
            {
                renderer.ValidationAgeMeshes(wait);
                MeshSceneTests.Capture(fixture, settings);
                return renderer.ValidationMeshes;
            }

            var first = Draw(everything);
            Check(first.Count == 4 && first.Uploaded > 0 && first.Bytes > 0, "the first frame uploads the meshes");
            Check(Draw(everything).Uploaded == 0, "the next frame uploads nothing");
            Check(Draw(everything, 40_000).Uploaded == 0, "a pause of 40 seconds keeps the meshes of the last frame");
            for (int i = 0; i < 10; i++) Draw(blocks, 1000);
            Check(renderer.ValidationMeshes.Count == first.Count, "meshes stay for ten seconds without use");
            Check(Draw(everything).Uploaded == 0, "turning back uploads nothing");
            for (int i = 0; i < 7; i++) Draw(blocks, 5000);
            var few = renderer.ValidationMeshes;
            Check(few.Count < first.Count && few.Bytes < first.Bytes, "meshes leave after thirty seconds without use");
            Check(Draw(everything).Uploaded > 0 && renderer.ValidationMeshes.Bytes == first.Bytes, "a mesh that has left is uploaded again");

            // Only what the current picture needs fits.
            long budget = renderer.ValidationMeshBudget;
            Check(budget is > 0 and <= 256 << 20, $"the budget is {budget >> 20} MiB");
            renderer.ValidationMeshBudget = few.Bytes;
            Draw(blocks, 600);
            Check(renderer.ValidationMeshes.Count == first.Count, "above the budget, meshes stay for a moment");
            for (int i = 0; i < 3; i++) Draw(blocks, 600);
            Check(renderer.ValidationMeshes == (few.Count, few.Bytes, 0), "above the budget, the others leave");
            Check(Draw(everything, 5000).Bytes == first.Bytes && Draw(everything, 5000).Uploaded == 0, "the picture may need more than the budget");

            expected = MeshSceneTests.Capture(fixture, everything);
        }

        using (var fixture = CreateFixture(1))
        {
            // A face that moves is a new mesh in every frame, so after thirty seconds one of them leaves in every frame.
            // That must not hide that the rocks are above the budget.
            var renderer = fixture.Renderer;
            long rock = 0, most = 0;
            for (int second = 0; second < 60; second++)
            {
                renderer.ValidationAgeMeshes(1000);
                UiMeshGeometry[] meshes = second < 35 ? [CreateBall(6, 4)] : [CreateBall(6, 4), CreateBall(48, 32)];
                fixture.Capture(ui => DrawMeshes(ui, meshes));
                if (second < 35) continue;
                if (rock == 0) renderer.ValidationMeshBudget = 4 * (rock = (long)renderer.ValidationMeshes.Uploaded);
                most = Math.Max(most, renderer.ValidationMeshes.Bytes);
            }
            Check(most <= 7 * rock, $"a stream of small meshes does not lift the budget ({(double)most / rock:F1} rocks, budget 4)");
        }

        using (var fixture = CreateFixture(1))
        {
            // New colors need a new mesh. The app says that the old one will not come back.
            var renderer = fixture.Renderer;
            UiMeshGeometry ball = CreateBall(48, 32), other = CreateBall(6, 4);
            void Draw(params UiMeshGeometry[] meshes)
            {
                renderer.ValidationAgeMeshes(600);
                fixture.Capture(ui => DrawMeshes(ui, meshes));
            }
            Draw(ball, other);
            var first = renderer.ValidationMeshes;
            for (int i = 0; i < 20; i++)
            {
                ball.MarkReplaced();
                ball = CreateBall(48, 32);
                Draw(ball, other);
            }
            Draw(ball, other);
            Draw(ball, other);
            Check(renderer.ValidationMeshes == (first.Count, first.Bytes, 0), "replaced meshes leave without a wait");
            ball.MarkReplaced();
            for (int i = 0; i < 4; i++) Draw(ball, other);
            Check(renderer.ValidationMeshes == (first.Count, first.Bytes, 0), "a replaced mesh stays while frames draw it");
            Draw(other);
            Draw(other);
            Draw(other);
            Check(renderer.ValidationMeshes.Count == 1, "it leaves after the last one");
            Draw(ball, other);
            Check(renderer.ValidationMeshes == first with { Uploaded = renderer.ValidationMeshes.Uploaded } && renderer.ValidationMeshes.Uploaded > 0,
                "drawing it again uploads it again");
        }

        using (var fixture = CreateFixture(1))
        {
            var renderer = fixture.Renderer;
            if (!renderer.ValidationSeparateMemory)
            {
                Console.WriteLine("SKIP full video memory: this adapter uses the memory of the computer.");
                return;
            }
            renderer.ValidationFullVideoMemory = true;
            var picture = MeshSceneTests.Capture(fixture, everything);
            Check(renderer.ValidationRefusedAllocations > 0, "allocations in the video memory were refused");
            Check(picture.AsSpan().SequenceEqual(expected), "the picture is the same when the video memory is full");
        }
    }

    private static void SceneChanges()
    {
        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.CreatePixelSized(640, 480), 1, metrics: true);
        var renderer = fixture.Renderer;
        using var outdoor = new UiLightGrid(new(1, 8, 8, 8), new(2, 4, 4, 4));
        using var house = new UiLightGrid(new(1, 8, 8, 8));
        UiLightGrid?[] grids = [null, outdoor, house];
        UiMeshGeometry[] models = [Cube, CreateBall(18, 12), Card];
        var pixels = Enumerable.Repeat((byte)255, 16 * 16 * 4).ToArray();
        var view = new UiMeshView(Matrix4x4.CreateOrthographic(8, 6, -10, 10), new(0, 0, 5), .5f, Vector3.UnitZ, .5f, Vector3.One, 0, default, 0);
        int current = 0;
        void Scene(UiImmediateContext ui)
        {
            if (!ui.IsPresentationPass) return;
            var light = grids[current] is { } grid ? new UiLightGridView(grid) : default;
            var layer = new UiLayer3D(Matrix4x4.Identity) { Viewport = new(0, 0, 640, 480), DepthScopeId = 1, LightGrid = light };
            if (!ui.BeginLayer("switch", new(false, 1, default) { Scene3D = layer })) throw new InvalidOperationException();
            ui.SubmitMesh(Cube, view, [new(Matrix4x4.CreateTranslation(-2, 0, 0), Vector4.One)], ui.WhiteTextureId);
            var texture = current == 0 ? ui.WhiteTextureId : new UiTextureId((nuint)(410 + current));
            ui.SubmitMesh(models[current], view, [new(Matrix4x4.Identity, Vector4.One)], texture);
            ui.SubmitMesh(models[current], view, [new(Matrix4x4.CreateTranslation(2, 0, 0), Vector4.One)], texture);
            ui.EndLayer();
        }
        var times = new List<double>();
        VulkanSceneResources Frame(int slot, int elapsed = 16, bool measure = false)
        {
            current = slot;
            renderer.ValidationAgeMeshes(elapsed);
            long start = Stopwatch.GetTimestamp();
            if (!fixture.Submit(Scene)) throw new InvalidOperationException("Expected a scene submission.");
            if (measure) times.Add(Stopwatch.GetElapsedTime(start).TotalMicroseconds);
            return renderer.CaptureSceneResources();
        }
        void Texture(int slot, bool load)
        {
            var id = new UiTextureId((nuint)(410 + slot));
            fixture.Context.QueueTextureUpdate(load
                ? new(UiTextureUpdateKind.Create, id, UiTextureFormat.Rgba8Unorm, 16, 16, pixels)
                : new(UiTextureUpdateKind.Destroy, id, UiTextureFormat.Rgba8Unorm, 0, 0, ReadOnlyMemory<byte>.Empty));
        }
        Frame(0);
        var start = Frame(0);
        Check(start.Meshes.Count == 1 && start.Meshes.LastUploadBytes == 0, "three draws share a single resident mesh");
        ulong peakPages = 0;
        for (int round = 0; round <= 10; round++)
        {
            Texture(1, true);
            var enter = Frame(1);
            Texture(2, true);
            var home = Frame(2);
            var again = Frame(1, measure: round != 0);
            if (enter.Meshes.Count != 2 || enter.LightGrids.Count != 1 || enter.LightGrids.PayloadBytes != (512 + 64) * 14 ||
                enter.Textures.PayloadBytes != start.Textures.PayloadBytes + (ulong)pixels.Length ||
                home.Meshes.Count != 3 || home.LightGrids.Count != 2 || home.Textures.Count != start.Textures.Count + 2 ||
                home.Meshes.AllocatedBytes < home.Meshes.PayloadBytes || home.LightGrids.AllocatedBytes < home.LightGrids.PayloadBytes ||
                again.Meshes.LastUploadBytes + again.LightGrids.LastUploadBytes + again.Textures.LastUploadBytes != 0)
                throw new InvalidOperationException($"Resource reuse at round {round}: {enter}, {home}, {again}");
            if (enter.Textures.LastUploadBytes != (ulong)pixels.Length || home.Textures.LastUploadBytes != (ulong)pixels.Length ||
                enter.Meshes.LastUploadBytes == 0 || enter.LightGrids.LastUploadBytes == 0 ||
                enter.MeshReuploadBytes != (round == 0 ? 0 : enter.Meshes.LastUploadBytes) ||
                enter.LightReuploadBytes != (round == 0 ? 0 : enter.LightGrids.LastUploadBytes))
                throw new InvalidOperationException($"Unexpected upload at round {round}: {enter}");
            Texture(1, false);
            Texture(2, false);
            var exit = Frame(0);
            var retired = Frame(0, 31_000);
            if (exit.Textures.PendingReleaseBytes == 0 || exit.Meshes.Count != 3 ||
                retired.Meshes.PendingReleaseBytes == 0 || retired.LightGrids.PendingReleaseBytes == 0)
                throw new InvalidOperationException($"Missing deferred release: {exit}, {retired}");
            for (int i = 0; i < 3; i++) Frame(0);
            var clean = Frame(0);
            if (clean.Meshes != start.Meshes || clean.Textures != start.Textures || clean.LightGrids != start.LightGrids)
                throw new InvalidOperationException($"Scene resources grew at round {round}: {start} -> {clean}");
            if (round == 0) peakPages = clean.SharedBufferPageBytes;
            if (clean.SharedBufferPageBytes > peakPages) throw new InvalidOperationException("Shared backing pages grew.");
            if (round > 0) Console.WriteLine(FormattableString.Invariant(
                $"SCENE {round} afterExpiry={clean.Meshes.PayloadBytes}/{clean.Textures.PayloadBytes}/{clean.LightGrids.PayloadBytes} pages={clean.SharedBufferPageBytes} reupload={enter.MeshReuploadBytes}/{enter.LightReuploadBytes} pending={retired.Meshes.PendingReleaseBytes}/{exit.Textures.PendingReleaseBytes}/{retired.LightGrids.PendingReleaseBytes} reentryUs={times[^1]:F2}"));
        }
        times.Sort();
        Console.WriteLine(FormattableString.Invariant($"PASS 10 scene cycles, no retained growth, warm re-entry P95={times[9]:F2} us, no re-entry uploads"));
    }

    private static void DrawMeshes(UiImmediateContext ui, UiMeshGeometry[] meshes)
    {
        if (!ui.IsPresentationPass) return;
        var view = new UiMeshView(Matrix4x4.CreateOrthographic(8, 8, -10, 10), default, .5f, Vector3.UnitZ, .5f, Vector3.One, 0, Vector3.One, 1);
        var layer = new UiLayerOptions(false, 1, default) { Scene3D = new UiLayer3D(Matrix4x4.Identity) { Viewport = new UiRect(0, 0, 200, 200), DepthScopeId = 1 } };
        if (!ui.BeginLayer("meshes", layer)) return;
        try
        {
            for (int i = 0; i < meshes.Length; i++)
                ui.SubmitMesh(meshes[i], view, [new UiMeshInstance(Matrix4x4.CreateTranslation(3 * i - 2, 0, 0), Vector4.One, .5f)], ui.WhiteTextureId);
        }
        finally { ui.EndLayer(); }
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
    }
}
