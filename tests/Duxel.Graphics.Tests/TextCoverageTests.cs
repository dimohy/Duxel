using Duxel.Core;
using Duxel.Platform.Windows;

internal static class TextCoverageTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true);
        var backend = new ToneProbe();
        fixture.Context.SetPlatformTextBackend(backend);
        void Paint(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            var list = ui.GetWindowDrawList();
            list.AddRectFilled(new(0, 0, 160, 48), new(255, 255, 255), ui.WhiteTextureId);
            list.AddRectFilled(new(0, 48, 160, 48), new(0, 0, 0), ui.WhiteTextureId);
            ui.PaintButtonText("Aa", new(8, 8), new(0, 0, 0));
            ui.PaintButtonText("Aa", new(48, 8), new(0, 0, 0, 128));
            ui.PaintButtonText("Aa", new(8, 56), new(255, 255, 255));
            ui.PaintButtonText("Aa", new(48, 56), new(245, 245, 245));
            ui.PaintSoftLabel("Aa", new(88, 8), new(0, 0, 0), 2);
        }
        using var frame = fixture.Build(Paint);
        var pixels = fixture.Render(frame);
        check(backend.Tones.SequenceEqual(new byte[] { 0, 7, 0 }),
            "two foreground tones and the independent shadow rasterize once despite opacity and color changes");
        check(frame.TextureUpdates.Any(t => t.Format == UiTextureFormat.R8CoverageUnorm &&
            t.Width > 24 && t.RgbaPixels.Length == t.Width * t.Height),
            "a blurred text shadow uploads one scalar coverage byte per pixel");
        int Sample(int x, int y, int channel = 0) => pixels[(y * (int)fixture.FrameInfo.DisplaySize.X + x) * 4 + channel];
        var settings = ((IPlatformTextBlendBackend)WindowsPlatformTextBackend.Instance).GetTextBlendSettings();
        float Coverage(float ink)
        {
            float k = ink == 0 ? settings.EnhancedContrast : 0;
            float a = 128 * (1 + k) / (255 + 128 * k);
            var g = settings.GammaRatios;
            return a + a * (1 - a) * (g.Y * a + g.W + ink * (g.X * a + g.Z));
        }
        check(Math.Abs(Sample(15, 15) - 255 * (1 - Coverage(0))) <= 1 &&
            Math.Abs(Sample(15, 63) - 255 * Coverage(1)) <= 1,
            "Vulkan blends raw half-coverage samples with the system text settings for both foreground tones");
        check(Math.Abs(Sample(55, 15) - (255 - 128 * Coverage(0))) <= 1 && Math.Abs(Sample(99, 20) - 127) <= 1,
            "opacity follows coverage correction and a soft shadow bypasses LCD correction");
        using var replay = fixture.Build(Paint);
        check(backend.Tones.Count == 3 && !replay.TextureUpdates.Any(t => t.Kind == UiTextureUpdateKind.Create),
            "repainting both tones and their shadow needs no new masks or uploads");
        fixture.Render(replay);

        foreach (var (paper, ink) in new (byte, byte)[] { (247, 31), (32, 243) })
        {
            var background = new UiColor(paper, paper, paper);
            byte green = ink < paper ? (byte)62 : (byte)214;
            byte blue = ink < paper ? (byte)96 : (byte)189;
            fixture.Renderer.SetClearColor(background);
            using var page = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, 96, 48), background, ui.WhiteTextureId);
                ui.PaintButtonText("Aa", new(8, 8), new(ink, ink, ink));
                ui.PaintButtonText("Aa", new(48, 8), new(ink, green, blue));
            });
            pixels = fixture.Render(page);
            double gamma = settings.Gamma;
            double boost = ink < paper ? settings.EnhancedContrast : 0;
            double a = 128 * (1 + boost) / (255 + 128 * boost);
            double Reference(byte channel) => Math.Pow((1 - a) * Math.Pow(paper / 255d, gamma)
                + a * Math.Pow(channel / 255d, gamma), 1 / gamma) * 255;
            check(Math.Abs(Sample(15, 15) - Reference(ink)) <= 1 && backend.Tones.Count == 3,
                $"changing window luminance to {paper} updates text blending without rebuilding the glyph");
            check(Math.Abs(Sample(55, 15) - Reference(ink)) <= 1 && Math.Abs(Sample(55, 15, 1) - Reference(green)) <= 1
                && Math.Abs(Sample(55, 15, 2) - Reference(blue)) <= 1,
                $"colored text on {paper} keeps per-channel gamma correction");
        }
    }

    private sealed class ToneProbe : IPlatformTextBackend, IPlatformTextLayoutBackend, IPlatformTextToneBackend
    {
        internal readonly List<byte> Tones = [];
        public ulong TextLayoutVersion => 0;
        public byte GetRasterTone(UiColor foreground) => (byte)((foreground.Rgba >> 5) & 7);
        public bool TryMeasure(in PlatformTextMeasureRequest request, out PlatformTextMeasureResult result)
        {
            result = new(24, 24, 18);
            return true;
        }
        public bool TryLayout(in PlatformTextMeasureRequest request, out PlatformTextLayoutResult result)
        {
            result = new(24, 24, 18, 18, 24);
            return true;
        }
        public bool TryRasterize(in PlatformTextRasterizeRequest request, out PlatformTextRasterizeResult result)
            => throw new InvalidOperationException("The foreground tone was lost.");
        public bool TryRasterize(in PlatformTextRasterizeRequest request, byte tone, out PlatformTextRasterizeResult result)
        {
            Tones.Add(tone);
            var mask = new byte[24 * 24 * 4];
            Array.Fill(mask, (byte)128);
            result = new(24, 24, mask, 18, 18, 24);
            return true;
        }
        public PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run, byte tone)
            => throw new NotSupportedException();
    }
}
