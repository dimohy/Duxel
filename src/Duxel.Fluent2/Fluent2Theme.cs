using Duxel.Core;

namespace Duxel.Fluent2;

/// <summary>App and subtree themes for Fluent 2 controls.</summary>
public static class Fluent2Theme
{
    public static UiCompiledDesign Light => UiCompiledDesign.Windows11 with { ControlSkins = UiControlSkins.Fluent2 };
    public static UiCompiledDesign Dark => UiCompiledDesign.Windows11Dark with { ControlSkins = UiControlSkins.Fluent2 };

    public static UiThemeProvider Scope(UiWidget child, bool dark = false)
    {
        var design = dark ? Dark : Light;
        return new(child, new UiFluentProviderTheme(design.Theme, design.Tokens) { ControlSkins = design.ControlSkins });
    }
}
