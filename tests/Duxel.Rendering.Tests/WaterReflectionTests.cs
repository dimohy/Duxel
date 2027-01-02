using System.Numerics;
using Duxel.Core;

internal static class WaterReflectionTests
{
    private static void Require(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Reflection: " + name);
    }

    internal static void Run()
    {
        const int w = 128, h = 96;
        var pool = new UiWaterReflection(w, h, 2, new(-4, -3), new(4, 3));
        var white = new UiColor(255, 255, 255);
        UiMeshVertex V(float x, float y) => new(new(x, y, -2), Vector3.UnitZ, default, white);
        var wall = new UiMeshGeometry([V(-1, 1), V(1, 1), V(1, 4), V(-1, 4)], [0, 1, 2, 0, 2, 3]);
        var animated = new UiMeshGeometry([V(-1, 1) with { Weights = Vector4.UnitX }, V(1, 1), V(0, 4)], [0, 1, 2]);
        UiMeshInstance left = new(Matrix4x4.CreateTranslation(-2, 0, 0), new(1, 0, 0, 1));
        UiMeshInstance right = new(Matrix4x4.CreateTranslation(2, 0, 0), new(0, 0, 1, 1));
        var empty = new UiColor[w * h];
        Vector4 tint = new(.1f, .28f, .42f, .76f);
        var water = UiMeshInstance.ReflectiveWater(tint, 0, 0);
        var batch = new UiMeshBatch(pool.Geometry,
            new(Matrix4x4.Identity, Vector3.UnitY, 1, Vector3.UnitY, 0, default, 0, default, 0), [water], new(271));
        Require(batch.Blends && !batch.IsSolid(true) && batch.ShadowStart == 1 && batch.CameraCount == 1,
            "reflective surfaces blend and never cast shadows");

        Require(!pool.Begin(new(1, 2, 3)), "eye on water");
        pool.Draw(wall, left);
        Require(pool.View.Colors.SequenceEqual(empty), "inactive pass stayed empty");
        for (int i = -20; i <= 20; i++)
        {
            // A point at Y=3 projects 4/5 of the way from the eye to the wall.
            float x = i * .25f;
            Require(pool.Begin(new(x, 6, 8)), "camera above water");
            pool.Draw(wall, water);
            pool.Draw(wall, UiMeshInstance.Water(Matrix4x4.Identity, Vector4.One, 1, 0));
            pool.Draw(wall, left with { Shader = UiMeshShader.Shadow });
            pool.Draw(wall, right with { World = Matrix4x4.CreateTranslation(0, -3, 0) });
            pool.Draw(animated, right);
            pool.Draw(wall, right, new UiImageData(1, 1, new byte[4]));
            Require(pool.View.Colors.SequenceEqual(empty), "recursion, shadows, submerged, skinned and cutout geometry");
            pool.Draw(wall, left);
            pool.Draw(wall, right);
            var pixels = pool.View.Colors;
            int At(float u) => w * (h / 2) + (int)((4 + x * .2f + u * .8f) * 16);
            Require(pixels[At(-2)] == new UiColor(255, 0, 0) && pixels[At(2)] == new UiColor(0, 0, 255),
                "left/right order and offscreen continuity");
            Require(pixels[..(16 * w)].SequenceEqual(empty.AsSpan(0, 16 * w)), "clip the part below water");
            Require(pixels[(70 * w)..].SequenceEqual(empty.AsSpan(70 * w)), "height projects towards camera");
        }

        var copy = pool.View.Snapshot();
        Require(!pool.Begin(new(0, 1, 8)) && pool.View.Colors.SequenceEqual(empty), "submerging clears the last image");
        var target = new UiOffscreenSurface(w, h);
        var transform = new Matrix4x4(.25f, 0, 0, 0, 0, 0, 0, 0, 0, -1f / 3, 0, 0, 0, 0, .5f, 1);
        UiColor[] Render(float y, float strength, float phase, bool clear = false)
        {
            target.Clear(default);
            var view = new UiMeshView(transform, new(5, y, 8), 0, Vector3.UnitY, 0, default, 0, default, 0);
            target.DrawMesh(pool.Geometry, view, [water with { Roughness = strength, Metallic = phase }],
                texture: clear ? pool.View.Snapshot() : copy);
            return target.Colors.ToArray();
        }
        var top = Render(6, 0, 0);
        var below = Render(1, 0, 0);
        Require(top[0] == below[0] && top.All(c => c.Rgba >> 24 == 194), "coverage does not change water opacity");
        Require(below.SequenceEqual(Render(1, 0, 0, true)), "no second image underneath");
        Require(top.Any(c => (c.Rgba & 255) > 100) && top.Any(c => (c.Rgba >> 16 & 255) > 160), "red and blue panels");
        var waves = Render(6, 1, 0);
        Require(!waves.SequenceEqual(top) && !waves.SequenceEqual(Render(6, 1, .13f)), "animated distortion even without sun");
        Require(waves.SequenceEqual(Render(6, 1, 1)), "loop closure");
        // The reflection lookup uses normalized UVs. Its wind waves must still agree
        // with plain water whose UVs are the same patch's world coordinates in metres.
        var corners = pool.Geometry.Vertices.ToArray();
        for (int i = 0; i < corners.Length; i++)
            corners[i] = corners[i] with { UV = new(corners[i].Position.X, corners[i].Position.Z) };
        var sheet = new UiMeshGeometry(corners, pool.Geometry.Indices);
        var clearImage = pool.View.Snapshot();
        foreach (var haze in new[] { new Vector3(.61f, .69f, .75f), new Vector3(.07f, .09f, .15f) })
        {
            var view = new UiMeshView(transform, new(5, 6, 8), 0, Vector3.UnitY, 0, default, 0, haze, 0);
            UiColor[]? first = null;
            int moving = 0;
            for (int frame = 0; frame < 120; frame++)
            {
                float phase = frame / (30f * 32);
                var mirror = UiMeshInstance.ReflectiveWater(tint, .6f, phase);
                target.Clear(default);
                target.DrawMesh(sheet, view, [UiMeshInstance.Water(Matrix4x4.Identity, tint, .6f, phase)]);
                var plain = target.Colors.ToArray();
                target.Clear(default);
                target.DrawMesh(pool.Geometry, view, [mirror], texture: clearImage);
                Require(target.Colors.SequenceEqual(plain), "an empty reflection must preserve near-water light at every phase");
                target.Clear(default);
                target.DrawMesh(pool.Geometry, view, [mirror], texture: copy);
                first ??= target.Colors.ToArray();
                if (frame != 119) continue;
                for (int p = 0; p < first.Length; p++)
                {
                    // Count motion inside the reflected panels, away from their silhouettes.
                    if (copy.RgbaPixels[p * 4 + 3] == 255 && (target.Colors[p].Rgba & 255) > 100 &&
                        (first[p].Rgba & 255) > 100 && first[p] != target.Colors[p]) moving++;
                }
            }
            Require(moving > 50, "reflected panels retain near-water motion without direct sun");
            Console.WriteLine($"PASS near-water reflection: 120 matching phases and {moving} moving panel pixels");
        }
        Console.WriteLine("PASS reflection: 41 side positions, clip, exclusions, opacity, underside, still and moving water");
        Refraction();
    }

    private static void Refraction()
    {
        // In this top-down view the centre vertex always lands on the centre
        // sample. Its depth and the ray into the bed can be checked independently.
        const int half = 32, size = half * 2 + 1, center = half * size + half;
        var eye = new Vector3(0, 4, 0);
        var camera = Matrix4x4.CreateLookAt(eye, default, -Vector3.UnitZ) * Matrix4x4.CreateOrthographic(4, 4, .1f, 10);
        var view = new UiMeshView(camera, eye, 0, Vector3.UnitY, 0, Vector3.One, 0, default, 0);
        var target = new UiOffscreenSurface(size, size);
        var data = new byte[64 * 64 * 4];
        for (int z = 0; z < 64; ++z)
            for (int x = 0; x < 64; ++x)
            {
                int i = (z * 64 + x) * 4;
                data[i] = (byte)Math.Clamp(128 + 16 * (x - 32), 0, 255);
                data[i+1] = (byte)Math.Clamp(128 + 16 * (z - 32), 0, 255);
                data[i+3] = 255;
            }
        var image = new UiImageData(64, 64, data);
        UiMeshGeometry Grid(float amplitude)
        {
            UiMeshVertex V(float x, float z) => new(new(x, 0, z), Vector3.UnitY, new(1.25f, amplitude), new(255, 255, 255));
            return new([V(-3, -3), V(-3, 3), V(3, 3), V(3, -3), V(0, 0)], [0,1,4, 1,2,4, 2,3,4, 3,0,4]);
        }
        var grid = Grid(1);
        var still = Grid(0);
        var water = UiMeshInstance.RefractiveWater(Matrix4x4.Identity, new(0, 0, .8f, .25f), .8f, 0);
        bool distorted = false;
        for (int i = 0; i < 12; i++)
        {
            var material = water with { Metallic = (i + 1) / 79f };
            target.Clear(default);
            target.DrawMesh(grid, view, [material], texture: image);
            float h = UiMeshInstance.WaterHeight(default, material.Roughness, material.Metallic, out var n);
            var clip = Vector4.Transform(new Vector4(0, h, 0, 1), camera);
            Require(Math.Abs(target.Depth[center] - clip.Z / clip.W) < 1e-5f, "vertex height follows the surface query");
            float incident = MathF.Acos(Math.Clamp(n.Y, 0, 1));
            float bent = MathF.Asin(.75f * MathF.Sin(incident));
            var ray = new Vector2(n.X, n.Z);
            float shift = MathF.Tan(incident - bent) * (1.25f + h);
            var uv = new Vector2(.5f) - ray * (shift / (4 * Math.Max(ray.Length(), 1e-6f)));
            var bed = image.SampleClamped(uv);
            uint pixel = target.Colors[center].Rgba;
            Require((pixel >> 24) == 255 && Math.Abs((pixel & 255) - 255 * .75f * bed.X) <= 1 &&
                Math.Abs((pixel >> 8 & 255) - 255 * .75f * bed.Y) <= 1, "transmission agrees with Snell's law");
            distorted |= Math.Abs((pixel & 255) - 90f) > 4;
        }
        Require(distorted, "a tilted facet must move the bed sample");
        target.Clear(default);
        target.DrawMesh(still, view, [water], texture: image);
        // The bed image ends at the camera frustum. A hard switch to the direct view
        // there would cut a line across a moving foreground.
        int transition = 0;
        for (int x = center; x < center + size / 2; x++)
            if (target.Colors[x].Rgba >> 24 is > 64 and < 255) transition++;
        Require(transition > 0 && target.Colors[center + size / 2].Rgba >> 24 == 64,
            "the submerged image fades into the direct bed at the screen edge");
        target.Clear(default);
        target.DrawMesh(still, view, [water], texture: new UiImageData(1, 1, new byte[4]));
        Require(Math.Abs(target.Depth[center] - Vector4.Transform(Vector4.UnitW, camera).Z) < 1e-5f, "a pinned bank stays level");
        EqualCoverage("refracted sheet");
        // Reverse the winding and clip all four triangles against the viewport.
        target.Clear(default);
        var reverse = new UiMeshGeometry(still.Vertices, still.Indices.ToArray().Reverse().ToArray());
        target.DrawMesh(reverse, view, [UiMeshInstance.Water(Matrix4x4.Identity, water.Tint, 0, 0)]);
        EqualCoverage("flat sheet");
        void EqualCoverage(string name)
        {
            int wrong = 0;
            foreach (var color in target.Colors)
                if (color.Rgba >> 24 != 64) wrong++;
            Require(wrong == 0, $"{name} must cover every sample once. {wrong} wrong, center alpha {target.Colors[center].Rgba >> 24}.");
        }
        Console.WriteLine("PASS refraction: 12 depth and Snell angle pairs, bank and clear texel");
    }
}
