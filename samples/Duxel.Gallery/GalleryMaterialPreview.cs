using Duxel.Core;
using Duxel.Material3;

namespace Duxel.Gallery;

/// <summary>Shows a Material preview in the Gallery's color mode until the user chooses a mode to compare.</summary>
internal sealed class GalleryMaterialPreview(UiWidget content) : UiThemeProvider(content)
{
    private static readonly UiFluentProviderTheme Light = ProviderTheme(Material3Theme.Light);
    private static readonly UiFluentProviderTheme Dark = ProviderTheme(Material3Theme.Dark);

    internal UiWidget CreateThemeControls() => Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 8),
        Fluent.Button(GalleryText.Get("Follow Gallery theme"), () => Theme = null),
        Fluent.Button(GalleryText.Get("Light theme"), () => Theme = Light),
        Fluent.Button(GalleryText.Get("Dark theme"), () => Theme = Dark));

    protected override UiFluentProviderTheme ResolveTheme(UiTheme inherited, UiDesignTokens inheritedTokens)
        => Theme ?? MaterialTheme(inherited.FluentColorScheme);

    private static UiFluentProviderTheme MaterialTheme(UiFluentColorScheme mode)
        => mode == UiFluentColorScheme.Dark ? Dark : Light;

    private static UiFluentProviderTheme ProviderTheme(UiCompiledDesign design)
        => new(design.Theme, design.Tokens) { ControlSkins = design.ControlSkins };
}
