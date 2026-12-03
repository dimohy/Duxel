using Duxel.Core;
using Duxel.Gallery;

internal static class RenderLabTests
{
    internal static void Run(string output)
    {
        Directory.CreateDirectory(output);
        var camera = new UiCamera2D(new(10, 20, 200, 100), new(-20, 30), 2);
        var point = new UiVector2(-37, 42);
        Check(camera.ScreenToWorld(camera.WorldToScreen(point)) == point, "world/screen round trip");
        Check(camera.GetVisibleWorld(new(110, 20, 200, 100)) == new UiRect(-20, 5, 50, 50), "clipped camera bounds");
        Check(camera.GetVisibleWorld(new(-300, -300, 20, 20)).Width == 0, "disjoint camera clip");
        var anchor = new UiVector2(32, 68);
        Check(camera.WithZoomAt(anchor, .5f).ScreenToWorld(anchor) == camera.ScreenToWorld(anchor), "zoom keeps pointer world position");
        Check(camera.PanByScreenDelta(new(18, -12)).Center == new UiVector2(-29, 36), "drag maps both screen axes to world units");
        try { _ = new UiCamera2D(default, default, float.NaN); throw new InvalidOperationException("NaN zoom accepted"); }
        catch (ArgumentOutOfRangeException) { }

        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(1280, 900), msaaSamples: 4);
        using var tree = new UiAccessibilityTree();
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
        fixture.Context.SetDesign(UiCompiledDesign.Windows11Dark);
        fixture.Context.SetAccessibilityTree(tree);
        var clipboard = new SourceClipboard();
        fixture.Context.SetClipboard(clipboard);
        void Draw(UiImmediateContext ui) => gallery.Render(ui);
        byte[] Frame(UiInputState? input = null) => fixture.Capture(Draw, input);
        RenderLabPage Open(string id)
        {
            gallery.SelectedPage = id;
            Frame(); Frame();
            var page = gallery.RenderLabForPage(id);
            Check(page.Samples.Single().Source == GallerySample.LocalizeSource(GalleryPageSource.ReadRaw(page.GetType().Name)), "compiled source on " + id);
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
            int width = (int)area.Width, height = (int)area.Height - 39;
            var result = new byte[width * height * 4];
            for (int i = 0; i < height; i++)
                Array.Copy(pixels, (((int)area.Y + i) * fixture.LastCaptureSize.Width + (int)area.X) * 4, result, i * width * 4, width * 4);
            return result;
        }

        UiInputState Pointer(UiRect view, float x = .5f, float y = .5f) => new(
            new(view.X + x * view.Width, view.Y + y * (view.Height - 39)), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void ClickScene(UiInputState point)
        {
            Frame(point with { LeftMouseDown = true, LeftMousePressed = true });
            Frame(point with { LeftMouseReleased = true });
        }

        var speed = (SpriteTimingPage)Open("Sprite throughput");
        Act("4,096 sprites");
        for (int i = 0; i < 66; i++) fixture.Submit(Draw);
        Frame();
        Check(speed.SamplePairs == 30 && speed.Observation.Contains("AddSprites"), "matched CPU samples reached completion");
        Act("UiDrawListBuilder.Sprites.cs");
        Check(speed.Samples[0].Source == GallerySample.LocalizeSource(GalleryPageSource.ReadRaw("UiDrawListBuilder.Sprites")), "selected API source");
        ClickScene(Pointer(Canvas(speed.Title)));
        Check(speed.SamplePairs < 30, "clicking the star field restarts the timer");
        Act("Run comparison");
        Check(speed.SamplePairs < 30, "restart clears old measurements");

        var layers = Open("Layers and caching");
        var area = Canvas(layers.Title);
        var front = Region(Frame(), area);
        var disc = Pointer(area);
        var discMoved = Pointer(area, .53f, .55f);
        Frame(disc with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(discMoved with { LeftMouseDown = true });
        Frame(discMoved with { LeftMouseReleased = true });
        var movedDiscs = Region(Frame(), area);
        Check(!front.AsSpan().SequenceEqual(movedDiscs) && layers.Observation ==
            GalleryText.Format("Visible layers {0} · built this frame {1} · total builds {2} · redraws {3}", 2, 0, 2, 0),
            "dragging a disc moves retained geometry without rebuilding it");
        front = movedDiscs;
        Act("Reverse order", UiAccessibilityAction.Toggle);
        Check(!front.AsSpan().SequenceEqual(Region(Frame(), area)), "layer order changes overlapping pixels");
        Act("Hide front layer", UiAccessibilityAction.Toggle);
        Act("Redraw");
        Check(layers.Observation == GalleryText.Format("Visible layers {0} · built this frame {1} · total builds {2} · redraws {3}", 1, 0, 2, 1), "retained redraw reuses geometry");
        Act("Change artwork");
        Act("Retain geometry", UiAccessibilityAction.Toggle);
        string before = layers.Observation;
        Frame();
        Check(before != layers.Observation, "streamed geometry rebuilds on another frame");

        var picking = (CameraPickingPage)Open("Camera and picking");
        area = Canvas(picking.Title);
        var mouse = Pointer(area);
        var stableGeometry = picking.GeometryBuilds;
        var startPixels = Region(Frame(), area);
        Frame(mouse with { LeftMouseDown = true, LeftMousePressed = true });
        var shortDrag = mouse with { MousePosition = new(mouse.MousePosition.X + 8, mouse.MousePosition.Y) };
        Frame(shortDrag with { LeftMouseDown = true });
        var movedPixels = Region(Frame(shortDrag with { LeftMouseReleased = true }), area);
        Check(picking.GeometryBuilds == stableGeometry && !startPixels.AsSpan().SequenceEqual(movedPixels),
            "camera pan moves retained beacon geometry without rebuilding a stable visible range");
        Act("Reset camera");
        Frame(mouse with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(mouse with { LeftMouseReleased = true });
        Check(picking.Observation.EndsWith("184", StringComparison.Ordinal), "pointer picks center beacon");
        Check(area.Height - 39 > 166, "preview grows with the page");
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
        Act("Cull offscreen objects", UiAccessibilityAction.Toggle);
        Check(picking.Observation.Contains("369/369") && culled.AsSpan().SequenceEqual(Region(Frame(), area)), "culling saves submissions and preserves pixels");
        Act("Copy full page C#");
        Check(clipboard.Text == gallery.FullImplementationForPage(picking.Title)
            && clipboard.Text.Contains("GalleryText.Get(\"Pan left\")", StringComparison.Ordinal),
            "full implementation copy preserves original translation keys");
        Act("UiCamera2D.cs");
        Check(picking.Samples[0].Source == GallerySample.LocalizeSource(GalleryPageSource.ReadRaw("UiCamera2D")), "public camera implementation");
        fixture.WriteCapturePng(Path.Combine(output, "camera.png"), Frame());

        var motion = Open("Motion and easing");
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
        Act("Reverse direction");

        var particles = Open("GPU particle simulation");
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
        fixture.WriteCapturePng(Path.Combine(output, "particles.png"), Frame());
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
