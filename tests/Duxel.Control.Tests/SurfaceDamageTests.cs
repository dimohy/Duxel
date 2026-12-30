using Duxel.Core;

internal static class SurfaceDamageTests
{
    internal static void Backdrops(Action<bool, string> check, UiBackdropFilterProgram program)
    {
        RetainedBackdrop(check, program);
        // The small square sits inside the sampling halo but outside the
        // actual glass. Only a square behind the glass can affect its color.
        foreach (bool behind in new[] { false, true })
        {
            var surface = new UiSurfaceDamage(stableFillEdges: false);
            void Render(uint color)
            {
                UiRect clip = new(0, 0, 256, 128), lens = new(16, 16, 80, 80);
                var list = new UiDrawListBuilder(clip);
                void Square() => list.AddRectFilledRounded(new(112, 40, 6, 6), new(color), new(2), 0, clip);
                if (behind) Square();
                list.PushCommandUserData(new UiBackdropFilterDraw(program, lens, [], 32));
                list.AddRectFilledRounded(lens, new(0xff404040), new(2), 8, lens);
                list.PopCommandUserData();
                if (!behind) Square();
                using var data = new UiDrawData(new(256, 128), default, new(2, 2), 0, 0, list.Build(),
                    UiPooledList<UiTextureUpdate>.FromArray([]));
                surface.PlanRepairs(data, default, new(512, 256));
            }
            Render(0xff448877);
            Render(0xff556622);
            check(surface.Partial && (behind ? surface.Repairs.Bounds == new UiRect(0, 0, 256, 256) :
                surface.Repairs.Bounds is { X: > 192, Width: < 32 }),
                $"A repair includes glass only for an earlier layer in its halo, behind={behind}");
            Render(0xff556622);
            check(surface.Repairs.Count == 0, $"An unchanged glass scene is reusable, behind={behind}");
        }

        List<UiDamageTracker.BackdropRegion> lenses = [
            new(new(50, 0, 60, 100), new(65, 10, 20, 60)),
            new(new(0, 0, 80, 100), new(10, 10, 40, 60)),
            new(new(100, 0, 90, 100), new(125, 10, 40, 60))
        ];
        UiRect tile = new(12, 12, 12, 12);
        check(UiDamageTracker.IncludeBackdropSources(ref tile, lenses) && tile == new UiRect(0, 0, 110, 100),
            "A merged repair follows overlapping output clips in reverse order and skips unrelated lenses");
    }

    private static void RetainedBackdrop(Action<bool, string> check, UiBackdropFilterProgram program)
    {
        var surface = new UiSurfaceDamage(reuseBackdropPixels: true);
        UiRect canvas = new(0, 0, 256, 128), lens = new(80, 40, 60, 30), output = new(80, 48, 60, 14);
        UiRect Frame(float strength, uint background = 0xff448877, uint caption = 0, UiBackdropSnapshot? held = null)
        {
            var list = new UiDrawListBuilder(canvas);
            list.AddRectFilledRounded(new(55, 77, 6, 6), new(background), new(2), 0, canvas);
            list.PushCommandUserData(new UiBackdropFilterDraw(program, lens, [new(strength)], 32, held));
            list.AddRectFilledRounded(lens, new(0xff404040), new(2), 8, output);
            list.PopCommandUserData();
            if (caption != 0)
                list.AddRectFilledRounded(new(151, 34, 6, 6), new(caption), new(2), 0, canvas);
            using var data = new UiDrawData(new(256, 128), default, new(1.125f, 1.125f), 0, 0,
                list.Build(), UiPooledList<UiTextureUpdate>.FromArray([]));
            surface.PlanRepairs(data, default, new(288, 144));
            return surface.Repairs.Bounds;
        }

        Frame(0);
        check(Frame(1) == new UiRect(88, 52, 72, 20),
            "A changing lens reuses the clean sampling margin around its clipped output at fractional scale");
        check(Frame(1, 0xff556622) == new UiRect(59, 52, 101, 44),
            "A background change outside the lens but inside its input also repairs the lens");
        Frame(1, caption: 0xff112233);
        check(Frame(2, caption: 0xff112233) == new UiRect(88, 36, 91, 36),
            "Replaying glass restores the background under an unchanged foreground mark before sampling");
        check(Frame(2, caption: 0xff556677) == new UiRect(167, 36, 12, 11),
            "A changed foreground mark alone cannot affect an earlier filter");
        check(Frame(3) == new UiRect(88, 36, 91, 36),
            "Removing a foreground mark while the lens changes clears its previous pixels");
        check(Frame(3) == default && surface.Repairs.Count == 0, "Retained glass settles to zero work");
        var snapshot = new UiBackdropSnapshot();
        Frame(4, held: snapshot);
        check(Frame(5, held: snapshot) == new UiRect(54, 9, 140, 106),
            "A shared transition snapshot keeps its complete sample area");
    }

    internal static void Run(Action<bool, string> check)
    {
        Resize(check);
        foreach (var vertical in new[] { false, true })
        {
            var stable = new UiSurfaceDamage();
            var interpolated = new UiSurfaceDamage(stableFillEdges: false);
            UiRect Orient(UiRect r) => vertical ? new(r.Y, r.X, r.Height, r.Width) : r;

            void Frame(float length)
            {
                UiRect clip = new(0, 0, 256, 256);
                var list = new UiDrawListBuilder(clip);
                list.AddRectFilledRounded(Orient(new(32, 24.25f, length, 12)), new(0xffff0080), new(2), 6, clip);
                list.AddRectFilledRounded(Orient(new(32, 180, 212, 12)), new(0xffc0c0c0), new(2), 6, clip);
                using var data = new UiDrawData(new(256, 256), default, new(2, 2), 0, 0, list.Build(),
                    UiPooledList<UiTextureUpdate>.FromArray([]));
                stable.PlanRepairs(data, default, new(512, 512));
                interpolated.PlanRepairs(data, default, new(512, 512));
            }

            Frame(120.25f);
            foreach (float length in new[] { 144.75f, 120.25f })
            {
                Frame(length);
                check(stable.Repairs.Bounds == Orient(new(290, 46, 66, 29)),
                    $"Stable fill repairs only the moving end at 2x, vertical={vertical}, length={length}");
                check(interpolated.Partial && interpolated.Repairs.Bounds == Orient(new(62, 46, 294, 29)),
                    $"Interpolated fill repairs the entire resized track and excludes its neighbour at 2x, vertical={vertical}, length={length}");
            }
            Frame(120.25f);
            check(stable.Repairs.Count == 0 && interpolated.Repairs.Count == 0,
                $"Stationary tracks need no repair at 2x, vertical={vertical}");
        }
    }

    private static void Resize(Action<bool, string> check)
    {
        // Keep the draw bytes (including the local clip) identical through a resize.
        // The old icon must be erased at its latest physical location when it disappears.
        UiVector2 size = new(256, 144);
        foreach (var (logical, origin, pixels) in new[]
        {
            (new UiVector2(192, 120), default(UiVector2), size),
            (size, new UiVector2(16, 12), size),
            (size, default, new UiVector2(320, 180))
        })
        {
            var surface = new UiSurfaceDamage();
            void Frame(UiVector2 extent, UiVector2 offset, UiVector2 target, bool visible = true)
            {
                UiRect clip = new(0, 0, 256, 144);
                var list = new UiDrawListBuilder(clip);
                if (visible)
                    list.AddRectFilledRounded(new(96, 60, 16, 8), new(0xff007aff), new(2), 3, clip);
                using var data = new UiDrawData(extent, offset, new(target.X / extent.X, target.Y / extent.Y),
                    0, 0, list.Build(), UiPooledList<UiTextureUpdate>.FromArray([]));
                surface.PlanRepairs(data, default, target);
            }

            Frame(logical, origin, pixels);
            Frame(size, default, size);
            check(!surface.Partial && surface.CommandBounds(0) == new UiRect(94, 58, 20, 12),
                $"Display changes reproject unchanged command bounds from {logical}, {origin}, {pixels}");
            Frame(size, default, size);
            check(surface.Partial && surface.Repairs.Count == 0,
                "Unchanged content needs no repair after the new projection is cached");
            Frame(size, default, size, visible: false);
            check(surface.Partial && surface.Repairs.Count == 1 && surface.Repairs[0] == new UiRect(94, 58, 20, 12),
                "Removing a rescaled icon repairs only its current pixel bounds");
        }
    }
}
