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
            Water(fixture, samples, output, Width, Height);
            using var small = new PresentationReuseTests.Fixture(3, false,
                PresentationTestPlatform.CreatePixelSized(Width / 2, Height / 2), samples, metrics: true);
            Water(small, samples, output, Width / 2, Height / 2);
        }
    }

    // Exercise the compiled shader, including the alpha blend over a coloured bed. The
    // deliberately black vertices would suppress the tint if Water went through Lit.
    private static void Water(PresentationReuseTests.Fixture fixture, int samples, string output, int width, int height)
    {
        string prefix = width == Width ? "water-" : "water-small-";
        var bed = new UiColor(115, 78, 42);
        var eye = new Vector3(0, 3, 3);
        var camera = Matrix4x4.CreateLookAt(eye, default, Vector3.UnitY) *
            Matrix4x4.CreatePerspectiveFieldOfView(.65f, (float)width / height, .1f, 30);
        var view = new UiMeshView(camera, eye, .3f, new(0, 1, -1), .35f, new(1, .95f, .8f), 0, default, 0);
        UiMeshVertex Corner(float x, float z) => new(new(x, 0, z), Vector3.UnitY, new(x, z), new(0, 0, 0));
        var sheet = new UiMeshGeometry([Corner(-6, -6), Corner(-6, 6), Corner(6, 6), Corner(6, -6)], [0, 1, 2, 0, 2, 3]);
        var water = UiMeshInstance.Water(Matrix4x4.Identity, new(.05f, .32f, .5f, .55f), .72f, 0);
        var reference = new UiOffscreenSurface(width, height);
        byte[] Picture(string name, UiMeshView light, UiMeshInstance instance, UiLightGridView grid = default)
        {
            var pixels = fixture.Capture(ui =>
            {
                if (!ui.IsPresentationPass) return;
                var area = new UiRect(0, 0, width, height);
                ui.GetWindowDrawList().AddRectFilled(area, bed, ui.WhiteTextureId);
                var layer = new UiLayer3D(Matrix4x4.Identity) { Viewport = area, DepthScopeId = 1, LightGrid = grid };
                if (!ui.BeginLayer("water", new(false, 1, default) { Scene3D = layer }))
                    throw new InvalidOperationException("Expected a visible water layer.");
                try { ui.SubmitMesh(sheet, light, [instance], ui.WhiteTextureId, []); }
                finally { ui.EndLayer(); }
            });
            reference.Clear(bed);
            reference.LightGrid = grid;
            reference.DrawMesh(sheet, light, [instance]);
            if (samples == 1) BrowserMeshFixture.Write(output, prefix + name, width, height, bed, grid,
                reference.RgbaPixels.ToArray(), new UiMeshBatch(sheet, light, [instance]));
            int wrong = Differences(pixels, reference.RgbaPixels, 3);
            if (wrong > width * height / 200)
            {
                fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-{prefix}{name}-cpu.png"), reference.RgbaPixels.ToArray());
                fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-{prefix}{name}-gpu.png"), pixels);
                throw new InvalidOperationException($"{name}: {wrong} water pixels differ from the CPU reference.");
            }
            Console.WriteLine($"PASS {name}, {width}x{height}, {samples} samples: {wrong} water pixels outside tolerance");
            return pixels;
        }

        var light = Picture("sun", view, water);
        var dark = Picture("no-sun", view with { Intensity = 0 }, water);
        var turned = Picture("away", view with { ToLight = new(0, 1, 1) }, water);
        var moved = Picture("phase", view, water with { Metallic = .25f });
        if (Differences(light, dark, 12) < 100 || Differences(moved, light, 12) < 100 || Differences(turned, dark, 1) != 0)
            throw new InvalidOperationException("Water must glint towards the sun, move with phase and stay dark facing away.");
        fixture.WriteCapturePng(Path.Combine(output, $"{samples}x-{prefix.TrimEnd('-')}.png"), light);
        using var cells = new UiLightGrid(new(1, 32, 12, 32));
        cells.Follow(0, default, new UiCellBox3D[3]);
        var window = cells.Window(0);
        cells.Fill(0, window, new(default, 1, default, 1f / 16));
        var roof = Picture("roof", view, water, new(cells));
        cells.Fill(0, window, new(default, 1, default, .15f));
        var shade = Picture("opening", view, water, new(cells));
        cells.Fill(0, window, new(default, 1, default, 1));
        var open = Picture("open", view, water, new(cells));
        var ripple = Picture("breeze", view, water with { Roughness = .18f });
        if (Differences(roof, dark, 1) != 0 || Differences(open, light, 1) != 0 ||
            Differences(shade, roof, 5) < 100 || Differences(shade, open, 5) < 100 || Differences(ripple, open, 8) < 100)
            throw new InvalidOperationException("Water must respond to shelter, exposure and wave strength.");

        // A 30 m view still resolves waves across the lake. Their positions
        // change without turning the whole reflection on or off.
        UiMeshView At(float factor, float fov) => view with
        {
            Eye = eye * factor,
            ViewProjection = Matrix4x4.CreateLookAt(eye * factor, default, Vector3.UnitY) *
                Matrix4x4.CreatePerspectiveFieldOfView(fov, (float)width / height, .1f, 200)
        };
        var shore = At(7, .1f);
        var across = Picture("across", shore, water);
        var shifted = Picture("across-phase", shore, water with { Metallic = .5f });
        long balance = 0;
        for (int i = 0; i < across.Length; i += 4) balance += across[i] - shifted[i];
        if (Differences(across, shifted, 12) < width * height / 20 || Math.Abs(balance) > 5L * width * height)
            throw new InvalidOperationException("Resolved waves must move without flashing the whole lake.");

        // At 170 m even the swell is filtered. Keep the same angular coverage of the sheet.
        var far = At(40, .0175f);
        var distant = Picture("distant", far, water);
        var distantMoved = Picture("distant-phase", far, water with { Metallic = .5f });
        var horizon = Picture("horizon", view with { Eye = new(0, .2f, 8), Intensity = 0, FogColor = new(.35f, .5f, .75f) }, water);
        if (Differences(distant, distantMoved, 1) != 0 || Differences(horizon, dark, 15) < 100)
            throw new InvalidOperationException("Distant reflections must be stable and the horizon visible at a grazing angle.");

        if (width != Width)
        {
            // With no direct light, the visible sky still reveals the moving surface.
            // Its contribution is local and scales down with the available light at night.
            var overcast = view with { Intensity = 0, FogColor = new(.61f, .69f, .75f) };
            var moonless = overcast with { FogColor = new(.035f, .06f, .10f) };
            var nightTint = water with { Tint = new(.02f, .085f, .13f, water.Tint.W) };
            var cloud = Picture("overcast", overcast, water);
            var cloudLater = Picture("overcast-phase", overcast, water with { Metallic = .025f });
            var night = Picture("night", moonless, nightTint);
            var nightLater = Picture("night-phase", moonless, nightTint with { Metallic = .025f });
            var asleep = Picture("windless", overcast, water with { Roughness = 0 });
            var asleepLater = Picture("windless-phase", overcast, water with { Roughness = 0, Metallic = .5f });
            if (Differences(cloud, cloudLater, 4) < width * height / 10 ||
                Differences(night, nightLater, 0) < width * height / 10 ||
                Differences(night, nightLater, 12) != 0 || Differences(asleep, asleepLater, 0) != 0)
                throw new InvalidOperationException("Near water must move in shade without brightening the night or stirring a flat sheet.");
        }

        if (width != Width) Refraction();

        void Refraction()
        {
            // The source is the view below the sheet, never the render target being written.
            // Asymmetric colour ramps reveal a reversed Y axis or an incorrect camera.
            var id = new UiTextureId(178);
            const int size = 96, side = 64;
            var data = new byte[size * size * 4];
            for (int y = 0; y < size; ++y)
                for (int x = 0; x < size; ++x)
                {
                    int i = (y * size + x) * 4;
                    data[i] = (byte)(25 + 2 * x);
                    data[i + 1] = (byte)(30 + 2 * y);
                    data[i + 2] = (byte)(105 + 75 * Math.Sin(.4 * x) * Math.Cos(.6 * y));
                    data[i + 3] = 255;
                }
            var image = new UiImageData(size, size, data);
            fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, id, UiTextureFormat.Rgba8Unorm, size, size, data)
                { IsColorImage = true, PreserveColorChannels = true });

            var points = new UiMeshVertex[(side + 1) * (side + 1)];
            var indices = new List<uint>(side * side * 6);
            for (int y = 0; y <= side; y++)
                for (int x = 0; x <= side; x++)
                {
                    uint i = (uint)(y * (side + 1) + x);
                    points[i] = Corner((x - side / 2) * .18f, (y - side / 2) * .18f) with { UV = new(1.25f, 1) };
                    if (x < side && y < side) indices.AddRange([i, i + side + 1, i + side + 2, i, i + side + 2, i + 1]);
                }
            var grid = new UiMeshGeometry(points, indices.ToArray());
            var submerged = view with { Intensity = 0 };
            byte[] Render(string suffix, UiMeshInstance instance)
            {
                var pixels = fixture.Capture(ui =>
                {
                    if (!ui.IsPresentationPass) return;
                    var rect = new UiRect(0, 0, width, height);
                    ui.GetWindowDrawList().AddRectFilled(rect, bed, ui.WhiteTextureId);
                    var layer = new UiLayer3D(Matrix4x4.Identity) { Viewport = rect, DepthScopeId = 1 };
                    if (!ui.BeginLayer("refraction", new(false, 1, default) { Scene3D = layer }))
                        throw new InvalidOperationException("Missing refractive surface.");
                    try { ui.SubmitMesh(grid, submerged, [instance], id); }
                    finally { ui.EndLayer(); }
                });
                reference.Clear(bed);
                reference.LightGrid = default;
                reference.DrawMesh(grid, submerged, [instance], texture: image);
                int wrong = Differences(pixels, reference.RgbaPixels, 3);
                Console.WriteLine($"REFRACT {suffix} msaa={samples} vsSingleSample={wrong}");
                if (samples == 1 && wrong > width * height / 200)
                    throw new InvalidOperationException($"{suffix}: {wrong} refracted pixels outside tolerance.");
                if (samples == 4)
                {
                    string name = $"bed-{suffix}";
                    fixture.WriteCapturePng(Path.Combine(output, name + ".png"), pixels);
                    BrowserMeshFixture.Write(output, name, width, height, bed, default, pixels, null, id, image,
                        new UiMeshBatch(grid, submerged, [instance], id));
                }
                return pixels;
            }
            var material = UiMeshInstance.RefractiveWater(Matrix4x4.Identity, new(.05f, .32f, .5f, .25f), .7f, .125f);
            var flat = Render("still", material with { Roughness = 0 });
            var first = Render("waves", material);
            var second = Render("phase", material with { Metallic = .1375f });
            if (Differences(dark, flat, 15) < width * height / 2 ||
                Differences(flat, first, 4) < width * height / 10 || Differences(first, second, 4) < width * height / 10)
                throw new InvalidOperationException("Refraction must bend the bed as waves travel even without sunlight.");

            // A sloping local crest changes reflection and refraction at the same position.
            // Reuse exactly the same triangles for the level and sloping normal controls.
            var slope = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i].Position;
                float rise = .12f * MathF.Exp(-2 * (p.X * p.X + p.Z * p.Z));
                slope[i] = Vector3.Normalize(new(4 * p.X * rise, 1, 4 * p.Z * rise));
                points[i] = points[i] with { Position = p with { Y = rise }, UV = new(1.25f + rise, 1) };
            }
            grid = new(points, grid.Indices);
            var unbent = Render("raised", material with { Roughness = 0 });
            for (int i = 0; i < points.Length; i++) points[i] = points[i] with { Normal = slope[i] };
            grid = new(points, grid.Indices);
            var bent = Render("disturbed", material with { Roughness = 0 });
            if (Differences(unbent, bent, 4) < width * height / 30)
                throw new InvalidOperationException("The local slope must bend the bed even in calm water.");

            for (int i = 0; i < points.Length; i++)
                points[i] = points[i] with { UV = new(points[i].Position.X, points[i].Position.Z) };
            var original = sheet;
            sheet = new(points, grid.Indices);
            var disturbed = UiMeshInstance.DisturbedWater(Matrix4x4.Identity, water.Tint, 0, 0);
            var crest = Picture("crest", view, disturbed);
            var wind = Picture("crest-wind", view, disturbed with { Roughness = water.Roughness });
            var still = Picture("crest-flat", view, water with { Roughness = 0 });
            var sidelight = view with { ToLight = new(.85f, 1, .6f), Intensity = .7f };
            var across = Picture("crest-side", sidelight, disturbed);
            var opposite = Picture("crest-opposite", sidelight with { ToLight = new(-.85f, 1, .6f) }, disturbed);
            var unlit = Picture("crest-unlit", sidelight with { Intensity = 0 }, disturbed);
            int bright = 0, shaded = 0;
            for (int i = 1; i < across.Length; i += 4)
            {
                if (across[i] > still[i] + 5) bright++;
                if (across[i] < still[i] - 5) shaded++;
            }
            if (bright < 100 || shaded < 100 || Differences(across, opposite, 5) < 100 ||
                Differences(unlit, still, 0) != 0)
                throw new InvalidOperationException($"Local light must turn with the sun and vanish in darkness ({bright}, {shaded}).");
            sheet = original;
            if (Differences(crest, still, 5) < 100 || Differences(crest, wind, 5) < 100 ||
                Differences(still, dark, 1) != 0)
                throw new InvalidOperationException("A local slope must catch sunlight with or without wind.");
        }

        static int Differences(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, int threshold)
        {
            int count = 0;
            for (int i = 0; i < a.Length; i += 4)
                if (Math.Abs(a[i] - b[i]) > threshold || Math.Abs(a[i + 1] - b[i + 1]) > threshold ||
                    Math.Abs(a[i + 2] - b[i + 2]) > threshold) count++;
            return count;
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
