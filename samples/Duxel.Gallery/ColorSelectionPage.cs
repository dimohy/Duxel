using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class ColorSelectionPage(bool palette) : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private UiWidget? _root;
    private IGallerySample[]? _samples;
    public string Title => palette ? nameof(Fluent.SwatchPicker) : nameof(Fluent.ColorPicker);
    public string Description => palette
        ? "Move between colors with the arrow keys. Press Space or Enter to select a color."
        : "Drag to change saturation and brightness. Use the sliders for hue and opacity.";
    public IReadOnlyList<IGallerySample> Samples { get { _ = Root; return _samples!; } }
    private UiWidget Root => _root ??= palette ? CreatePalette() : CreatePicker();
    UiWidget IObserverNaturalPage.MeasureRoot => Root;
    public void Render(UiImmediateContext ui) => Root.Render(ui);
    public void Dispose() => _root?.Dispose();

    private UiWidget CreatePalette()
    {
        var selected = new UiState<string?>("blue");
        var colors = GallerySample.Define("items", () => new UiColorSwatch[]
        {
            new("red", GalleryText.Get("Red"), new(196, 43, 28)),
            new("orange", GalleryText.Get("Orange"), new(242, 103, 34)),
            new("gold", GalleryText.Get("Gold"), new(255, 185, 0)),
            new("green", GalleryText.Get("Green"), new(16, 124, 16)),
            new("teal", GalleryText.Get("Teal"), new(0, 133, 150)),
            new("blue", GalleryText.Get("Blue"), new(15, 108, 189)),
            new("purple", GalleryText.Get("Purple"), new(114, 76, 174)),
            new("pink", GalleryText.Get("Pink"), new(201, 39, 118)),
            new("white", GalleryText.Get("White"), new(255, 255, 255)),
            new("gray", GalleryText.Get("Gray"), new(124, 124, 124)),
            new("black", GalleryText.Get("Black"), new(24, 24, 24)),
            new("reserved", GalleryText.Get("Reserved color"), new(121, 151, 203), false)
        });
        var items = colors.Value;
        var grid = GallerySample.Create(() => Fluent.SwatchPicker(GalleryText.Get("Color grid"), selected.Binding,
            items, new(Columns: 6, Size: UiSwatchSize.Large, Shape: UiSwatchShape.Rounded)));
        var row = GallerySample.Create(() => Fluent.SwatchPicker(GalleryText.Get("Compact palette"), selected.Binding,
            items, new(Size: UiSwatchSize.Small, Shape: UiSwatchShape.Circular, Tight: true)));
        foreach (var sample in new[] { grid, row })
        {
            var source = sample.Source;
            sample.BindSource(() => selected.Value, key =>
                $"var selected = new UiState<string?>({GallerySample.String(key)});\n{colors.Source}\n{source}");
        }
        _samples = [grid, row];
        return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Fluent.Text(Text.Subtitle1, GalleryText.Get("Color grid")),
            Fluent.Text(Text.Body1, () => GalleryText.Format("Selected color: {0}", Array.Find(items, item => item.Key == selected.Value).Label)),
            grid, Fluent.Text(Text.Subtitle1, GalleryText.Get("Compact palette")), row);
    }

    private UiWidget CreatePicker()
    {
        var color = new UiState<UiHsvColor>(new(208, .92f, .74f));
        var sample = GallerySample.Create(() => Fluent.ColorPicker(color.Binding, new(
            SaturationLabel: GalleryText.Get("Saturation"), ValueLabel: GalleryText.Get("Brightness"),
            HueLabel: GalleryText.Get("Hue"), AlphaLabel: GalleryText.Get("Opacity"))));
        var source = sample.Source;
        sample.BindSource(() => color.Value, c =>
            $"var color = new UiState<UiHsvColor>(new({GallerySample.Number(c.Hue)}, {GallerySample.Number(c.Saturation)}, "
            + $"{GallerySample.Number(c.Value)}, {GallerySample.Number(c.Alpha)}));\n{source}");
        _samples = [sample];
        string Hex()
        {
            var rgba = color.Value.ToColor().Rgba;
            return $"#{rgba & 255:X2}{(rgba >> 8) & 255:X2}{(rgba >> 16) & 255:X2}{rgba >> 24:X2}";
        }
        return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Dux.Wrap(new(Spacing: 10, RunSpacing: 4, CrossAlignment: UiWrapCrossAlignment.Center),
                new UiInlineText([new("██")]) { ForegroundProvider = () => color.Value.ToColor() },
                Fluent.Text(Text.Subtitle1, Hex)), sample);
    }
}
