using Duxel.Core;

namespace Duxel.Material3;

[UiDslOptions]
public sealed record Material3CardColors(UiColor? Container = null, UiColor? Content = null,
    UiColor? DisabledContainer = null, UiColor? DisabledContent = null);

[UiDslOptions]
public sealed record Material3CardElevation(float Resting = 0, float Pressed = 0, float Focused = 0,
    float Hovered = 0, float Dragged = 0, float Disabled = 0);

[UiDslOptions]
public sealed record Material3CardOptions(Material3CardColors? Colors = null, Material3CardElevation? Elevation = null,
    float CornerRadius = 12, Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null,
    Material3SurfaceBorder? Border = null, bool ReducedMotion = false)
{
    [UiDslOptions] public UiBinding<bool>? EnabledState { get; init; }
    [UiDslOptions] public UiEdgeInsets? Padding { get; init; }
    [UiDslOptions] public bool CutCorners { get; init; }
}

public static partial class Material
{
    public static UiWidget Card(string title, UiWidget content) => CreateCard(title, content, CardStyle.Filled);
    public static UiWidget ElevatedCard(string title, UiWidget content) => CreateCard(title, content, CardStyle.Elevated);
    public static UiWidget OutlinedCard(string title, UiWidget content) => CreateCard(title, content, CardStyle.Outlined);

    public static UiWidget Card(string title, UiWidget content, Material3CardOptions options)
        => CreateCard(title, content, CardStyle.Filled, options);
    public static UiWidget ElevatedCard(string title, UiWidget content, Material3CardOptions options)
        => CreateCard(title, content, CardStyle.Elevated, options);
    public static UiWidget OutlinedCard(string title, UiWidget content, Material3CardOptions options)
        => CreateCard(title, content, CardStyle.Outlined, options);

    public static UiWidget Card(string title, UiWidget content, Action onClick, Material3CardOptions? options = null,
        bool enabled = true, UiInteractionSource? interactionSource = null)
        => CreateCard(title, content, CardStyle.Filled, options, CardActivation(title, onClick, enabled, interactionSource));
    public static UiWidget ElevatedCard(string title, UiWidget content, Action onClick, Material3CardOptions? options = null,
        bool enabled = true, UiInteractionSource? interactionSource = null)
        => CreateCard(title, content, CardStyle.Elevated, options, CardActivation(title, onClick, enabled, interactionSource));
    public static UiWidget OutlinedCard(string title, UiWidget content, Action onClick, Material3CardOptions? options = null,
        bool enabled = true, UiInteractionSource? interactionSource = null)
        => CreateCard(title, content, CardStyle.Outlined, options, CardActivation(title, onClick, enabled, interactionSource));

    /// <summary>A filled card whose content supplies its own layout and padding.</summary>
    public static UiWidget Card(UiWidget content, Material3CardOptions? options = null)
        => CreateCard(content, CardStyle.Filled, options);
    public static UiWidget ElevatedCard(UiWidget content, Material3CardOptions? options = null)
        => CreateCard(content, CardStyle.Elevated, options);
    public static UiWidget OutlinedCard(UiWidget content, Material3CardOptions? options = null)
        => CreateCard(content, CardStyle.Outlined, options);

    /// <summary>A filled card with caller-provided content and an accessible action label.</summary>
    public static UiWidget Card(UiWidget content, string label, Action onClick, Material3CardOptions? options = null,
        bool enabled = true, UiInteractionSource? interactionSource = null)
        => CreateCard(content, CardStyle.Filled, options, CardActivation(label, onClick, enabled, interactionSource));
    public static UiWidget ElevatedCard(UiWidget content, string label, Action onClick, Material3CardOptions? options = null,
        bool enabled = true, UiInteractionSource? interactionSource = null)
        => CreateCard(content, CardStyle.Elevated, options, CardActivation(label, onClick, enabled, interactionSource));
    public static UiWidget OutlinedCard(UiWidget content, string label, Action onClick, Material3CardOptions? options = null,
        bool enabled = true, UiInteractionSource? interactionSource = null)
        => CreateCard(content, CardStyle.Outlined, options, CardActivation(label, onClick, enabled, interactionSource));

    private enum CardStyle { Filled, Elevated, Outlined }
    private static readonly Material3CardOptions DefaultCardOptions = new();
    private static readonly Material3CardElevation FilledAndOutlinedCardElevation = new(Hovered: 1, Dragged: 6);
    private static readonly Material3CardElevation RaisedCardElevation = new(1, 1, 1, 3, 8, 1);

    private static SurfaceActivation CardActivation(string title, Action onClick, bool enabled, UiInteractionSource? source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(onClick);
        return new(title, UiSurfaceInputKind.Click, enabled, null, onClick, source);
    }

    private static UiWidget CreateCard(string title, UiWidget content, CardStyle style,
        Material3CardOptions? options = null, SurfaceActivation? activation = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        return CreateCard(content, style, options, activation, title);
    }

    private static UiWidget CreateCard(UiWidget content, CardStyle style, Material3CardOptions? options,
        SurfaceActivation? activation = null, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        options ??= DefaultCardOptions;
        var levels = options.Elevation ?? (style == CardStyle.Elevated ? RaisedCardElevation : FilledAndOutlinedCardElevation);
        if (!ValidSurfaceDimension(options.CornerRadius) ||
            options.Border is { } border && !ValidSurfaceDimension(border.Width) ||
            !ValidSurfaceDimension(levels.Resting) || !ValidSurfaceDimension(levels.Pressed) ||
            !ValidSurfaceDimension(levels.Focused) || !ValidSurfaceDimension(levels.Hovered) ||
            !ValidSurfaceDimension(levels.Dragged) || !ValidSurfaceDimension(levels.Disabled))
            throw new ArgumentOutOfRangeException(nameof(options));
        options.Corners?.Validate();
        var layout = new UiContainerOptions(Padding: options.Padding ?? (title is null ? default : new UiEdgeInsets(16)),
            Constraints: activation is null ? null : new(48, float.PositiveInfinity, 48, float.PositiveInfinity)).Validate();
        var body = title is null ? content : Dux.Column(new UiFlexOptions(Spacing: 8), Text(title, 20), content);
        return new MaterialCard(body, style, options, levels, activation, layout);
    }

    private sealed class MaterialCard(UiWidget body, CardStyle style, Material3CardOptions options,
        Material3CardElevation levels, SurfaceActivation? activation, UiContainerOptions layoutOptions)
        : UiContainerBox<InteractiveBoxLayout, UiPlainContainerPresentation>(body, layoutOptions),
            IUiSurfaceInput
    {
        private static readonly UiInteraction[] ElevationKinds = [UiInteraction.Hover, UiInteraction.Focus, UiInteraction.Press, UiInteraction.Drag];
        private UiControlInteraction? _interactions;
        private MaterialRipple? _ripple;
        private UiBoxShadow? _polygonShadow;
        private MaterialInteractionOrder _order;
        private SurfaceElevationTransition _motion;
        private float? _sampledElevation;

        private bool Enabled => activation?.Enabled != false && options.EnabledState?.Value != false;
        internal override bool AllowsVisualOverflow => levels.Resting > 0 || levels.Disabled > 0 ||
            activation is not null && (levels.Pressed > 0 || levels.Focused > 0 || levels.Hovered > 0 || levels.Dragged > 0);

        string IUiSurfaceInput.Label => activation!.Label;
        bool IUiSurfaceInput.Enabled => Enabled;
        UiSurfaceInputKind IUiSurfaceInput.Kind => UiSurfaceInputKind.Click;
        bool IUiSurfaceInput.Value => false;
        void IUiSurfaceInput.Activate() => activation!.Activate();

        void IUiSurfaceInput.PaintInteraction(UiImmediateContext ui, UiControlContext context, UiRect surface,
            UiRoundedSurfaceStyle appearance, UiButtonInteraction input)
        {
            var enabled = Enabled && context.IsEnabled;
            var external = activation!.InteractionSource is { } source
                ? (_interactions ??= new(source, RequestFrame)).Update(ui, input, enabled) : UiInteraction.None;
            var forced = context.Theme.ForcedColors.HasValue;
            var flags = (input.Held ? UiInteraction.Press : UiInteraction.None) |
                (input.Hovered && !ui.IsTouchContact ? UiInteraction.Hover : UiInteraction.None) |
                (input.Focused ? UiInteraction.Focus : UiInteraction.None);
            var previous = _order.Current;
            var current = _order.Update(enabled && !forced && ui.IsHostWindowActive ? external | flags : UiInteraction.None, ElevationKinds);
            var target = forced ? 0 : !enabled ? levels.Disabled : current switch
            {
                UiInteraction.Press => levels.Pressed,
                UiInteraction.Focus => levels.Focused,
                UiInteraction.Hover => levels.Hovered,
                UiInteraction.Drag => levels.Dragged,
                _ => levels.Resting
            };
            var elevation = _motion.Sample(ui, previous, current, target, forced || !enabled || options.ReducedMotion || ui.HostPrefersReducedMotion);
            // The background precedes the child input pass. Publish another frame when its elevation changes.
            if ((_sampledElevation ?? levels.Resting) != elevation)
                ui.RequestFrameAt(ui.GetTime());
            _sampledElevation = elevation;
            MaterialRipple.Paint(ref _ripple, context, surface, appearance, appearance.Foreground, input, external,
                enabled, useFocusRing: false, reducedMotion: options.ReducedMotion);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            var enabled = Enabled && context.IsEnabled;
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var normalContainer = style switch
            {
                CardStyle.Filled => palette.SurfaceContainerHighest ?? palette.SurfaceContainer,
                CardStyle.Elevated => palette.SurfaceContainerLow ?? palette.SurfaceContainer,
                _ => palette.Surface
            };
            var normalInk = options.Colors?.Content ?? (options.Colors?.Container is { } customContainer
                ? SurfaceContentColor(in palette, customContainer, context.TextDefaults.Color ?? context.Theme.Text) : palette.OnSurface);
            var disabledContainer = style == CardStyle.Filled
                ? Material3Theme.Blend(normalContainer, palette.SurfaceVariant ?? palette.Surface, .38f)
                : palette.Surface;
            var container = enabled ? options.Colors?.Container ?? normalContainer : options.Colors?.DisabledContainer ?? disabledContainer;
            var fill = forced?.Canvas ?? ElevatedSurfaceColor(in palette, container, ui.SurfaceTonalState);
            var ink = forced is { } contrast ? enabled ? contrast.CanvasText : contrast.GrayText
                : enabled ? normalInk : options.Colors?.DisabledContent ?? Material3Theme.WithOpacity(normalInk, .38f);
            var borderColor = options.Border?.Color ?? (enabled ? palette.OutlineVariant ?? palette.Outline
                : Material3Theme.Blend(palette.SurfaceContainerLow ?? palette.SurfaceContainer, palette.Outline, .12f));
            var shadowOptions = forced.HasValue ? default : MaterialSurfaceShadow(enabled ? _sampledElevation ?? levels.Resting : levels.Disabled);
            var outline = ResolveOutline(context.Theme, layout.Surface, context.RightToLeft);
            UiBoxShadow? shadow = null;
            if (outline.Polygon is not null && shadowOptions != default && context.IsPresentationPass)
            {
                shadow = _polygonShadow ??= new(shadowOptions);
                shadow.Options = shadowOptions;
            }
            var appearance = outline with { Background = fill, Foreground = ink, Shadow = shadowOptions,
                BorderColor = borderColor, BorderWidth = options.Border?.Width ?? (forced.HasValue || style == CardStyle.Outlined ? 1 : 0) };
            using var text = ui.BeginTextDefaults(new(Color: ink));
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try { ui.RenderContainer<UiPlainContainerPresentation>(Child, layout, appearance, shadow, activation is null ? null : this, analyticShadow: true); }
            finally { ui.PopStyleColor(); }
        }

        internal UiRoundedSurfaceStyle ResolveOutline(in UiTheme theme, UiRect bounds, bool rightToLeft)
        {
            var polygon = options.Polygon?.ForDirection(rightToLeft);
            var size = new UiVector2(bounds.Width, bounds.Height);
            var radius = options.CornerRadius;
            var themeShape = polygon is null && options.Corners is null && !options.CutCorners &&
                radius == DefaultCardOptions.CornerRadius ? Material3Theme.Shapes(theme)?.Medium : null;
            var corners = options.Corners?.Resolve(size, rightToLeft) ?? themeShape?.Resolve(size, rightToLeft);
            var cutCorners = options.CutCorners || themeShape?.CutCorners == true;
            if (cutCorners && polygon is null)
                corners ??= new UiCornerRadii(radius, radius, radius, radius).Fit(size);
            return new(default, default, corners is { Uniform: true } uniform ? uniform.TopLeft : radius,
                default, default, RoundBottomCorners: true, Polygon: polygon,
                Corners: corners is { Uniform: false } || cutCorners ? corners : null, CutCorners: cutCorners);
        }

        protected override void OnDispose()
        {
            _interactions?.Dispose();
            _polygonShadow?.Dispose();
            base.OnDispose();
        }
    }
}
