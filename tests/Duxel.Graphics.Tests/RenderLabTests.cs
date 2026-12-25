using System.Numerics;
using Duxel.Core;
using Duxel.Gallery;
using Duxel.Samples;
using Duxel.Scenes;

internal static class RenderLabTests
{
    internal static void Run(string output)
    {
        Directory.CreateDirectory(output);
        VerifyResolution();
        var camera = new UiCamera2D(new(10, 20, 200, 100), new(-20, 30), 2);
        var point = new UiVector2(-37, 42);
        Check(camera.ScreenToWorld(camera.WorldToScreen(point)) == point, "world/screen round trip");
        Check(camera.GetVisibleWorld(new(110, 20, 200, 100)) == new UiRect(-20, 5, 50, 50), "clipped camera bounds");
        Check(camera.GetVisibleWorld(new(-300, -300, 20, 20)).Width == 0, "disjoint camera clip");
        Check(camera.TryCreateLayer(new(35, 60, 120, 60), out var worldLayer) &&
            worldLayer.Viewport == new UiRect(35, 60, 120, 60) && !worldLayer.WriteDepth &&
            worldLayer.TryMapScreenPoint(camera.WorldToScreen(point), camera.Viewport, out var worldPoint) &&
            MathF.Abs(point.X - worldPoint.X) < .001f && MathF.Abs(point.Y - worldPoint.Y) < .001f,
            "retained world geometry and immediate sprites share the same clipped camera");
        Check(!camera.TryCreateLayer(new(-300, -300, 20, 20), out _), "disjoint camera skips layer");
        var anchor = new UiVector2(32, 68);
        Check(camera.WithZoomAt(anchor, .5f).ScreenToWorld(anchor) == camera.ScreenToWorld(anchor), "zoom keeps pointer world position");
        Check(camera.PanByScreenDelta(new(18, -12)).Center == new UiVector2(-29, 36), "drag maps both screen axes to world units");
        try { _ = new UiCamera2D(default, default, float.NaN); throw new InvalidOperationException("NaN zoom accepted"); }
        catch (ArgumentOutOfRangeException) { }

        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(1280, 900), msaaSamples: 4, metrics: true);
        using var tree = new UiAccessibilityTree();
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
        var fonts = GalleryText.ConfigureFonts(new());
        fixture.Context.SetTypographyFonts(fonts.Typography);
        fixture.Context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
        fixture.Context.SetDesign(UiCompiledDesign.Windows11Dark);
        fixture.Context.SetAccessibilityTree(tree);
        var clipboard = new SourceClipboard();
        fixture.Context.SetClipboard(clipboard);
        void Draw(UiImmediateContext ui)
        {
            var size = fixture.Context.GetIO().DisplaySize;
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, size.X, size.Y), ui.GetStyle().WindowBg);
            gallery.Render(ui);
        }
        byte[] Frame(UiInputState? input = null)
        {
            fixture.Context.State.RendererFrameMetrics = fixture.Renderer.LastFrameMetrics;
            return fixture.Capture(Draw, input);
        }
        RenderLabPage Open(string id)
        {
            gallery.SelectedPage = id;
            Frame(); Frame();
            var page = gallery.RenderLabForPage(id);
            Check(page.Samples.Single().Source == GallerySample.LocalizeSource(GalleryPageSource.ReadRaw(page.GetType().Name)), "compiled source on " + id);
            var headings = tree.CaptureSnapshot().Elements.Select(element => element.Node.Name).ToHashSet(StringComparer.Ordinal);
            Check(headings.Contains(GalleryText.Get("How to compare")) && headings.Contains(GalleryText.Get("What Duxel provides")),
                "comparison instructions and Duxel advantage on " + id);
            Act("Copy scene code");
            Check(clipboard.Text == GalleryPageSource.ReadRaw(page.SceneSource) &&
                clipboard.Text.Contains(page is MaterialLabPage or PortableTexturePage or FontAtlasPage or LightGridPage ? "namespace Duxel.Samples;" : "namespace Duxel.Scenes;") && !clipboard.Text.Contains("GalleryText."),
                "copied scene is the compiled, Gallery-independent C# for " + id);
            return page;
        }
        void Act(string key, UiAccessibilityAction action = UiAccessibilityAction.Invoke)
        {
            var item = tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == GalleryText.Get(key)
                && element.Node.Role is UiAccessibilityRole.Button or UiAccessibilityRole.Switch);
            Check(tree.RequestAction(item.Node.Id, item.RuntimeId, action, wait: false) == UiAccessibilityResult.Success, key);
            Frame(); Frame();
        }
        UiRect Canvas(string page) => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == GalleryText.Format("{0} preview", GalleryText.Get(page))
            && e.Node.Role == UiAccessibilityRole.Pane).Node.Bounds;
        byte[] Region(byte[] pixels, UiRect area)
        {
            int width = (int)area.Width, height = (int)area.Height;
            var result = new byte[width * height * 4];
            for (int i = 0; i < height; i++)
                Array.Copy(pixels, (((int)area.Y + i) * fixture.LastCaptureSize.Width + (int)area.X) * 4, result, i * width * 4, width * 4);
            return result;
        }

        UiInputState Pointer(UiRect view, float x = .5f, float y = .5f) => new(
            new(view.X + x * view.Width, view.Y + y * view.Height), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void ClickScene(UiInputState point)
        {
            Frame(point with { LeftMouseDown = true, LeftMousePressed = true });
            Frame(point with { LeftMouseReleased = true });
        }

        var material = (MaterialLabPage)Open(MaterialLabPage.PageTitle);
        var surface = Canvas(material.Title);
        var center = new UiRect(surface.X + surface.Width * .23f - 42, surface.Y + surface.Height / 2 - 42, 84, 84);
        var neural = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "celadon.png"), neural);
        Check(material.Inline && material.TextureBytes == 160 * 1024, "inline TSNC uploads four latent surfaces");
        var target = Region(neural, center);
        Act("RGBA8");
        Check(!material.Inline && material.TextureBytes == 1536 * 1024, "decoded RGBA includes all three maps");
        var litFrame = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "celadon-rgba.png"), litFrame);
        var rgba = Region(litFrame, center);
        Check(rgba.Distinct().Count() > 50, "visible texture detail at the center of the rendered sphere");
        int deviceKib = fixture.Renderer.TextureFeatures.AstcLdr ? 384 : 512;
        foreach (var (label, kib) in new[] { ("BC1", 256), ("BC7", 320), ("Device format", deviceKib), ("TSNC", 160) })
        {
            Act(label);
            var shaded = Frame();
            if (label == "Device format") fixture.WriteCapturePng(Path.Combine(output, "celadon-device.png"), shaded);
            var result = Region(shaded, center);
            var difference = rgba.Zip(result, (a, b) => Math.Abs(a - b)).Average();
            Check(material.TextureBytes == kib * 1024 && difference < 12,
                $"same celadon scene in {label} with mean channel error {difference:F2}");
            if (label == "TSNC") Check(target.SequenceEqual(result), "re-uploaded neural material is identical");
        }
        Act("Color only", UiAccessibilityAction.Toggle);
        Check(!target.SequenceEqual(Region(Frame(), center)), "unlit glaze hides the light");
        Act("Show normals", UiAccessibilityAction.Toggle);
        var normals = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "celadon-normals.png"), normals);
        Check(!target.SequenceEqual(Region(normals, center)), "normal map view changes the sphere");
        Act("RGBA8");
        var mapped = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "celadon-normals-rgba.png"), mapped);
        var beforeTurn = Region(mapped, center);
        Act("Device format");
        var deviceNormals = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "celadon-normals-device.png"), deviceNormals);
        Check(material.TextureBytes == deviceKib * 1024 &&
            beforeTurn.Zip(Region(deviceNormals, center), (a, b) => Math.Abs(a - b)).Average() < 2,
            "paired channel normals agree with the decoded texture");
        Act("RGBA8");
        Frame(Pointer(surface, .23f) with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(Pointer(surface, .28f) with { LeftMouseDown = true });
        Frame(Pointer(surface, .28f) with { LeftMouseReleased = true });
        Check(MathF.Abs(material.Yaw) > .1f, "rotating the sphere changes its pose");
        var afterTurn = Region(Frame(), center);
        Check(beforeTurn.Zip(afterTurn, (a, b) => Math.Abs(a - b)).Average() > 1,
            "the pattern in the normal map turns with the material on a symmetric sphere");
        Act("TSNC");
        Act("Reset view");
        Check(material.Yaw == 0 && target.SequenceEqual(Region(Frame(), center)), "restore the same pose and shader");
        Act("Measure GPU");
        for (int i = 0; i < 99 && material.Measuring; i++) Frame();
        Check(!material.Measuring && (material.Observation.Contains("µs") ||
            material.Observation.Contains(GalleryText.Get("GPU timing unavailable"))), "bounded GPU measurement");
        Console.WriteLine(material.Observation);

        var portable = (PortableTexturePage)Open(PortableTexturePage.PageTitle);
        Check(!material.Uploaded, "leaving the material page releases its textures");
        var image = portable.Image;
        Check(image.Format == UiTextureFormat.Bc7Unorm && image.Mip == 1 && image.Bytes == 6144,
            "the 96 × 64 preview uses one BC7 mip");
        var lakeView = Canvas(portable.Title);
        var imageId = image.Id;
        var half = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "lake-half.png"), half);
        float slot = (lakeView.Width - Math.Min(360, lakeView.Width * .42f)) / 2;
        var crop = new UiRect(MathF.Round(lakeView.X + slot * 1.5f) - 96, lakeView.Y + lakeView.Height * .5f - 76, 192, 128);
        var hover = Frame(Pointer(lakeView, (slot * .5f - 26) / lakeView.Width));
        Check(image.Id == imageId && !Region(half, crop).SequenceEqual(Region(hover, crop)),
            "magnifying another part of the picture reuses the same texture");
        Act("Quarter size");
        Check(image.Width == 48 && image.Height == 32 && image.Mip == 2 && image.Bytes == 1536, "quarter-size BC7");
        Act("Match display size", UiAccessibilityAction.Toggle);
        Check(image.Width == 192 && image.Mip == 0 && image.Bytes == 24576, "force base level");
        Act("Full size");
        var compressed = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "lake-bc7.png"), compressed);
        Act("GPU compression", UiAccessibilityAction.Toggle);
        Check(image.Format == UiTextureFormat.Rgba8Unorm && image.Bytes == 98304, "original lake");
        var uncompressed = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "lake-rgba.png"), uncompressed);
        var tile = crop with { X = MathF.Round(lakeView.X + slot * .5f) - 96 };
        var lakeReference = Region(uncompressed, tile);
        double error = lakeReference.Zip(Region(compressed, tile), (a, b) => Math.Abs(a - b)).Average();
        Check(lakeReference.Distinct().Count() > 160 && error is > 0 and < 8, $"full-size lake detail, mean error {error:F3}");
        Act("GPU compression", UiAccessibilityAction.Toggle);
        Check(Region(compressed, tile).SequenceEqual(Region(Frame(), tile)), "restore full-size compressed image");
        var atlas = (FontAtlasPage)Open(FontAtlasPage.PageTitle);
        Check(image.Id == default, "retire the portable texture when navigating away");
        var cells = Canvas(atlas.Title);
        var initial = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "glyph.png"), initial);
        int firstCode = atlas.Selected;
        Check(firstCode >= 0 && atlas.CachedBytes > 0 && atlas.CachedBytes < atlas.PixelBytes,
            "direct-text fixture exposes an embedded bitmap atlas and a lossless byte count");
        Act("Next glyph");
        Check(firstCode != atlas.Selected && !Region(initial, cells).SequenceEqual(Region(Frame(), cells)), "change glyph");
        Act("Previous glyph");
        Check(firstCode == atlas.Selected, "return to previous glyph");
        Act("Pixel grid", UiAccessibilityAction.Toggle);
        Check(!Region(initial, cells).SequenceEqual(Region(Frame(), cells)), "filtered texture replaces coverage grid");
        ClickScene(Pointer(cells, .5f + 19 / cells.Width, 1 - 20 / cells.Height));
        Check(firstCode != atlas.Selected, "click a glyph in the preview strip");

        var wind = (WindpostPage)Open(WindpostPage.PageTitle);
        Act("Turn windmill", UiAccessibilityAction.Toggle);
        // Let the windmill switch finish moving. The paused sky and the controls must both stay still
        // across the subsequent resolution changes. Advance the fixture clock, never the real clock.
        for (int i = 0; i < 24; i++) fixture.Submit(Draw);
        var sky = Canvas(wind.Title);
        var archipelago = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "windpost.png"), archipelago);
        var full = fixture.Renderer.LastFrameMetrics;
        var landscape = Region(archipelago, sky);
        // The toolbar above the title contains a live frame rate. Compare the static instructions and switches.
        var top = tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == GalleryText.Get("How to compare")).Node.Bounds.Y;
        var heading = new UiRect(sky.X, top, sky.Width, sky.Y - top - 54);
        Check(heading.Height > 40, "instructions and switches are visible above the mesh");
        Check(full.MeshColorPixels > 0 && full.MeshEffectTargetBytes > 0 && full.MeshPostPasses == 1,
            "native offscreen mesh targets are measured");
        foreach (int percent in new[] { 75, 50, 100 })
        {
            Act($"3D {percent}%");
            var screen = Frame();
            fixture.WriteCapturePng(Path.Combine(output, $"windpost-{percent}.png"), screen);
            var current = fixture.Renderer.LastFrameMetrics;
            var scene = Region(screen, sky);
            var scale = percent / 100f;
            Check(wind.Lighting.PostEffects.RenderScale == scale &&
                Math.Abs((double)current.MeshColorPixels / full.MeshColorPixels - scale * scale) < .01 &&
                (percent == 100 || current.MeshEffectTargetBytes < full.MeshEffectTargetBytes) &&
                current.MeshInstances == full.MeshInstances && current.ShadowDrawCalls == full.ShadowDrawCalls &&
                current.MeshDrawCalls == full.MeshDrawCalls && current.MeshTriangles == full.MeshTriangles,
                $"3D {percent}% changes the color and depth buffers only");
            Check(sky == Canvas(wind.Title) && Region(screen, heading).SequenceEqual(Region(archipelago, heading)),
                $"3D {percent}% preserves the viewport and full-resolution header");
            long absoluteDifference = 0;
            for (int i = 0; i < scene.Length; i++)
                if ((i & 3) != 3) absoluteDifference += Math.Abs(landscape[i] - scene[i]);
            var mean = absoluteDifference * 4d / (scene.Length * 3);
            Check(percent == 100 ? absoluteDifference == 0 : mean is > .01 and < 8,
                $"3D {percent}% preserves the paused view (RGB MAE {mean:F3})");
            Console.WriteLine(FormattableString.Invariant(
                $"Windpost {percent}%: {current.MeshColorPixels} color pixels, {current.MeshEffectTargetBytes} B targets, RGB MAE {mean:F4}"));
        }
        Act("3D 50%");
        Act("Show normals", UiAccessibilityAction.Toggle);
        Check(!wind.Lighting.PostEffects.Enabled && wind.Observation.StartsWith("3D 100%", StringComparison.Ordinal),
            "the diagnostic normal view reports native resolution");
        Act("Show normals", UiAccessibilityAction.Toggle);
        Check(wind.Lighting.PostEffects.RenderScale == .5f, "return to the chosen scale after inspecting normals");
        Act("Adaptive 3D", UiAccessibilityAction.Toggle);
        Check(landscape.SequenceEqual(Region(Frame(), sky)), "automatic resolution stays at full size while paused");
        Act("Adaptive 3D", UiAccessibilityAction.Toggle);
        Act("Limit to 30 FPS", UiAccessibilityAction.Toggle);
        Check(wind.TargetFrameRate == 30, "the 30 FPS switch limits the window");
        Act("Limit to 30 FPS", UiAccessibilityAction.Toggle);
        Check(wind.TargetFrameRate == 0 && !wind.Observation.Contains("GPU", StringComparison.Ordinal), "a paused scene shows no GPU time");
        int many = wind.InstanceCount;
        Check(many > 100 && wind.Batches is > 0 and < 20, "instanced islands share a small number of mesh draws");
        Act("More islands", UiAccessibilityAction.Toggle);
        Check(wind.InstanceCount < many && !Region(archipelago, sky).SequenceEqual(Region(Frame(), sky)),
            "island switch reduces the rendered scene");
        var lit = Region(Frame(), sky);
        Check(wind.Lighting.ShadowMap.Enabled && wind.Lighting.PointLight.Intensity > 0 && wind.Lighting.PostEffects.Enabled,
            "Windpost uses the same shadow, point light and composite settings as Studio");
        Act("Cast shadows", UiAccessibilityAction.Toggle);
        var shadowless = Region(Frame(), sky);
        Check(!wind.Lighting.ShadowMap.Enabled && !lit.SequenceEqual(shadowless), "directional shadows affect the island");
        Act("Point light", UiAccessibilityAction.Toggle);
        var daylight = Region(Frame(), sky);
        Check(wind.Lighting.PointLight.Intensity == 0 && !shadowless.SequenceEqual(daylight), "point light reaches the island");
        Act("Post-processing", UiAccessibilityAction.Toggle);
        var plain = Region(Frame(), sky);
        Check(!wind.Lighting.PostEffects.Enabled && !daylight.SequenceEqual(plain), "post-processing changes the 3D viewport");
        Act("Show normals", UiAccessibilityAction.Toggle);
        Check(wind.ShowNormals && !plain.SequenceEqual(Region(Frame(), sky)), "mesh normal visualization changes the preview");
        var yaw = wind.Yaw;
        Frame(Pointer(sky) with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(Pointer(sky, .65f) with { LeftMouseDown = true });
        Frame(Pointer(sky, .65f) with { LeftMouseReleased = true });
        Check(Math.Abs(wind.Yaw - yaw) > .1f, "dragging orbits the 3D camera");
        Act("Reset camera");
        Check(wind.Yaw == yaw, "reset the island view");
        Act("MeshBatch.cs");
        Check(wind.Samples[0].Source == GallerySample.LocalizeSource(GalleryPageSource.ReadRaw("MeshBatch")),
            "Gallery reads the 3D API example from the Duxel.Game package");

        var yard = (LightGridPage)Open(LightGridPage.PageTitle);
        var garden = Canvas(yard.Title);
        for (int i = 0; i < 24; i++) fixture.Submit(Draw);
        var evening = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "light-grid.png"), evening);
        long whole = yard.SentBytes;
        Check(yard.Lanterns == 4 && whole > 500_000 && fixture.Renderer.LastFrameMetrics.MeshLightUploadBytes == 0,
            $"the first frame sends the whole grid ({whole} bytes) and a scene at rest sends nothing");
        Act("Add lantern");
        Check(yard.Lanterns == 5 && yard.SentBytes is > 10_000 and < 400_000, $"a new lantern sends the cells around it ({yard.SentBytes} bytes)");
        Check(!Region(evening, garden).SequenceEqual(Region(Frame(), garden)), "the new lantern lights the yard");
        long lantern = yard.SentBytes;
        float hour = yard.Hour;
        Act("Let time pass", UiAccessibilityAction.Toggle);
        for (int i = 0; i < 60; i++)
        {
            Frame();
            Check(fixture.Renderer.LastFrameMetrics.MeshLightUploadBytes == 0, "time passes without a new cell");
        }
        Act("Let time pass", UiAccessibilityAction.Toggle);
        Check(yard.Hour > hour + .5f && yard.SentBytes == lantern, $"an hour of dusk ({yard.Hour:F2}) sends no light");
        float turn = yard.Yaw;
        var ground = Pointer(garden, .42f, .72f);
        Frame(ground with { LeftMousePressed = true, LeftMouseDown = true });
        for (int i = 1; i < 7; i++)
            Frame(ground with { MousePosition = new(ground.MousePosition.X + i % 2, ground.MousePosition.Y), LeftMouseDown = true });
        Frame(ground with { LeftMouseReleased = true });
        Check(yard.Lanterns == 6 && yard.Yaw == turn, "a click that shakes a little places a lantern");
        Frame(Pointer(garden, .42f, .72f) with { LeftMousePressed = true, LeftMouseDown = true });
        Frame(Pointer(garden, .5f, .72f) with { LeftMouseDown = true });
        Frame(Pointer(garden, .5f, .72f) with { LeftMouseReleased = true });
        Check(yard.Lanterns == 6 && MathF.Abs(yard.Yaw - turn) > .1f, "dragging turns the view and places nothing");
        Act("Reset camera");
        Check(yard.Yaw == turn, "reset the view of the yard");
        foreach (var (x, z) in new[] { (-8.5f, -.5f), (-1.5f, .5f), (3.5f, 3.5f), (-7.5f, 6.5f) })
        {
            int before = yard.Lanterns;
            var glass = Vector4.Transform(new Vector4(x, 1.35f, z, 1), LanternYard.Camera(garden, yard.Yaw, yard.Elevation, out _));
            ClickScene(Pointer(garden, .5f + .5f * glass.X / glass.W, .5f - .5f * glass.Y / glass.W));
            Check(yard.Lanterns == before - 1, $"a click on the lantern at {x}, {z} takes it away");
            Act("Add lantern");
        }
        Check(yard.Lanterns == 6, "the free places fill up again");
        foreach (string setting in new[] { "Cast shadows", "Roof", "Light grid" })
        {
            var before = Region(Frame(), garden);
            Act(setting, UiAccessibilityAction.Toggle);
            var after = Frame();
            fixture.WriteCapturePng(Path.Combine(output, $"light-grid-without-{setting.Split(' ')[^1].ToLowerInvariant()}.png"), after);
            Check(!before.SequenceEqual(Region(after, garden)), setting + " changes the yard");
        }
        Act("Remove lanterns");
        Check(yard.Lanterns == 0, "remove every lantern");

        var speed = (SpriteTimingPage)Open("Sprite throughput");
        Act("4,096 sprites");
        for (int i = 0; i < 66; i++) fixture.Submit(Draw);
        Frame();
        Check(speed.SamplePairs == 30 && speed.Observation.Contains("AddSprites"), "matched CPU samples reached completion");
        Check(speed.Observation.Contains("95") && speed.Observation.Contains("µs"), "draw-list timing includes tail latency and units");
        Act("Set baseline");
        Act("Copy readings");
        Check(clipboard.Text.Contains(speed.Observation) && clipboard.Text.Contains("SpriteField.cs"), "copy includes the measured distribution");
        for (int i = 0; i < 75; i++) fixture.Submit(Draw);
        fixture.WriteCapturePng(Path.Combine(output, "sprites.png"), Frame());
        var stars = Canvas(speed.Title);
        var skyOnly = stars with { Y = stars.Y + 68, Height = stars.Height - 68 };
        var reference = Region(Frame(), skyOnly);
        Act("GPU instancing", UiAccessibilityAction.Toggle);
        Check(speed.SamplePairs < 30, "switching the measured methods starts a fresh series");
        for (int i = 0; i < 66; i++) fixture.Submit(Draw);
        var instanced = Frame();
        Check(speed.SamplePairs == 30 && speed.Observation.Contains("AddSpriteInstances") &&
            speed.Observation.Contains("AddSprites") && !speed.Observation.Contains("AddImage"),
            "same-input CPU comparison between batched quads and GPU sprite instances");
        Check(reference.SequenceEqual(Region(instanced, skyOnly)), "both sprite paths produce identical stars");
        fixture.WriteCapturePng(Path.Combine(output, "sprite-instances.png"), instanced);
        Act("UiDrawListBuilder.Sprites.cs");
        Check(speed.Samples[0].Source == GallerySample.LocalizeSource(GalleryPageSource.ReadRaw("UiDrawListBuilder.Sprites")), "selected API source");
        ClickScene(Pointer(Canvas(speed.Title)));
        Check(speed.SamplePairs < 30, "clicking the star field restarts the timer");
        Act("Run comparison");
        Check(speed.SamplePairs < 30, "restart clears old measurements");

        Act("16,384 sprites");
        Check(speed.StarCount == 16384, "sprite stress preset submits sixteen thousand stars");

        var layers = (LayerCompositionPage)Open("Layers and caching");
        var area = Canvas(layers.Title);
        var panels = Frame();
        fixture.WriteCapturePng(Path.Combine(output, "layers-initial.png"), panels);
        var front = Region(panels, area);
        int originalBuilds = layers.SceneFrame.TotalBuilds;
        Check(layers.SceneFrame.VisibleLayers == LayerCompositionScene.LayerCount && layers.Observation.Contains("216"),
            "three panels show 216 objects");
        var panel = Pointer(area);
        Frame(panel with { LeftMouseDown = true, LeftMousePressed = true });
        Check(layers.SceneFrame.SelectedLayer == 2, "overlapping panels select the front layer");
        Frame(Pointer(area, .52f, .55f) with { LeftMouseDown = true });
        var panelMoves = Enumerable.Range(1, 80).Select(i => panel with
        {
            LeftMouseDown = true,
            MousePosition = new(panel.MousePosition.X + i * 1.5f, panel.MousePosition.Y + i * .35f)
        }).ToArray();
        using (var batch = fixture.Build(Draw, null, orderedInputs: panelMoves))
            fixture.RenderSubmit(batch);
        Check(fixture.Context.InputProcessingMetrics is { RequestedSteps: 80, CompletedSteps: 1 },
            "captured panel drag coalesces 80 moves");
        var movedFrame = Frame(panelMoves[^1] with { LeftMouseDown = false, LeftMouseReleased = true });
        Check(!front.AsSpan().SequenceEqual(Region(movedFrame, area)) &&
            layers.SceneFrame is { SelectedLayer: 2, BuiltLayers: 0 } && layers.SceneFrame.TotalBuilds == originalBuilds,
            "dragging moves the whole retained panel without rebuilding geometry");
        fixture.WriteCapturePng(Path.Combine(output, "layers.png"), movedFrame);
        Act("Reset panel positions");
        Check(layers.SceneFrame.SelectedLayer == -1 && front.AsSpan().SequenceEqual(Region(Frame(), area)),
            "reset restores the original panel positions and pixels");
        var behind = Pointer(area, .19f, .5f);
        var raised = Frame(behind with { LeftMouseDown = true, LeftMousePressed = true });
        Check(layers.SceneFrame is { SelectedLayer: 0, BuiltLayers: 0 } &&
            !front.AsSpan().SequenceEqual(Region(raised, area)), "pressing a back panel immediately brings it forward with cached geometry");
        Frame(behind with { LeftMouseReleased = true });
        ClickScene(panel);
        Check(layers.SceneFrame.SelectedLayer == 0, "the raised panel now wins picking in the overlap");
        fixture.WriteCapturePng(Path.Combine(output, "layers-raised.png"), Frame());

        var promoted = Region(Frame(), area);
        Act("Reverse order", UiAccessibilityAction.Toggle);
        Check(!promoted.AsSpan().SequenceEqual(Region(Frame(), area)), "reversing the current stack changes overlapping pixels");
        ClickScene(panel);
        Check(layers.SceneFrame.SelectedLayer == 1, "reordering changes hit priority");
        Act("Hide front layer", UiAccessibilityAction.Toggle);
        Check(layers.SceneFrame is { VisibleLayers: 2, SelectedLayer: -1 }, "the hidden front layer loses its selection");
        ClickScene(behind);
        ClickScene(panel);
        Check(layers.SceneFrame is { VisibleLayers: 2, SelectedLayer: 0, BuiltLayers: 0 }, "a visible panel rises while the hidden panel stays hidden");
        Act("Hide front layer", UiAccessibilityAction.Toggle);
        ClickScene(panel);
        Check(layers.SceneFrame is { VisibleLayers: 3, SelectedLayer: 1 }, "showing the hidden panel restores its frontmost position");
        Act("Hide front layer", UiAccessibilityAction.Toggle);
        Act("Redraw");
        Check(layers.SceneFrame.BuiltLayers == 0 && layers.SceneFrame.TotalBuilds == originalBuilds, "retained redraw reuses geometry");
        Act("Change artwork");
        Check(layers.SceneFrame.TotalBuilds == originalBuilds + 2, "artwork changes only build visible panels");
        Act("Retain geometry", UiAccessibilityAction.Toggle);
        int streamedBuilds = layers.SceneFrame.TotalBuilds;
        Frame();
        Check(layers.SceneFrame is { BuiltLayers: 2 } && layers.SceneFrame.TotalBuilds == streamedBuilds + 2,
            "without retention the two visible panels rebuild");
        Act("LayerCompositionScene.cs");
        Check(layers.Samples[0].Source.Contains("class LayerCompositionScene"), "the reusable scene has its own source tab");
        Act("Copy full page C#");
        Check(clipboard.Text.Contains("class LayerCompositionScene"), "copy includes the reusable scene");

        var picking = (CameraPickingPage)Open("Camera and picking");
        area = Canvas(picking.Title);
        fixture.WriteCapturePng(Path.Combine(output, "camera-initial.png"), Frame());
        Act("Zoom in");
        Act("Zoom in");
        fixture.WriteCapturePng(Path.Combine(output, "camera-zoom4.png"), Frame());
        Act("Reset camera");
        var mouse = Pointer(area);
        // Move away from the nearest culling boundary before measuring replay. Depending on
        // the preview width, even a short drag from the origin can cross a column of beacons.
        const float delta = 8;
        float edge = area.Width * .5f + BeaconGrid.Radius;
        float offset = MathF.Abs(MathF.IEEERemainder(edge, BeaconGrid.SpacingX)) <= delta ? BeaconGrid.SpacingX / 2 : 0;
        UiInputState Pan(float x) => mouse with { MousePosition = new(mouse.MousePosition.X + x, mouse.MousePosition.Y) };
        Frame(mouse with { LeftMouseDown = true, LeftMousePressed = true });
        var startPixels = Region(Frame(Pan(offset) with { LeftMouseDown = true }), area);
        var stableGeometry = picking.GeometryBuilds;
        var beforePan = picking.Observation;
        var movedPixels = Region(Frame(Pan(offset + delta) with { LeftMouseDown = true }), area);
        Check(picking.GeometryBuilds == stableGeometry && picking.CameraCenter.X == -(offset + delta)
            && beforePan == picking.Observation && !startPixels.AsSpan().SequenceEqual(movedPixels),
            "camera pan moves retained geometry without rebuilding a stable visible range");
        Frame(Pan(offset + BeaconGrid.SpacingX) with { LeftMouseReleased = true });
        Check(picking.GeometryBuilds == stableGeometry + 1, "crossing a column rebuilds even if the visible count is unchanged");
        Act("Reset camera");
        Frame(mouse with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(mouse with { LeftMouseReleased = true });
        Check(picking.Observation.EndsWith("184", StringComparison.Ordinal), "pointer picks center beacon");
        Check(area.Height > 166, "preview grows with the page");
        using (var batch = fixture.Build(Draw, null, orderedInputs:
            [mouse with { MouseWheel = -1 }, mouse]))
            fixture.RenderSubmit(batch);
        Frame();
        Check(Canvas(picking.Title) == area && picking.Observation.Contains("0.8"), "wheel down zooms out without scrolling the page");
        Frame(mouse with { MouseWheel = 1 });
        var dragged = mouse with { MousePosition = new(mouse.MousePosition.X + 92, mouse.MousePosition.Y + 72) };
        using (var batch = fixture.Build(Draw, null, orderedInputs:
            [mouse with { LeftMouseDown = true, LeftMousePressed = true },
             dragged with { LeftMouseDown = true },
             dragged with { LeftMouseReleased = true }]))
            fixture.RenderSubmit(batch);
        Frame(mouse with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(mouse with { LeftMouseReleased = true });
        Check(picking.Observation.EndsWith("100", StringComparison.Ordinal), "two-axis drag moves beacons, click selects in the new world coordinates");
        Frame(mouse with { MousePosition = new(area.X + 10, area.Y + area.Height + 12), MouseWheel = -1 });
        Frame();
        Check(Canvas(picking.Title).Y < area.Y, "wheel over notes scrolls the page");
        Frame(mouse with { MousePosition = new(area.X + 10, area.Y + area.Height + 12), MouseWheel = 1 });
        Frame();
        Act("Reset camera");
        Frame(mouse with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(mouse with { LeftMouseDown = true, MousePosition = new(mouse.MousePosition.X + 8, mouse.MousePosition.Y) });
        Frame(mouse with { LeftMouseDown = true, MousePosition = new(mouse.MousePosition.X + 10, mouse.MousePosition.Y) });
        var moves = Enumerable.Range(1, 80)
            .Select(i => mouse with { LeftMouseDown = true, MousePosition = new(mouse.MousePosition.X + 10 + i, mouse.MousePosition.Y) })
            .ToArray();
        using (var batch = fixture.Build(Draw, null, orderedInputs: moves))
            fixture.RenderSubmit(batch);
        Check(fixture.Context.InputProcessingMetrics is { RequestedSteps: 80, CompletedSteps: 1, BuiltDrawings: 1 },
            "captured camera drag lays out once for 80 consecutive moves");
        Frame(dragged with { LeftMouseReleased = true });
        ClickScene(mouse);
        Check(picking.Observation.EndsWith("100", StringComparison.Ordinal), "coalesced drag keeps final release and selection coordinates");
        Act("Reset camera");
        Act("Zoom in"); Act("Pan right");
        var culled = Region(Frame(), area);
        var baseline = picking.Observation;
        Act("Set baseline");
        Act("Cull offscreen objects", UiAccessibilityAction.Toggle);
        Check(picking.Observation.Contains("369/369") && culled.AsSpan().SequenceEqual(Region(Frame(), area)), "culling saves submissions and preserves pixels");
        Act("Copy readings");
        Check(clipboard.Text.Contains(baseline) && clipboard.Text.Contains("369/369") && clipboard.Text.Contains("DIP"),
            "comparison preserves the culled reading, current result and viewport");
        Act("Clear baseline");
        Act("Copy readings");
        Check(!clipboard.Text.Contains(baseline) && clipboard.Text.Contains("369/369"), "clearing a baseline keeps the live reading");
        Act("Copy full page C#");
        Check(clipboard.Text == gallery.FullImplementationForPage(picking.Title)
            && clipboard.Text.Contains("GalleryText.Get(\"Pan left\")", StringComparison.Ordinal),
            "full implementation copy preserves original translation keys");
        Act("UiCamera2D.cs");
        Check(picking.Samples[0].Source == GallerySample.LocalizeSource(GalleryPageSource.ReadRaw("UiCamera2D")), "public camera implementation");
        Act("Reset camera");
        var map = picking.MinimapBounds;
        var mapStart = mouse with { MousePosition = new(map.X + map.Width * .25f, map.Y + map.Height * .5f) };
        Frame(mapStart with { LeftMouseDown = true, LeftMousePressed = true });
        Check(picking.CameraCenter.X < -100, "minimap press navigates to the left of the world");
        var mapEnd = mapStart with { MousePosition = new(map.X + map.Width * .78f, mapStart.MousePosition.Y) };
        Frame(mapEnd with { LeftMouseDown = true });
        Frame(mapEnd with { LeftMouseReleased = true });
        Check(picking.CameraCenter.X > 100, "minimap drag navigates without activating the scene drag");
        fixture.WriteCapturePng(Path.Combine(output, "camera.png"), Frame());

        var motion = (MotionCurvesPage)Open("Motion and easing");
        area = Canvas(motion.Title);
        var originalLights = Region(Frame(), area);
        ClickScene(Pointer(area, .3f));
        for (int i = 0; i < 15; i++) fixture.Submit(Draw);
        var start = Region(Frame(), area);
        Check(!originalLights.AsSpan().SequenceEqual(start), "clicking a track redirects the lights");
        Act("Reverse direction");
        for (int i = 0; i < 15; i++) fixture.Submit(Draw);
        Check(!start.AsSpan().SequenceEqual(Region(Frame(), area)), "easing moves rendered lights");
        Act("Animate size and opacity", UiAccessibilityAction.Toggle);
        Act("Slow motion", UiAccessibilityAction.Toggle);
        Frame(Pointer(area, .2f) with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(Pointer(area, .78f) with { LeftMouseDown = true });
        Check(motion.Target > .7f && motion.Observation.Contains("InOutSine", StringComparison.Ordinal) &&
              motion.Observation.Contains("OutCubic", StringComparison.Ordinal), "dragging the target updates the readout for all easing tracks");
        Frame(Pointer(area, .78f) with { LeftMouseReleased = true });
        Act("At 25%");
        Check(motion.LastPositions is { Linear: 25, Sine: 15, Cubic: 58, Target: 100 }, "sample the three curves at the same quarter time");
        Act("Set baseline");
        Act("At 75%");
        var threeQuarters = Region(Frame(), area);
        Check(motion.LastPositions is { Linear: 75, Sine: 85, Cubic: 98, Target: 100 } &&
            threeQuarters.AsSpan().SequenceEqual(Region(Frame(), area)), "sampled curves hold steady between frames");
        Act("Copy readings");
        Check(clipboard.Text.Contains("InOutSine 15%") && clipboard.Text.Contains("InOutSine 85%"),
            "curve comparison includes fixed times and positions");
        for (int i = 0; i < 75; i++) fixture.Submit(Draw);
        fixture.WriteCapturePng(Path.Combine(output, "easing.png"), Frame());
        Act("Reverse direction");
        Check(motion.LastPositions is { Target: 0 }, "reversing exits the fixed-time view");

        var bezier = (BezierPage)Open(BezierPage.PageTitle);
        area = Canvas(bezier.Title);
        var fixedFour = bezier.Comparison.Fixed;
        var fine = bezier.Comparison.Adaptive;
        Check(fixedFour.Segments == 4 && fine.Segments > 4 && fine.SampledError < .35f &&
            fixedFour.SampledError > fine.SampledError, $"adaptive subdivision improves the coarse approximation ({fixedFour} vs {fine})");
        Act("Set baseline");
        Act("32 segments");
        Check(bezier.Comparison.Fixed.SampledError < fixedFour.SampledError && bezier.Comparison.Adaptive == fine,
            "increasing fixed segmentation leaves the adaptive curve unchanged");
        Act("Fine tolerance", UiAccessibilityAction.Toggle);
        Check(bezier.Comparison.Adaptive.Segments < fine.Segments && bezier.Comparison.Adaptive.SampledError <= 2,
            "a looser tolerance uses fewer line segments");
        Act("Straight line");
        Check(bezier.Comparison.Adaptive is { Segments: 1, SampledError: < .001f }, "one segment suffices for a straight line");
        var straight = Region(Frame(), area);
        var handle = Pointer(area, .64f, .61f);
        Frame(handle with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(Pointer(area, .84f, .16f) with { LeftMouseDown = true });
        var bent = Frame(Pointer(area, .84f, .16f) with { LeftMouseReleased = true });
        Check(bezier.Comparison.Adaptive.Segments > 1 && !straight.AsSpan().SequenceEqual(Region(bent, area)),
            "dragging a control point in the right panel bends both paths");
        Act("Reset curve");
        Check(bezier.Comparison.Adaptive == fine && bezier.Comparison.Fixed == fixedFour, "reset restores both error measurements");
        Act("Clear baseline");
        for (int i = 0; i < 75; i++) fixture.Submit(Draw);
        fixture.WriteCapturePng(Path.Combine(output, "bezier.png"), Frame());
        var collapsed = new BezierComparison();
        collapsed.Update(default, 12, .1f);
        Check(collapsed.Adaptive is { Segments: 1, SampledError: 0 }, "coincident endpoints have a finite distance");
        collapsed.Update(new(new(0, 0), new(40, 0), new(-20, 0), new(4, 0)), 4, .1f);
        Check(collapsed.Adaptive is { Segments: > 1, SampledError: < .11f }, "collinear overshoots use the finite chord");

        var particles = (ParticleSimulationPage)Open("GPU particle simulation");
        area = Canvas(particles.Title);
        var seeds = Region(Frame(), area);
        ClickScene(Pointer(area));
        for (int i = 0; i < 6; i++) fixture.Submit(Draw);
        ClickScene(Pointer(area));
        var paused = Region(Frame(), area);
        Check(!seeds.AsSpan().SequenceEqual(paused) && paused.AsSpan().SequenceEqual(Region(Frame(), area)),
            "clicking the swarm starts and pauses GPU motion");
        Act("Reset simulation");
        Act("Single step");
        Check(!seeds.AsSpan().SequenceEqual(Region(Frame(), area)), "Vulkan compute advances particle positions");
        Act("Add 64 particles");
        Check(particles.Observation.Contains("128/512"), "appending particles preserves and grows the system");
        Act("Reset simulation");
        Check(seeds.AsSpan().SequenceEqual(Region(Frame(), area)), "reset restores deterministic seeds");
        Act("Fill arena");
        Check(particles.Observation.Contains("512/512"), "one action fills the GPU simulation to 512 particles");
        var gate = particles.GateHandle;
        var gateStart = Pointer(area) with { MousePosition = new(gate.X + gate.Width * .5f, gate.Y + gate.Height * .5f) };
        Frame(gateStart with { LeftMouseDown = true, LeftMousePressed = true });
        var gateMoved = gateStart with { MousePosition = new(area.X + area.Width * .44f, gateStart.MousePosition.Y) };
        Frame(gateMoved with { LeftMouseDown = true });
        var enclosed = Frame(gateMoved with { LeftMouseReleased = true });
        Check(particles.GatePosition < .5f && !seeds.AsSpan().SequenceEqual(Region(enclosed, area)),
            "dragging the gate changes the GPU simulation bounds");
        fixture.WriteCapturePng(Path.Combine(output, "particles.png"), enclosed);
    }
    private static void VerifyResolution()
    {
        Check(default(UiMeshPostEffects).RenderScale == 1 &&
            new UiMeshPostEffects { RenderScale = 1 } == default &&
            new UiMeshPostEffects { RenderScale = .75f }.Enabled,
            "a scaled view uses a separate target even without color grading");
        foreach (float scale in new[] { float.NaN, float.NegativeInfinity, .49f, 1.01f })
        {
            try { _ = new UiMeshPostEffects { RenderScale = scale }; throw new InvalidOperationException("Invalid scale accepted"); }
            catch (ArgumentOutOfRangeException) { }
            try { _ = new UiDynamicResolution(minimumScale: scale); throw new InvalidOperationException("Invalid floor accepted"); }
            catch (ArgumentOutOfRangeException) { }
        }
        var control = new UiDynamicResolution(60, .7f);
        var slow = TimeSpan.FromMilliseconds(30);
        for (int i = 0; i < 7; i++) control.Update(slow);
        Check(control.Scale == 1 && control.Update(TimeSpan.FromSeconds(4)) == 1, "ignore short spikes and idle gaps");
        var frame = new UiRendererFrameMetrics
        {
            MeshDrawCalls = 2, GpuRenderMicroseconds = 30000, PresentationSequence = 1, PresentationIntervalSeconds = .01
        };
        for (int i = 0; i < 10; i++) control.Update(frame);
        for (ulong i = 2; i <= 8; i++) control.Update(frame with { PresentationSequence = i, PresentationReused = true });
        Check(control.Scale == 1, "a repeated or retained frame cannot trigger a scale change");
        for (ulong i = 9; i <= 15; i++) control.Update(frame with { PresentationSequence = i });
        Check(control.Scale == .875f, "sustained GPU overload overrides fast CPU cadence");
        for (int i = 0; i < 64; i++) control.Update(slow);
        Check(control.Scale == .75f, "minimum rounded up to the nearest sixteenth");
        for (int i = 0; i < 47; i++) control.Update(TimeSpan.FromMilliseconds(10));
        Check(control.Scale == .75f && control.Update(TimeSpan.FromMilliseconds(10)) == .8125f,
            "restore detail gradually after sustained spare capacity");
        control.Reset();
        frame = frame with { GpuRenderMicroseconds = double.NaN, PresentationIntervalSeconds = .022 };
        for (ulong i = 1; i <= 8; i++) control.Update(frame with { PresentationSequence = i });
        Check(control.Scale == .9375f, "presentation interval fallback without hardware timing");
    }

    private sealed class SourceClipboard : IUiClipboard
    {
        public string Text { get; private set; } = string.Empty;
        public string GetText() => Text;
        public void SetText(string text) => Text = text;
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
    }
}
