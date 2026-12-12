namespace Duxel.Core;

/// <summary>The origin and duration of an opt-in circular theme transition.</summary>
public readonly record struct UiThemeTransition
{
    public UiVector2 Origin { get; }
    public double DurationSeconds { get; }

    /// <param name="origin">The center in logical, window-client coordinates.</param>
    /// <param name="durationSeconds">The duration in seconds. Zero applies the theme immediately.</param>
    public UiThemeTransition(UiVector2 origin, double durationSeconds = .36)
    {
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            throw new ArgumentOutOfRangeException(nameof(origin));
        if (!double.IsFinite(durationSeconds) || durationSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        Origin = origin;
        DurationSeconds = durationSeconds;
    }
}

internal readonly record struct UiThemeRevealFrame(UiTextureId Texture, UiVector2 Size, UiVector2 Origin, float Radius);

public sealed partial class UiContext
{
    private UiTextureId? _preparedThemeSnapshot;
    private ActiveThemeTransition? _activeThemeTransition;

    private void StartThemeFrame(UiFrameInfo frame)
    {
        var canAnimate = !frame.PrefersReducedMotion && !frame.HostVisibility.IsHidden
            && frame.DisplaySize == _displaySize && frame.DisplayFramebufferScale == _framebufferScale;
        if (!canAnimate)
            _activeThemeTransition = null;

        var transition = _state.RequestedThemeTransition;
        if (_state.TryConsumeTheme(out var theme))
        {
            _activeThemeTransition = canAnimate && _drawDataClaimed && transition.DurationSeconds > 0
                && _preparedThemeSnapshot is { } texture && !theme.ForcedColors.HasValue
                ? new(texture, transition, _state.TimeSeconds)
                : null;
            _theme = theme;
        }
        _preparedThemeSnapshot = null;
    }

    private UiTextureId? PrepareThemeSnapshot(ulong sequence)
    {
        if (_frameInfo.PrefersReducedMotion || _frameInfo.HostVisibility.IsHidden || _theme.ForcedColors.HasValue
            || _state.RequestedThemeTransition.DurationSeconds <= 0
            || _state.RequestedTheme is not { ForcedColors: null } requested
            || _displaySize.X <= 0 || _displaySize.Y <= 0 || HasSameTheme(requested))
            return _preparedThemeSnapshot = null;

        // Engine-owned identities descend from the top of the texture ID range.
        return _preparedThemeSnapshot = new(checked(nuint.MaxValue - (nuint)sequence));
    }

    private UiThemeRevealFrame? AdvanceThemeReveal(UiImmediateContext ui)
    {
        if (_activeThemeTransition is not { } active)
            return null;

        var now = _state.TimeSeconds;
        var duration = active.Options.DurationSeconds;
        var progress = Math.Clamp((now - active.Started) / duration, 0, 1);
        if (progress >= 1)
        {
            _activeThemeTransition = null;
            return null;
        }

        var origin = new UiVector2(Math.Clamp(active.Options.Origin.X, 0, _displaySize.X),
            Math.Clamp(active.Options.Origin.Y, 0, _displaySize.Y));
        var x = Math.Max(origin.X, _displaySize.X - origin.X);
        var y = Math.Max(origin.Y, _displaySize.Y - origin.Y);
        var remaining = 1 - progress;
        var radius = (float)(Math.Sqrt((double)x * x + (double)y * y) * (1 - remaining * remaining * remaining));
        ui.RequestFrameAt(Math.Min(active.Started + duration, now + UiTransitionOptions.DefaultFrameIntervalSeconds));
        return new(active.Texture, _displaySize, origin, Math.Max(.01f, radius));
    }

    private bool HasSameTheme(UiTheme requested)
    {
        if (_theme.FluentColorScheme != requested.FluentColorScheme || !Equals(_theme.DesignPalette, requested.DesignPalette)
            || !Equals(_theme.LayoutStyleKey, requested.LayoutStyleKey))
            return false;
        for (var index = 0; index < UiThemeColors.StyleColorCount; index++)
            if (_theme[(UiStyleColor)index] != requested[(UiStyleColor)index])
                return false;
        return true;
    }

    private readonly record struct ActiveThemeTransition(UiTextureId Texture, UiThemeTransition Options, double Started);
}
