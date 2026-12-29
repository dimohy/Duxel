using Duxel.Core;

internal static class SurfaceDamageTests
{
    internal static void Backdrops(Action<bool, string> check, UiBackdropFilterProgram program)
    {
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

    internal static void Run(Action<bool, string> check)
    {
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
}
