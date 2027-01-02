using System.Numerics;
using Duxel.Core;

internal static class MeshBatchTests
{
    private static readonly UiMeshView View = new(Matrix4x4.Identity, default, .5f, Vector3.UnitY, 1, Vector3.One, 0, default, 0);

    internal static void Run()
    {
        PassTests();
        SolidTests();
        PoseTests();
        WaterTests();
        WaterContinuity();
    }

    private static void PoseTests()
    {
        UiMeshVertex Vertex(float x, float y) => new(new(x, y, .5f), Vector3.UnitZ, default,
            new(255, 255, 255), 1, Vector4.UnitX);
        var mesh = new UiMeshGeometry([Vertex(-.3f,-.3f), Vertex(0,.3f), Vertex(.3f,-.3f)], [0,1,2]);
        var left = new UiMeshInstance(Matrix4x4.Identity, new(1, 0, 0, 1), Shader: UiMeshShader.Unlit);
        var right = left with { JointOffset = 257, Tint = new(0, 0, 1, 1) };
        var words = System.Runtime.InteropServices.MemoryMarshal.AsBytes(new[] { right }.AsSpan());
        Check(words.Length == 96 && BitConverter.ToUInt32(words[92..]) == 257 * 8 + 1 && right.BrowserMode(5) == 262 * 8 + 1,
            "Native layout and browser joint base agree.");
        Check((right with { Shader = UiMeshShader.Normals }).JointOffset == 257 && right.Shader == left.Shader,
            "Changing shader and changing pose are independent.");
        var palette = Enumerable.Repeat(Matrix4x4.Identity, 259).ToArray();
        palette[1] = Matrix4x4.CreateTranslation(-.5f, 0, 0);
        palette[258] = Matrix4x4.CreateTranslation(.5f, 0, 0);
        var batch = new UiMeshBatch(mesh, View, [left, right], joints: palette);
        var stored = new UiMeshBatch(batch);
        palette[258] = default;
        var surface = new UiOffscreenSurface(80, 40);
        surface.DrawMesh(mesh, View, stored.Instances, joints: stored.Joints);
        Check(surface.Colors[20 * 80 + 20] == new UiColor(255,0,0) && surface.Colors[20 * 80 + 60] == new UiColor(0,0,255),
            "Two palette offsets in a retained batch move the right vertices.");
        static void Reject(Action call)
        {
            try { call(); throw new InvalidOperationException("Invalid pose accepted."); }
            catch (ArgumentException) { }
        }
        Reject(() => new UiMeshBatch(mesh, View, [right], joints: palette.AsSpan(0,258)));
        Reject(() => new UiMeshBatch(mesh, View, [left], joints: palette));
        Reject(() => new UiMeshBatch(Triangle(255,255,255), View, [right], joints: palette));
        Reject(() => _ = left with { JointOffset = -1 });
        Reject(() => _ = left with { JointOffset = 1 << 21 });
        Reject(() => _ = left with { Shader = (UiMeshShader)8 });
        Reject(() => right.BrowserMode(1 << 21));
    }

    private static void WaterTests()
    {
        var still = UiMeshInstance.Water(Matrix4x4.Identity, new(.06f, .31f, .55f, .52f), .68f, 0);
        var mesh = Triangle(255, 255, 255);
        var batch = new UiMeshBatch(mesh, View, [still]);
        Check(batch.Blends && !batch.IsSolid(true) && batch.ShadowStart == 1 && batch.CameraCount == 1,
            "Water receives light and blends without casting a shadow.");
        var target = new UiOffscreenSurface(65, 65);
        UiColor Sample(Vector2 uv, Vector3 eye, float phase = 0, float strength = .68f, float intensity = 1, Vector3 horizon = default)
        {
            UiMeshVertex Corner(float x, float y) => new(new(x, y, 0), Vector3.UnitY, uv, new(0, 0, 0));
            var water = new UiMeshGeometry([Corner(-1,-1), Corner(0,1), Corner(1,-1)], [0,1,2]);
            target.Clear(default);
            target.DrawMesh(water, View with { Eye = eye, ToLight = new(1, 1, 0), Intensity = intensity, FogColor = horizon },
                [still with { Roughness = strength, Metallic = phase }]);
            return target.Colors[32 * 65 + 32];
        }
        Vector3 reflection = new(-2, 2, 0);
        var bright = Sample(Vector2.Zero, reflection);
        var dark = Sample(Vector2.Zero, reflection, intensity: 0);
        Check((bright.Rgba & 255) > (dark.Rgba & 255) + 100 && (bright.Rgba >> 24) == 133 &&
            (dark.Rgba >> 24) == 133, "Reflected sunlight brightens visible facets without hiding the bed.");
        Check(Sample(Vector2.Zero, new(2, 2, 0)) == dark && Sample(Vector2.Zero, -reflection) == dark &&
            Sample(Vector2.Zero, reflection, strength: 0) == dark, "No highlights below the surface, behind the sun or on disabled water.");
        Check(Sample(new(32, -32), reflection, 1) == bright && Sample(Vector2.Zero, reflection, .25f) != bright,
            "The waves move, match at tile edges and repeat without a jump.");

        using var grid = new UiLightGrid(new(1, 8, 8, 8));
        grid.Follow(0, default, new UiCellBox3D[3]);
        target.LightGrid = new(grid);
        var room = grid.Window(0);
        grid.Fill(0, room, new(default, 1, default, 1f / 16));
        Check(Sample(default, reflection) == dark, "A roof hides the glint even without a shadow map.");
        grid.Fill(0, room, new(default, 1, default, .15f));
        uint partial = Sample(default, reflection).Rgba & 255;
        Check((dark.Rgba & 255) < partial && partial < (bright.Rgba & 255), "A partial opening lets only some sunlight through.");
        grid.Fill(0, room, new(default, 1, default, 1));
        Check(Sample(default, reflection) == bright, "Fully open water keeps the original glint.");
        // The sample and its normal must describe one surface. Test phase-warped
        // crests away from the origin, including points on both sides of a tile.
        const float step = 1f / 1024;
        float Level(Vector2 at, float phase) => UiMeshInstance.WaterHeight(at, .76f, phase, out _);
        float maxError = 0, crest = float.MinValue, trough = float.MaxValue, steepest = 0, largestStep = 0;
        float previous = Level(new(4.125f, -1.25f), 0);
        for (int i = 0; i < 120; ++i)
        {
            float phase = i / (32f * 30);
            Vector2 at = new((i * 19 % 97 - 48) * .25f, (i * 23 % 131 - 65) * .125f);
            float height = UiMeshInstance.WaterHeight(at, .76f, phase, out var normal);
            float dx = (Level(at + new Vector2(step, 0), phase) - Level(at - new Vector2(step, 0), phase)) / (2 * step);
            float dz = (Level(at + new Vector2(0, step), phase) - Level(at - new Vector2(0, step), phase)) / (2 * step);
            maxError = Math.Max(maxError, Vector3.Distance(normal, Vector3.Normalize(new(-dx, 1, -dz))));
            Check(Math.Abs(height) < .18f && height == UiMeshInstance.WaterHeight(at + new Vector2(32, -32), .76f, phase, out var tile)
                && normal == tile, "Wave height, phase and slope must meet at each tile boundary.");
            float now = UiMeshInstance.WaterHeight(new(4.125f, -1.25f), .76f, phase, out var tilt);
            crest = Math.Max(crest, now);
            trough = Math.Min(trough, now);
            steepest = Math.Max(steepest, Vector3.Distance(tilt, Vector3.UnitY));
            largestStep = Math.Max(largestStep, Math.Abs(now - previous));
            previous = now;
        }
        Console.WriteLine($"Waves: 120 frames, height range {crest - trough:F5} m, max step {largestStep:F5} m, normal error {maxError:F6}");
        Check(maxError < .006f && crest - trough > .04f && steepest > .1f && largestStep < .04f,
            "A travelling surface changes height smoothly and its analytic slope matches the derivative.");
        Check(Level(new(2, 3), 0) == Level(new(2, 3), 1) &&
            UiMeshInstance.WaterHeight(new(2, 3), 0, .25f, out var flat) == 0 && flat == Vector3.UnitY,
            "A complete turn repeats and still water is flat.");
        foreach (var invalid in new[] { float.NaN, float.NegativeInfinity, -.01f, 1.01f })
        {
            try { UiMeshInstance.WaterHeight(default, invalid, 0, out _); throw new InvalidOperationException("wave strength"); }
            catch (ArgumentOutOfRangeException) { }
            try { UiMeshInstance.WaterHeight(default, 1, invalid, out _); throw new InvalidOperationException("wave phase"); }
            catch (ArgumentOutOfRangeException) { }
        }
        Vector3 middle = reflection * 9;
        Check(Sample(default, middle) != Sample(new(17, 9), middle, .7f),
            "Resolvable waves must keep moving more than 25 metres from the camera.");
        Vector3 far = reflection * 60;
        var average = Sample(default, far);
        Check(average != dark && Sample(new(17, 9), far, .7f) == average,
            "Distant sun reflections use the average instead of flickering between facets.");
        Vector3 across = new(6, .3f, 0);
        Check((Sample(default, across, horizon: Vector3.One).Rgba & 255) > (dark.Rgba & 255) + 50 &&
            Sample(default, -across, horizon: Vector3.One) == dark, "Only the top reflects the horizon at grazing angles.");
    }

    private static void WaterContinuity()
    {
        // A 4 m patch at 30 fps. Bound abrupt changes while still requiring motion.
        const int side = 32, count = side * side;
        UiMeshVertex Corner(float x, float z) => new(new(x, 0, z), Vector3.UnitY,
            new(19 + 2 * x, 7 + 2 * z), new(255, 255, 255));
        var sheet = new UiMeshGeometry([Corner(-1, -1), Corner(-1, 1), Corner(1, 1), Corner(1, -1)],
            [0, 1, 2, 0, 2, 3]);
        var surface = new UiOffscreenSurface(side, side);
        var projection = new Matrix4x4(1, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, .5f, 1);
        var view = View with { ViewProjection = projection, Eye = new(5.5f, 3.75f, 1.5f), ToLight = new(1, 1, 0), Intensity = 0,
            FogColor = new(.61f, .69f, .75f) };
        var last = new float[count];
        var steps = new float[count * 119];
        var water = UiMeshInstance.Water(Matrix4x4.Identity, new(.1f, .52f, .65f, .56f), .434f, 0);
        for (int i = 0; i < 120; i++)
        {
            surface.Clear(new(52, 86, 105));
            surface.DrawMesh(sheet, view, [water with { Metallic = i / (32f * 30) }]);
            for (int p = 0; p < count; p++)
            {
                uint rgba = surface.Colors[p].Rgba;
                float y = .2126f * (rgba & 255) + .7152f * (rgba >> 8 & 255) + .0722f * (rgba >> 16 & 255);
                if (i > 0) steps[(i - 1) * count + p] = Math.Abs(y - last[p]);
                last[p] = y;
            }
        }
        Array.Sort(steps);
        float p99 = steps[steps.Length * 99 / 100];
        Console.WriteLine($"Overcast at 30 fps: median change {steps[steps.Length / 2]:F3}, 99th percentile {p99:F3}");
        Check(steps[steps.Length / 2] > 1 && p99 <= 9, "Close water must move without abrupt flashes under cloud.");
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
