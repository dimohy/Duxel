using Duxel.Core;

namespace Duxel.Material3;

public enum Material3SearchBarValue { Collapsed, Expanded }

/// <summary>The saved layout and results fade of a search bar, from zero to one.</summary>
public readonly record struct Material3SearchBarSnapshot(float Progress, float ContentProgress);

internal enum MaterialSearchPresentation { FullScreen, Contained, Docked, DockedWithGap }

/// <summary>Coordinates one collapsed search input and its expanded search surface.</summary>
public sealed partial class Material3SearchBarState
{
    private const float CollapsedThreshold = .02f;
    private static readonly Material3SearchAnimation DefaultContentFadeIn =
        new(DurationSeconds: .1, DelaySeconds: .05, Curve: new(.3, 0, 1, 1));
    private static readonly Material3SearchAnimation DefaultContentFadeOut =
        new(DurationSeconds: .1, Curve: new(0, 0, 0, 1));

    private readonly UiBinding<Material3SearchBarValue> _target;
    private readonly Material3SearchMotionOptions? _motion;
    private MaterialSearchAnimation _spatial;
    private MaterialSearchAnimation _resultSlide;
    private (float HiddenOffset, float Scale)? _resultGeometry;
    private MaterialSearchAnimation _content;
    private bool _opening;
    private Action? _requestFrame;
    private bool _snapped;
    private bool _holdContent;
    private object? _motionContext;
    private MotionSample? _motionSample;
    private bool _presentationReducedMotion;
    private (object Context, int Frame, UiRect Bounds)? _anchor;
    private bool _touchInteraction;
    private string? _resultsFocusInput;
    private readonly UiTextInputPositionMemory _inputPosition = new();

    private readonly record struct MotionSample(double Time, bool Opening, bool Instant, bool Snapped,
        Material3SearchAnimation Spatial, Material3SearchAnimation Content, MaterialSearchPresentation Presentation);

    public Material3SearchBarState() : this(Material3SearchBarValue.Collapsed) { }

    public Material3SearchBarState(Material3SearchBarValue initialValue)
        : this(initialValue, null) { }

    public Material3SearchBarState(Material3SearchBarValue initialValue, Material3SearchMotionOptions? motion)
        : this(new UiState<Material3SearchBarValue>(initialValue).Binding)
    {
        if (!Enum.IsDefined(initialValue))
            throw new ArgumentOutOfRangeException(nameof(initialValue));
        motion?.Validate();
        _motion = motion;
    }

    internal Material3SearchBarState(UiBinding<bool> expanded) : this(BindTarget(expanded)) { }

    private Material3SearchBarState(UiBinding<Material3SearchBarValue> target)
    {
        _target = target;
        ContentOpacity = LayoutProgress = target.Value == Material3SearchBarValue.Expanded ? 1 : 0;
        _opening = Progress == 1;
    }

    private static UiBinding<Material3SearchBarValue> BindTarget(UiBinding<bool> expanded)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        return new(() => expanded.Value ? Material3SearchBarValue.Expanded : Material3SearchBarValue.Collapsed,
            value => expanded.Value = value == Material3SearchBarValue.Expanded);
    }

    /// <summary>Saves the current layout and results opacity.</summary>
    public Material3SearchBarSnapshot CaptureSnapshot() => new(Progress, ContentOpacity);

    public Material3SearchBarValue TargetValue => _target.Value;
    public Material3SearchBarValue CurrentValue => Progress <= CollapsedThreshold
        ? Material3SearchBarValue.Collapsed : Material3SearchBarValue.Expanded;
    public float Progress => Math.Clamp(LayoutProgress, 0, 1);
    internal float LayoutProgress { get; private set; }
    public bool IsAnimating => _spatial.IsRunning;
    internal float ContentOpacity { get; private set; }
    internal float ResultSlideOffset { get; private set; }
    private bool SlideResultsIn => TargetValue == Material3SearchBarValue.Expanded && Progress > .1f;
    internal bool ShowsSlidingResults => _resultSlide.IsRunning || SlideResultsIn;
    internal bool IsPresentationAnimating => IsAnimating || (_motionSample?.Presentation switch
    {
        MaterialSearchPresentation.Contained => _content.IsRunning,
        MaterialSearchPresentation.DockedWithGap => _content.IsRunning || _resultSlide.IsRunning,
        _ => false
    });
    internal bool IsClosing => !_snapped && TargetValue == Material3SearchBarValue.Collapsed;
    internal bool PresentsEditor => !_openingDeferred && CurrentValue == Material3SearchBarValue.Expanded;

    public void Expand() => AnimateTo(Material3SearchBarValue.Expanded);
    public void Collapse()
    {
        _resultsFocusInput = null;
        AnimateTo(Material3SearchBarValue.Collapsed);
    }

    /// <summary>Sets the layout progress immediately and holds it until the next explicit expansion or collapse.</summary>
    /// <remarks>The independently timed content fade keeps its current target.</remarks>
    public void SnapTo(float fraction)
    {
        if (!float.IsFinite(fraction) || fraction is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(fraction));
        if (_snapped && Progress == fraction)
            return;

        FinishTransition(cancel: true);
        _snapped = true;
        _openingDeferred = false;
        LayoutProgress = fraction;
        _spatial.Reset(fraction, Math.Max(0, _motionSample?.Time ?? 0));
        if (_motionSample is { } sample)
            _motionSample = sample with { Time = double.NegativeInfinity };
        _target.Value = fraction == 1 ? Material3SearchBarValue.Expanded : Material3SearchBarValue.Collapsed;
        if (CurrentValue == Material3SearchBarValue.Collapsed)
            _resultsFocusInput = null;
        _requestFrame?.Invoke();
    }


    internal bool RestoreTriggerFocus => !_touchInteraction;
    internal void ResetInputNavigation() => _touchInteraction = false;
    internal UiTextInputNavigation CreateInputNavigation(UiBinding<string> binding, string? label)
    {
        label ??= "Suggestions available";
        if (string.IsNullOrWhiteSpace(label) || UiAccessibilityTree.ContainsControl(label, false))
            throw new ArgumentException("Invalid label.", nameof(label));
        return new(ActivateInput, binding, _inputPosition, () => PresentsEditor ? label : null);
    }

    internal void ActivateInput(UiTextInputActivation activation, string input)
    {
        if (activation != UiTextInputActivation.TextGrowth)
            _touchInteraction = activation == UiTextInputActivation.Touch;
        if (_snapped ? CurrentValue == Material3SearchBarValue.Collapsed : TargetValue == Material3SearchBarValue.Collapsed)
            Expand();
        else if (PresentsEditor)
            _resultsFocusInput = activation == UiTextInputActivation.Down ? input : null;
    }

    internal UiImmediateContext.DownwardFocusScope BeginResultsFocus(UiImmediateContext ui, UiRect input)
        => _resultsFocusInput is { } id && !IsClosing && ui.CanNavigateFromTextInput(id) && input is { Width: > 0, Height: > 0 }
            ? ui.BeginDownwardFocusSearch(input) : default;

    internal void ApplyResultsFocus(UiImmediateContext ui, UiImmediateContext.DownwardFocusScope focus)
    {
        if (_resultsFocusInput is not { } input)
            return;
        if (IsClosing || !ui.CanNavigateFromTextInput(input) ||
            focus.TryFocus() || !IsPresentationAnimating)
            _resultsFocusInput = null;
    }

    internal void TrackAnchor(UiControlContext context, UiRect surface)
    {
        if (surface.Width <= 0 || surface.Height <= 0)
            return;
        var ui = context.Immediate;
        var origin = ui.GetCursorScreenPos();
        var bounds = ui.WidgetScreenBounds(surface with { X = surface.X + origin.X, Y = surface.Y + origin.Y });
        _anchor = (context.LayoutMeasurementKey.Resources, context.LayoutFrame, bounds);
    }

    internal UiRect? GetAnchor(UiControlContext context)
        => _anchor is { } anchor && ReferenceEquals(anchor.Context, context.LayoutMeasurementKey.Resources) &&
            anchor.Frame >= context.LayoutFrame - 1 ? anchor.Bounds : null;

    internal bool HideClosingAppBarInput(UiImmediateContext ui)
    {
        if (_motionSample?.Presentation is not (MaterialSearchPresentation.FullScreen or MaterialSearchPresentation.Contained) ||
            !IsClosing || _openingDeferred || _presentationReducedMotion || ui.HostPrefersReducedMotion)
            return false;

        // The anchor paints first and can have a different theme from the expanded surface.
        return _spatial.Sample(ui.GetTime()) > CollapsedThreshold;
    }

    internal void Advance(UiImmediateContext ui, bool reducedMotion, MaterialSearchPresentation presentation,
        Material3SearchMotionOptions? surfaceMotion = null, bool sharedInput = false)
    {
        var context = new UiControlContext(ui);
        _requestFrame = ui.FrameRequestCallback;
        var resources = context.LayoutMeasurementKey.Resources;
        var now = ui.GetTime();
        var opening = TargetValue == Material3SearchBarValue.Expanded;
        UpdateOpeningComposition(ui, opening, sharedInput);
        _presentationReducedMotion = reducedMotion || context.Theme.ForcedColors.HasValue;
        var instant = _presentationReducedMotion || ui.HostPrefersReducedMotion;
        var role = presentation switch
        {
            MaterialSearchPresentation.Contained => Material3SpringRole.FastSpatial,
            MaterialSearchPresentation.DockedWithGap => opening ? Material3SpringRole.DefaultSpatial : Material3SpringRole.FastSpatial,
            _ => opening ? Material3SpringRole.SlowSpatial : Material3SpringRole.DefaultSpatial
        };
        var spatial = (opening ? surfaceMotion?.Expand ?? _motion?.Expand : surfaceMotion?.Collapse ?? _motion?.Collapse)
            ?? new Material3SearchAnimation(Spring: Material3Theme.Spring(context.Theme, role));
        var fadeIn = _snapped ? _opening : opening;
        var content = (fadeIn ? surfaceMotion?.ContentFadeIn ?? _motion?.ContentFadeIn
            : surfaceMotion?.ContentFadeOut ?? _motion?.ContentFadeOut)
            ?? (fadeIn ? DefaultContentFadeIn : DefaultContentFadeOut);
        var sample = new MotionSample(now, opening, instant, _snapped, spatial, content, presentation);
        if (ReferenceEquals(resources, _motionContext) && _motionSample == sample)
            return;
        _motionSample = sample;
        if (!ReferenceEquals(resources, _motionContext))
        {
            _motionContext = resources;
            _spatial.Reset(LayoutProgress, now);
            _resultGeometry = null;
            _resultSlide.Reset(0, now);
            ResultSlideOffset = 0;
            _content.Reset(ContentOpacity, now);
        }
        if (!_snapped)
            LayoutProgress = _spatial.Advance(ui, opening ? 1 : 0, instant, spatial);
        if (presentation == MaterialSearchPresentation.DockedWithGap && _resultGeometry is { } sliding)
            UpdateSlidingResults(ui, sliding, sample);
        if (_holdContent)
            return;
        _opening = fadeIn;
        ContentOpacity = Math.Clamp(_content.Advance(ui, fadeIn ? 1 : 0, instant, content), 0, 1);
    }

    internal void PlaceSlidingResults(UiImmediateContext ui, float fullyExpandedHeight)
    {
        if (_motionSample is not { } frame)
            return;
        var scale = ui.ContentScale;
        var hiddenOffset = MathF.Floor(fullyExpandedHeight * scale * -.5f + .5f);
        if (_resultGeometry is null)
            _resultSlide.Reset(SlideResultsIn ? 0 : MathF.Abs(hiddenOffset), frame.Time);
        _resultGeometry = (hiddenOffset, scale);
        UpdateSlidingResults(ui, _resultGeometry.Value, frame);
    }

    private void UpdateSlidingResults(UiImmediateContext ui, (float HiddenOffset, float Scale) geometry,
        MotionSample frame)
    {
        // Compose slides by an IntOffset based on half the full results height.
        var target = SlideResultsIn ? 0 : MathF.Abs(geometry.HiddenOffset);
        var distance = _resultSlide.Advance(ui, target, frame.Instant, frame.Spatial);
        var offset = distance * MathF.CopySign(1, geometry.HiddenOffset);
        ResultSlideOffset = MathF.Floor(offset + .5f) / geometry.Scale;
    }
}
