using Duxel.Core;
using Duxel.Material3;

internal static class Material3ElevationShadowTests
{
    private const int Width = 360;
    private const int Height = 220;

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        fixture.Context.SetDesign(Material3Theme.Light);
        var bounds = new UiRect(110, 90, 140, 54);
        var lightLeft = new UiRect(-700, 0, 600, 500);
        var lightRight = lightLeft with { X = 500 };
        var surfaceColor = new UiColor(246, 246, 246);
        using var surface = Material.Surface(Dux.SizedBox(Material.Text("Raised surface"), width: bounds.Width, height: bounds.Height),
            new Material3SurfaceOptions(ContainerColor: surfaceColor, CornerRadius: 8, ShadowElevation: 18));

        byte[] DrawAt(UiRect display) => fixture.Capture(ui =>
        {
            ui.HostDisplayBounds = display;
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), new(255, 255, 255), ui.WhiteTextureId);
            ui.SetCursorScreenPos(new(bounds.X, bounds.Y));
            surface.Render(ui);
        });

        var left = DrawAt(lightLeft);
        fixture.WriteCapturePng(Path.Combine(output, "material-shadow-light-left.png"), left);
        var right = DrawAt(lightRight);
        fixture.WriteCapturePng(Path.Combine(output, "material-shadow-light-right.png"), right);

        check(Luma(left, 255, 116) + 8 < Luma(left, 104, 116) &&
              Luma(right, 104, 116) + 8 < Luma(right, 255, 116),
            $"A fixed Material surface casts its spot shadow away from either side of the display light ({Luma(left, 104, 116)}/{Luma(left, 255, 116)} and {Luma(right, 104, 116)}/{Luma(right, 255, 116)})");
        check(Luma(left, 150, 129) == Luma(right, 150, 129) && Luma(left, 150, 129) == 246,
            "The shadow light moves independently of the surface fill");

        UiBoxShadowOptions projected = default;
        using (var commands = fixture.Build(ui =>
        {
            ui.HostDisplayBounds = lightLeft;
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), new(255, 255, 255), ui.WhiteTextureId);
            var context = new UiControlContext(ui);
            var unresolved = UiAndroidElevationShadow.Create(18);
            projected = ui.ResolveElevationShadow(unresolved, bounds);
            context.SoftBoxShadow(unresolved, bounds, 8);
            context.SoftBoxShadow(unresolved, bounds with { Y = 154 }, 8, new(19, 5, 13, 0), cutCorners: true);
        }))
        {
            var shadows = commands.DrawLists.SelectMany(list => list.Commands)
                .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.ProjectedSoftShadow).ToArray();
            check(shadows.Length == 1 && shadows[0].ElementCount == 6 && shadows[0].PrimitiveInstanceCount == 2 &&
                  commands.TextureUpdates.All(update => !update.IsColorImage),
                "Projected rounded and cut-corner shadows share one analytic draw without raster uploads");
            var batch = fixture.Render(commands);
            check(Luma(batch, 255, 115) + 8 < Luma(batch, 104, 115) &&
                  Luma(batch, 255, 181) + 8 < Luma(batch, 104, 181),
                "Both projected shapes use the correct primitive stride in the same GPU draw");
        }

        const float ratio = 18f / (500 - 18);
        var distanceFromLight = new UiVector2(580, 117);
        check(MathF.Abs(projected.Second.Offset.X - distanceFromLight.X * ratio) < .001f &&
              MathF.Abs(projected.Second.Offset.Y - distanceFromLight.Y * ratio) < .001f &&
              projected.Second.ScaleDelta == ratio && projected.First.Opacity == .039f &&
              projected.Second.Opacity == .19f,
            "Projection and opacity match Skia's disc-light geometry and the Android 16 default shadow alphas");
        var projectedBounds = projected.PaintBounds(bounds);
        check(projectedBounds.X + projectedBounds.Width > bounds.X + bounds.Width + projected.Second.Offset.X &&
              projectedBounds.Y + projectedBounds.Height > bounds.Y + bounds.Height + projected.Second.Offset.Y,
            "Shadow paint bounds contain the enlarged and shifted spot layer");

        const float dpi = 1.5f;
        var window = UiImmediateContext.OwnedMenuPopupBounds(bounds, dpi);
        var shape = new UiOwnedPopupOutline(new(0, 0, bounds.Width * dpi, bounds.Height * dpi), default, false, UiPolygon.Regular(6));
        var native = UiOwnedPopupShadow.Create(projected, shape, bounds, window, dpi)
            ?? throw new InvalidOperationException("Projected native popup shadow was unavailable.");
        var nativeRaster = native.Rasterize();
        var pixels = nativeRaster.Pixels.Span;
        var leftAlpha = 0;
        var rightAlpha = 0;
        for (var row = 0; row < native.Bounds.Height; row++)
        {
            for (var column = 0; column < native.Bounds.Width; column++)
            {
                var x = native.Bounds.X + column;
                var alpha = pixels[(row * native.Bounds.Width + column) * 4 + 3];
                if (x < 0)
                    leftAlpha += alpha;
                else if (x >= native.Shape.Bounds.Width)
                    rightAlpha += alpha;
            }
        }
        check(native.Layers.Second.ScaleDelta == ratio && native.Layers.Second.Offset.X == projected.Second.Offset.X * dpi &&
              rightAlpha > leftAlpha && rightAlpha > 0,
            "The native polygon popup projects in the same direction and scales its shadow in physical pixels");

        CaptureAndroidComparison(output, check);
    }

    private static void CaptureAndroidComparison(string output, Action<bool, string> check)
    {
        const int displayWidth = 400;
        const int displayHeight = 800;
        const int surfaceWidth = 124;
        const int surfaceHeight = 72;
        const float cutX = 20f / surfaceWidth;
        const float cutY = 20f / surfaceHeight;
        int[] elevations = [1, 3, 8, 16, 24];
        var cutOutline = Material3SurfacePolygon.FromVertices([
            new(cutX, 0), new(1 - cutX, 0), new(1, cutY), new(1, 1 - cutY),
            new(1 - cutX, 1), new(cutX, 1), new(0, 1 - cutY), new(0, cutY)]);
        var color = new UiColor(242, 242, 242);
        using var fixture = new PresentationReuseTests.Fixture(1, true,
            PresentationTestPlatform.CreatePixelSized(displayWidth, displayHeight));
        fixture.Context.SetDesign(Material3Theme.Light);
        var frame = fixture.Capture(ui =>
        {
            ui.HostDisplayBounds = new(0, 0, displayWidth, displayHeight);
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, displayWidth, displayHeight), new(255, 255, 255), ui.WhiteTextureId);
            for (var row = 0; row < elevations.Length; row++)
            {
                for (var column = 0; column < 2; column++)
                {
                    ui.SetCursorScreenPos(new(44 + column * 188, 64 + row * 136));
                    var options = new Material3SurfaceOptions(ContainerColor: color,
                        CornerRadius: column == 0 ? 20 : 0, ShadowElevation: elevations[row],
                        Polygon: column == 0 ? null : cutOutline);
                    using var surface = Material.Surface(Dux.SizedBox(width: surfaceWidth, height: surfaceHeight), options);
                    surface.Render(ui);
                }
            }
        });
        fixture.WriteCapturePng(Path.Combine(output, "material-shadow-android-comparison.png"), frame);
        check(frame[(100 * displayWidth + 100) * 4] == 242 && frame[(100 * displayWidth + 280) * 4] == 242 &&
              frame[(699 * displayWidth + 100) * 4] < 240 && frame[(699 * displayWidth + 280) * 4] < 240,
            "The Android comparison fixture renders both surface outlines and their high-elevation shadows");
        // Opaque white background and a 24 dp surface in the API 36 reference capture.
        (int X, int Y, int Intensity)[] androidSamples =
            [(5, 644, 254), (17, 644, 252), (190, 644, 253), (366, 644, 248), (386, 644, 253), (100, 699, 223)];
        check(androidSamples.All(sample =>
                Math.Abs(frame[(sample.Y * displayWidth + sample.X) * 4] - sample.Intensity) <= 2),
            "The Android penumbra matches six rounded and cut-corner screenshot samples within two grayscale levels");
    }

    private static int Luma(byte[] frame, int x, int y) => frame[(y * Width + x) * 4];
}
