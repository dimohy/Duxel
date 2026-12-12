using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class CarouselPage : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private Content? _content;
    private Content State => _content ??= new();
    public string Title => "Carousel";
    public string Description => "Browse slides using the previous and next buttons, page names, or thumbnails.";
    public IReadOnlyList<IGallerySample> Samples => State.Samples;
    UiWidget IObserverNaturalPage.MeasureRoot => State.Root;
    public void Render(UiImmediateContext ui) => State.Root.Render(ui);
    public void Dispose() => _content?.Root.Dispose();

    private sealed class Content
    {
        internal IReadOnlyList<IGallerySample> Samples { get; } = [CreateSample(false), CreateSample(true)];
        internal UiWidget Root { get; }

        internal Content()
        {
            Root = Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                Fluent.Title3(GalleryText.Get("Step selection")), (UiWidget)Samples[0],
                Fluent.Title3(GalleryText.Get("Image previews and autoplay")), (UiWidget)Samples[1]);
        }
    }

    private static GallerySample<UiFluentCarousel> CreateSample(bool previews)
    {
        var selected = new UiState<string>("sea");
        var opened = new UiState<int>(0);
        (string Key, string Label, byte R, byte G, byte B)[] slides =
        [
            ("sea", GalleryText.Get("Sea"), 16, 110, 190),
            ("forest", GalleryText.Get("Forest"), 16, 124, 65),
            ("sunset", GalleryText.Get("Sunset"), 219, 98, 38)
        ];
        var label = previews ? GalleryText.Get("Image collection") : GalleryText.Get("Destinations");
        var options = new UiCarouselOptions
        {
            PreviousLabel = GalleryText.Get("Previous slide"), NextLabel = GalleryText.Get("Next slide"), AutoPlayLabel = GalleryText.Get("Autoplay"),
            Wrap = previews, AutoPlayInterval = previews ? TimeSpan.FromSeconds(4) : null
        };
        var chooseLabel = GalleryText.Get("Choose {0}");
        var selectionCount = GalleryText.Get("Selections: {0}");
        // Capture the same illustration function in the copyable C# sample.
        var landscape = GallerySample.Define("landscape", () => new Func<byte, byte, byte, UiImageSource>((r, g, b) =>
        {
            const int width = 840, height = 144;
            var pixels = new byte[width * height * 4];
            for (var x = 0; x < width; x++)
            {
                var phase = x * .018 + g;
                var ridge = 73 + 19 * Math.Sin(phase) + 10 * Math.Cos(phase * 2.4);
                var shore = 105 + 11 * Math.Sin(phase * .7);
                for (var y = 0; y < height; y++)
                {
                    var sun = (x - 455) * (x - 455) + (y - 40) * (y - 40) < 24 * 24;
                    var light = y < ridge ? .86 + y * .003 : y < shore ? .76 : .64 + .05 * Math.Sin(phase + y);
                    var i = (y * width + x) * 4;
                    pixels[i] = sun && y < ridge ? (byte)255 : (byte)(r * light);
                    pixels[i + 1] = sun && y < ridge ? (byte)242 : (byte)(g * light);
                    pixels[i + 2] = sun && y < ridge ? (byte)193 : (byte)(b * light);
                    pixels[i + 3] = 255;
                }
            }
            return new UiImageSource(new(width, height, pixels));
        }));
        var sample = GallerySample.Create(() => Fluent.Carousel(label, selected.Binding,
            slides.Select(item =>
            {
                var image = landscape.Value(item.R, item.G, item.B);
                var body = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                    new UiImage(image) { Size = new(420, 72), Fit = UiImageFit.Contain },
                    Fluent.Button(string.Format(chooseLabel, item.Label), () => opened.Value++),
                    Fluent.Body1(() => string.Format(selectionCount, opened.Value)));
                return new UiCarouselSlide(item.Key, item.Label, body, previews ? image : null);
            }).ToArray(), options));
        sample.BindSource(() => (Key: selected.Value, Opened: opened.Value, sample.Preview.IsPlaying), state =>
        {
            var entries = string.Join(",\n", slides.Select(item =>
                $"    Slide({GallerySample.String(item.Key)}, {GallerySample.String(item.Label)}, {item.R}, {item.G}, {item.B})"));
            return $"var selected = new UiState<string>({GallerySample.String(state.Key)});\n"
                + $"var opened = new UiState<int>({state.Opened});\n"
                + landscape.Source + "\n"
                + "UiCarouselSlide Slide(string key, string label, byte r, byte g, byte b)\n{\n"
                + "    var image = landscape(r, g, b);\n"
                + "    var body = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),\n"
                + "        new UiImage(image) { Size = new(420, 72), Fit = UiImageFit.Contain },\n"
                + $"        Fluent.Button(string.Format({GallerySample.String(chooseLabel)}, label), () => opened.Value++),\n"
                + $"        Fluent.Body1(() => string.Format({GallerySample.String(selectionCount)}, opened.Value)));\n"
                + $"    return new UiCarouselSlide(key, label, body{(previews ? ", image" : "")});\n}}\n"
                + $"using var carousel = Fluent.Carousel({GallerySample.String(label)}, selected.Binding, new UiCarouselSlide[]\n{{\n{entries}\n}},\n"
                + "    new()\n    {\n"
                + $"        PreviousLabel = {GallerySample.String(options.PreviousLabel)}, NextLabel = {GallerySample.String(options.NextLabel)},\n"
                + $"        AutoPlayLabel = {GallerySample.String(options.AutoPlayLabel)},\n"
                + (previews ? "        Wrap = true, AutoPlayInterval = TimeSpan.FromSeconds(4)\n" : "")
                + "    });\n"
                + (previews ? $"carousel.IsPlaying = {GallerySample.Boolean(state.IsPlaying)};\n" : "")
                + "carousel.Render(ui);";
        });
        return sample;
    }
}
