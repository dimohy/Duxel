using Duxel.Core;

namespace Duxel.Material3;

public enum Material3SearchBarValue { Collapsed, Expanded }

internal enum MaterialSearchPresentation { FullScreen, Contained, Docked, DockedWithGap }

/// <summary>Coordinates one collapsed search input and its expanded search surface.</summary>
public sealed class Material3SearchBarState
{
    private readonly UiState<Material3SearchBarValue> _target;
    private MaterialEffectsSpring _spatial;
    private MaterialEffectsSpring _resultSlide;
    private UiFloatTransition _content;
    private bool _opening;
    private double? _fadeStartsAt;
    private object? _motionContext;
    private (object Context, int Frame, UiRect Bounds)? _anchor;
    private bool _touchInteraction;
    private bool _focusResults;
    private readonly UiTextInputPositionMemory _inputPosition = new();

    public Material3SearchBarState() : this(Material3SearchBarValue.Collapsed) { }

    public Material3SearchBarState(Material3SearchBarValue initialValue)
    {
        if (!Enum.IsDefined(initialValue))
            throw new ArgumentOutOfRangeException(nameof(initialValue));
        _target = new(initialValue);
        ContentOpacity = Progress = initialValue == Material3SearchBarValue.Expanded ? 1 : 0;
        ResultSlide = Progress;
    }

    public Material3SearchBarValue TargetValue => _target.Value;
    public Material3SearchBarValue CurrentValue => Progress <= .02f
        ? Material3SearchBarValue.Collapsed : Material3SearchBarValue.Expanded;
    public float Progress { get; private set; }
    public bool IsAnimating { get; private set; }
    internal float ContentOpacity { get; private set; }
    internal float ResultSlide { get; private set; }

    public void Expand() => _target.Value = Material3SearchBarValue.Expanded;
    public void Collapse()
    {
        _focusResults = false;
        _target.Value = Material3SearchBarValue.Collapsed;
    }

    internal bool RestoreTriggerFocus => !_touchInteraction;
    internal void ResetInputNavigation() => _touchInteraction = false;
    internal UiTextInputNavigation CreateInputNavigation(UiBinding<string> binding) => new(ActivateInput, binding, _inputPosition);

    internal void ActivateInput(UiTextInputActivation activation)
    {
        if (activation != UiTextInputActivation.TextGrowth)
            _touchInteraction = activation == UiTextInputActivation.Touch;
        if (TargetValue == Material3SearchBarValue.Collapsed)
            Expand();
        else if (activation == UiTextInputActivation.Down)
            _focusResults = true;
    }

    internal bool TakeResultsFocusRequest()
    {
        var requested = _focusResults;
        _focusResults = false;
        return requested;
    }

    internal void TrackAnchor(UiControlContext context, UiRect bounds)
        => _anchor = (context.LayoutMeasurementKey.Resources, context.LayoutFrame, bounds);

    internal UiRect? GetAnchor(UiControlContext context)
        => _anchor is { } anchor && ReferenceEquals(anchor.Context, context.LayoutMeasurementKey.Resources) &&
            anchor.Frame >= context.LayoutFrame - 1 ? anchor.Bounds : null;

    internal void Advance(UiImmediateContext ui, bool reducedMotion, MaterialSearchPresentation presentation)
    {
        var context = new UiControlContext(ui);
        var resources = context.LayoutMeasurementKey.Resources;
        var now = ui.GetTime();
        var opening = TargetValue == Material3SearchBarValue.Expanded;
        var instant = reducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
        var expressive = Material3Theme.IsExpressive(context.Theme);
        var useFastSpring = presentation == MaterialSearchPresentation.Contained ||
            presentation == MaterialSearchPresentation.DockedWithGap && !opening;
        var damping = expressive ? useFastSpring ? .6 : .8 : .9;
        var fast = expressive ? 800 : 1400;
        var standard = expressive ? 380 : 700;
        var slow = expressive ? 200 : 300;
        var stiffness = presentation switch
        {
            MaterialSearchPresentation.Contained => fast,
            MaterialSearchPresentation.DockedWithGap => opening ? standard : fast,
            _ => opening ? slow : standard
        };
        if (!ReferenceEquals(resources, _motionContext))
        {
            _motionContext = resources;
            _spatial.Reset(Progress, now, damping, stiffness);
            _resultSlide.Reset(ResultSlide, now);
            _content.Reset(Progress);
            _opening = Progress == 1;
            _fadeStartsAt = null;
        }
        Progress = Math.Clamp(_spatial.Advance(now, opening ? 1 : 0, instant, damping, stiffness, .001, .02), 0, 1);
        IsAnimating = !_spatial.Settled;
        if (presentation == MaterialSearchPresentation.DockedWithGap)
        {
            // The result slide starts once the expanding surface has space to reveal it.
            ResultSlide = Math.Clamp(_resultSlide.Advance(now, opening && Progress > .1f ? 1 : 0,
                instant, damping, stiffness, .001, .02), 0, 1);
            IsAnimating |= !_resultSlide.Settled;
        }
        if (IsAnimating)
            ui.RequestFrameAt(now + 1d / 60);
        if (presentation is not (MaterialSearchPresentation.Contained or MaterialSearchPresentation.DockedWithGap))
            return;
        if (_opening != opening)
        {
            _opening = opening;
            _fadeStartsAt = opening && !instant && ContentOpacity < 1 ? now + .05 : null;
            if (_fadeStartsAt.HasValue)
                _content.Reset(ContentOpacity);
        }
        var curve = opening ? new UiCubicBezier(.3f, 0, 1, 1) : new UiCubicBezier(0, 0, 0, 1);
        var options = new UiTransitionOptions(.1, ReducedMotion: instant) { Curve = curve };
        if (_fadeStartsAt is { } fadeStart)
        {
            if (!instant && now < fadeStart)
            {
                ui.RequestFrameAt(fadeStart);
                return;
            }
            _fadeStartsAt = null;
            if (!instant)
                _content.Update(1, fadeStart, options);
        }
        var content = ui.AnimateFloatFrame(ref _content, opening ? 1 : 0, options);
        ContentOpacity = content.Value;
        IsAnimating |= content.Running;
    }
}
