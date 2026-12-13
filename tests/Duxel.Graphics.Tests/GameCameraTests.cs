using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using Duxel.Core;
using Duxel.Gallery;
using Duxel.Scenes;

internal static class GameCameraTests
{
    internal static void CheckGalleryMaximize(string output)
    {
        Directory.CreateDirectory(output);
        var platform = PresentationTestPlatform.Create(1280, 900);
        using var fixture = new PresentationReuseTests.Fixture(3, true, platform, msaaSamples: 4);
        fixture.Renderer.ValidationEnableAdaptiveStaticTriangles();
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows()) { SelectedPage = "Moonlake" };
        fixture.Context.SetDesign(UiCompiledDesign.Windows11);
        void Draw(UiImmediateContext ui) => gallery.Render(ui);
        void Present(int count)
        {
            var deadline = Stopwatch.StartNew();
            for (var i = 0; i < count;)
            {
                if (fixture.Submit(Draw)) i++;
                if (deadline.Elapsed > TimeSpan.FromSeconds(45))
                    throw new TimeoutException("Moonlake stopped presenting during a window transition.");
            }
        }
        Present(8);
        var initial = platform.FramebufferSize;
        for (int cycle = 0; cycle < 3; cycle++)
        {
            foreach (bool maximized in new[] { true, false })
            {
                platform.ToggleMaximizeWindow();
                // Cross the thirty-frame mutation window so resident primitives can switch storage.
                Present(38);
                var size = platform.FramebufferSize;
                if (platform.IsMaximized != maximized || (maximized ? size == initial : size != initial))
                    throw new InvalidOperationException($"Window transition failed: maximized={maximized}, {initial} -> {size}.");
                Console.WriteLine($"PASS Moonlake cycle {cycle + 1}, maximized={maximized}, framebuffer={size}.");
            }
        }
    }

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
        bool SourceMatches(string file) => gallery.MoonlakePage.Samples.Single().Source
            .Equals(GallerySample.LocalizeSource(GalleryPageSource.ReadRaw(file)), StringComparison.Ordinal);
        foreach (var file in new[] { "UiParallaxCamera", "UiDrawListBuilder.Sprites", "MoonlakePage", "MoonlakeLandscape", "MoonlakeCourse", "MoonlakeBoat", "MoonlakeScene", "RegattaRace", "FixedStepClock", "GameInput", "InputTape" })
        {
            Invoke(file + ".cs");
            if (!SourceMatches(file))
                throw new InvalidOperationException("Gallery source did not switch to " + file);
        }
        foreach (var race in new[] { "2D regatta", "3D regatta" })
        {
            Invoke(GalleryText.Get(race));
            if (!SourceMatches(nameof(MoonlakeRegatta)))
                throw new InvalidOperationException("Race source was not selected.");
            fixture.WriteCapturePng(Path.Combine(output, race[..2] + ".png"), Frame());
        }
        Invoke(GalleryText.Get("Lake panorama"));
        gallery.SelectedPage = "SVG";
        Frame();
        gallery.SelectedPage = "Moonlake";
        Frame();
        Console.WriteLine($"PASS Gallery preview {preview}, playback, all scene sources and page reentry.");
    }

    internal static void CheckScrolledGalleryDamage(string output)
    {
        Directory.CreateDirectory(output);
        using var fixture = new PresentationReuseTests.Fixture(3, true, PresentationTestPlatform.CreatePixelSized(1440, 900), msaaSamples: 4);
        using var tree = new UiAccessibilityTree();
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows()) { SelectedPage = "Moonlake" };
        gallery.FreezeDiagnosticsForMeasurement();
        fixture.Context.SetDesign(UiCompiledDesign.Windows11);
        fixture.Context.SetAccessibilityTree(tree);
        void Draw(UiImmediateContext ui)
        {
            fixture.Renderer.SetClearColor(ui.GetStyle().WindowBg);
            gallery.Render(ui);
            ui.SetRepaintHighlights(true);
        }
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        for (var i = 0; i < 8; i++) fixture.Capture(Draw, input);
        UiRect Preview() => tree.CaptureSnapshot().Elements
            .Single(element => element.Node.Name == GalleryText.Get("Moonlake preview")).Node.Bounds;
        UiAccessibilityNode Page() => tree.CaptureSnapshot().Elements
            .Single(element => element.Node.Name == GalleryText.Get("Gallery page") && element.Node.Scroll.HasValue).Node;
        var pane = Page();
        var activeRepairs = new List<(string Input, float Before, float After, UiRect Area)>();
        void Scroll(string kind, UiInputState step, string? screenshot = null)
        {
            var before = Page().Scroll!.Value.Offset.Y;
            var pixels = fixture.Capture(Draw, step);
            var after = Page().Scroll!.Value.Offset.Y;
            if (before != after)
                activeRepairs.Add((kind, before, after, fixture.Renderer.LastFrameMetrics.RepaintBounds));
            if (screenshot is not null)
                fixture.WriteCapturePng(Path.Combine(output, screenshot), pixels);
        }
        var initial = Preview();
        input = input with { MousePosition = new(initial.X + initial.Width / 2, initial.Y + initial.Height / 2) };
        for (var attempt = 0; attempt < 8; attempt++)
        {
            Scroll("wheel", input with { MouseWheel = -1 });
            Scroll("wheel", input);
            if (Preview().Height <= 130) break;
        }
        var visible = Preview();
        if (visible.Height <= 0 || visible.Height >= initial.Height || visible.Height > 130)
            throw new InvalidOperationException($"Moonlake preview was not partially clipped: {initial} -> {visible}.");
        var repairs = new List<UiRect>();
        byte[] pixels = [];
        for (var i = 0; i < 12; i++)
        {
            pixels = fixture.Capture(Draw, input);
            if (i >= 4) repairs.Add(fixture.Renderer.LastFrameMetrics.RepaintBounds);
        }
        fixture.WriteCapturePng(Path.Combine(output, "gallery-scrolled.png"), pixels);
        File.WriteAllLines(Path.Combine(output, "gallery-scrolled-repaint.txt"),
            new[] { $"initial={initial} visible={visible}" }.Concat(repairs.Select((repair, i) => $"{i}: {repair}")));

        var scroll = Page().Scroll!.Value;
        var track = scroll.Viewport.Y + 4;
        var handle = MathF.Max(16, track * track / scroll.Content.Y);
        var thumb = new UiVector2(pane.Bounds.X + pane.Bounds.Width - 5,
            pane.Bounds.Y + (float)(scroll.Offset.Y / scroll.VerticalMaximum) * (track - handle) + handle / 2);
        var held = input with { MousePosition = thumb, LeftMouseDown = true };
        fixture.Capture(Draw, held with { LeftMousePressed = true });
        foreach (var distance in new[] { -4, -10, -16, 0, 16, 50, 0 })
            Scroll("thumb", held with { MousePosition = thumb with { Y = thumb.Y + distance } },
                distance == -10 ? "gallery-thumb-active.png" : null);
        Scroll("thumb", input with { MousePosition = thumb, LeftMouseReleased = true });
        File.WriteAllLines(Path.Combine(output, "gallery-active-scroll-repaint.txt"),
            new[] { $"page={pane.Bounds}" }.Concat(activeRepairs.Select(repair =>
                FormattableString.Invariant($"{repair.Input}: offset {repair.Before} -> {repair.After}, {repair.Area}"))));

        if (!activeRepairs.Any(repair => repair.Input == "wheel") ||
            activeRepairs.Count(repair => repair.Input == "thumb") < 4 ||
            activeRepairs.Any(repair => repair.Area.Width <= 0 || repair.Area.Height <= 0 ||
                repair.Area.X < pane.Bounds.X - 2 || repair.Area.Y < pane.Bounds.Y - 2 ||
                repair.Area.X + repair.Area.Width > pane.Bounds.X + pane.Bounds.Width + 2 ||
                repair.Area.Y + repair.Area.Height > pane.Bounds.Y + pane.Bounds.Height + 2))
            throw new InvalidOperationException("The right page did not keep wheel and scrollbar repairs local.");
        if (repairs.Any(area => area.Width * area.Height >= .15f * 1440 * 900) ||
            !repairs.Skip(4).All(area => area == visible))
            throw new InvalidOperationException($"Moonlake did not keep steady repair local: {string.Join(", ", repairs)}.");
        Console.WriteLine($"PASS Moonlake right page bounds contain all {activeRepairs.Count} wheel and thumb repairs. Idle preview: {visible}.");
    }

    internal static void Regatta(string output, RegattaView view)
    {
        Directory.CreateDirectory(output);
        var game = new MoonlakeRegatta();
        float[] course = [0, -.52f, .46f, .18f, -.62f, .54f, -.34f, 0];
        var split = new MoonlakeRegatta();
        foreach (float target in course)
        {
            game.Advance(5f / 2.8f, target);
            for (int i = 0; i < 80; i++) split.Advance(5f / 2.8f / 80, target);
            if (MathF.Abs(game.Position - split.Position) > .0001f)
                throw new InvalidOperationException("Steering depends on host frame rate.");
        }
        if (!game.Finished || game.Score != 8) throw new InvalidOperationException("Perfect route scoring failed.");
        game.Restart();
        game.Advance(100, 1);
        if (!game.Finished || game.Score != 0) throw new InvalidOperationException("Missed gates scored.");
        game.Restart();

        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(1280, 720), msaaSamples: 4);
        var bounds = new UiRect(0, 0, 1280, 720);
        Action<UiImmediateContext> play = ui => game.Play(ui, bounds, 1f / 60, view);
        var input = new UiInputState(default, false, false, false, false, false, false, 0, 0, [], [], default, default);
        var rows = new List<string>(920) { "frame,cpu_ms,build_ms,gpu_ms,allocation,upload,capacity,depth" };
        var ticks = Stopwatch.StartNew();
        var passed = false;
        for (int frame = 0; frame < 910; frame++)
        {
            var start = Stopwatch.GetTimestamp();
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            float target = course[Math.Min(game.GatesPassed, course.Length - 1)];
            input = input with { MousePosition = new(640 * (1 + target), 400) };
            double buildMs;
            using (var data = fixture.Build(play, input))
            {
                buildMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (!fixture.RenderSubmit(data)) throw new InvalidOperationException("Game frame not submitted.");
            }
            var cpu = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
            var metrics = fixture.Renderer.LastFrameMetrics;
            if (frame >= 40 && !game.Finished)
                rows.Add(FormattableString.Invariant($"{frame},{cpu:F6},{buildMs:F6},{metrics.GpuRenderMicroseconds / 1000:F6},{bytes},{fixture.Renderer.ValidationUploads.DynamicBytes},{fixture.Renderer.ValidationDynamicBufferCapacity},{metrics.DepthAllocatedBytes}"));
            if (frame is 72 or 280 or 520)
            {
                var pixels = fixture.Capture(ui => game.Play(ui, bounds, 0, view), input);
                fixture.WriteCapturePng(Path.Combine(output, $"{view}-{frame}.png"), pixels);
                if (frame == 72)
                {
                    var paused = fixture.Capture(ui => game.Play(ui, bounds, 0, view), input);
                    if (!pixels.AsSpan().SequenceEqual(paused))
                        throw new InvalidOperationException($"{view} moved without simulation time.");
                    // The warm sail panels survive compositing between the two differently projected cameras.
                    var coral = 0;
                    for (var y = 335; y < 580; y++)
                        for (var x = 520; x < 750; x++)
                        {
                            var p = (y * 1280 + x) * 4;
                            if (pixels[p] > 202 && pixels[p + 1] < 152 && pixels[p + 2] < 121) coral++;
                        }
                    if (coral < 100) throw new InvalidOperationException($"{view} has lost its sail geometry ({coral} pixels).");
                }
            }
            if (game.Finished) { passed = true; break; }
        }
        if (!passed || game.Score != 8) throw new InvalidOperationException($"Pointer gameplay scored {game.Score}/8.");
        File.WriteAllLines(Path.Combine(output, view + ".csv"), rows);
        Console.WriteLine($"PASS {view}: pointer replay scored 8/8, misses 0/8, {rows.Count - 1} timed frames, {ticks.Elapsed.TotalSeconds:F2}s including capture.");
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
