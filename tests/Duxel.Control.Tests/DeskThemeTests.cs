using Duxel.Core;
using Duxel.LiquidGlass;

internal static class DeskThemeTests
{
    internal static void Run(Action<bool, string> check)
    {
        var light = GlassTheme.Light.Compile(UiSystemColorScheme.Dark);
        var dark = GlassTheme.Dark.Compile(UiSystemColorScheme.Light);
        check(light.Theme.WindowBg != dark.Theme.WindowBg &&
            GlassTheme.System.Compile(UiSystemColorScheme.Dark).Theme.WindowBg == dark.Theme.WindowBg &&
            GlassTheme.System.Compile(UiSystemColorScheme.Light).Theme.WindowBg == light.Theme.WindowBg,
            "Desk follows system appearance unless a local scheme is selected");

        var accent = new UiColor(104, 86, 211);
        var options = new UiSystemAppearance(accent, ReduceTransparency: true, IncreaseContrast: true);
        var enforced = GlassTheme.Light.Compile(preferences: options).Theme;
        check(enforced.ReduceTransparency && enforced.Border == enforced.Text &&
            enforced.CheckMark == accent && enforced.SliderGrab == accent,
            "Desk honors host contrast, transparency and accent settings");
        var localAccent = new UiColor(0, 91, 120);
        var local = new GlassTheme(Accent: localAccent, ReduceTransparency: true);
        check(local.Compile(preferences: options).Theme is { ReduceTransparency: true } modified &&
            modified.CheckMark == localAccent && modified.Border == modified.Text &&
            local.Compile().Theme.ReduceTransparency && !GlassTheme.Light.Compile().Theme.ReduceTransparency,
            "Overriding the accent preserves host accessibility and never modifies the default theme");

        foreach (float tint in new[] { 0f, 1f }) _ = new GlassTheme(TintStrength: tint).Compile();
        foreach (float tint in new[] { -0.01f, 1.01f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            bool rejected = false;
            try { _ = new GlassTheme(TintStrength: tint).Compile(); }
            catch (ArgumentOutOfRangeException error) when (error.ParamName == nameof(GlassTheme.TintStrength))
            {
                rejected = true;
            }
            check(rejected, $"Desk rejects invalid sidebar tint {tint}");
        }
    }
}
