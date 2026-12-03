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
        try { _ = new UiCamera2D(default, default, float.NaN); throw new InvalidOperationException("NaN zoom accepted"); }
        catch (ArgumentOutOfRangeException) { }

        using var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.Create(1280, 900), msaaSamples: 4);
        using var tree = new UiAccessibilityTree();
        using var gallery = new ObserverScreen(ObserverServices.CreateWindows());
        fixture.Context.SetDesign(UiCompiledDesign.Windows11Dark);
        fixture.Context.SetAccessibilityTree(tree);
        void Draw(UiImmediateContext ui) => gallery.Render(ui);
        byte[] Frame(UiInputState? input = null) => fixture.Capture(Draw, input);
        RenderLabPage Open(string id)
        {
            gallery.SelectedPage = id;
            Frame(); Frame();
            var page = gallery.RenderLabForPage(id);
            Check(page.Samples.Single().Source == GalleryPageSource.ReadRaw(page.GetType().Name), "compiled source on " + id);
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
            int width = (int)area.Width, height = 164;
            var result = new byte[width * height * 4];
            for (int i = 0; i < height; i++)
                Array.Copy(pixels, (((int)area.Y + i) * fixture.LastCaptureSize.Width + (int)area.X) * 4, result, i * width * 4, width * 4);
            return result;
        }

        var speed = (SpriteTimingPage)Open("Sprite throughput");
        Act("4,096 sprites");
        for (int i = 0; i < 66; i++) fixture.Submit(Draw);
        Frame();
        Check(speed.SamplePairs == 30 && speed.Observation.Contains("AddSprites"), "matched CPU samples reached completion");
        Act("UiDrawListBuilder.Sprites.cs");
        Check(speed.Samples[0].Source == GalleryPageSource.ReadRaw("UiDrawListBuilder.Sprites"), "selected API source");
        Act("Run comparison");
        Check(speed.SamplePairs < 30, "restart clears old measurements");

        var layers = Open("Layers and caching");
        var area = Canvas(layers.Title);
        var front = Region(Frame(), area);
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

        var picking = Open("Camera and picking");
        area = Canvas(picking.Title);
        var mouse = new UiInputState(new(area.X + area.Width * .5f, area.Y + 83), false, false, false, false, false, false, 0, 0, [], [], default, default);
        Frame(mouse with { LeftMouseDown = true, LeftMousePressed = true });
        Frame(mouse with { LeftMouseReleased = true });
        Check(picking.Observation.EndsWith("184", StringComparison.Ordinal), "pointer picks center beacon");
        Act("Zoom in"); Act("Pan right");
        var culled = Region(Frame(), area);
        Act("Cull offscreen objects", UiAccessibilityAction.Toggle);
        Check(picking.Observation.Contains("369/369") && culled.AsSpan().SequenceEqual(Region(Frame(), area)), "culling saves submissions and preserves pixels");
        Act("UiCamera2D.cs");
        Check(picking.Samples[0].Source == GalleryPageSource.ReadRaw("UiCamera2D"), "public camera implementation");
        fixture.WriteCapturePng(Path.Combine(output, "camera.png"), Frame());

        var motion = Open("Motion and easing");
        area = Canvas(motion.Title);
        var start = Region(Frame(), area);
        Act("Reverse direction");
        for (int i = 0; i < 15; i++) fixture.Submit(Draw);
        Check(!start.AsSpan().SequenceEqual(Region(Frame(), area)), "easing moves rendered lights");
        Act("Animate size and opacity", UiAccessibilityAction.Toggle);
        Act("Reverse direction");

        var particles = Open("GPU particle simulation");
        area = Canvas(particles.Title);
        var seeds = Region(Frame(), area);
        Act("Single step");
        Check(!seeds.AsSpan().SequenceEqual(Region(Frame(), area)), "Vulkan compute advances particle positions");
        Act("Add 64 particles");
        Check(particles.Observation.Contains("128/512"), "appending particles preserves and grows the system");
        Act("Reset simulation");
        Check(seeds.AsSpan().SequenceEqual(Region(Frame(), area)), "reset restores deterministic seeds");
        fixture.WriteCapturePng(Path.Combine(output, "particles.png"), Frame());
    }
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
    }
}
