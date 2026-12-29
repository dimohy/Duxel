namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    /// <summary>Native top-level host activation for the current captured frame.</summary>
    public bool IsHostWindowActive { get; internal set; } = true;
    public bool PrefersReducedTransparency => SystemAppearance.ReduceTransparency || _theme.ReduceTransparency;
    private bool _supportsBackdropFilters;
    public bool SupportsBackdropFilters
    {
        get => _supportsBackdropFilters && !PrefersReducedTransparency;
        internal set => _supportsBackdropFilters = value;
    }
    internal bool HasNewKeyPress => _keyEvents.Any(static key => key.IsDown);
}
