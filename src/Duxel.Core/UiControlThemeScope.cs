namespace Duxel.Core;

public enum UiFlowDirection
{
    Inherit, LeftToRight, RightToLeft
}

internal readonly record struct UiControlEnvironment(UiTheme Theme, UiDesignTokens Tokens,
    UiControlFontEnvironment Fonts, bool RightToLeft, UiControlSkins Skins, float ScrollbarSize, UiTextDefaults TextDefaults,
    UiSurfaceTonalState SurfaceTonalState, object? ControlFeedback);

internal readonly record struct UiSurfaceTonalState(double Elevation, bool Disabled = false);

/// <summary>Restores the previous palette, control geometry and input environment when disposed.</summary>
public readonly struct UiControlThemeScope : IDisposable
{
    private readonly UiImmediateContext _owner;
    private readonly UiControlEnvironment _environment;
    internal UiControlThemeScope(UiImmediateContext owner)
    {
        _owner = owner;
        _environment = owner.ControlEnvironment;
    }
    public void Dispose() => _owner?.RestoreControlEnvironment(_environment);
}

public readonly partial struct UiControlContext
{
    public bool RightToLeft => _ui.RightToLeft;
    internal UiSurfaceTonalState SurfaceTonalState => _ui.SurfaceTonalState;
    internal UiControlThemeScope BeginFluentProvider(UiFluentProviderTheme? theme, UiTypographyFonts? fonts = null,
        UiFlowDirection direction = UiFlowDirection.Inherit) => _ui.BeginFluentProvider(theme, fonts, direction);
}

public sealed partial class UiImmediateContext
{
    public bool RightToLeft { get; private set; }
    internal UiSurfaceTonalState SurfaceTonalState { get; private set; }
    internal object? ControlFeedback { get; private set; }
    internal UiControlEnvironment ControlEnvironment =>
        new(_theme, _designTokens, ControlFontEnvironment, RightToLeft, _controlSkins, ScrollbarSize, TextDefaults, SurfaceTonalState, ControlFeedback);

    internal UiControlThemeScope BeginControlFeedbackScope(object feedback)
    {
        var scope = new UiControlThemeScope(this);
        ControlFeedback = feedback;
        return scope;
    }

    internal SurfaceTonalScope BeginSurfaceTonalScope(UiSurfaceTonalState state) => new(this, state);

    internal readonly struct SurfaceTonalScope : IDisposable
    {
        private readonly UiImmediateContext _owner;
        private readonly UiSurfaceTonalState _previous;

        internal SurfaceTonalScope(UiImmediateContext owner, UiSurfaceTonalState state)
        {
            _owner = owner;
            _previous = owner.SurfaceTonalState;
            owner.SurfaceTonalState = state;
        }

        public void Dispose() => _owner.SurfaceTonalState = _previous;
    }

    internal UiControlThemeScope BeginFluentProvider(UiFluentProviderTheme? theme, UiTypographyFonts? fonts = null,
        UiFlowDirection direction = UiFlowDirection.Inherit)
    {
        var scope = new UiControlThemeScope(this);
        if (theme is not null)
            ApplyControlTheme(theme.Palette, theme.Tokens, theme.ControlSkins);
        if ((fonts ?? theme?.Fonts) is { } selected)
            RestoreControlFonts(new(selected, selected.Regular, selected.SecondaryRegular));
        if (direction != UiFlowDirection.Inherit)
            RightToLeft = direction == UiFlowDirection.RightToLeft;
        return scope;
    }

    /// <summary>Use a compiled widget design for a local rendering or measurement scope.</summary>
    public UiControlThemeScope UseWidgetTheme(in UiCompiledDesign design)
    {
        var scope = new UiControlThemeScope(this);
        ApplyControlTheme(design.Theme, design.Tokens, design.ControlSkins);
        return scope;
    }

    private void ApplyControlTheme(in UiTheme palette, UiDesignTokens? tokens, UiControlSkins? controlSkins)
    {
        // System contrast colors remain authoritative inside nested app themes.
        _theme = _theme.ForcedColors is { } forced ? forced.Apply(palette) : palette;
        foreach (var disabled in _disabledStack)
            if (disabled) _theme = ApplyThemeAlpha(_theme, .5f);
        _designTokens = tokens ?? _designTokens;
        if (controlSkins is { } skins)
        {
            _controlSkins = skins;
            ScrollbarSize = skins.Scrollbar.Width ?? ScrollbarSize;
        }
    }

    internal void RestoreControlEnvironment(UiControlEnvironment environment)
    {
        _theme = environment.Theme;
        _designTokens = environment.Tokens;
        _controlSkins = environment.Skins;
        ScrollbarSize = environment.ScrollbarSize;
        RestoreControlFonts(environment.Fonts);
        RightToLeft = environment.RightToLeft;
        TextDefaults = environment.TextDefaults;
        SurfaceTonalState = environment.SurfaceTonalState;
        ControlFeedback = environment.ControlFeedback;
    }
}

internal readonly record struct UiControlFontEnvironment(UiTypographyFonts? Fonts, string? Primary, string? Secondary);

public sealed partial class UiImmediateContext
{
    internal UiControlFontEnvironment ControlFontEnvironment => new(_typographyFonts, _directTextPrimaryFontPath, _directTextSecondaryFontPath);
    internal void RestoreControlFonts(UiControlFontEnvironment environment)
    {
        _typographyFonts = environment.Fonts;
        _directTextPrimaryFontPath = environment.Primary;
        _directTextSecondaryFontPath = environment.Secondary;
    }
}
