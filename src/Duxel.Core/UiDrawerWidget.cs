namespace Duxel.Core;

public enum UiDrawerType { Overlay, Inline }
public enum UiDrawerPosition { Start, End, Bottom }
public enum UiDrawerSize { Small, Medium, Large, Full }
internal enum UiDrawerSwipeArea { None, Viewport, Surface }
/// <summary>The title and optional owned action content in a Drawer header.</summary>
public readonly record struct UiDrawerHeader(string Title, UiWidget? Actions = null)
{
    /// <summary>Optional owned navigation content rendered above the title.</summary>
    public UiWidget? Navigation { get; init; }
}

/// <summary>The owned content and initial scrolling of a Drawer body.</summary>
public readonly record struct UiDrawerBody(UiWidget Content, bool Scroll = true);

/// <summary>Owned actions laid out in the optional footer of a Drawer.</summary>
public readonly record struct UiDrawerFooter(UiWidget[] Actions);

public readonly record struct UiDrawerOptions(UiDrawerType Type = UiDrawerType.Overlay,
    UiDrawerPosition Position = UiDrawerPosition.Start, UiDrawerSize Size = UiDrawerSize.Small,
    float? Extent = null, float? InlineCrossExtent = null, bool Modal = true, bool LightDismiss = true,
    bool ShowCloseButton = true, string CloseLabel = "Close", string? Description = null,
    bool RightToLeft = false, bool StickyHeaderFooter = true, bool MotionEnabled = true, bool Separator = false, bool ScrollBody = true)
{
    public UiDrawerOptions() : this(UiDrawerType.Overlay, UiDrawerPosition.Start, UiDrawerSize.Small,
        null, null, true, true, true, "Close", null, false, true, true, false, true) { }
    internal void Validate()
    {
        if ((uint)Type > 1 || (uint)Position > 2 || (uint)Size > 3
            || Extent is { } extent && (!float.IsFinite(extent) || extent <= 0)
            || InlineCrossExtent is { } cross && (!float.IsFinite(cross) || cross <= 0))
            throw new ArgumentOutOfRangeException(nameof(UiDrawerOptions));
        ArgumentException.ThrowIfNullOrWhiteSpace(CloseLabel);
        if (UiAccessibilityTree.ContainsControl(CloseLabel, false)
            || Description is { } text && UiAccessibilityTree.ContainsControl(text, true))
            throw new ArgumentException("Drawer accessibility text contains unsupported control characters.");
    }
    internal float ResolveExtent(float available) => MathF.Min(available, Extent ?? Size switch
    {
        UiDrawerSize.Small => 320,
        UiDrawerSize.Medium => 592,
        UiDrawerSize.Large => 940,
        _ => available
    });
}
public interface IUiDrawerPresentation : IUiSurfacePresentation
{
    static virtual UiColor? ScrollSeparator(UiControlContext context) => null;
    /// <summary>Horizontal and top space by which navigation extends into the surface padding.</summary>
    static virtual UiVector2 HeaderNavigationOutset => default;
}

internal sealed class UiDrawerInputState : UiOverlayInputState
{
    internal bool BackdropPressed, MotionEnabled, Inline, AutoFocusPending;
    internal bool RetainModalInputDuringExit;
    internal UiBoxShadow? Shadow;
    internal UiPaintGroup? SurfacePaint, BackBodyPaint, OwnedSurfacePaint;
    internal UiOwnedPopupCapturePolicy RequestedCapturePolicy;
    internal UiRect NaturalBounds;
    internal UiRect? ViewportClip;
    internal UiDrawerInlineMotion InlineMotion;
    internal UiDrawerHorizontalSwipe OverlaySwipe = new(screenSpace: true);
    internal float? OverlaySwipeReveal;
    internal UiColor BackdropColor;
    internal UiDrawerOutline? Outline;
    internal UiVector2 ClosedOffset;
    internal IUiOverlayMotion? OverlayMotion;
    internal UiDrawerBackGesture BackGesture;
    internal bool? FocusPreservingBackWithMouse;
    internal UiWindowBarAppearance? BarAppearance;
    internal (float Progress, bool FromLeft, double StartedAt)? InlineBackExit;
    internal System.Numerics.Matrix3x2 BackTransform = System.Numerics.Matrix3x2.Identity;
    internal UiOverlayMotionSample EntryFrom = new(1, 1, 0), LastMotion = new(1, 1, 1);
    internal override void PrepareOpening() => Context?.PrepareDrawerOpening(this);
    internal override void PrepareClosing() => Context?.PrepareDrawerClosing(this);
    internal override double? InteractionDeadline => null;
    internal override bool ContainsScreenPoint(UiVector2 point) => Outline is { } outline
        ? outline.ContainsPoint(point.X, point.Y) : UiWidgetClipGeometry.Contains(Bounds, point);
    internal override void CancelPendingDismissal() { }
    internal override void ResetInteraction(bool releaseResources)
    {
        BackdropPressed = false;
        OwnedSurfacePaint?.Dispose();
        OwnedSurfacePaint = null;
        Outline = null;
        BackGesture = default;
        FocusPreservingBackWithMouse = null;
        BarAppearance = null;
        InlineBackExit = null;
        BackTransform = System.Numerics.Matrix3x2.Identity;
        OverlaySwipe = new(screenSpace: true);
        OverlaySwipeReveal = null;
        if (!releaseResources)
        {
            // The inline exit still composites the last surface, which can sample the Back body.
            if (!Inline || !MotionEnabled || SurfacePaint is null)
                ReleaseBackBodyPaint();
            return;
        }
        InlineMotion.Reset();
        Shadow?.Dispose();
        Shadow = null;
        ReleaseSurfacePaint();
    }

    internal void ReleaseBackBodyPaint()
    {
        BackBodyPaint?.Dispose();
        BackBodyPaint = null;
    }

    internal void ReleaseSurfacePaint()
    {
        SurfacePaint?.Dispose();
        SurfacePaint = null;
        ReleaseBackBodyPaint();
    }
}

internal readonly record struct UiDrawerViewport(UiRect Bounds, UiRect Clip);

/// <summary>Owns an edge surface with shared focus/visibility, a scrolling body and retained header/footer slots.</summary>
public class UiDrawer<TCloseBehavior, TPresentation> : UiControlWidget
    where TCloseBehavior : IUiPointerActivationBehavior
    where TPresentation : IUiDrawerPresentation
{
    private string _title;
    private UiDrawerOptions _options;
    private readonly UiDrawerType? _fixedType;
    private readonly UiSurfaceVisibility _visibility;
    private (object Resources, int Frame, UiDrawerOptions Options, UiVector2 Natural)? _inlineMeasurement;
    internal readonly UiDrawerInputState Input = new();
    internal readonly UiSurfaceBody<TPresentation> Body;
    internal readonly UiScrollView Viewport;
    internal readonly UiWidget SurfaceViewport;
    public UiDrawer(string title, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance) : this(title, content, actions, options, identity, null)
    {
    }

    private protected UiDrawer(string title, UiWidget content, UiWidget[]? actions, UiDrawerOptions? options,
        UiWidgetIdentity identity, UiDrawerType? fixedType) : this(new UiDrawerHeader(title), content, actions, options, identity, fixedType)
    {
    }

    public UiDrawer(UiDrawerHeader header, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance) : this(header, content, actions, options, identity, null)
    {
    }

    public UiDrawer(UiDrawerHeader header, UiDrawerBody body, UiDrawerFooter? footer = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance) : this(header, body, footer, options, identity, null)
    {
    }

    private protected UiDrawer(UiDrawerHeader header, UiDrawerBody body, UiDrawerFooter? footer, UiDrawerOptions? options,
        UiWidgetIdentity identity, UiDrawerType? fixedType)
        : this(header, body.Content, footer?.Actions, (options ?? new UiDrawerOptions()) with { ScrollBody = body.Scroll }, identity, fixedType)
    {
    }

    internal UiDrawer(UiDrawerHeader header, UiWidget content, UiWidget[]? actions, UiDrawerOptions? options,
        UiWidgetIdentity identity, UiDrawerType? fixedType, Func<UiScrollView, UiWidget>? wrapViewport = null) : base(identity)
    {
        ValidateTitle(header.Title);
        ArgumentNullException.ThrowIfNull(content);
        _options = options ?? new();
        _options.Validate();
        _fixedType = fixedType;
        if (fixedType is { } type)
            _options = _options with { Type = type };
        actions = actions?.ToArray() ?? [];
        var unique = new HashSet<UiWidget>(ReferenceEqualityComparer.Instance) { content };
        ValidateOwnedChild("content", content);
        if (header.Actions is { } headerActions)
        {
            if (!unique.Add(headerActions)) throw new ArgumentException("Drawer slots cannot share a widget instance.", nameof(header));
            ValidateOwnedChild("header-actions", headerActions);
        }
        if (header.Navigation is { } navigation)
        {
            if (!unique.Add(navigation)) throw new ArgumentException("Drawer slots cannot share a widget instance.", nameof(header));
            ValidateOwnedChild("header-navigation", navigation);
        }
        for (var i = 0; i < actions.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(actions[i]);
            if (!unique.Add(actions[i])) throw new ArgumentException("Drawer slots cannot share a widget instance.", nameof(actions));
            ValidateOwnedChild(i.ToString(System.Globalization.CultureInfo.InvariantCulture), actions[i]);
        }
        _title = header.Title;
        _visibility = new(Input, RequestRebuild);
        Body = new(header.Title, content, actions, () => Close(), header.Actions, TCloseBehavior.PointerActivation, header.Navigation);
        Viewport = Dux.ScrollView(Body);
        SurfaceViewport = wrapViewport is null ? Viewport : wrapViewport(Viewport);
        OwnChild("surface", SurfaceViewport);
    }
    public string Title
    {
        get => _title;
        set
        {
            ThrowIfDisposed();
            ValidateTitle(value);
            if (_title == value) return;
            ThrowIfBuilding();
            _title = value;
            Body.Title.Text = value;
            RequestRebuild();
        }
    }
    public UiDrawerOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (_fixedType is { } fixedType && value.Type != fixedType)
                throw new ArgumentException("This drawer has a fixed hosting type.", nameof(value));
            if (_options == value) return;
            if (Input.Open && _options.Type != value.Type) throw new InvalidOperationException("Close the drawer before changing its hosting type.");
            ThrowIfBuilding();
            if (_options.Type != value.Type)
            {
                Input.InlineMotion.Reset();
                Input.ReleaseSurfacePaint();
                _inlineMeasurement = null;
            }
            _options = value;
            RequestRebuild();
        }
    }
    public UiWidget Content => Body.Content.Child;
    public UiWidget? HeaderActions => Body.HeaderActions;
    public UiWidget? HeaderNavigation => Body.HeaderNavigation;
    public ReadOnlySpan<UiWidget> Actions => Body.Actions.Children;
    public bool IsOpen => Input.Open;
    public UiBinding<bool>? Open
    {
        get => _visibility.Binding;
        set { ThrowIfDisposed(); ThrowIfBuilding(); _visibility.SetBinding(value); }
    }
    public Action<bool>? OpenChanged
    {
        get => _visibility.Changed;
        set { ThrowIfDisposed(); _visibility.Changed = value; }
    }
    public void Show() { ThrowIfDisposed(); _visibility.Show(RenderingContext?.ControlActivationOrigin); }
    public bool Close() { ThrowIfDisposed(); return _visibility.Close(); }
    protected override bool CanRetainMeasurement => false;
    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        if (Options.Type == UiDrawerType.Overlay) return default;
        var progress = Input.InlineMotion.Sample(_visibility.DesiredOpen, IsMotionEnabled(context), context.TimeSeconds);
        if (progress <= 0 && !_visibility.DesiredOpen) return default;
        var natural = InlineSize(context);
        _inlineMeasurement = (context.LayoutMeasurementKey.Resources, context.LayoutFrame, Options, natural);
        return UiDrawerInlineMotion.Allocation(natural, progress, Options.Position == UiDrawerPosition.Bottom);
    }
    internal UiVector2 InlineNaturalSize(UiControlContext context)
        => _inlineMeasurement is { } measured && ReferenceEquals(measured.Resources, context.LayoutMeasurementKey.Resources)
            && measured.Frame == context.LayoutFrame && measured.Options == Options ? measured.Natural : InlineSize(context);
    internal UiVector2 InlineSize(UiControlContext context)
    {
        var constraints = context.LayoutConstraints.Validate();
        var bottom = Options.Position == UiDrawerPosition.Bottom;
        var available = bottom ? constraints.MaxHeight : constraints.MaxWidth;
        var cross = Options.InlineCrossExtent ?? (bottom ? constraints.MaxWidth : constraints.MaxHeight);
        var extent = ResolveExtent(context, available);
        if (!float.IsFinite(extent) || !float.IsFinite(cross))
            throw new InvalidOperationException("An inline drawer requires finite axis constraints or an explicit cross extent.");
        return constraints.Constrain(bottom ? new(cross, extent) : new(extent, cross));
    }
    internal virtual float ResolveExtent(UiControlContext context, float available) =>
        Options.ResolveExtent(available);
    internal virtual UiRect ArrangeOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds) => bounds;
    internal virtual bool SlideInlineFromOutside => false;
    internal virtual bool FillOpeningOvershoot => false;
    internal virtual bool FocusInlineOnOpen => false;
    internal virtual bool PointerOnlyOverlay => false;
    internal virtual bool DismissOnOutsidePointerDown => false;
    internal virtual bool RetainModalInputDuringExit => false;
    internal virtual bool CaptureOverlayBackdropWithSurface => false;
    internal virtual UiWindowBarAppearance? WindowBars(UiColor foreground) => null;
    internal virtual bool SuspendOverlayContentInput => false;
    internal virtual UiRect GetOverlayClip(UiImmediateContext ui, UiRect hostClip) => hostClip;
    internal virtual UiRect? GetOverlayOverflowClip(UiImmediateContext ui, UiRect viewport) => null;
    internal virtual bool DismissOnEscapeRelease => false;
    internal UiDrawerSwipeArea OverlaySwipeArea { get; init; }
    internal bool OverlaySwipeWithMouse { get; init; } = true;
    internal UiDrawerViewport? HostViewport { get; set; }
    internal virtual UiRect ArrangeBackOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds, UiDrawerBackPreview preview)
        => ArrangeOverlay(ui, viewport, bounds);
    internal virtual float OverlaySurfaceScaleY(UiRect viewport, UiRect bounds, UiVector2 translation) => 1;
    internal virtual UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds) => null;
    internal virtual (UiRect Bounds, UiRoundedSurfaceStyle? Style) ArrangeOverlayShadow(
        UiRect surface, UiRoundedSurfaceStyle? style) => (surface, style);
    internal virtual UiEdgeInsets GetBodyInsets(UiControlContext context) => default;
    internal virtual UiEdgeInsets GetOverlayBodyInsets(UiControlContext context, UiRect viewport, UiRect bounds, float slideY)
        => GetBodyInsets(context);
    internal virtual UiEdgeInsets? ConsumedBodyWindowInsets => null;
    internal virtual UiDialogMetrics GetDrawerMetrics() => TPresentation.Metrics;
    internal virtual bool ShowHeaderTitle => true;
    internal virtual bool IsMotionEnabled(UiControlContext context) => Options.MotionEnabled;
    internal virtual IUiDrawerAnchorMotion? GetInlineMotion(UiControlContext context) => null;
    internal virtual IUiOverlayMotion? GetOverlayMotion(UiControlContext context) => null;
    internal virtual UiVector2 OverlayClosedOffset(UiRect viewport, UiRect natural, UiVector2 fallback) => fallback;
    internal virtual bool ShouldCloseOnEscape() => true;
    internal virtual bool ShapeDefinesOverlayHitTarget => false;
    internal virtual string? BackdropDismissLabel => null;
    internal virtual bool RestoreTriggerFocusOnClose => true;
    internal virtual bool IsAdditionalDismissKey(UiKeyEvent key) => false;
    internal virtual bool ShouldCloseOnBack() => true;
    internal virtual bool KeyboardBackTakesPriority => false;
    internal virtual bool TryHandleBack(UiImmediateContext ui) =>
        KeyboardBackTakesPriority && ui.TryDismissOverlaySoftwareKeyboard(Input);
    internal virtual UiDrawerBackMotion? PredictiveBackMotion => null;
    internal virtual UiAccessibilitySurfaceActions? SurfaceActions => null;
    internal virtual UiAccessibilityResult ApplySurfaceAction(UiAccessibilityAction action) =>
        action == UiAccessibilityAction.Invoke && SurfaceActions is { DismissLabel: not null } && Close()
            ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
    protected override void RenderControl(UiImmediateContext ui)
    {
        Input.Attach(ui);
        var (pending, origin) = _visibility.TakePending();
        ui.RenderDrawer(this, PrimaryInputId(Title), Open?.Value, pending, origin);
        if (pending == true && !Input.Open) RequestRebuild();
    }
    private static void ValidateTitle(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (UiAccessibilityTree.ContainsControl(title, false)) throw new ArgumentException("Drawer title must be single-line text.", nameof(title));
    }
    private protected override void ReleaseOwnedResources()
    {
        _visibility.Dispose();
        base.ReleaseOwnedResources();
    }
}

/// <summary>Drawer whose header close button activates on pointer release.</summary>
public class UiDrawer<TPresentation> : UiDrawer<UiReleaseButtonBehavior, TPresentation>
    where TPresentation : IUiDrawerPresentation
{
    public UiDrawer(string title, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(title, content, actions, options, identity) { }

    public UiDrawer(UiDrawerHeader header, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(header, content, actions, options, identity) { }

    public UiDrawer(UiDrawerHeader header, UiDrawerBody body, UiDrawerFooter? footer = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(header, body, footer, options, identity) { }

    private protected UiDrawer(string title, UiWidget content, UiWidget[]? actions, UiDrawerOptions? options,
        UiWidgetIdentity identity, UiDrawerType fixedType) : base(title, content, actions, options, identity, fixedType) { }

    private protected UiDrawer(UiDrawerHeader header, UiWidget content, UiWidget[]? actions, UiDrawerOptions? options,
        UiWidgetIdentity identity, UiDrawerType fixedType) : base(header, content, actions, options, identity, fixedType) { }

    private protected UiDrawer(UiDrawerHeader header, UiDrawerBody body, UiDrawerFooter? footer, UiDrawerOptions? options,
        UiWidgetIdentity identity, UiDrawerType fixedType) : base(header, body, footer, options, identity, fixedType) { }
}


/// <summary>A drawer that participates in its parent's layout and keeps the surrounding content interactive.</summary>
public class UiInlineDrawer<TPresentation> : UiDrawer<TPresentation> where TPresentation : IUiDrawerPresentation
{
    public UiInlineDrawer(string title, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(title, content, actions, options, identity, UiDrawerType.Inline)
    {
    }

    public UiInlineDrawer(UiDrawerHeader header, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(header, content, actions, options, identity, UiDrawerType.Inline)
    {
    }

    public UiInlineDrawer(UiDrawerHeader header, UiDrawerBody body, UiDrawerFooter? footer = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(header, body, footer, options, identity, UiDrawerType.Inline)
    {
    }
}

/// <summary>A drawer that opens above the page and defaults to modal interaction.</summary>
public class UiOverlayDrawer<TPresentation> : UiDrawer<TPresentation> where TPresentation : IUiDrawerPresentation
{
    public UiOverlayDrawer(string title, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(title, content, actions, options, identity, UiDrawerType.Overlay)
    {
    }

    public UiOverlayDrawer(UiDrawerHeader header, UiWidget content, UiWidget[]? actions = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(header, content, actions, options, identity, UiDrawerType.Overlay)
    {
    }

    public UiOverlayDrawer(UiDrawerHeader header, UiDrawerBody body, UiDrawerFooter? footer = null, UiDrawerOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(header, body, footer, options, identity, UiDrawerType.Overlay)
    {
    }
}
