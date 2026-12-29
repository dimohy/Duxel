using Duxel.Core;

[assembly: UiWidgetThemeExport(typeof(Duxel.Fluent2.Fluent2Theme), nameof(Duxel.Fluent2.Fluent2Theme.Widgets), 10)]

namespace Duxel.Fluent2;

/// <summary>App and subtree themes for Fluent 2 controls.</summary>
public static class Fluent2Theme
{
    public static UiWidgetThemeInfo Widgets { get; } = new("Fluent 2", OperatingSystem.IsWindows(),
        static (scheme, _) => scheme == UiSystemColorScheme.Dark ? Dark : Light);

    public static UiCompiledDesign Light => Create(UiCompiledDesign.Windows11);
    public static UiCompiledDesign Dark => Create(UiCompiledDesign.Windows11Dark);

    private static UiCompiledDesign Create(UiCompiledDesign design) => design with
    {
        Theme = design.Theme with { WidgetSet = FluentWidgetSet.Instance },
        ControlSkins = UiControlSkins.Fluent2
    };

    public static UiThemeProvider Scope(UiWidget child, bool dark = false)
    {
        var design = dark ? Dark : Light;
        return new(child, new UiFluentProviderTheme(design.Theme, design.Tokens) { ControlSkins = design.ControlSkins });
    }
}
