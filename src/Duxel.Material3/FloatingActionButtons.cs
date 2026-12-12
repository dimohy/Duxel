using Duxel.Core;

namespace Duxel.Material3;

/// <summary>FAB shadow elevation for each interaction. The resting value also controls surface tint.</summary>
[UiDslOptions]
public sealed record Material3FabElevation(float Resting = 6, float Pressed = 6, float Focused = 6, float Hovered = 8)
{
    public static Material3FabElevation Lowered { get; } = new(1, 1, 1, 3);
    public static Material3FabElevation BottomAppBar { get; } = new(0, 0, 0, 0);
}

/// <summary>Customizes a FAB surface and its decorative content. The button owns the supplied widgets.</summary>
[UiDslOptions]
public sealed record Material3FabOptions(Material3Symbol? Symbol = null, UiWidget? Icon = null, UiWidget? Content = null,
    float? CornerRadius = null, Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null,
    UiColor? ContainerColor = null, UiColor? ContentColor = null, Material3FabElevation? Elevation = null,
    UiInteractionSource? InteractionSource = null, UiBinding<bool>? Expanded = null, bool ReducedMotion = false)
{
    /// <summary>Minimum reserved input size in layout units. Zero uses the visual size.</summary>
    [UiDslOptions]
    public float MinimumTargetSize { get; init; } = 48;

    /// <summary>Use the extended FAB's text or content without a leading icon.</summary>
    [UiDslOptions]
    public bool TextOnly { get; init; }
}

public static partial class Material
{
    public static UiWidget FloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<RegularFab>(false), symbol, null);

    public static UiWidget FloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<RegularFab>(false), null, options ?? throw new ArgumentNullException(nameof(options)));

    public static UiWidget SmallFloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<SmallFab>(false), symbol, null);

    public static UiWidget SmallFloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<SmallFab>(false), null, options ?? throw new ArgumentNullException(nameof(options)));

    public static UiWidget MediumFloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<MediumFab>(false), symbol, null);

    public static UiWidget MediumFloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<MediumFab>(false), null, options ?? throw new ArgumentNullException(nameof(options)));

    public static UiWidget LargeFloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<LargeFab>(false), symbol, null);

    public static UiWidget LargeFloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<LargeFab>(false), null, options ?? throw new ArgumentNullException(nameof(options)));

    public static UiWidget ExtendedFloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<RegularFab>(true), symbol, null);

    public static UiWidget ExtendedFloatingActionButton(string label, Action onClick)
        => ExtendedFloatingActionButton(label, onClick, TextOnlyFabOptions);

    public static UiWidget ExtendedFloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<RegularFab>(true), null, options ?? throw new ArgumentNullException(nameof(options)));

    public static UiWidget SmallExtendedFloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<SmallFab>(true), symbol, null);

    public static UiWidget SmallExtendedFloatingActionButton(string label, Action onClick)
        => SmallExtendedFloatingActionButton(label, onClick, TextOnlyFabOptions);

    public static UiWidget SmallExtendedFloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<SmallFab>(true), null, options ?? throw new ArgumentNullException(nameof(options)));

    public static UiWidget MediumExtendedFloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<MediumFab>(true), symbol, null);

    public static UiWidget MediumExtendedFloatingActionButton(string label, Action onClick)
        => MediumExtendedFloatingActionButton(label, onClick, TextOnlyFabOptions);

    public static UiWidget MediumExtendedFloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<MediumFab>(true), null, options ?? throw new ArgumentNullException(nameof(options)));

    public static UiWidget LargeExtendedFloatingActionButton(string label, Material3Symbol symbol, Action onClick)
        => CreateFab(label, onClick, FabMetrics.For<LargeFab>(true), symbol, null);

    public static UiWidget LargeExtendedFloatingActionButton(string label, Action onClick)
        => LargeExtendedFloatingActionButton(label, onClick, TextOnlyFabOptions);

    public static UiWidget LargeExtendedFloatingActionButton(string label, Action onClick, Material3FabOptions options)
        => CreateFab(label, onClick, FabMetrics.For<LargeFab>(true), null, options ?? throw new ArgumentNullException(nameof(options)));

    private const float FabRestingElevation = 6;
    private const float FabMinimumTargetSize = 48;
    private static readonly UiBoxShadowOptions FabRestingShadow = MaterialSurfaceShadow(FabRestingElevation);
    private static readonly Material3FabElevation DefaultFabElevation = new();
    private static readonly Material3FabOptions TextOnlyFabOptions = new() { TextOnly = true };

    private static UiWidget CreateFab(string label, Action onClick, FabMetrics metrics, Material3Symbol? symbol, Material3FabOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onClick);
        if (options is { } style)
        {
            if (!ValidSurfaceDimension(style.MinimumTargetSize))
                throw new ArgumentOutOfRangeException(nameof(options), "The minimum FAB target size must be finite and nonnegative.");
            if (style.CornerRadius is { } radius && !ValidSurfaceDimension(radius))
                throw new ArgumentOutOfRangeException(nameof(options), "The corner radius must be finite and nonnegative.");
            if (style.Polygon is not null && (style.Corners is not null || style.CornerRadius.HasValue)
                || style.Corners is not null && style.CornerRadius.HasValue)
                throw new ArgumentException("Specify one FAB outline.", nameof(options));
            style.Corners?.Validate();
            if (style.Elevation is { } depth && (!ValidSurfaceDimension(depth.Resting) || !ValidSurfaceDimension(depth.Pressed)
                || !ValidSurfaceDimension(depth.Focused) || !ValidSurfaceDimension(depth.Hovered)))
                throw new ArgumentOutOfRangeException(nameof(options), "FAB elevations must be finite and nonnegative.");
            if (style.Symbol.HasValue && style.Icon is not null || !metrics.Extended && style.Content is not null &&
                (style.Icon is not null || style.Symbol.HasValue))
                throw new ArgumentException("The FAB has more than one widget for the same content slot.", nameof(options));
            if (style.TextOnly && (!metrics.Extended || style.Icon is not null || style.Symbol.HasValue))
                throw new ArgumentException("Text-only FAB content requires an extended size and no leading icon.", nameof(options));
            if (style.Expanded is not null && (!metrics.Extended || style.TextOnly ||
                style.Content is not null && style.Icon is null && !style.Symbol.HasValue))
                throw new ArgumentException("An expandable FAB needs an extended size and an icon.", nameof(options));
            if (style.Content is not null && ReferenceEquals(style.Content, style.Icon))
                throw new ArgumentException("The icon and content need distinct widgets.", nameof(options));
        }

        symbol ??= options?.Symbol;
        if (symbol is null && options?.Icon is null && options?.Content is null && options?.TextOnly != true)
            symbol = Material3Symbol.Add;
        return new FabActionButton(label, onClick, metrics, symbol.HasValue ? Symbol(symbol.Value) : default, options);
    }

    private static UiRect CenterFabFace(UiRect target, UiVector2 face, float minimum)
    {
        var reservedX = MathF.Max(0, MathF.Min(minimum, target.Width) - face.X);
        var reservedY = MathF.Max(0, MathF.Min(minimum, target.Height) - face.Y);
        return new(target.X + reservedX * .5f, target.Y + reservedY * .5f, target.Width - reservedX, target.Height - reservedY);
    }

    private readonly record struct FabMetrics(float Edge, float Radius, float Icon, bool Extended = false,
        float ExpandedWidth = 0, float Start = 0, float End = 0, float Gap = 0,
        Material3TextStyle TextStyle = Material3TextStyle.LabelLarge, bool BaselineExtended = false)
    {
        internal float ContentStart => BaselineExtended ? 20 : Start;
        internal float ContentEnd => BaselineExtended ? 20 : End;

        internal static FabMetrics For<TSize>(bool extended) where TSize : IFabSize
        {
            if (!extended)
                return new(TSize.Size, TSize.Shape, TSize.Icon);
            return TSize.Size switch
            {
                40 => new(56, 16, 24, true, 56, 16, 16, 8, Material3TextStyle.TitleMedium),
                80 => new(80, 20, 28, true, 80, 26, 26, 12, Material3TextStyle.TitleLarge),
                96 => new(96, 28, 32, true, 96, 28, 28, 16, Material3TextStyle.HeadlineSmall),
                _ => new(56, 16, 24, true, 80, 16, 20, 12, BaselineExtended: true)
            };
        }
    }

    private sealed class FabActionButton : MaterialPressButton<FabActionPresentation>
    {
        private static readonly UiCubicBezier ElevationIn = new(.4, 0, .2, 1);
        private static readonly UiCubicBezier ElevationOut = new(.4, 0, .6, 1);
        private static readonly UiInteraction[] ElevationKinds = [UiInteraction.Hover, UiInteraction.Focus, UiInteraction.Press];

        private readonly FabMetrics _metrics;
        private readonly Material3FabOptions? _options;
        private readonly Material3FabElevation _elevations;
        private readonly UiControlInteraction? _interactionSource;
        private UiBoxShadow? _contourShadow;
        private UiPaintGroup? _labelFade;
        private bool _toolbarVibrant;
        private UiColor? _toolbarContainer, _toolbarContent;
        private MaterialEffectsSpring _width, _alpha;
        private WeakReference<UiImmediateContext>? _expansionContext;
        private int _expansionFrame;
        private FabExpansion _expansion;
        private UiFloatTransition _elevation;
        private UiTransitionOptions _elevationTiming = new(.12) { Curve = ElevationIn };
        private MaterialInteractionOrder _elevationOrder;

        internal FabActionButton(string label, Action action, FabMetrics metrics, UiMenuIcon symbol, Material3FabOptions? options)
            : base(label, action)
        {
            (_metrics, _options) = (metrics, options);
            _elevations = options?.Elevation ?? DefaultFabElevation;
            _elevation = new(_elevations.Resting);
            if (options?.Content is { } content)
                ValidateOwnedChild("content", content);
            if (options?.Icon is { } icon)
                ValidateOwnedChild("icon", icon);
            if (options?.Content is { } child)
                OwnChild("content", child);
            if (options?.Icon is { } iconChild)
                OwnChild("icon", iconChild);
            if (options?.InteractionSource is { } source)
                _interactionSource = new(source, RequestFrame);
            Content = new(symbol, IconOnly: !metrics.Extended || options?.Content is not null);
        }

        internal override bool AllowsVisualOverflow => true;
        internal void SetToolbarColors(bool vibrant, UiColor? container, UiColor? content)
            => (_toolbarVibrant, _toolbarContainer, _toolbarContent) = (vibrant, container, content);
        internal float VisibilityPaintOutset => 1 + 5 * MathF.Min(24,
            MathF.Max(MathF.Max(_elevations.Resting, _elevations.Hovered), MathF.Max(_elevations.Pressed, _elevations.Focused)));
        protected override bool CanRetainMeasurement => _options is null ||
            _options.Expanded is null && _options.Content is null && _options.Icon is null;

        private bool Reduced(UiImmediateContext ui) => _options?.ReducedMotion == true ||
            ui.HostPrefersReducedMotion || ui.ButtonTheme.ForcedColors.HasValue;

        internal UiControlTypographyScope BeginLabel(UiControlContext context, bool hasText)
            => _metrics.TextStyle switch
            {
                Material3TextStyle.TitleMedium => context.BeginTypography<UiMediumTypeface, TitleMediumScale>(hasText),
                Material3TextStyle.TitleLarge => context.BeginTypography<UiRegularTypeface, TitleLargeScale>(hasText),
                Material3TextStyle.HeadlineSmall => context.BeginTypography<UiRegularTypeface, HeadlineSmallScale>(hasText),
                _ => context.BeginTypography<UiMediumTypeface, LabelLargeScale>(hasText)
            };

        private readonly record struct FabExpansion(bool Expanded, float Width, float Alpha, bool Animating);

        private FabExpansion SampleExpansion(UiImmediateContext ui)
        {
            if (_options?.Expanded is not { } expanded)
                return new(true, 1, 1, false);
            var frame = ui.GetFrameCount();
            if (_expansionContext is { } reference && reference.TryGetTarget(out var previous) && ReferenceEquals(previous, ui))
            {
                // A binding may change while processing input after this frame's layout.
                if (_expansionFrame == frame)
                    return _expansion;
            }
            else
            {
                (_expansionContext ??= new(ui)).SetTarget(ui);
                _width = _alpha = default;
            }

            var target = expanded.Value ? 1f : 0f;
            var now = ui.GetTime();
            var theme = ui.ButtonTheme;
            var snap = Reduced(ui);
            var baselineExit = _metrics.BaselineExtended && target == 0;
            var width = _width.Advance(now, target, snap, Material3Theme.Spring(theme,
                baselineExit ? Material3SpringRole.DefaultSpatial : Material3SpringRole.FastSpatial), .001, .02);
            var alpha = _alpha.Advance(now, target, snap, Material3Theme.Spring(theme,
                _metrics.BaselineExtended && target == 1 ? Material3SpringRole.DefaultEffects : Material3SpringRole.FastEffects), .001, .02);
            _expansionFrame = frame;
            return _expansion = new(target == 1, width, Math.Clamp(alpha, 0, 1), !_width.Settled || !_alpha.Settled);
        }

        private (UiVector2 Icon, UiVector2 Label) MeasureSlots(UiControlContext context, UiVector2 textSize, bool showLabel)
        {
            var ui = context.Immediate;
            var natural = new UiBoxConstraints(0, float.PositiveInfinity, 0, float.PositiveInfinity);
            using var typography = context.BeginTextDefaults(ToTextDefaults(context.Theme, _metrics.TextStyle));
            var icon = _options?.Icon is { } customIcon
                ? ui.MeasureClippedLayoutDecoration(customIcon, natural)
                : Content.Icon.IsEmpty ? default : new UiVector2(_metrics.Icon, _metrics.Icon);
            if (!showLabel)
                return (icon, default);
            if (_options?.Content is not { } child)
                return (icon, textSize);
            return (icon, ui.MeasureClippedLayoutDecoration(child, natural));
        }

        private readonly record struct FabLayout(UiVector2 Face, UiVector2 Icon, UiVector2 Label, float VisibleLabelSpan, FabExpansion Expansion);
        private float MinimumTargetSize(UiControlContext context)
            => InteractiveLayoutSize(context, _options?.MinimumTargetSize ?? FabMinimumTargetSize);

        private FabLayout MeasureLayout(UiControlContext context, UiVector2 textSize, UiVector2 requested)
        {
            var progress = SampleExpansion(context.Immediate);
            var (icon, label) = MeasureSlots(context, textSize, progress.Expanded || progress.Animating);
            var width = MathF.Max(_metrics.Edge, MathF.Max(icon.X, label.X));
            var labelSpan = 0f;
            if (_metrics.Extended && icon.X <= 0)
                width = MathF.Max(_metrics.ExpandedWidth, label.X + _metrics.ContentStart + _metrics.ContentEnd);
            else if (_metrics.Extended)
            {
                if (_metrics.BaselineExtended)
                {
                    // The baseline FAB animates the inline label. Its padding changes with the target state.
                    labelSpan = (_metrics.Gap + label.X) * Math.Clamp(progress.Width, 0, 1);
                    var padding = progress.Expanded ? _metrics.Start + _metrics.End : 0;
                    width = MathF.Max(progress.Expanded ? _metrics.ExpandedWidth : _metrics.Edge, padding + icon.X + labelSpan);
                }
                else
                {
                    var expandedWidth = _metrics.Start + icon.X + _metrics.Gap + label.X + _metrics.End;
                    var collapsedWidth = MathF.Max(_metrics.Edge, _metrics.Start + icon.X + _metrics.End);
                    width = float.Lerp(collapsedWidth, MathF.Max(_metrics.ExpandedWidth, expandedWidth),
                        progress.Expanded || progress.Animating ? progress.Width : 0);
                }
            }
            return new(new(MathF.Max(requested.X, width), MathF.Max(requested.Y, MathF.Max(_metrics.Edge, MathF.Max(icon.Y, label.Y)))),
                icon, label, labelSpan, progress);
        }

        internal UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requested)
        {
            var face = MeasureLayout(context, textSize, requested).Face;
            var minimum = MinimumTargetSize(context);
            return new(MathF.Max(minimum, face.X), MathF.Max(minimum, face.Y));
        }

        internal void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
        {
            var ui = context.Immediate;
            var theme = context.Theme;
            var enabled = context.IsEnabled;
            var external = _interactionSource?.Update(ui, interaction, enabled) ?? UiInteraction.None;
            var flags = external | (interaction.Held ? UiInteraction.Press : UiInteraction.None)
                | (interaction.Hovered && !ui.IsTouchContact ? UiInteraction.Hover : UiInteraction.None)
                | (interaction.Focused ? UiInteraction.Focus : UiInteraction.None);
            var elevation = SampleElevation(ui, enabled && ui.IsHostWindowActive ? flags : UiInteraction.None, !enabled || Reduced(ui));
            if (!context.IsPresentationPass)
                return;

            var layout = MeasureLayout(context, textSize, Size);
            if (_options?.Expanded is { } expanded)
            {
                if (layout.Expansion.Animating || expanded.Value != layout.Expansion.Expanded)
                    ui.RequestFrameAt(ui.GetTime() + UiTransitionOptions.DefaultFrameIntervalSeconds);
                if (!layout.Expansion.Animating)
                {
                    _labelFade?.Dispose();
                    _labelFade = null;
                }
            }
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            bounds = CenterFabFace(bounds, layout.Face, MinimumTargetSize(context));
            var colors = Material3Theme.Colors(theme);
            var defaultContainer = (_toolbarVibrant ? colors.TertiaryContainer : null) ?? colors.PrimaryContainer;
            var defaultInk = (_toolbarVibrant ? colors.OnTertiaryContainer : null) ?? colors.OnPrimaryContainer;
            var ownContainer = _options?.ContainerColor;
            var fill = ownContainer ?? _toolbarContainer ?? defaultContainer;
            var ink = _options?.ContentColor ?? (ownContainer is { } custom
                ? SurfaceContentColor(colors, custom, context.TextDefaults.Color ?? theme.Text)
                : _toolbarContent ?? defaultInk);
            var tonal = AddSurfaceElevation(ui, _elevations.Resting);
            using var tonalScope = ui.BeginSurfaceTonalScope(tonal);
            fill = ElevatedSurfaceColor(colors, fill, tonal);
            var border = 0f;
            if (theme.ForcedColors is { } forced)
            {
                var highlight = enabled && (interaction.Held || interaction.Hovered);
                fill = highlight ? forced.Highlight : forced.ButtonFace;
                ink = !enabled ? forced.GrayText : highlight ? forced.HighlightText : forced.ButtonText;
                border = 1;
            }
            else if (!enabled)
            {
                fill = Material3Theme.WithOpacity(colors.OnSurface, .12f);
                ink = Material3Theme.WithOpacity(colors.OnSurface, .38f);
            }

            var size = new UiVector2(bounds.Width, bounds.Height);
            var polygon = _options?.Polygon?.Outline;
            var shapes = Material3Theme.Shapes(theme);
            var themeShape = polygon is not null || _options?.Corners is not null || _options?.CornerRadius is not null ? null
                : _metrics.Edge switch
                {
                    40 => shapes?.Medium,
                    80 => shapes?.LargeIncreased,
                    96 => shapes?.ExtraLarge,
                    _ => shapes?.Large
                };
            var corners = _options?.Corners?.Resolve(size, context.RightToLeft) ?? themeShape?.Resolve(size, context.RightToLeft);
            var cutCorners = themeShape?.CutCorners == true;
            var radius = polygon is not null || corners is { Uniform: false }
                ? 0 : corners?.TopLeft ?? _options?.CornerRadius ?? _metrics.Radius;
            var shape = new UiRoundedSurfaceStyle(fill, ink, radius, default, default, RoundBottomCorners: true,
                BorderColor: ink, BorderWidth: border, Polygon: polygon,
                Corners: cutCorners || corners is { Uniform: false } ? corners : null, CutCorners: cutCorners);
            if (enabled && !theme.ForcedColors.HasValue && elevation > 0)
            {
                var shadow = elevation == FabRestingElevation ? FabRestingShadow : MaterialSurfaceShadow(elevation);
                if (shape.Polygon is not null || shape.Corners.HasValue)
                {
                    (_contourShadow ??= new(shadow)).Options = shadow;
                    shape.PaintShadow(context, bounds, _contourShadow);
                }
                else
                    context.SoftBoxShadow(shadow, bounds, shape.FitRadius(bounds));
            }
            shape.Paint(context, bounds);
            PaintShapedButtonFeedback(context with { ReducedToggleMotion = Reduced(ui) }, bounds, shape, ink, interaction, external,
                useFocusRing: false);
            using var clip = context.Clip(bounds);
            using var outline = _options?.Content is not null || _options?.Icon is not null ? shape.ClipContents(context, bounds) : default;
            PaintContents(context, bounds, layout, text, textSize, ink, interaction);
        }

        private float SampleElevation(UiImmediateContext ui, UiInteraction flags, bool reduced)
        {
            var previous = _elevationOrder.Current;
            var current = _elevationOrder.Update(flags & (UiInteraction.Hover | UiInteraction.Focus | UiInteraction.Press), ElevationKinds);
            if (previous != current)
                _elevationTiming = current != UiInteraction.None
                    ? new(.12) { Curve = ElevationIn }
                    : new(previous == UiInteraction.Hover ? .12 : .15) { Curve = ElevationOut };
            var target = current switch
            {
                UiInteraction.Press => _elevations.Pressed,
                UiInteraction.Focus => _elevations.Focused,
                UiInteraction.Hover => _elevations.Hovered,
                _ => _elevations.Resting
            };
            return ui.AnimateFloat(ref _elevation, target, _elevationTiming with { ReducedMotion = reduced });
        }

        private void PaintContents(UiControlContext context, UiRect bounds, FabLayout layout, string text, UiVector2 textSize, UiColor ink,
            UiButtonInteraction interaction)
        {
            var icon = layout.Icon;
            var label = layout.Label;
            if (icon.X == 0)
            {
                var padding = _metrics.Extended ? _metrics.ContentStart + _metrics.ContentEnd : 0;
                var labelSpace = MathF.Max(0, bounds.Width - padding);
                var contentBounds = Centered(bounds, label with { X = MathF.Min(label.X, labelSpace) });
                using var textClip = context.Clip(new(bounds.X + padding * .5f, bounds.Y, labelSpace, bounds.Height));
                if (_options?.Content is { } content)
                    PaintLabel(context, content, contentBounds, ink);
                else if (_metrics.Extended && labelSpace > 0)
                    context.TypographyButtonText(text, contentBounds, textSize, ink);
                return;
            }
            var center = MathF.Max(0, (bounds.Width - icon.X) * .5f);
            var start = !_metrics.Extended ? center
                : _metrics.BaselineExtended && !layout.Expansion.Expanded
                    ? MathF.Max(0, center - layout.VisibleLabelSpan * .5f)
                    : _metrics.Start;
            var iconBounds = Slot(bounds, start, icon, context.RightToLeft);
            if (_options?.Icon is { } widget)
                PaintLabel(context, widget, iconBounds, ink);
            else
                Content.Icon.Paint(context, iconBounds, ink, interaction);

            var alpha = layout.Expansion.Alpha;
            if (!_metrics.Extended || label.X <= 0 || alpha <= 0)
                return;
            var span = layout.VisibleLabelSpan - _metrics.Gap;
            if (_metrics.BaselineExtended && span <= 0)
                return;
            var labelBounds = Slot(bounds, start + icon.X + _metrics.Gap, label, context.RightToLeft);
            using var labelClip = _metrics.BaselineExtended && span < label.X
                ? context.Clip(Slot(bounds, start + icon.X + _metrics.Gap, label with { X = span }, context.RightToLeft))
                : default;
            if (_options?.Content is not { } child)
                context.TypographyButtonText(text, labelBounds, textSize, Material3Theme.WithOpacity(ink, alpha));
            else if (alpha >= 1)
                PaintLabel(context, child, labelBounds, ink);
            else
                context.Immediate.PaintInteractiveContent(_labelFade ??= new(), labelBounds, alpha,
                    (Owner: this, Context: context, Child: child, Bounds: labelBounds, Ink: ink),
                    static args => args.Owner.PaintLabel(args.Context, args.Child, args.Bounds, args.Ink));
        }

        private void PaintLabel(UiControlContext context, UiWidget child, UiRect bounds, UiColor ink)
        {
            using var typography = context.BeginTextDefaults(ToTextDefaults(context.Theme, _metrics.TextStyle) with { Color = ink });
            UiMenuSlotLayout.RenderWidget(context, child, bounds, ink);
        }

        private static UiRect Centered(UiRect bounds, UiVector2 size)
            => Slot(bounds, (bounds.Width - size.X) * .5f, size, false);

        private static UiRect Slot(UiRect bounds, float start, UiVector2 size, bool rtl) =>
            new(rtl ? bounds.X + bounds.Width - start - size.X : bounds.X + start,
                bounds.Y + (bounds.Height - size.Y) * .5f, size.X, size.Y);

        protected override void OnDispose()
        {
            _interactionSource?.Dispose();
            _contourShadow?.Dispose();
            _labelFade?.Dispose();
            base.OnDispose();
        }
    }

    private readonly struct FabActionPresentation : IUiButtonPresentation
    {
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => ((FabActionButton)context.PaintOwner!).BeginLabel(context, hasText);
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
            => ((FabActionButton)context.PaintOwner!).Measure(context, textSize, requestedSize);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
            => ((FabActionButton)context.PaintOwner!).Paint(context, text, textSize, bounds, interaction);
    }
}
