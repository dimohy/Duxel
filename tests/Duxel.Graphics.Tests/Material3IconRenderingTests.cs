using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;
using Duxel.Svg;

internal static class Material3IconRenderingTests
{
    private const int Width = 360;
    private const int Height = 120;
    private static readonly UiColor Background = new(17, 19, 24);
    private static readonly UiColor Green = new(32, 176, 105);
    private static readonly UiColor Blue = new(49, 123, 224);
    private static readonly UiColor Orange = new(232, 132, 52);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var liveTint = new UiState<UiColor>(Orange);
        var bitmap = new UiImageSource(new(4, 2,
        [
            32, 176, 105, 255, 32, 176, 105, 255, 49, 123, 224, 255, 49, 123, 224, 255,
            32, 176, 105, 0,   32, 176, 105, 0,   49, 123, 224, 0,   49, 123, 224, 0,
        ]));
        using var row = Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.Icon(Material3Symbol.Check),
            Material.Icon(Material3Symbol.Check, new Material3IconOptions("완료##상태", Tint: Green), size: 24),
            Material.Icon(bitmap, new Material3IconOptions("원본 색", PreserveSourceColors: true), size: 40),
            Material.Icon(bitmap, new Material3IconOptions("지정한 색") { TintProvider = () => liveTint.Value }, size: 40),
            Material.Icon(bitmap, new Material3IconOptions("비트맵 크기", Tint: Orange)),
            Material.Icon(UiMenuIcon.Create<Artwork, Artwork>(), new Material3IconOptions(PreserveSourceColors: true)));
        long currentUploads = 0;
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Background, ui.WhiteTextureId);
            using var contentColor = ui.BeginTextDefaults(new UiTextDefaults(Color: Blue));
            row.Render(ui);
            currentUploads = ui.ImageTextureStatistics.Uploads;
        }, new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default));

        var first = Frame();
        var elements = tree.CaptureSnapshot().Elements.Where(x => x.Node.Role == UiAccessibilityRole.Image).ToArray();
        var mark = Image("완료##상태");
        var original = Image("원본 색").Bounds;
        var tinted = Image("지정한 색").Bounds;
        var native = Image("비트맵 크기").Bounds;
        check(elements.Length == 4 && elements.All(x => !x.Node.Focusable && x.Node.ReadOnly) &&
            mark.Bounds is { Width: 24, Height: 24 } && native is { Width: 4, Height: 2 } &&
            original is { Width: 40, Height: 40 },
            "Named Material icons expose literal image descriptions without adding a tab stop; bitmaps honor intrinsic and explicit sizes");
        check(HasColor(first, new(12, mark.Bounds.Y, 24, 24), Blue) && HasColor(first, mark.Bounds, Green),
            "Decorative symbols inherit the content color and a named symbol can override it");
        check(Pixel(first, original, 10, 13) == Green.Rgba && Pixel(first, original, 30, 13) == Blue.Rgba &&
            Pixel(first, original, 10, 32) == Background.Rgba,
            "An original-color bitmap retains both source colors and fits in its square viewport");
        check(Pixel(first, tinted, 10, 13) == Orange.Rgba && Pixel(first, tinted, 30, 13) == Orange.Rgba &&
            Pixel(first, tinted, 10, 26) == Background.Rgba,
            "A bitmap tint replaces source RGB and preserves transparent pixels");
        check(Artwork.PaintColor == new UiColor(255, 255, 255),
            "An original-color custom painter receives neutral white for foreground modulation");

        var uploads = currentUploads;
        liveTint.Value = Blue;
        var second = Frame();
        check(Pixel(second, tinted, 10, 13) == Blue.Rgba && Pixel(second, tinted, 30, 13) == Blue.Rgba &&
            uploads == 1 && currentUploads == uploads,
            "Original and tinted bitmap icons share one texture, including after a live color update");
        fixture.WriteCapturePng(Path.Combine(output, "material-icon-colors.png"), first);

        var forced = new UiForcedColorPalette(new(4, 8, 16), new(240, 230, 220), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        fixture.Context.SetDesign(Material3Theme.Dark with { Theme = forced.Apply(Material3Theme.Dark.Theme) });
        var contrast = Frame();
        check(HasColor(contrast, mark.Bounds, Blue) && Pixel(contrast, original, 10, 13) == Green.Rgba,
            "Forced colors use inherited content ink for a tinted icon and preserve opted-in artwork colors");
        RunPainter(output, check);
        RunSvg(output, check);

        UiAccessibilityNode Image(string name) => elements.Single(x => x.Node.Name == name).Node;
    }

    private static void RunPainter(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var painter = UiMenuIcon.Create<TwoColorArtwork, TwoColorArtwork>();
        var tint = Orange;
        using var row = Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.Icon(painter, new UiVector2(40, 20), new("Painter intrinsic", PreserveSourceColors: true)),
            Material.Icon(painter, new UiVector2(40, 20), new("Painter original", PreserveSourceColors: true), size: 40),
            Material.Icon(painter, new UiVector2(40, 20), new("Painter tint") { TintProvider = () => tint }, size: 40));

        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Background, ui.WhiteTextureId);
            row.Render(ui);
        });

        var pixels = Frame();
        var visible = tree.CaptureSnapshot().Elements;
        UiRect Image(string name) => visible.Single(e => e.Node.Name == name && e.Node.Role == UiAccessibilityRole.Image).Node.Bounds;
        var intrinsic = Image("Painter intrinsic");
        var original = Image("Painter original");
        var tinted = Image("Painter tint");
        check(intrinsic is { Width: 40, Height: 20 } && original is { Width: 40, Height: 40 } &&
            Pixel(pixels, original, 10, 5) == Background.Rgba && Pixel(pixels, original, 10, 18) == Green.Rgba,
            "An intrinsic-size painter retains its proportions when fitted into an explicit square");
        check(Pixel(pixels, tinted, 10, 18) == Orange.Rgba && MatchesHalfCoverage(Pixel(pixels, tinted, 30, 18), Orange) &&
            Pixel(pixels, tinted, 19, 18) == Background.Rgba,
            "Painter tint replaces authored colors after painting and preserves painted and transparent coverage");
        tint = Blue;
        pixels = Frame();
        check(Pixel(pixels, tinted, 10, 18) == Blue.Rgba && MatchesHalfCoverage(Pixel(pixels, tinted, 30, 18), Blue) &&
            Pixel(pixels, original, 10, 18) == Green.Rgba,
            "A live painter tint recolors only the tinted icon on the next frame");
        fixture.WriteCapturePng(Path.Combine(output, "material-painter-icon-colors.png"), pixels);
    }

    private static void RunSvg(string output, Action<bool, string> check)
    {
        Directory.CreateDirectory(output);
        var path = Path.Combine(output, "material-icon-paint.svg");
        File.WriteAllText(path, """
            <svg xmlns="http://www.w3.org/2000/svg" width="40" height="20" viewBox="0 0 40 20">
              <rect x="1" y="1" width="17" height="18" rx="3" fill="#20b069"/>
              <rect x="21" y="1" width="17" height="18" rx="3" fill="#317be0" opacity=".5"/>
            </svg>
            """);
        using var store = new SvgStore();
        var document = store.Load(path);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Dark);
        var tint = Orange;
        using var row = Dux.Row(new UiFlexOptions(Spacing: 8),
            Material.Icon(document, new Material3IconOptions("원본 SVG", PreserveSourceColors: true), size: 40),
            Material.Icon(document, new Material3IconOptions("색을 입힌 SVG") { TintProvider = () => tint }, size: 40));
        UiSvgTextureStatistics textures = default;
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), Background, ui.WhiteTextureId);
            row.Render(ui);
            textures = ui.SvgTextureStatistics;
        });

        var first = Frame();
        var snapshot = tree.CaptureSnapshot();
        var original = snapshot.Elements.Single(x => x.Node.Name == "원본 SVG").Node;
        var tinted = snapshot.Elements.Single(x => x.Node.Name == "색을 입힌 SVG").Node;
        var originalPartial = Pixel(first, original.Bounds, 29, 20);
        var tintedPartial = Pixel(first, tinted.Bounds, 29, 20);
        check(original.Role == UiAccessibilityRole.Image && tinted.Role == UiAccessibilityRole.Image &&
            original.Bounds is { Width: 40, Height: 40 } && Pixel(first, original.Bounds, 9, 20) == Green.Rgba &&
            Pixel(first, tinted.Bounds, 9, 20) == Orange.Rgba && Pixel(first, tinted.Bounds, 9, 5) == Background.Rgba,
            "Authored and tinted SVG icons share a fitted viewport while retaining their own draw modes");
        check(tintedPartial != originalPartial && MatchesHalfCoverage(tintedPartial, Orange) &&
            Pixel(first, tinted.Bounds, 19, 20) == Background.Rgba,
            $"SVG tint preserves partial alpha and transparent gaps ({originalPartial:X8}, {tintedPartial:X8})");

        tint = Green;
        var second = Frame();
        check(Pixel(second, tinted.Bounds, 9, 20) == Green.Rgba &&
            MatchesHalfCoverage(Pixel(second, tinted.Bounds, 29, 20), Green) &&
            textures.GpuRenderRequests == 1 && textures.Uploads == 0 && store.Statistics.Rasterizations == 0,
            $"SVG tint changes only draw color, reusing its GPU texture ({textures.GpuRenderRequests} renders, {textures.Uploads} uploads)");
        fixture.WriteCapturePng(Path.Combine(output, "material-svg-icon-colors.png"), first);
    }

    private static bool MatchesHalfCoverage(uint observed, UiColor ink)
    {
        for (var shift = 0; shift < 24; shift += 8)
        {
            var expected = ((byte)(Background.Rgba >> shift) + (byte)(ink.Rgba >> shift)) / 2f;
            if (MathF.Abs((byte)(observed >> shift) - expected) > 2)
                return false;
        }
        return true;
    }

    private static bool HasColor(byte[] pixels, UiRect bounds, UiColor color)
    {
        for (var y = 0; y < (int)bounds.Height; y++)
            for (var x = 0; x < (int)bounds.Width; x++)
                if (Pixel(pixels, bounds, x, y) == color.Rgba)
                    return true;
        return false;
    }

    private static uint Pixel(byte[] pixels, UiRect bounds, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((((int)bounds.Y + y) * Width + (int)bounds.X + x) * 4, 4));

    private readonly struct Artwork : IUiButtonIcon
    {
        internal static UiColor PaintColor;

        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
            => PaintColor = color;
    }

    private readonly struct TwoColorArtwork : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            var face = bounds.Width * .45f;
            context.Frame(bounds with { Width = face }, Green, default, 0, 0);
            context.Frame(new(bounds.X + bounds.Width - face, bounds.Y, face, bounds.Height), new(49, 123, 224, 128),
                default, 0, 0);
        }
    }
}
