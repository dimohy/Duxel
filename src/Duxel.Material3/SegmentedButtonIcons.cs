using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Icons for selected and unselected segments. A null symbol leaves that state empty.</summary>
[UiDslOptions]
public sealed record Material3SegmentedButtonIcons(Material3Symbol? Active = Material3Symbol.Check, Material3Symbol? Inactive = null)
{
    /// <summary>Optional C# painter in place of the selected symbol.</summary>
    public UiMenuIcon? ActiveContent { get; init; }
    /// <summary>Optional C# painter in place of the unselected symbol.</summary>
    public UiMenuIcon? InactiveContent { get; init; }
}

/// <summary>Custom visual widgets for the selected and unselected icon states of a segment.</summary>
[UiDslOptions]
public sealed record Material3SegmentedButtonIconContent(UiWidget? Active = null, UiWidget? Inactive = null)
{
    internal bool RetainsMeasurement =>
        Active is not { RetainsMeasurement: false } && Inactive is not { RetainsMeasurement: false };
}

internal readonly record struct MaterialSegmentIcons(UiMenuIcon Active, UiMenuIcon Inactive, bool Fixed = false,
    Material3SegmentedButtonIconContent? Widgets = null)
{
    internal bool HasActive => Widgets?.Active is not null || !Active.IsEmpty;
    internal bool HasInactive => Widgets?.Inactive is not null || !Inactive.IsEmpty;
    internal bool HasIcon => HasActive || HasInactive;
}

internal readonly record struct MaterialSegmentIconFrame(float LabelOffset, float ActiveOpacity, float InactiveOpacity, float Scale);

internal struct MaterialSegmentIconMotion
{
    private static readonly MaterialSpringCurve StandardSpatial = new(.9, 1400);
    private static readonly MaterialSpringCurve ExpressiveSpatial = new(.6, 800);
    private static readonly MaterialSpringCurve DefaultEffects = new(1, 1600);

    private MaterialEffectsSpring _label, _fade;
    private double _enterTime;
    private bool _initialized, _selected;
    private UiPaintGroup? _activePaint, _inactivePaint;
    private UiLayoutSlotNavigation? _navigation;

    internal UiPaintGroup PaintGroup(bool active)
        => active ? _activePaint ??= new() : _inactivePaint ??= new();

    internal UiLayoutSlotNavigation Navigation => _navigation ??= new();

    internal void Dispose()
    {
        _activePaint?.Dispose();
        _inactivePaint?.Dispose();
    }

    internal MaterialSegmentIconFrame Update(UiImmediateContext ui, MaterialSegmentIcons icons, bool selected, bool snap, bool expressive)
    {
        if (icons.Fixed)
            return new(1, 1, 0, 1);
        if (!icons.HasIcon)
            return default;

        var now = ui.GetTime();
        var damping = expressive ? .6 : .9;
        var stiffness = expressive ? 800 : 1400;
        var entering = false;
        var activeOpacity = 0f;
        var inactiveOpacity = 0f;
        var scale = 1f;
        var hasSlot = selected;
        if (icons.HasInactive)
        {
            // Keep the icon slot while either side still contributes to the crossfade.
            var mix = Math.Clamp(_fade.Advance(now, selected ? 1 : 0, snap, 1, 1600, .01, .5), 0, 1);
            activeOpacity = icons.HasActive ? mix : 0;
            inactiveOpacity = 1 - mix;
            hasSlot = icons.HasActive || !selected || inactiveOpacity > 0;
        }
        else if (selected)
        {
            if (!_initialized || snap)
                _enterTime = double.NegativeInfinity;
            else if (!_selected || now < _enterTime)
                _enterTime = now;

            activeOpacity = 1;
            if (!double.IsNegativeInfinity(_enterTime))
            {
                var elapsed = now - _enterTime;
                var spatial = (expressive ? ExpressiveSpatial : StandardSpatial).Sample(-1, 0, elapsed);
                var effect = DefaultEffects.Sample(-1, 0, elapsed);
                entering = Unsettled(spatial) || Unsettled(effect);
                if (entering)
                {
                    scale = (float)Math.Max(0, 1 + spatial.Position);
                    activeOpacity = (float)Math.Clamp(1 + effect.Position, 0, 1);
                }
                else
                    _enterTime = double.NegativeInfinity;
            }
        }
        _initialized = true;
        _selected = selected;

        var label = _label.Advance(now, hasSlot ? 1 : 0, snap, damping, stiffness, .01, .5);
        if (!snap && (entering || !_label.Settled || !_fade.Settled))
            ui.RequestFrameAt(now + 1d / 60);
        return new(label, activeOpacity, inactiveOpacity, scale);
    }

    private static bool Unsettled((double Position, double Velocity) sample) =>
        Math.Abs(sample.Position) >= .01 || Math.Abs(sample.Velocity) >= .5;
}
