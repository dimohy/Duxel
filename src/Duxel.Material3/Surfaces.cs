using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Colors and elevation of a Material surface.</summary>
[UiDslOptions]
public sealed record Material3SurfaceOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    float TonalElevation = 0, float CornerRadius = 0, float ShadowElevation = 0,
    Material3SurfaceBorder? Border = null, Material3SurfacePolygon? Polygon = null, Material3SurfaceCorners? Corners = null)
{
    /// <summary>Uses straight cuts for the supplied corner sizes.</summary>
    [UiDslOptions] public bool CutCorners { get; init; }
}

/// <summary>A polygon that determines the fill, outline, clipping, shadow and pointer area of a surface.</summary>
[UiDslOptions]
public sealed class Material3SurfacePolygon
{
    private static readonly UiPolygon DefaultOutline = UiPolygon.Regular(6);
    private readonly bool _hasPolygon;
    private UiPolygon _outline;
    private MaterialLoadingOutline? _roundedOutline;
    private UiOutlineCubic[]? _path;
    private MaterialLoadingOutline? _loadingOutline;
    private Material3PolygonRounding? _rounding;
    private Material3SurfacePathContour[]? _contours;
    private UiPolygon? _mirrored;
    public Material3SurfacePolygon(int? sides = null, float? rotationDegrees = null, Material3SurfaceVertex[]? vertices = null)
    {
        if (vertices is not null && (sides.HasValue || rotationDegrees.HasValue))
            throw new ArgumentException("Specify regular polygon parameters or vertices.", nameof(vertices));
        _hasPolygon = vertices is not null || sides.HasValue || rotationDegrees.HasValue;
        _outline = vertices is not null ? new UiPolygon(vertices.Select(static vertex => vertex.Point))
            : _hasPolygon ? UiPolygon.Regular(sides ?? 6, rotationDegrees ?? -90) : DefaultOutline;
    }

    private Material3SurfacePolygon(UiPolygon outline) => (_hasPolygon, _outline) = (true, outline);

    public static Material3SurfacePolygon FromVertices(IEnumerable<UiVector2> vertices)
        => new(new UiPolygon(vertices));

    /// <summary>Creates a surface outline from closed line or Bézier contours.</summary>
    public static Material3SurfacePolygon FromPath(IEnumerable<UiOutlineContour> contours)
    {
        var curves = ReadPath(contours);
        return new(UiOutlinePath.FlattenCubics(curves)) { _path = SingleContour(curves) };
    }

    private static UiOutlineCubic[][] ReadPath(IEnumerable<UiOutlineContour> contours)
    {
        ArgumentNullException.ThrowIfNull(contours);
        return contours.Select(static contour => UiOutlinePath.ReadContour(contour).ToArray()).ToArray();
    }

    private static UiOutlineCubic[]? SingleContour(UiOutlineCubic[][] curves) => curves.Length == 1 ? curves[0] : null;

    /// <summary>Rounds the corners of a regular or vertex-defined polygon in normalized surface units.</summary>
    [UiDslOptions]
    public Material3PolygonRounding? Rounding
    {
        get => _rounding;
        init
        {
            if (value is null)
                return;
            if (_contours is not null || _outline.HasMultipleContours)
                throw new ArgumentException("Specify path contours or corner rounding.");
            _roundedOutline = MaterialLoadingOutline.Create(_outline.Vertices, value);
            _rounding = value;
        }
    }

    /// <summary>Closed contours whose overlaps use the even-odd rule.</summary>
    [UiDslOptions]
    public Material3SurfacePathContour[]? Contours
    {
        get => _contours?.ToArray();
        init
        {
            if (value is null)
                return;
            if (_hasPolygon || _rounding is not null)
                throw new ArgumentException("Specify contours or polygon vertices and regular parameters.");
            var curves = ReadPath(value.Select(static contour =>
                new UiOutlineContour(contour.Start.Point, contour.Segments.Select(static segment =>
                    new UiOutlineSegment(segment.End.Point, segment.Control1?.Point, segment.Control2?.Point)).ToArray())));
            _outline = UiOutlinePath.FlattenCubics(curves);
            _path = SingleContour(curves);
            _contours = value.ToArray();
        }
    }

    internal UiPolygon Outline => _roundedOutline?.FillOutline ?? _outline;
    internal bool HasMultipleContours => _outline.HasMultipleContours;
    internal MaterialLoadingOutline LoadingOutline => _roundedOutline ?? (_loadingOutline ??= _path is { } path
        ? MaterialLoadingOutline.FromPath(path, _outline.Vertices)
        : MaterialLoadingOutline.Create(_outline.Vertices));
    internal UiPolygon ForDirection(bool rightToLeft) => rightToLeft ? _mirrored ??= Outline.MirrorHorizontally() : Outline;
}

/// <summary>Normalized corner radius and smoothing for a polygon. Per-vertex values use the input vertex order.</summary>
[UiDslOptions]
public sealed record Material3PolygonRounding(float Radius = 0, float Smoothing = 0,
    Material3PolygonCorner[]? PerVertex = null);

/// <summary>Corner radius in normalized coordinates and a smoothing factor between zero and one.</summary>
[UiDslOptions]
public sealed record Material3PolygonCorner(float Radius, float Smoothing = 0);

/// <summary>A vertex given as a fraction of the surface width and height.</summary>
[UiDslOptions]
public sealed record Material3SurfaceVertex(float X, float Y)
{
    internal UiVector2 Point => new(X, Y);
}

/// <summary>Segments closed back to the starting point.</summary>
[UiDslOptions]
public sealed record Material3SurfacePathContour(Material3SurfaceVertex Start, Material3SurfacePathSegment[] Segments);

/// <summary>A line, quadratic or cubic segment according to the supplied controls.</summary>
[UiDslOptions]
public sealed record Material3SurfacePathSegment(Material3SurfaceVertex End,
    Material3SurfaceVertex? Control1 = null, Material3SurfaceVertex? Control2 = null);

/// <summary>Draws a stroke inside the surface outline. The default color follows the theme's outline.</summary>
[UiDslOptions]
public sealed record Material3SurfaceBorder(float Width = 1, UiColor? Color = null);

public static partial class Material
{
    public static UiWidget Surface(UiWidget content, float padding = 0) => Surface(content, DefaultSurface, padding);

    /// <summary>Adds this surface's tonal elevation to the elevation inherited by its content.</summary>
    public static UiWidget Surface(UiWidget content, Material3SurfaceOptions options, float padding = 0)
    {
        ArgumentNullException.ThrowIfNull(options);
        return CreateSurface(content, options, padding);
    }

    /// <summary>Runs an action when the labeled surface is activated.</summary>
    public static UiWidget Surface(string label, UiWidget content, Action onClick,
        Material3SurfaceOptions? options = null, bool enabled = true, float padding = 12,
        UiInteractionSource? interactionSource = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return CreateSurface(content, options ?? DefaultSurface, padding,
            new(label, UiSurfaceInputKind.Click, enabled, null, onClick, interactionSource));
    }

    /// <summary>Reports selection from a binding and lets the action choose the next selection.</summary>
    public static UiWidget Surface(string label, UiWidget content, UiBinding<bool> selected, Action onClick,
        Material3SurfaceOptions? options = null, bool enabled = true, float padding = 12,
        UiInteractionSource? interactionSource = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(onClick);
        return CreateSurface(content, options ?? DefaultSurface, padding,
            new(label, UiSurfaceInputKind.Select, enabled, selected, onClick, interactionSource));
    }

    /// <summary>Inverts the checked binding when the surface is activated.</summary>
    public static UiWidget Surface(string label, UiWidget content, UiBinding<bool> isChecked,
        Material3SurfaceOptions? options = null, bool enabled = true, float padding = 12,
        UiInteractionSource? interactionSource = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(isChecked);
        return CreateSurface(content, options ?? DefaultSurface, padding,
            new(label, UiSurfaceInputKind.Toggle, enabled, isChecked, null, interactionSource));
    }

    private static UiWidget CreateSurface(UiWidget content, Material3SurfaceOptions options, float padding,
        SurfaceActivation? activation = null, CollapsedSearchSurface? search = null, bool shareSearchOutline = false)
    {
        ValidateSurfaceOptions(options);
        return new SurfaceWidget(content, padding, options, activation, search, shareSearchOutline);
    }

    private static void ValidateSurfaceOptions(Material3SurfaceOptions options)
    {
        if (!ValidSurfaceDimension(options.TonalElevation) || !ValidSurfaceDimension(options.CornerRadius)
            || !ValidSurfaceDimension(options.ShadowElevation) || options.Border is { } border && !ValidSurfaceDimension(border.Width))
            throw new ArgumentOutOfRangeException(nameof(options), "Surface dimensions and elevations must be finite and nonnegative.");
        if (options.Polygon is not null && (options.Corners is not null || options.CutCorners) ||
            options.CornerRadius != 0 && (options.Polygon is not null || options.Corners is not null))
            throw new ArgumentException("Specify one surface outline.", nameof(options));
        options.Corners?.Validate();
    }

    /// <summary>Sets whether surface tint is applied within this subtree.</summary>
    public static UiWidget TonalElevationScope(UiWidget content, bool enabled)
        => new TonalElevationScopeWidget(content, enabled);

    private static readonly Material3SurfaceOptions DefaultSurface = new();
    private static bool ValidSurfaceDimension(float value) => float.IsFinite(value) && value >= 0;

    private sealed class TonalElevationScopeWidget(UiWidget content, bool enabled)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            using var scope = ui.BeginSurfaceTonalScope(ui.SurfaceTonalState with { Disabled = !enabled });
            base.RenderControl(ui);
        }
    }

    private sealed record SurfaceActivation(string Label, UiSurfaceInputKind Kind, bool Enabled,
        UiBinding<bool>? State, Action? OnClick, UiInteractionSource? InteractionSource)
    {
        internal void Activate()
        {
            if (Kind == UiSurfaceInputKind.Toggle)
                State!.Value = !State.Value;
            else
                OnClick!();
        }
    }

    private readonly record struct CollapsedSearchSurface(Material3SearchBarState? State, bool UseDockedShape = false);

    private sealed class SurfaceWidget(UiWidget content, float padding, Material3SurfaceOptions options, SurfaceActivation? activation,
        CollapsedSearchSurface? search = null, bool shareSearchOutline = false)
        : UiContainerBox<InteractiveBoxLayout, UiPlainContainerPresentation>(content,
            new(Padding: new UiEdgeInsets(padding), Constraints: activation is null ? null : new(48, float.PositiveInfinity, 48, float.PositiveInfinity))),
            IUiSurfaceInput
    {
        private UiBoxShadow? _shadow;
        private UiControlInteraction? _interactions;
        private MaterialRipple? _ripple;
        internal override bool AllowsVisualOverflow => options.ShadowElevation > 0;

        string IUiSurfaceInput.Label => activation!.Label;
        bool IUiSurfaceInput.Enabled => activation!.Enabled;
        UiSurfaceInputKind IUiSurfaceInput.Kind => activation!.Kind;
        bool IUiSurfaceInput.Value => activation?.State?.Value == true;
        bool IUiSurfaceInput.InheritsExpansionAction => true;

        void IUiSurfaceInput.Activate() => activation!.Activate();

        void IUiSurfaceInput.PaintInteraction(UiImmediateContext ui, UiControlContext context, UiRect surface,
            UiRoundedSurfaceStyle style, UiButtonInteraction interaction)
        {
            var enabled = activation!.Enabled && context.IsEnabled;
            var external = UiInteraction.None;
            if (activation.InteractionSource is { } source)
                external = (_interactions ??= new(source, RequestFrame)).Update(ui, interaction, enabled);
            MaterialRipple.Paint(ref _ripple, context, surface, style, style.Foreground, interaction, external,
                enabled, Material3Theme.UsesExpressiveMotion(context.Theme), patternedTouch: true);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            search?.State?.TrackAnchor(context, layout.Surface);
            var tonalState = AddSurfaceElevation(ui, options.TonalElevation);
            using var scope = ui.BeginSurfaceTonalScope(tonalState);
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var container = options.ContainerColor ?? (search.HasValue ? SearchContainerColor(in colors) : colors.Surface);
            var forced = theme.ForcedColors;
            var fill = forced?.Canvas ?? ElevatedSurfaceColor(in colors, container, tonalState);
            var ink = forced?.CanvasText ?? options.ContentColor ?? SurfaceContentColor(in colors, container,
                context.TextDefaults.Color ?? theme.Text);
            var shadowOptions = forced.HasValue ? default : search.HasValue ? MaterialSurfaceShadow(options.ShadowElevation)
                : UiAndroidElevationShadow.Create(options.ShadowElevation);
            var shadow = shadowOptions == default ? null : _shadow ??= new(shadowOptions);
            var size = new UiVector2(layout.Surface.Width, layout.Surface.Height);
            var corners = options.Corners?.Resolve(size, context.RightToLeft);
            var defaultPill = search.HasValue && !options.CutCorners && options.CornerRadius == 0
                && corners is null && options.Polygon is null;
            var radius = corners is { Uniform: true } uniform ? uniform.TopLeft
                : defaultPill ? MathF.Min(size.X, size.Y) * .5f : options.CornerRadius;
            if (options.CutCorners)
                corners ??= new UiCornerRadii(radius, radius, radius, radius).Fit(size);
            var highContrastOutline = search.HasValue && forced.HasValue;
            var style = new UiRoundedSurfaceStyle(fill, ink, options.CutCorners ? 0 : radius, shadowOptions, default,
                RoundBottomCorners: true, BorderColor: highContrastOutline ? forced!.Value.CanvasText : options.Border?.Color ?? colors.Outline,
                BorderWidth: highContrastOutline ? MathF.Max(1, options.Border?.Width ?? 0) : options.Border?.Width ?? 0,
                Polygon: options.Polygon?.ForDirection(context.RightToLeft && (search.HasValue || shareSearchOutline)),
                Corners: options.CutCorners || corners is { Uniform: false } ? corners : null,
                CutCorners: options.CutCorners);
            if (search is { UseDockedShape: true })
                style = ApplyDockedSearchShape(style, context, layout.Surface);
            using var text = ui.BeginTextDefaults(new(Color: ink));
            ui.PushStyleColor(UiStyleColor.Text, ink);
            using var keyboard = ui.SuppressSoftwareKeyboardRequests(search?.State is not null);
            try
            {
                ui.RenderContainer<UiPlainContainerPresentation>(Child, layout, style, shadow, activation is null ? null : this,
                    shareSurfaceOutline: search.HasValue || shareSearchOutline);
            }
            finally { ui.PopStyleColor(); }
        }

        protected override void OnDispose()
        {
            _interactions?.Dispose();
            _shadow?.Dispose();
            base.OnDispose();
        }
    }

    private static UiBoxShadowOptions MaterialSurfaceShadow(float elevation)
    {
        elevation = MathF.Min(elevation, 24);
        return elevation == 0 ? default : new(
            new(default, elevation * 1.5f, new(0, 0, 0, 31)),
            new(new(0, elevation), elevation * 2, new(0, 0, 0, 36)));
    }

    private static UiSurfaceTonalState AddSurfaceElevation(UiImmediateContext ui, float elevation)
        => ui.SurfaceTonalState with { Elevation = ui.SurfaceTonalState.Elevation + elevation };

    private static UiColor ElevatedSurfaceColor(in Material3ColorScheme colors, UiColor container, UiSurfaceTonalState state)
    {
        if (state.Disabled || state.Elevation == 0 || container != colors.Surface)
            return container;
        var opacity = MathF.Min(1, (4.5f * (float)Math.Log(state.Elevation + 1) + 2) / 100);
        var tint = colors.SurfaceTint ?? colors.Primary;
        var remaining = (container.Rgba >> 24) / 255f * (1 - opacity);
        var alpha = opacity + remaining;
        byte Blend(int shift) => (byte)MathF.Round(((byte)(tint.Rgba >> shift) * opacity +
            (byte)(container.Rgba >> shift) * remaining) / alpha);
        return new(Blend(0), Blend(8), Blend(16), (byte)MathF.Round(alpha * 255));
    }

    private static UiColor SurfaceContentColor(in Material3ColorScheme colors, UiColor container, UiColor inherited)
    {
        // AndroidX compares role values in this order when a custom scheme reuses a color.
        ReadOnlySpan<(UiColor? Background, UiColor? Foreground)> roles =
        [
            (colors.Primary, colors.OnPrimary), (colors.Secondary, colors.OnSecondary), (colors.Tertiary, colors.OnTertiary),
            (colors.Background, colors.OnBackground), (colors.Error, colors.OnError),
            (colors.PrimaryContainer, colors.OnPrimaryContainer), (colors.SecondaryContainer, colors.OnSecondaryContainer),
            (colors.TertiaryContainer, colors.OnTertiaryContainer), (colors.ErrorContainer, colors.OnErrorContainer),
            (colors.InverseSurface, colors.InverseOnSurface), (colors.Surface, colors.OnSurface),
            (colors.SurfaceVariant, colors.OnSurfaceVariant), (colors.SurfaceBright, colors.OnSurface),
            (colors.SurfaceContainer, colors.OnSurface), (colors.SurfaceContainerHigh, colors.OnSurface),
            (colors.SurfaceContainerHighest, colors.OnSurface), (colors.SurfaceContainerLow, colors.OnSurface),
            (colors.SurfaceContainerLowest, colors.OnSurface), (colors.SurfaceDim, colors.OnSurface),
            (colors.PrimaryFixed, colors.OnPrimaryFixed), (colors.PrimaryFixedDim, colors.OnPrimaryFixed),
            (colors.SecondaryFixed, colors.OnSecondaryFixed), (colors.SecondaryFixedDim, colors.OnSecondaryFixed),
            (colors.TertiaryFixed, colors.OnTertiaryFixed), (colors.TertiaryFixedDim, colors.OnTertiaryFixed),
        ];
        foreach (var role in roles)
            if (role.Background == container)
                return role.Foreground ?? inherited;
        return inherited;
    }

    private readonly struct PlainSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext context, UiRect bounds)
            => context.Frame(bounds, context.Theme.ForcedColors?.Canvas ?? Material3Theme.Colors(context.Theme).Surface, default, 0, 0);
    }
}
