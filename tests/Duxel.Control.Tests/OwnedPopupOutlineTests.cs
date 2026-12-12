using Duxel.Core;

internal static class OwnedPopupOutlineTests
{
    internal static void Run(Action<bool, string> check)
    {
        var window = new PlatformPopupBounds(200, 300, 126, 76);
        var bounds = new UiRect(160.25f, 240.25f, 100, 60);
        const float scale = 1.25f;
        var rectangular = new UiRoundedSurfaceStyle(default, default, 0, default, default, RoundBottomCorners: true);
        check(UiOwnedPopupOutline.Create(rectangular, bounds, window, scale) is null,
            "A square popup uses the native rectangular window without an outline update");

        CheckCoverage(rectangular with { Radius = 18 }, "rounded corners at fractional DPI");
        CheckCoverage(rectangular with { Corners = new(24, 0, 16, 8), CutCorners = true }, "asymmetric straight cuts");
        CheckCoverage(rectangular with { Polygon = FramePolygon() }, "the empty center of an even-odd polygon");
        var alignedCuts = new UiOwnedPopupOutline(new(.5f, .5f, 12, 12), new(4, 4, 4, 4), true, null);
        check(alignedCuts.Rectangles().Contains(new(3, 1, 6, 1)),
            "A pixel centered on a cut outline follows the native region's half-open span rule");

        var first = UiOwnedPopupOutline.Create(rectangular with { Polygon = FramePolygon() }, bounds, window, scale);
        var second = UiOwnedPopupOutline.Create(rectangular with { Polygon = FramePolygon() }, bounds, window, scale);
        check(UiOwnedPopupOutline.Same(first, second), "Equal polygon outlines reuse the native region across frames");
        check(!UiOwnedPopupOutline.Same(first, null), "Changing to a rectangular popup clears the previous native region");

        check(UiOwnedPopupShadow.Create(default, null, bounds, window, scale) is null,
            "A popup with zero elevation requires no native shadow surface");
        var layers = new UiBoxShadowOptions(new(new(0, 3), 6, new(0, 0, 0, 48)));
        var shadow = UiOwnedPopupShadow.Create(layers, first, bounds, window, scale)
            ?? throw new InvalidOperationException("Expected a native shadow description.");
        check(UiOwnedPopupShadow.Same(shadow, UiOwnedPopupShadow.Create(layers, second, bounds, window, scale)),
            "Equivalent contours reuse the prepared native shadow");
        var shadowImage = shadow.Rasterize();
        byte AlphaAt(int x, int y) => shadowImage.Pixels.Span[((y - shadow.Bounds.Y) * shadowImage.Width + x - shadow.Bounds.X) * 4 + 3];
        check(AlphaAt(62, 18) == 0 && AlphaAt(62, 77) is > 0 and < 255,
            "The native shadow shades pixels below the popup and preserves the opaque body");
        var pixel = new UiSvgRaster(1, 1, new byte[] { 128, 64, 32, 128 });
        Span<uint> bgra = stackalloc uint[1];
        UiOwnedPopupShadow.CopyPremultipliedBgra(pixel, bgra);
        check(bgra[0] == 0x80402010, "Native shadows transfer premultiplied BGRA pixels to the compositor");

        var layout = UiOwnedMenuPopupLayout.Create("menu", bounds, rectangular with { Radius = 18, Shadow = layers }, scale, animate: true);
        var anchor = new System.Numerics.Vector2(bounds.X, bounds.Y);
        var closing = layout.Frame(new(.8f, .5f, true), anchor, null, inputEnabled: false);
        var stable = layout.Frame(new(1, 1, false), anchor, null);
        check(closing is { Opacity: 128, InputEnabled: false, Blit: { } blit } && blit.Source.Width > blit.Destination.Width
            && stable is { Opacity: 255, InputEnabled: true, Blit: null } && stable.Bounds == closing.Bounds,
            "Native menu motion scales and fades the recorded image without resizing its swapchain or accepting closing input");
        var oversized = layout.Frame(new(1.018f, 1, true), anchor, null);
        check(oversized.Blit is { Destination: var destination } && destination.X >= 0 && destination.Y >= 0
            && destination.X + destination.Width <= layout.Bounds.Width && destination.Y + destination.Height <= layout.Bounds.Height,
            "The fixed native viewport contains the expressive spring overshoot");

        var clock = new PopupMotionClock();
        using var motion = new UiMenuPopupMotionState(clock);
        _ = motion.Advance(10, true);
        motion.SetNativeLayout(layout, 10);
        _ = motion.Advance(10.2, true);
        var stayedAtStart = clock.LatestTime == 10;
        motion.NativePresentation!.Submitted = true;
        _ = motion.Advance(10.22, true);
        stayedAtStart &= clock.LatestTime == 10;
        _ = motion.Advance(10.25, true);
        check(stayedAtStart && Math.Abs(clock.LatestTime - 10.03) < .000001,
            "The native opening clock waits for initial Vulkan submission and then advances normally");

        void CheckCoverage(UiRoundedSurfaceStyle style, string variant)
        {
            var shape = UiOwnedPopupOutline.Create(style, bounds, window, scale) ?? throw new InvalidOperationException(variant);
            var actual = new bool[window.Width * window.Height];
            foreach (var rect in shape.Rectangles())
                for (var y = rect.Y; y < rect.Y + rect.Height; y++)
                    for (var x = rect.X; x < rect.X + rect.Width; x++)
                        actual[y * window.Width + x] = true;
            for (var y = 0; y < window.Height; y++)
                for (var x = 0; x < window.Width; x++)
                {
                    var sample = new UiVector2((x + window.X + .5f) / scale, (y + window.Y + .5f) / scale);
                    var covered = actual[y * window.Width + x];
                    if (covered == style.ContainsPointer(bounds, sample))
                        continue;
                    // Conversion back to logical floats can put an exactly aligned center on
                    // either side of the outline. The native span rule is checked separately.
                    const float epsilon = .0001f;
                    if (style.ContainsPointer(bounds, new(sample.X - epsilon, sample.Y)) != covered &&
                        style.ContainsPointer(bounds, new(sample.X + epsilon, sample.Y)) != covered &&
                        style.ContainsPointer(bounds, new(sample.X, sample.Y - epsilon)) != covered &&
                        style.ContainsPointer(bounds, new(sample.X, sample.Y + epsilon)) != covered)
                        throw new InvalidOperationException($"Native region disagrees for {variant} at ({x}, {y}).");
                }
            check(actual.Contains(true) && actual.Contains(false), $"Native region and pointer outline agree for {variant}");
        }
    }

    private static UiPolygon FramePolygon() => UiPolygon.FromContours([
        [new(0, 0), new(1, 0), new(1, 1), new(0, 1)],
        [new(.28f, .27f), new(.72f, .27f), new(.72f, .76f), new(.28f, .76f)]
    ]);

    private sealed class PopupMotionClock : IUiMenuPopupMotion
    {
        internal double LatestTime;
        public UiMenuMotionSample Advance(double time, bool open)
        {
            LatestTime = time;
            return new(.8f, 0, true);
        }
    }
}
