using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using Duxel.Core;
using Duxel.Gallery;

internal static class GameCameraTests
{
    internal static void CheckGallery(string output)
    {
        Directory.CreateDirectory(output);
        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(1280, 1000), msaaSamples: 4);
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(UiCompiledDesign.Windows11);
        fixture.Context.SetAccessibilityTree(tree);
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows()) { SelectedPage = "Moonlake" };
        byte[] Frame() => fixture.Capture(ui =>
        {
            fixture.Renderer.SetClearColor(ui.GetStyle().WindowBg);
            gallery.Render(ui);
        });
        Frame();
        var first = Frame();
        var elements = tree.CaptureSnapshot().Elements;
        var preview = elements.Single(element => element.Node.Name == GalleryText.Get("Moonlake preview")).Node.Bounds;
        if (preview.Width < 120 || preview.Height < 110)
            throw new InvalidOperationException($"Gallery preview has no usable visible area: {preview}");
        fixture.WriteCapturePng(Path.Combine(output, "gallery.png"), first);
        void Invoke(string name)
        {
            var item = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == name && e.Node.Role == UiAccessibilityRole.Button);
            if (tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Gallery button could not be invoked: " + name);
            Frame();
            Frame();
        }
        Invoke(GalleryText.Get("Pause animation"));
        byte[] PreviewPixels()
        {
            var pixels = Frame();
            var width = (int)preview.Width;
            var height = (int)preview.Height;
            var region = new byte[width * height * 4];
            for (var y = 0; y < height; y++)
                Array.Copy(pixels, (((int)preview.Y + y) * fixture.LastCaptureSize.Width + (int)preview.X) * 4,
                    region, y * width * 4, width * 4);
            return region;
        }
        var paused = PreviewPixels();
        if (!paused.AsSpan().SequenceEqual(PreviewPixels()))
            throw new InvalidOperationException("Moonlake moved while paused.");
        Invoke(GalleryText.Get("Play animation"));
        for (var i = 0; i < 6; i++) Frame();
        if (paused.AsSpan().SequenceEqual(PreviewPixels()))
            throw new InvalidOperationException("Moonlake did not resume.");
        foreach (var file in new[] { "UiParallaxCamera", "UiDrawListBuilder.Sprites", "MoonlakePage", "MoonlakeScene" })
        {
            Invoke(file + ".cs");
            if (!gallery.MoonlakePage.Samples.Single().Source.Equals(GalleryPageSource.ReadRaw(file), StringComparison.Ordinal))
                throw new InvalidOperationException("Gallery source did not switch to " + file);
        }
        gallery.SelectedPage = "SVG";
        Frame();
        gallery.SelectedPage = "Moonlake";
        Frame();
        Console.WriteLine($"PASS Gallery preview {preview}, playback, four source files and page reentry.");
    }

    internal static void CheckComposition(string output)
    {
        Directory.CreateDirectory(output);
        var scene = new Duxel.Scenes.MoonlakeScene();
        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(800, 450), msaaSamples: 4);
        byte[]? first = null;
        for (var i = 0; i <= 48; i++)
        {
            var time = i == 48 ? 0 : i * .12f;
            var pixels = fixture.Capture(ui => scene.Draw(ui, new(0, 0, ui.GetMainViewport().Size.X, ui.GetMainViewport().Size.Y), time));
            first ??= pixels;
            if (i == 24 && first.AsSpan().SequenceEqual(pixels))
                throw new InvalidOperationException("The animated composition did not move.");
            if (i == 48 && !first.AsSpan().SequenceEqual(pixels))
                throw new InvalidOperationException("The camera did not return to identical pixels.");
            fixture.WriteCapturePng(Path.Combine(output, $"frame-{i:D2}.png"), pixels);
        }

        var second = new Duxel.Scenes.MoonlakeScene();
        var left = new UiRect(40, 30, 320, 210);
        var right = new UiRect(420, 90, 320, 210);
        var separate = fixture.Capture(ui => second.Draw(ui, right, 5));
        var together = fixture.Capture(ui =>
        {
            if (!scene.Draw(ui, left, 2) || !second.Draw(ui, right, 5))
                throw new InvalidOperationException("Both scene instances should be visible.");
            if (scene.Draw(ui, new(-600, 0, 200, 100), 2))
                throw new InvalidOperationException("A fully clipped scene requested another frame.");
        });
        for (var y = (int)right.Y; y < right.Y + right.Height; y++)
        {
            var offset = (y * fixture.LastCaptureSize.Width + (int)right.X) * 4;
            var length = (int)right.Width * 4;
            if (!separate.AsSpan(offset, length).SequenceEqual(together.AsSpan(offset, length)))
                throw new InvalidOperationException("One camera changed the other camera's pixels.");
        }

        // Exercise an existing prefix, a draw-list split, flipped UVs, mixed tint
        // and partially clipped sprites against the established single-image API.
        var sprites = new UiSprite[16003];
        for (var i = 0; i < sprites.Length; i++)
        {
            var x = (i * 17) % 809 - 7;
            var y = (i * 11) % 457 - 5;
            sprites[i] = new(new(x, y), new(x + (i % 3 == 0 ? -8 : 8), y + 5),
                new(1, 0), new(0, 1), new((byte)i, 120, 230, 95));
        }
        var patterned = new UiTextureId(2_300_800_001);
        fixture.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, patterned, UiTextureFormat.Rgba8Unorm, 2, 2,
            new byte[] { 255, 24, 32, 255, 40, 255, 48, 255, 32, 48, 255, 255, 255, 200, 80, 255 }));
        var reference = fixture.Capture(ui => Sprites(ui, false));
        var batched = fixture.Capture(ui => Sprites(ui, true));
        if (!reference.AsSpan().SequenceEqual(batched))
            throw new InvalidOperationException("Batched sprites differ across a draw-list boundary.");

        void Sprites(UiImmediateContext ui, bool batch)
        {
            var draw = ui.GetWindowDrawList();
            var texture = patterned;
            draw.AddTriangleFilled(new(1, 0), new(4, 3), new(1, 5), new UiColor(0xffffffff));
            draw.PushClipRect(new(12, 7, 734, 401));
            if (batch)
                draw.AddSprites(texture, sprites);
            else
                foreach (var s in sprites)
                    draw.AddImage(texture, s.Min, s.Max, s.UvMin, s.UvMax, s.Tint);
            draw.PopClipRect();
        }
    }

    internal static void Run(string output, string scene)
    {
        if (scene is not ("sprites" or "batched-sprites" or "orbit" or "visible" or "mixed" or "return" or "hidden"))
            throw new ArgumentException("Unknown game camera scene.", nameof(scene));
        Directory.CreateDirectory(output);
        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(1280, 720));
        var rows = new List<string> { "frame\tbuild_ms\trender_ms\tbytes\tcapacity\tculled\tdraws\tpixels" };
        var spriteBatch = new UiSprite[512];
        var ids = Enumerable.Range(0, 24).Select(i => $"plane-{i}").ToArray();
        for (var frame = 0; frame < 120; frame++)
        {
            var start = Stopwatch.GetTimestamp();
            using var data = fixture.Build(Draw);
            var built = Stopwatch.GetTimestamp();
            var capture = frame is 28 or 48 or 58 or 78 or 98 or 118;
            byte[]? pixels = null;
            if (capture) pixels = fixture.Render(data);
            else if (!fixture.RenderSubmit(data)) throw new InvalidOperationException("Frame was not presented.");
            var end = Stopwatch.GetTimestamp();
            var metrics = fixture.Renderer.LastFrameMetrics;
            var hash = pixels is null ? "-" : Convert.ToHexString(SHA256.HashData(pixels));
            rows.Add(string.Create(CultureInfo.InvariantCulture,
                $"{frame}\t{Stopwatch.GetElapsedTime(start, built).TotalMilliseconds:F5}\t{Stopwatch.GetElapsedTime(built, end).TotalMilliseconds:F5}\t{fixture.Renderer.ValidationUploads.DynamicBytes}\t{fixture.Renderer.ValidationDynamicBufferCapacity}\t{metrics.CulledLayerLists}\t{metrics.DrawCalls}\t{hash}"));

            void Draw(UiImmediateContext ui)
            {
                var logicalSize = ui.GetMainViewport().Size;
                var width = Math.Max(1, (int)logicalSize.X - 12);
                var height = Math.Max(1, (int)logicalSize.Y - 12);
                for (var layer = 0; layer < ids.Length; layer++)
                {
                    var sprites = scene is "sprites" or "batched-sprites";
                    var visible = scene switch
                    {
                        "hidden" => false,
                        "mixed" => layer % 8 == 0,
                        "return" => (frame / 12 + layer) % 4 == 0,
                        _ => true
                    };
                    var transform = Matrix4x4.CreateRotationZ(.006f * MathF.Sin(frame * .05f + layer))
                        * Matrix4x4.CreateTranslation(visible ? 0 : 4, 0, .9f - layer * .025f);
                    if (scene == "orbit")
                    {
                        var angle = .6f * MathF.Sin(frame * .035f + layer);
                        transform = Matrix4x4.CreateRotationY(angle)
                            * Matrix4x4.CreateTranslation((layer % 5 - 2) * .4f, 0, layer * .028f)
                            * Matrix4x4.CreateLookAt(new(0, 0, 2.8f), Vector3.Zero, Vector3.UnitY)
                            * Matrix4x4.CreatePerspectiveFieldOfView(1.1f, width / (float)height, .1f, 12);
                    }
                    if (!sprites)
                        ui.BeginLayer(ids[layer], new(false, 1, default) { Scene3D = new(transform) });
                    var draw = ui.GetWindowDrawList();
                    for (var n = 0; n < 512; n++)
                    {
                        var x = (n * 37 + frame + layer * 7) % width;
                        var y = (n * 53 + layer * 11) % height;
                        var color = new UiColor((byte)(50 + layer * 8), (byte)(65 + n % 175), (byte)(210 - layer * 5), 185);
                        if (scene == "batched-sprites")
                            spriteBatch[n] = new(new(x, y), new(x + 3, y + 4), default, new(1, 1), color);
                        else
                            draw.AddImage(ui.WhiteTextureId, new(x, y), new(x + 3, y + 4), default, new(1, 1), color);
                    }
                    if (scene == "batched-sprites") draw.AddSprites(ui.WhiteTextureId, spriteBatch);
                    if (!sprites)
                    {
                        draw.AddCircleFilled(new(30 + layer * 6, 88), 5, new UiColor(0xFFFFC080), ui.WhiteTextureId);
                        draw.AddRectFilled(new(95, 30 + layer * 5, 7, 5), new UiColor(0xFFA06020), ui.WhiteTextureId);
                        ui.EndLayer();
                    }
                }
            }
        }
        File.WriteAllLines(Path.Combine(output, scene + ".tsv"), rows);
    }
}
