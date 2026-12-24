using System.Numerics;
using Duxel.Core;

internal static class MeshBatchTests
{
    private static readonly UiMeshView View = new(Matrix4x4.Identity, default, .5f, Vector3.UnitY, 1, Vector3.One, 0, default, 0);

    internal static void Run()
    {
        PassTests();
        SolidTests();
    }

    private static void PassTests()
    {
        var random = new Random(5);
        var triangle = Triangle(255, 255, 255);
        var buffer = new UiMeshInstanceBuffer();
        for (int round = 0; round < 400; round++)
        {
            int kinds = 1 + random.Next(7);
            var added = Enumerable.Range(0, 1 + random.Next(12)).Select(tag => (Tag: tag, Passes: (UiMeshPasses)random.Next(4))).ToArray();
            for (int i = 0; i < added.Length; i++)
                if ((kinds & (int)added[i].Passes) != (int)added[i].Passes) added[i].Passes = UiMeshPasses.All;
            bool blended = random.Next(8) == 0 && added[0].Passes != 0;
            foreach (var (tag, passes) in added)
                buffer.Add(new(Matrix4x4.Identity, new(tag, 0, 0, 1), Shader: blended && tag == 0 ? UiMeshShader.Shadow : UiMeshShader.Lit), passes);
            added = [.. added.Where(a => a.Passes != 0)];
            Check(buffer.Count == added.Length, "An instance for no pass is left out.");
            if (added.Length == 0) continue;
            var batch = new UiMeshBatch(triangle, View, buffer.AsSpan(), default, default, buffer, null);
            var tags = batch.Instances.ToArray().Select(instance => (int)instance.Tint.X).ToArray();
            var camera = added.Where(a => blended || (a.Passes & UiMeshPasses.Camera) != 0).Select(a => a.Tag);
            var shadow = added.Where(a => blended || (a.Passes & UiMeshPasses.Shadow) != 0).Select(a => a.Tag);
            Check(tags.Take(batch.CameraCount).SequenceEqual(camera) && batch.Blends == blended,
                "The camera draws its instances in the order of Add, so the last of several surfaces in one plane wins.");
            Check(tags.Skip(batch.ShadowStart).Order().SequenceEqual(shadow) || (blended && added.Length == 1),
                "The shadow map draws exactly the instances that can cast a visible shadow.");
            var copy = new UiMeshBatch(batch);
            Check(copy.Instances.SequenceEqual(batch.Instances) && copy.CameraCount == batch.CameraCount && copy.ShadowStart == batch.ShadowStart,
                "A detached batch keeps the ranges of both passes.");
            buffer.Clear();
        }
    }

    private static void SolidTests()
    {
        bool Solid(UiMeshGeometry mesh, float tint, float cutoff, bool opaqueTexture = true, UiMeshShader shader = UiMeshShader.Lit) =>
            new UiMeshBatch(mesh, View, [new(Matrix4x4.Identity, new(1, 1, 1, tint), AlphaCutoff: cutoff, Shader: shader)]).IsSolid(opaqueTexture);
        var (opaque, half, varying) = (Triangle(255, 255, 255), Triangle(128, 128, 128), Triangle(255, 200, 255));
        Check(Solid(opaque, 1, .5f) && Solid(half, 1, .5f) && !Solid(half, .9f, .5f) && Solid(opaque, 1, 0, false) && !Solid(opaque, 1, .01f, false),
            "A surface is solid when neither its color nor its texture can fall below the cutoff.");
        // Multisampling can extrapolate a varying alpha below its smallest value.
        Check(!Solid(varying, 1, .5f) && !Solid(varying, 1, .01f) && Solid(varying, 1, 0),
            "Vertices with different alphas need the test for every sample.");
        Check(!Solid(opaque, 1, .5f, true, UiMeshShader.Shadow) && !Solid(opaque, 1, 1),
            "Projected shadows blend, and a cutoff at the alpha itself leaves no room for rounding.");
    }

    private static UiMeshGeometry Triangle(byte a, byte b, byte c)
    {
        UiMeshVertex Corner(float x, float y, byte alpha) => new(new(x, y, 0), Vector3.UnitZ, new(x, y), new(255, 255, 255, alpha));
        return new([Corner(0, 0, a), Corner(1, 0, b), Corner(0, 1, c)], [0u, 1, 2]);
    }

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
