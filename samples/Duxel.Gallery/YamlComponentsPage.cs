using Duxel.Core;
using Duxel.Generated.Views;

namespace Duxel.Gallery;

internal sealed class YamlComponentsPage : UiFlexWidget<UiVerticalAxis>, IGallerySourcePage
{
    internal const string Title = "YAML components";
    internal const string Description = "Toggle a connection in its card or in Quick settings. Pinning is independent for each card.";

    private YamlComponentsPage(GallerySample<UiWidget> componentSample, GallerySample<UiWidget> compositionSample)
        : base([compositionSample, componentSample], new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min))
    {
        Samples = [compositionSample, componentSample];
    }

    public IReadOnlyList<IGallerySample> Samples { get; }

    internal static YamlComponentsPage Create()
    {
        const string composition = "GalleryYamlComponents.duxel";
        const string component = "StatusCard.duxel";
        var connections = GalleryYamlComponentsView.CreateWidget(
            inputConnectionsTitle: static () => GalleryText.Get("Connection cards"),
            inputQuickSettingsTitle: static () => GalleryText.Get("Quick settings"),
            inputWifiDescription: static () => GalleryText.Get("Wireless network access"),
            inputBluetoothDescription: static () => GalleryText.Get("Nearby devices and accessories"),
            inputVpnDescription: static () => GalleryText.Get("Private network access"));
        var preview = Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
            connections, Widget.Text(composition, UiTextRole.Subtitle));
        return new(
            new(Widget.Text(component, UiTextRole.Subtitle), ReadCode(component)),
            new(preview, ReadCode(composition)));
    }

    private static UiCodeView ReadCode(string file)
        => GallerySample.InlineCode(GalleryPageSource.ReadAsset(file), localize: false,
            labels: GalleryText.CodeViewLabels() with { Title = file, AccessibleName = file });
}
