using System.Numerics;
using Duxel.Core;

/// <summary>Draw one scene along different paths of the renderer. The pictures have to agree.</summary>
internal static class MeshSceneTests
{
    [Flags]
    internal enum Parts
    {
        Blocks = 1, Spheres = 2, Leaves = 4, Decals = 8, Skinned = 16, Materials = 32, Far = 64, Panel = 128,
        All = Blocks | Spheres | Leaves | Decals | Skinned | Materials | Far | Panel
    }

    /// <summary>Cut replaces opaque textures by equal ones with a single translucent texel, which selects the
    /// pipelines for surfaces with holes. Split leaves instances out of the passes that cannot show them.</summary>
    internal readonly record struct Settings(Parts Parts, bool Shadow = true, bool Post = false, float Opacity = 1,
        bool Cut = false, bool Split = false, long? Version = null, float Turn = 0);

    private const int Width = 840, Height = 600;
    private static readonly UiTextureId Leaf = new(161), Wood = new(162), CutWood = new(163), CutWhite = new(164), Bumps = new(165), Arm = new(166);
    internal static readonly UiMeshGeometry Cube = CreateCube(), Ball = CreateBall(24, 16), Column = CreateColumn(12, 10), Card = CreateCard();
    private static readonly UiMeshInstanceBuffer Instances = new();

    internal static void Run(string output)
    {
        Directory.CreateDirectory(output);
        foreach (int samples in new[] { 1, 4 })
        {
            using var fixture = CreateFixture(samples);
            void Same(string name, Settings a, Settings b, int allowed = 0)
            {
                var (first, second) = (Capture(fixture, a), Capture(fixture, b));
                int different = 0;
                for (int i = 0; i < first.Length; i++) if (first[i] != second[i]) different++;
                if (different > allowed)
                {
                    fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-{name}-a.png"), first);
                    fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-{name}-b.png"), second);
                    throw new InvalidOperationException($"{name}, {samples} samples: {different} different values.");
                }
                Console.WriteLine($"PASS {name}, {samples} samples");
            }

            var scene = new Settings(Parts.All);
            var plain = Capture(fixture, scene);
            fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-scene.png"), plain);
            if (plain.AsSpan().SequenceEqual(Capture(fixture, scene with { Shadow = false }))) throw new InvalidOperationException("The shadow map had no effect.");
            Same("surfaces with and without holes agree", scene, scene with { Cut = true });
            Same("solid surfaces agree without a shadow map", scene with { Shadow = false }, scene with { Shadow = false, Cut = true });
            Same("separate camera and shadow instances agree", scene, scene with { Split = true });
            Same("post-processing agrees", scene with { Parts = Parts.All & ~Parts.Panel, Post = true },
                scene with { Parts = Parts.All & ~Parts.Panel, Post = true, Cut = true, Split = true });
            Same("translucent layers agree", scene with { Opacity = .6f }, scene with { Opacity = .6f, Cut = true, Split = true });
            Same("retained drawing agrees", scene, scene with { Version = 1, Split = true });
            Same("replayed drawing agrees", scene, scene with { Version = 1, Split = true });
        }
    }

    internal static PresentationReuseTests.Fixture CreateFixture(int samples)
    {
        var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.CreatePixelSized(Width, Height), samples, metrics: true);
        void Texture(UiTextureId id, int size, Func<int, int, UiColor> pixel)
        {
            var pixels = new byte[size * size * 4];
            for (int i = 0; i < size * size; i++) BitConverter.TryWriteBytes(pixels.AsSpan(i * 4), pixel(i % size, i / size).Rgba);
            fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, id, UiTextureFormat.Rgba8Unorm, size, size, pixels));
        }
        UiColor Grain(int x, int y) => new((byte)(150 + 60 * ((x + y / 5) % 4 / 3f)), (byte)(105 + 5 * (y % 7)), 70);
        Texture(Leaf, 16, (x, y) => new(90, (byte)(150 + 6 * (x ^ y)), 60, (byte)((x * 7 + y * 5) % 9 < 5 ? 255 : 0)));
        Texture(Wood, 32, Grain);
        Texture(CutWood, 32, (x, y) => x + y == 0 ? Grain(x, y) with { Rgba = Grain(x, y).Rgba & 0xfeffffff } : Grain(x, y));
        Texture(CutWhite, 2, (x, y) => new(255, 255, 255, (byte)(x + y == 0 ? 254 : 255)));
        Texture(Bumps, 8, (x, y) => new((byte)(128 + 40 * MathF.Sin(x)), (byte)(128 + 40 * MathF.Cos(y)), 240));
        Texture(Arm, 4, (x, y) => new((byte)(200 + 10 * x), (byte)(60 * y), (byte)(80 * (x & 1))));
        return fixture;
    }

    internal static byte[] Capture(PresentationReuseTests.Fixture fixture, Settings settings) => fixture.Capture(ui => Draw(ui, settings));

    internal static void Draw(UiImmediateContext ui, Settings settings)
    {
        if (!ui.IsPresentationPass) return;
        var area = new UiRect(0, 0, Width, Height);
        ui.GetWindowDrawList().AddRectFilled(area, new UiColor(120, 150, 190), ui.WhiteTextureId);
        var eye = new Vector3(8 * MathF.Cos(.9f + settings.Turn), 5.5f, 9 * MathF.Sin(.9f + settings.Turn));
        var camera = Matrix4x4.CreateLookAt(eye, new(0, .6f, 0), Vector3.UnitY) *
            Matrix4x4.CreatePerspectiveFieldOfView(.85f, (float)Width / Height, .1f, 60);
        var toSun = Vector3.Normalize(new(.55f, 1, -.35f));
        var sun = Matrix4x4.CreateLookAt(toSun * 24, default, Vector3.UnitY) * Matrix4x4.CreateOrthographic(26, 26, 1, 48);
        var view = new UiMeshView(camera, eye, .42f, toSun, .85f, new(1, .95f, .86f), .03f, new(.62f, .7f, .82f), 5)
        {
            PointLight = new(new(1.5f, 1.4f, 2), 5, new(1, .6f, .3f), 1.1f),
            ShadowMap = settings.Shadow ? new(sun, .75f, .002f, .03f, 1024) : default,
            PostEffects = settings.Post ? new(.15f, .1f, .25f, .2f) : default
        };
        var layer = new UiLayerOptions(false, settings.Opacity, default)
        {
            Scene3D = new UiLayer3D(Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1 },
            ContentVersion = settings.Version
        };
        if (!ui.BeginLayer(settings.Post ? "post" : "scene", layer)) return;
        try
        {
            var white = settings.Cut ? CutWhite : ui.WhiteTextureId;
            var wood = settings.Cut ? CutWood : Wood;
            void Add(in UiMeshInstance instance)
            {
#if !MESH_BASE
                if (settings.Split)
                {
                    float scale = new Vector3(instance.World.M11, instance.World.M12, instance.World.M13).Length();
                    scale = MathF.Max(scale, new Vector3(instance.World.M21, instance.World.M22, instance.World.M23).Length());
                    scale = MathF.Max(scale, new Vector3(instance.World.M31, instance.World.M32, instance.World.M33).Length());
                    float radius = 1.8f * scale;
                    var passes = (Visible(camera, instance.World.Translation, radius) ? UiMeshPasses.Camera : 0) |
                        (settings.Shadow && Visible(sun, instance.World.Translation, radius) ? UiMeshPasses.Shadow : 0);
                    Instances.Add(instance, passes);
                    return;
                }
#endif
                Instances.Add(instance);
            }
            void Submit(UiMeshGeometry mesh, UiTextureId texture, ReadOnlySpan<Matrix4x4> joints = default)
            {
                if (Instances.Count > 0) ui.SubmitMeshBuffer(mesh, view, Instances, texture, joints);
            }

            Add(new(Matrix4x4.CreateScale(9, .1f, 9) * Matrix4x4.CreateTranslation(0, -.1f, 0), new(.75f, .8f, .72f, 1), .9f));
            Submit(Cube, white);
            if (settings.Parts.HasFlag(Parts.Blocks))
            {
                for (int kind = 0; kind < 2; kind++)
                {
                    for (int i = kind; i < 100; i += 2)
                    {
                        float x = i % 10 * 1.7f - 7.6f, z = i / 10 * 1.7f - 7.6f, tall = .25f + (i * 37 % 11) * .09f;
                        Add(new(Matrix4x4.CreateScale(.42f, tall, .36f) * Matrix4x4.CreateRotationY(i * .7f) *
                            Matrix4x4.CreateTranslation(x, tall, z), new(.5f + i % 5 * .1f, .9f - i % 3 * .2f, .6f, 1), i % 4 * .3f, i % 3 * .4f));
                    }
                    Submit(Cube, kind == 0 ? white : wood);
                }
            }
            if (settings.Parts.HasFlag(Parts.Far))
            {
                // One tower stands behind the camera and shades the picture. The others stand outside the sun's map.
                Add(new(Matrix4x4.CreateScale(.8f, 9, .8f) * Matrix4x4.CreateTranslation(9.5f, 9, -3), Vector4.One));
                Add(new(Matrix4x4.CreateScale(1, 6, 1) * Matrix4x4.CreateTranslation(-20, 2, -26), new(.9f, .5f, .5f, 1)));
                Add(new(Matrix4x4.CreateScale(1, 5, 1) * Matrix4x4.CreateTranslation(-26, 2, -20), new(.5f, .5f, .9f, 1)));
                Add(new(Matrix4x4.CreateScale(.5f, .5f, .5f) * Matrix4x4.CreateTranslation(0, 4, 0), new(.9f, .8f, .4f, 1)));
                // Three slabs with their tops in one plane. The last one wins, although only the middle one reaches the sun's map.
                Add(new(Matrix4x4.CreateScale(2, .5f, 2) * Matrix4x4.CreateTranslation(-18, .5f, -20), new(.9f, .3f, .2f, 1)));
                Add(new(Matrix4x4.CreateScale(4, .5f, 8) * Matrix4x4.CreateTranslation(-16, .5f, -14), new(.3f, .8f, .3f, 1)));
                Add(new(Matrix4x4.CreateScale(2, .5f, 2) * Matrix4x4.CreateTranslation(-16, .5f, -20), new(.2f, .4f, .9f, 1)));
                Submit(Cube, white);
            }
            if (settings.Parts.HasFlag(Parts.Spheres))
            {
                for (int i = 0; i < 9; i++)
                    Add(new(Matrix4x4.CreateScale(.55f) * Matrix4x4.CreateTranslation(i % 3 * 3 - 3, 1.7f, i / 3 * 3 - 3),
                        new(.8f, .3f + i * .07f, .4f, 1), i * .1f, i / 9f, 0, i == 4 ? UiMeshShader.Normals : i == 7 ? UiMeshShader.Unlit : UiMeshShader.Lit));
                Submit(Ball, white);
            }
            if (settings.Parts.HasFlag(Parts.Panel) && !settings.Post)
                ui.GetWindowDrawList().AddRectFilled(new(30, 30, 150, 60), new UiColor(245, 240, 227), ui.WhiteTextureId);
            if (settings.Parts.HasFlag(Parts.Leaves))
            {
                for (int i = 0; i < 40; i++)
                    Add(new(Matrix4x4.CreateScale(.8f) * Matrix4x4.CreateRotationX(i * .3f) * Matrix4x4.CreateRotationY(i * 1.1f) *
                        Matrix4x4.CreateTranslation(MathF.Sin(i) * 5, 1 + i % 5 * .4f, MathF.Cos(i * 1.7f) * 5), new(1, 1, .9f, 1), AlphaCutoff: .5f));
                Submit(Card, Leaf);
            }
            if (settings.Parts.HasFlag(Parts.Skinned))
            {
                for (int i = 0; i < 3; i++)
                {
                    Add(new(Matrix4x4.CreateTranslation(i * 2 - 1, 0, 4.5f), new(.4f, .6f + i * .15f, .9f, 1), .5f));
                    Submit(Column, white, [Matrix4x4.Identity, Matrix4x4.CreateTranslation(0, -1, 0) *
                        Matrix4x4.CreateRotationZ(i * .5f - .4f) * Matrix4x4.CreateTranslation(0, 1, 0)]);
                }
            }
            if (settings.Parts.HasFlag(Parts.Materials))
            {
                var material = new UiMeshMaterial(wood, Bumps, Arm);
                ui.SubmitMaterialMesh(Cube, view, [new(Matrix4x4.CreateScale(.7f) * Matrix4x4.CreateRotationY(.5f) *
                    Matrix4x4.CreateTranslation(3.5f, 1.2f, 3.5f), Vector4.One, 1, 1)], material);
            }
            if (settings.Parts.HasFlag(Parts.Decals))
            {
                for (int i = 0; i < 12; i++)
                    Add(new(Matrix4x4.CreateRotationX(-MathF.PI / 2) * Matrix4x4.CreateTranslation(i % 4 * 1.2f - 2, .02f + i * .002f, i / 4 * 1.1f + 1),
                        new(.05f, .06f, .1f, .3f), Shader: UiMeshShader.Shadow));
                Submit(Card, white);
            }
            if (settings.Parts.HasFlag(Parts.Panel) && !settings.Post)
                ui.GetWindowDrawList().AddRectFilled(new(660, 520, 150, 50), new UiColor(40, 60, 90), ui.WhiteTextureId);
        }
        finally { ui.EndLayer(); }
        ui.GetWindowDrawList().AddRectFilled(new(15, 560, 90, 25), new UiColor(245, 240, 227), ui.WhiteTextureId);
    }

    private static bool Visible(in Matrix4x4 projection, Vector3 center, float radius)
    {
        ReadOnlySpan<Vector4> planes =
        [
            Clip(projection, 3) + Clip(projection, 0), Clip(projection, 3) - Clip(projection, 0),
            Clip(projection, 3) + Clip(projection, 1), Clip(projection, 3) - Clip(projection, 1),
            Clip(projection, 2), Clip(projection, 3) - Clip(projection, 2)
        ];
        foreach (var plane in planes)
            if (Vector4.Dot(plane, new(center, 1)) < -radius * plane.AsVector3().Length()) return false;
        return true;

        static Vector4 Clip(in Matrix4x4 m, int index) => new(m[0, index], m[1, index], m[2, index], m[3, index]);
    }

    private static Vector3 AsVector3(this Vector4 value) => new(value.X, value.Y, value.Z);

    private static UiMeshGeometry CreateCube()
    {
        var vertices = new List<UiMeshVertex>();
        var indices = new List<uint>();
        foreach (var normal in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
        {
            var side = MathF.Abs(normal.Y) > .5f ? Vector3.UnitX : Vector3.UnitY;
            var other = Vector3.Cross(normal, side);
            uint start = (uint)vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = i is 1 or 2 ? 1 : 0, v = i / 2;
                vertices.Add(new(normal + side * (u * 2 - 1) + other * (v * 2 - 1), normal, new(u, v), new((byte)(200 + i * 18), 240, 230)));
            }
            indices.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
        }
        return new(vertices.ToArray(), indices.ToArray());
    }

    internal static UiMeshGeometry CreateBall(int around, int rows)
    {
        var vertices = new List<UiMeshVertex>();
        var indices = new List<uint>();
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= around; x++)
        {
            var (sine, cosine) = MathF.SinCos(MathF.PI * y / rows);
            var (east, north) = MathF.SinCos(MathF.Tau * x / around);
            var normal = Vector3.Normalize(new(sine * north, cosine, sine * east));
            vertices.Add(new(normal, normal, new((float)x / around, (float)y / rows), new(255, 255, 255)));
            if (x == around || y == rows) continue;
            uint at = (uint)(y * (around + 1) + x), below = at + (uint)around + 1;
            indices.AddRange([at, at + 1, below, below, at + 1, below + 1]);
        }
        return new(vertices.ToArray(), indices.ToArray());
    }

    private static UiMeshGeometry CreateColumn(int around, int rows)
    {
        var vertices = new List<UiMeshVertex>();
        var indices = new List<uint>();
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= around; x++)
        {
            var (sine, cosine) = MathF.SinCos(MathF.Tau * x / around);
            float height = 2f * y / rows, upper = Math.Clamp((height - .7f) / .6f, 0, 1);
            vertices.Add(new(new(cosine * .3f, height, sine * .3f), new(cosine, 0, sine), new((float)x / around, height), new(255, 255, 255))
            {
                Joints = 0x0100, Weights = new(1 - upper, upper, 0, 0)
            });
            if (x == around || y == rows) continue;
            uint at = (uint)(y * (around + 1) + x), above = at + (uint)around + 1;
            indices.AddRange([at, above, at + 1, at + 1, above, above + 1]);
        }
        return new(vertices.ToArray(), indices.ToArray());
    }

    private static UiMeshGeometry CreateCard()
    {
        UiMeshVertex Corner(int x, int y) => new(new(x * .5f, y * .5f, 0), Vector3.UnitZ, new((x + 1) * .5f, (1 - y) * .5f), new(255, 255, 255));
        return new([Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1)], [0u, 1, 2, 2, 3, 0]);
    }
}
