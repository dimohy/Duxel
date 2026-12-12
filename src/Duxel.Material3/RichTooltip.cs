using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Lets a set of tooltips share a separate display priority within a window.</summary>
public sealed class Material3TooltipGroup
{
    internal static readonly Material3TooltipGroup Default = new();
}

/// <summary>Controls whether a tooltip is requested independently of pointer and keyboard input.</summary>
public sealed class Material3TooltipState
{
    private static long _nextRequest;
    public Material3TooltipState() : this(Material3TooltipGroup.Default) { }
    public Material3TooltipState(Material3TooltipGroup group) => Group = group ?? throw new ArgumentNullException(nameof(group));
    internal Material3TooltipGroup Group { get; }
    internal UiState<bool> Visible { get; } = new(false);
    internal UiState<long> RequestOrder { get; } = new(0);
    public bool IsVisible => Visible.Value;
    internal long GetRequestOrder() => RequestOrder.Value;
    internal void BeginShowRequest() => RequestOrder.Value = Interlocked.Increment(ref _nextRequest);
    public void Show()
    {
        BeginShowRequest();
        Visible.Value = true;
    }
    public void Dismiss() => Visible.Value = false;
}

/// <summary>Width along the popup edge and height toward the anchor, in layout units.</summary>
[UiDslOptions]
public sealed record Material3TooltipCaretSize(float Width = 16, float Height = 8)
{
    internal void Validate()
    {
        if (!float.IsFinite(Width) || Width <= 0 || !float.IsFinite(Height) || Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(Material3TooltipCaretSize));
    }
}

[UiDslOptions]
public sealed record Material3RichTooltipOptions(float MaxWidth = 320, UiPopupPosition Position = UiPopupPosition.Above,
    float Gap = 4, bool WithCaret = false, bool Persistent = false, bool EnableUserInput = true, bool FocusOnOpen = false,
    float HoverDelaySeconds = 0, float CornerRadius = 12, float ShadowElevation = 3,
    UiColor? ContainerColor = null, UiColor? ContentColor = null, UiColor? TitleContentColor = null, UiColor? ActionContentColor = null)
{
    /// <summary>Elevation added to the surrounding Material surface for tonal color and nested content.</summary>
    [UiDslOptions]
    public float TonalElevation { get; init; }

    [UiDslOptions]
    public Material3SurfaceCorners? Corners { get; init; }

    [UiDslOptions]
    public Material3TooltipCaretSize? CaretSize { get; init; }

    [UiDslOptions]
    public Material3SurfacePolygon? Polygon { get; init; }

    [UiDslOptions]
    public Material3SurfacePolygon? CaretPolygon { get; init; }

    /// <summary>Applies Material anchor placement, including flip and viewport clamping.</summary>
    [UiDslOptions]
    public Material3TooltipAnchorPosition? AnchorPosition { get; init; }

    [UiDslOptions]
    public UiPopupPositionProvider? PositionProvider { get; init; }

    /// <summary>Moves focus into the tooltip and keeps input there until dismissal.</summary>
    [UiDslOptions]
    public bool Focusable { get; init; }

    /// <summary>Marks an action in the tooltip content. An explicit action widget is recognized automatically.</summary>
    [UiDslOptions]
    public bool HasAction { get; init; }

    /// <summary>Handles outside presses and Escape. Dismiss the tooltip state to accept the request.</summary>
    [UiDslOptions]
    public Action? OnDismissRequest { get; init; }

    /// <summary>Accessible name for the action that reveals the tooltip. Null hides this action.</summary>
    [UiDslOptions]
    public string? ShowActionLabel { get; init; } = "Show tooltip";

    internal void Validate()
    {
        if (!float.IsFinite(MaxWidth) || MaxWidth <= 0 || !float.IsFinite(Gap) || Gap < 0 ||
            !float.IsFinite(HoverDelaySeconds) || HoverDelaySeconds < 0 ||
            !float.IsFinite(CornerRadius) || CornerRadius < 0 || !float.IsFinite(ShadowElevation) || ShadowElevation < 0 ||
            !float.IsFinite(TonalElevation) || TonalElevation < 0)
            throw new ArgumentOutOfRangeException(nameof(Material3RichTooltipOptions));
        Corners?.Validate();
        CaretSize?.Validate();
        Material.ValidateTooltipActionLabel(ShowActionLabel);
        if (Corners is not null && Polygon is not null)
            throw new ArgumentException("Specify corner radii or a body polygon.", nameof(Polygon));
    }
}

public static partial class Material
{
    public static UiWidget RichTooltip(string anchorLabel, string title, string text, string? actionLabel = null,
        Action? onAction = null, float width = 288)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(anchorLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(text);
        if (UiAccessibilityTree.ContainsControl(anchorLabel))
            throw new ArgumentException("The tooltip anchor label must be on one line.", nameof(anchorLabel));
        if ((actionLabel is null) != (onAction is null))
            throw new ArgumentException("The action requires both a label and a callback.", nameof(actionLabel));
        if (!float.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        return CreateRichTooltip(OutlinedButton(anchorLabel, static () => { }), Text(text, Material3TextStyle.BodyMedium),
            anchorLabel, new(), Text(title, Material3TextStyle.TitleSmall), actionLabel is null ? null : TextButton(actionLabel, onAction!),
            new(MaxWidth: width, Position: UiPopupPosition.AboveStart), fitContent: false,
            description: string.IsNullOrWhiteSpace(text) ? null : text);
    }

    public static UiWidget RichTooltip(UiWidget target, UiWidget content, string accessibleName,
        Material3TooltipState? state = null, UiWidget? title = null, UiWidget? action = null, Material3RichTooltipOptions? options = null)
    {
        ValidateTooltipContent(target, content, accessibleName);
        options ??= new();
        options.Validate();
        return CreateRichTooltip(target, content, accessibleName, state ?? new(), title, action, options);
    }

    private static UiWidget CreateRichTooltip(UiWidget target, UiWidget content, string accessibleName, Material3TooltipState state,
        UiWidget? title, UiWidget? action, Material3RichTooltipOptions options, bool fitContent = true, string? description = null)
    {
        var items = new List<UiWidget>(3);
        if (title is not null)
            items.Add(new TooltipContentSlot(title, TooltipContentRole.Title, options.TitleContentColor, top: 28, alignFirstBaseline: true));
        var simple = title is null && action is null;
        items.Add(new TooltipContentSlot(content, TooltipContentRole.Body, options.ContentColor,
            top: simple ? 4 : 24, bottom: simple ? 4 : 16, alignFirstBaseline: !simple));
        if (action is not null)
            items.Add(new TooltipContentSlot(action, TooltipContentRole.Action, options.ActionContentColor, bottom: 8, minimumHeight: 36));
        return new TooltipPopoverWidget(target, accessibleName, Dux.Column(new UiFlexOptions(), [.. items]), state,
            TooltipPopoverOptions(options.MaxWidth, options.Position, options.Gap, options.WithCaret, options.FocusOnOpen || options.Focusable,
                new(options.Persistent, options.EnableUserInput, options.HoverDelaySeconds, fitContent,
                    HasAction: action is not null || options.HasAction),
                new(options.ContainerColor, options.ContentColor, options.CornerRadius, MaterialSurfaceShadow(options.ShadowElevation),
                options.TonalElevation), options.Corners, options.CaretSize, options.Polygon, options.CaretPolygon, isPlain: false,
                MaterialTooltipPlacement.Resolve(options.PositionProvider, options.AnchorPosition), options.OnDismissRequest)
                with
                {
                    ContentPadding = new(16, 0), TooltipAnchorDescription = description, TrapFocus = options.Focusable,
                    TooltipShowActionLabel = options.EnableUserInput ? options.ShowActionLabel : null
                });
    }

    private static void ValidateTooltipContent(UiWidget target, UiWidget content, string accessibleName)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(accessibleName);
        if (UiAccessibilityTree.ContainsControl(accessibleName, false))
            throw new ArgumentException("The tooltip name must be on one line.", nameof(accessibleName));
    }

    private static UiPopoverOptions TooltipPopoverOptions(float width, UiPopupPosition position, float gap, bool withCaret, bool focusOnOpen,
        UiTooltipPopoverBehavior behavior, UiPopoverSurfaceOverrides surface, Material3SurfaceCorners? corners,
        Material3TooltipCaretSize? caretSize, Material3SurfacePolygon? polygon, Material3SurfacePolygon? caretPolygon, bool isPlain,
        UiPopupPositionProvider? positionProvider, Action? onDismissRequest,
        UiPopoverAppearance appearance = UiPopoverAppearance.Neutral)
    {
        var body = polygon?.Outline;
        var caret = caretPolygon?.Outline;
        var themeOutline = corners is null && body is null && surface.CornerRadius == (isPlain ? 4 : 12);
        var outline = new TooltipOutline(corners, body, caret, themeOutline, isPlain);
        return new UiPopoverOptions(Width: width, DisableAutoFocus: !focusOnOpen, Appearance: appearance, TriggerMode: UiPopoverTriggerMode.Hover,
            Positioning: new UiPopupPositioning { Position = position, Gap = gap,
                ArrowHeight = caretSize?.Height ?? 8, ArrowWidth = caretSize?.Width ?? 16,
                ArrowPadding = corners is null && body is null ? surface.CornerRadius : 0 },
            WithArrow: withCaret || caretSize is not null || caret is not null, MouseLeaveDelaySeconds: .12)
        {
            CloseOnFocusLeave = true,
            SurfaceRole = UiAccessibilityRole.Tooltip,
            PositionProvider = positionProvider,
            OnDismissRequest = onDismissRequest,
            TooltipBehavior = behavior,
            Viewport = UiPopoverViewport.WorkArea,
            TooltipMotion = static context => Material3Theme.TooltipMotion(context.Theme),
            SurfaceOverrides = surface with { ResolveOutline = outline.Resolve }
        };
    }

    private sealed class TooltipPopoverWidget : UiWidget
    {
        private readonly UiPopover<MaterialPopoverPresentation> _popover;
        private readonly Material3TooltipState _state;
        private UiRetainedLayout<UiVector2>? _measurement;

        internal TooltipPopoverWidget(UiWidget anchor, string label, UiWidget content, Material3TooltipState state, UiPopoverOptions options)
        {
            _state = state;
            _popover = new(anchor, label, content, options) { Open = state.Visible.Binding };
            _popover.SetTooltipGroup(state.Group, state.GetRequestOrder, state.BeginShowRequest);
            OwnChild("popover", _popover);
        }

        protected override IUiView Build(UiBuildContext context)
        {
            context.Watch(_state.Visible);
            context.Watch(_state.RequestOrder);
            return context.Child("popover", () => _popover);
        }

        protected override bool CanRetainMeasurement => CanRetainOwnedMeasurement(_popover);
        internal override void InvalidateRetainedMeasurement() => _measurement?.Invalidate();
        protected override UiVector2 MeasureContent(UiControlContext context)
            => MeasureOwnedChild(this, _popover, context, context.LayoutConstraints, ref _measurement, false);
    }

    private enum TooltipContentRole { Plain, Title, Body, Action }

    private sealed class TooltipContentSlot(UiWidget child, TooltipContentRole role, UiColor? color,
        float top = 0, float bottom = 0, float minimumHeight = 0, bool alignFirstBaseline = false)
        : UiArrangedChildrenWidget([child])
    {
        private UiTextDefaults Style(in UiTheme theme) => ToTextDefaults(theme, role switch
        {
            TooltipContentRole.Plain => Material3TextStyle.BodySmall,
            TooltipContentRole.Title => Material3TextStyle.TitleSmall,
            TooltipContentRole.Action => Material3TextStyle.LabelLarge,
            _ => Material3TextStyle.BodyMedium
        });

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var constraints = context.LayoutConstraints;
            var childConstraints = new UiBoxConstraints(0, constraints.MaxWidth, 0, MathF.Max(0, constraints.MaxHeight - bottom));
            using var defaults = context.BeginTextDefaults(Style(context.Theme) with { Color = ResolveInk(context.Theme) });
            UiTextBaselines baselines = default;
            var size = alignFirstBaseline || context.MeasuresTextBaselines
                ? context.MeasureConstrained(child, childConstraints, out baselines)
                : context.MeasureConstrained(child, childConstraints);
            var before = alignFirstBaseline ? top - baselines.First.GetValueOrDefault() : top;
            before = Math.Clamp(before, 0, MathF.Max(0, childConstraints.MaxHeight - size.Y));
            var slot = constraints.Constrain(new(size.X, MathF.Max(minimumHeight, before + size.Y + bottom)));
            bounds[0] = new(context.RightToLeft ? slot.X - size.X : 0, before, size.X, size.Y);
            context.SetMeasuredTextBaselines(baselines.Translate(before));
            return slot;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var theme = ui.GetStyle();
            var ink = ResolveInk(theme);
            using var defaults = ui.BeginTextDefaults(Style(theme) with { Color = ink });
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try { base.RenderControl(ui); }
            finally { ui.PopStyleColor(); }
        }

        private UiColor ResolveInk(in UiTheme theme)
        {
            ref readonly var colors = ref Material3Theme.Colors(theme);
            return theme.ForcedColors?.CanvasText ?? color ?? (role switch
            {
                TooltipContentRole.Plain => colors.InverseOnSurface ?? colors.Surface,
                TooltipContentRole.Action => colors.Primary,
                _ => colors.OnSurfaceVariant ?? colors.OnSurface
            });
        }
    }
}
