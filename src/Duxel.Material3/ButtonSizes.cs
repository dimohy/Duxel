using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Material 3 expressive button container sizes.</summary>
public enum Material3ButtonSize { ExtraSmall, Small, Medium, Large, ExtraLarge }

/// <summary>The default shape of a button before it is pressed.</summary>
public enum Material3ButtonShapePreset { Round, Square }
public enum Material3ButtonCornerKind { Rounded, Cut }

/// <summary>Resting and pressed logical corners. Unspecified corners use the size's Material tokens.</summary>
[UiDslOptions]
public sealed record Material3ButtonShapes(Material3ButtonShapePreset Preset = Material3ButtonShapePreset.Round,
    Material3SurfaceCorners? Rest = null, Material3SurfaceCorners? Pressed = null)
{
    [UiDslOptions] public Material3ButtonCornerKind RestKind { get; init; }
    [UiDslOptions] public Material3ButtonCornerKind PressedKind { get; init; }
    [UiDslOptions] public Material3SurfaceCorners? Checked { get; init; }
    [UiDslOptions] public Material3ButtonCornerKind CheckedKind { get; init; }
    /// <summary>Overrides the resting corners with a closed, normalized outline.</summary>
    [UiDslOptions] public Material3SurfacePolygon? RestOutline { get; init; }
    /// <summary>Overrides the pressed corners with a closed, normalized outline.</summary>
    [UiDslOptions] public Material3SurfacePolygon? PressedOutline { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? CheckedOutline { get; init; }
}

/// <summary>Overrides the style's enabled and disabled container and content colors.</summary>
[UiDslOptions]
public sealed record Material3ButtonColors(UiColor? Container = null, UiColor? Content = null,
    UiColor? DisabledContainer = null, UiColor? DisabledContent = null);

/// <summary>Shadow elevation in layout units for each button interaction.</summary>
[UiDslOptions]
public sealed record Material3ButtonElevation(float Resting = 0, float Pressed = 0, float Focused = 0,
    float Hovered = 0, float Disabled = 0);

/// <summary>Button sizing, appearance, and decorative content.</summary>
[UiDslOptions]
public sealed record Material3ButtonOptions(Material3ButtonSize Size = Material3ButtonSize.Small,
    Material3Symbol? LeadingIcon = null, Material3Symbol? TrailingIcon = null)
{
    [UiDslOptions] public Material3ButtonShapes? Shapes { get; init; }
    [UiDslOptions] public bool ReducedMotion { get; init; }
    [UiDslOptions] public Material3ButtonColors? Colors { get; init; }
    /// <summary>Checked container and content colors for a toggle button, including its disabled state.</summary>
    [UiDslOptions] public Material3ButtonColors? CheckedColors { get; init; }
    [UiDslOptions] public Material3SurfaceBorder? Border { get; init; }
    [UiDslOptions] public Material3ButtonElevation? Elevation { get; init; }
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
    /// <summary>Optional logical start, top, end, and bottom content insets.</summary>
    [UiDslOptions] public UiEdgeInsets? ContentPadding { get; init; }
    /// <summary>Decorative content in place of the visible label. The button owns this widget and retains its accessible label.</summary>
    [UiDslOptions] public UiWidget? Content { get; init; }
    /// <summary>Uses the 36 DIP small face and compact padding on the edges carrying icons.</summary>
    [UiDslOptions] public bool PrecisionPointerSizing { get; init; }
}

public static partial class Material
{
    public static UiWidget Button(string label, Action onClick, Material3ButtonOptions options)
        => SizedButton<Filled>(label, onClick, options);
    public static UiWidget ElevatedButton(string label, Action onClick, Material3ButtonOptions options)
        => SizedButton<Elevated>(label, onClick, options);
    public static UiWidget FilledTonalButton(string label, Action onClick, Material3ButtonOptions options)
        => SizedButton<Tonal>(label, onClick, options);
    public static UiWidget OutlinedButton(string label, Action onClick, Material3ButtonOptions options)
        => SizedButton<Outlined>(label, onClick, options);
    public static UiWidget TextButton(string label, Action onClick, Material3ButtonOptions options)
        => SizedButton<TextOnly>(label, onClick, options);
    public static UiWidget ToggleButton(string label, UiBinding<bool> selected, Material3ButtonOptions options)
        => SizedToggle<Filled>(label, selected, options);
    public static UiWidget ElevatedToggleButton(string label, UiBinding<bool> selected, Material3ButtonOptions options)
        => SizedToggle<Elevated>(label, selected, options);
    public static UiWidget FilledTonalToggleButton(string label, UiBinding<bool> selected, Material3ButtonOptions options)
        => SizedToggle<Tonal>(label, selected, options);
    public static UiWidget OutlinedToggleButton(string label, UiBinding<bool> selected, Material3ButtonOptions options)
        => SizedToggle<Outlined>(label, selected, options);

    private static UiWidget SizedButton<TStyle>(string label, Action onClick, Material3ButtonOptions options, bool classic = false)
        where TStyle : IActionButtonStyle
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return new SizedActionButton<TStyle>(label, onClick, CreateButtonFace(options, toggle: false, classic));
    }

    private static UiWidget SizedToggle<TStyle>(string label, UiBinding<bool> selected, Material3ButtonOptions options)
        where TStyle : IActionButtonStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        return new SizedToggleButton<TStyle>(label, selected, CreateButtonFace(options, toggle: true, classic: false));
    }

    private static SizedButtonFace CreateButtonFace(Material3ButtonOptions options, bool toggle, bool classic)
    {
        ArgumentNullException.ThrowIfNull(options);
        var shapes = options.Shapes;
        if (shapes is not null && (shapes.Preset is not (Material3ButtonShapePreset.Round or Material3ButtonShapePreset.Square) ||
            (uint)shapes.RestKind > (uint)Material3ButtonCornerKind.Cut ||
            (uint)shapes.PressedKind > (uint)Material3ButtonCornerKind.Cut ||
            (uint)shapes.CheckedKind > (uint)Material3ButtonCornerKind.Cut))
            throw new ArgumentOutOfRangeException(nameof(options));
        shapes?.Rest?.Validate();
        shapes?.Pressed?.Validate();
        shapes?.Checked?.Validate();
        var metrics = ButtonSizeMetrics.For(options.Size);
        var padding = options.ContentPadding ?? new UiEdgeInsets(metrics.HorizontalPadding, metrics.VerticalPadding);
        if (!ValidSurfaceDimension(padding.Left) || !ValidSurfaceDimension(padding.Right) ||
            !ValidSurfaceDimension(padding.Top) || !ValidSurfaceDimension(padding.Bottom) ||
            !float.IsFinite(padding.Left + padding.Right) || !float.IsFinite(padding.Top + padding.Bottom) ||
            options.Border is { } border && !ValidSurfaceDimension(border.Width) ||
            !ValidButtonElevation(options.Elevation))
            throw new ArgumentOutOfRangeException(nameof(options), "Button padding, border, and elevations must be finite and nonnegative.");
        return new SizedButtonFace(options, new(metrics, padding,
            options.LeadingIcon is { } leading ? Symbol(leading) : default,
            options.TrailingIcon is { } trailing ? Symbol(trailing) : default), toggle, classic);
    }

    private readonly record struct ButtonSizeMetrics(float Height, float HorizontalPadding, float VerticalPadding,
        float IconSize, float IconSpacing, float SquareRadius, float PressedRadius)
    {
        // Use ButtonDefaults.contentPaddingFor, including its extra-small padding override.
        internal static ButtonSizeMetrics For(Material3ButtonSize size) => size switch
        {
            Material3ButtonSize.ExtraSmall => new(32, 12, 6, 20, 8, 12, 8),
            Material3ButtonSize.Small => new(40, 16, 10, 20, 8, 12, 8),
            Material3ButtonSize.Medium => new(56, 24, 16, 24, 8, 16, 12),
            Material3ButtonSize.Large => new(96, 48, 32, 32, 12, 28, 16),
            Material3ButtonSize.ExtraLarge => new(136, 64, 48, 40, 16, 28, 16),
            _ => throw new ArgumentOutOfRangeException(nameof(size))
        };
    }

    private readonly record struct SizedButtonContent(ButtonSizeMetrics Metrics, UiEdgeInsets Padding, UiMenuIcon Leading, UiMenuIcon Trailing)
    {
        private int IconCount => (Leading.IsEmpty ? 0 : 1) + (Trailing.IsEmpty ? 0 : 1);
        private float HorizontalPadding => Padding.Left + Padding.Right;
        private float VerticalPadding => Padding.Top + Padding.Bottom;

        internal UiVector2 Measure(UiVector2 text, float minimumWidth) => new(
            MathF.Max(minimumWidth, text.X + HorizontalPadding + IconCount * (Metrics.IconSize + Metrics.IconSpacing)),
            MathF.Max(Metrics.Height, MathF.Max(text.Y, IconCount == 0 ? 0 : Metrics.IconSize) + VerticalPadding));

        internal void Paint(UiControlContext context, UiRect surface, string text, UiVector2 textSize,
            UiColor color, UiButtonInteraction interaction, UiWidget? content, UiTextDefaults typography)
        {
            var available = surface.Width - HorizontalPadding;
            var height = surface.Height - VerticalPadding;
            if (available <= 0 || height <= 0)
                return;
            var count = IconCount;
            var iconSize = count == 0 ? 0 : MathF.Min(MathF.Min(Metrics.IconSize, height), available / count);
            var gap = count == 0 ? 0 : MathF.Min(Metrics.IconSpacing, available / count - iconSize);
            var iconsWidth = count * (iconSize + gap);
            var space = MathF.Max(0, available - iconsWidth);
            using var defaults = content is not null
                ? context.BeginTextDefaults(typography with { Color = color })
                : (UiTextDefaultsScope?)null;
            if (content is not null && (textSize.X > space || textSize.Y > height))
                textSize = context.Immediate.MeasureClippedLayoutDecoration(content, new(0, space, 0, height));
            var labelWidth = MathF.Min(textSize.X, space);
            var position = Padding.Left + (available - iconsWidth - labelWidth) * .5f;
            var top = surface.Y + Padding.Top;
            var rightToLeft = context.RightToLeft;
            using var clip = context.Clip(surface);
            if (!Leading.IsEmpty)
            {
                Leading.Paint(context, Place(position, iconSize, iconSize), color, interaction);
                position += iconSize + gap;
            }
            if (labelWidth > 0 && content is not null)
                UiMenuSlotLayout.RenderWidget(context, content, Place(position, labelWidth, MathF.Min(height, textSize.Y)), color);
            else if (labelWidth > 0)
            {
                var label = Place(position, labelWidth, height);
                var textX = rightToLeft ? label.X + label.Width - textSize.X : label.X;
                using var labelClip = context.Clip(label);
                context.TypographyButtonText(text, label with { X = textX, Width = textSize.X }, textSize, color);
            }
            if (!Trailing.IsEmpty)
                Trailing.Paint(context, Place(position + labelWidth + gap, iconSize, iconSize), color, interaction);

            UiRect Place(float start, float width, float itemHeight)
                => new(rightToLeft ? surface.X + surface.Width - start - width : surface.X + start,
                    top + (height - itemHeight) * .5f, width, itemHeight);
        }
    }

    private sealed class SizedActionButton<TStyle> : MaterialPressButton<SizedActionPresentation<TStyle>>
        where TStyle : IActionButtonStyle
    {
        internal SizedButtonFace Face { get; }

        internal SizedActionButton(string label, Action onClick, SizedButtonFace face) : base(label, onClick)
        {
            Face = face;
            if (face.Options.Content is { } child)
            {
                OwnChild("content", child);
                Content = new(default, IconOnly: true);
            }
            face.Connect(RequestFrame);
        }

        protected override bool CanRetainMeasurement => Face.Options.Content is null;
        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft) => Face.Inset(size);
        protected override void OnDispose()
        {
            Face.Dispose();
            base.OnDispose();
        }
    }

    private sealed class SizedToggleButton<TStyle> : MaterialPressToggle<UiReleaseButtonBehavior, SizedTogglePresentation<TStyle>>
        where TStyle : IActionButtonStyle
    {
        internal SizedButtonFace Face { get; }

        internal SizedToggleButton(string label, UiBinding<bool> selected, SizedButtonFace face) : base(label, selected)
        {
            Face = face;
            if (face.Options.Content is { } child)
            {
                OwnChild("content", child);
                Content = new(default, IconOnly: true);
            }
            face.Connect(RequestFrame);
        }

        protected override bool CanRetainMeasurement => Face.Options.Content is null;
        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft) => Face.Inset(size);
        protected override void OnDispose()
        {
            Face.Dispose();
            base.OnDispose();
        }
    }

    private sealed class SizedButtonFace(Material3ButtonOptions options, SizedButtonContent layout, bool toggle, bool classic)
    {
        private ButtonCornerMotion _corners;
        private ButtonElevationMotion _elevation;
        private MaterialEffectsSpring _borderWidth, _borderOpacity;
        private UiControlInteraction? _interactionSource;
        private UiVector2 _inset, _contentSize;
        internal Material3ButtonOptions Options => options;

        internal void Connect(Action invalidate)
        {
            if (options.InteractionSource is { } source)
                _interactionSource = new(source, invalidate);
        }

        internal void Dispose()
        {
            _interactionSource?.Dispose();
            _elevation.Dispose();
        }

        private SizedButtonContent ResolveLayout(UiControlContext context)
        {
            if (options.Size != Material3ButtonSize.Small ||
                !(options.PrecisionPointerSizing || Material3Theme.UsesPrecisionPointerSizing(context)))
                return layout;
            // Compose keeps the small toggle 40 DIP high when the theme enables compact padding.
            var minimumHeight = toggle && !options.PrecisionPointerSizing ? 40 : 36;
            var padding = options.ContentPadding ?? new UiEdgeInsets(layout.Leading.IsEmpty ? 16 : 12, 8,
                layout.Trailing.IsEmpty ? 16 : 12, 8);
            return layout with { Metrics = layout.Metrics with { Height = minimumHeight }, Padding = padding };
        }

        internal UiVector2 Inset(UiVector2 size) =>
            new(MathF.Min(_inset.X, size.X * .5f), MathF.Min(_inset.Y, size.Y * .5f));

        private UiTextDefaults ContentTypography(in UiTheme theme) => ToTextDefaults(theme, options.Size switch
        {
            Material3ButtonSize.Medium => Material3TextStyle.TitleMedium,
            Material3ButtonSize.Large => Material3TextStyle.HeadlineSmall,
            Material3ButtonSize.ExtraLarge => Material3TextStyle.HeadlineLarge,
            _ => Material3TextStyle.LabelLarge
        });

        internal UiControlTypographyScope BeginText(UiControlContext context, bool hasText) => options.Size switch
        {
            Material3ButtonSize.Medium => context.BeginTypography<UiMediumTypeface, TitleMediumScale>(hasText),
            Material3ButtonSize.Large => context.BeginTypography<UiRegularTypeface, HeadlineSmallScale>(hasText),
            Material3ButtonSize.ExtraLarge => context.BeginTypography<UiRegularTypeface, HeadlineLargeScale>(hasText),
            _ => context.BeginTypography<UiMediumTypeface, LabelLargeScale>(hasText)
        };

        internal UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
        {
            var resolved = ResolveLayout(context);
            if (options.Content is { } child)
            {
                using var defaults = context.BeginTextDefaults(ContentTypography(context.Theme));
                _contentSize = textSize = context.Immediate.MeasureClippedLayoutDecoration(child,
                    new(0, float.PositiveInfinity, 0, float.PositiveInfinity));
            }
            var face = resolved.Measure(textSize, minimumWidth: toggle ? 0 : 58);
            var width = MathF.Max(face.X, requestedSize.X);
            var height = MathF.Max(face.Y, requestedSize.Y);
            var minimum = InteractiveLayoutSize(context);
            _inset = new(MathF.Max(0, (minimum - width) * .5f), MathF.Max(0, (minimum - height) * .5f));
            var size = new UiVector2(MathF.Max(minimum, width), MathF.Max(minimum, height));
            if (context.MeasuresTextBaselines && context.ButtonHasText)
            {
                var allocatedHeight = context.LayoutConstraints.Constrain(size).Y;
                var labelOffset = (allocatedHeight - textSize.Y + resolved.Padding.Top - resolved.Padding.Bottom) / 2;
                var baseline = labelOffset + context.TypographyBaseline;
                context.SetMeasuredTextBaselines(new(baseline, baseline));
            }
            return size;
        }

        private UiRoundedSurfaceStyle SampleShape(UiControlContext context, UiRect surface, bool pressed, bool selected)
        {
            var size = new UiVector2(surface.Width, surface.Height);
            var shapes = options.Shapes;
            var restingRadius = shapes?.Preset == Material3ButtonShapePreset.Square
                ? layout.Metrics.SquareRadius : MathF.Min(size.X, size.Y) * .5f;
            if (classic)
                return ButtonCorners(new(restingRadius, restingRadius, restingRadius, restingRadius), Material3ButtonCornerKind.Rounded, size);

            var (outline, corners, kind, radius) = pressed
                ? (shapes?.PressedOutline, shapes?.Pressed, shapes?.PressedKind, layout.Metrics.PressedRadius)
                : selected
                    ? (shapes?.CheckedOutline, shapes?.Checked, shapes?.CheckedKind, layout.Metrics.SquareRadius)
                    : (shapes?.RestOutline, shapes?.Rest, shapes?.RestKind, restingRadius);
            if (outline is not null)
                return ButtonOutline(outline, context.RightToLeft);
            var useThemeShape = corners is null && kind != Material3ButtonCornerKind.Cut &&
                (pressed || selected || shapes?.Preset == Material3ButtonShapePreset.Square);
            var themeShape = useThemeShape ? Material3Theme.ButtonShape(context.Theme, options.Size, pressed) : null;
            var target = corners?.ResolveUnfitted(size, rightToLeft: false)
                ?? themeShape?.Resolve(size, rightToLeft: false) ?? new UiCornerRadii(radius, radius, radius, radius);
            var mirrored = corners?.MirrorInRightToLeft == true
                ? new UiCornerRadii(target.TopRight, target.TopLeft, target.BottomLeft, target.BottomRight)
                : themeShape?.Resolve(size, rightToLeft: true) ?? target;
            var hasPolygon = shapes is { RestOutline: not null } or { PressedOutline: not null } ||
                toggle && shapes?.CheckedOutline is not null;
            var (damping, stiffness) = Material3Theme.Spring(context.Theme,
                toggle ? Material3SpringRole.FastSpatial : Material3SpringRole.DefaultEffects);
            var cornerKind = themeShape?.CutCorners == true ? Material3ButtonCornerKind.Cut : kind ?? Material3ButtonCornerKind.Rounded;
            return _corners.Sample(context.Immediate, size, target, cornerKind,
                Snap(context) || hasPolygon, damping, stiffness,
                mirrored, context.RightToLeft);
        }

        private bool Snap(UiControlContext context) => options.ReducedMotion ||
            context.Immediate.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;

        internal void Paint<TStyle>(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiButtonInteraction interaction, bool selected) where TStyle : IActionButtonStyle
        {
            var ui = context.Immediate;
            var external = _interactionSource?.Update(ui, interaction, context.IsEnabled) ?? UiInteraction.None;
            var inset = Inset(new(bounds.Width, bounds.Height));
            var surface = new UiRect(bounds.X + inset.X, bounds.Y + inset.Y, bounds.Width - 2 * inset.X, bounds.Height - 2 * inset.Y);
            if (surface.Width <= 0 || surface.Height <= 0)
                return;
            var enabled = context.IsEnabled;
            var palette = Material3Theme.Colors(context.Theme);
            var (fill, ink, outline) = toggle ? TStyle.ResolveToggle(palette, selected) : TStyle.Resolve(palette);
            var border = TStyle.HasOutline && !selected ? 1f : 0f;
            if (context.Theme.ForcedColors is { } forced)
            {
                var highlight = enabled && (selected || interaction.Held || interaction.Hovered ||
                    (external & (UiInteraction.Press | UiInteraction.Hover)) != 0);
                fill = highlight ? forced.Highlight : forced.ButtonFace;
                ink = !enabled ? forced.GrayText : highlight ? forced.HighlightText : forced.ButtonText;
                outline = ink;
                border = 1;
            }
            else
            {
                if (!enabled)
                {
                    fill = TStyle.HasFill ? Material3Theme.WithOpacity(palette.OnSurface, .12f)
                        : toggle && TStyle.HasOutline ? Material3Theme.WithOpacity(outline, .12f) : default;
                    ink = Material3Theme.WithOpacity(TStyle.HasOutline ? palette.OnSurfaceVariant ?? palette.OnSurface : palette.OnSurface, .38f);
                    outline = Material3Theme.WithOpacity(outline, .12f);
                }
                var custom = selected ? options.CheckedColors : options.Colors;
                fill = (enabled ? custom?.Container
                    : custom?.DisabledContainer ?? options.Colors?.DisabledContainer) ?? fill;
                ink = (enabled ? custom?.Content
                    : custom?.DisabledContent ?? options.Colors?.DisabledContent) ?? ink;
                if (options.Border is { } stroke)
                {
                    border = stroke.Width;
                    outline = stroke.Color ?? (enabled ? palette.Outline : Material3Theme.WithOpacity(palette.OnSurface, .12f));
                }
                else if (toggle && TStyle.HasOutline)
                {
                    var now = context.TimeSeconds;
                    var snap = Snap(context);
                    var opacity = _borderOpacity.Advance(now, border, snap,
                        Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects), .001, .02);
                    border = MathF.Max(0, _borderWidth.Advance(now, border, snap,
                        Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial), .001, .02));
                    outline = Material3Theme.WithOpacity(outline, Math.Clamp(opacity, 0, 1));
                    if (!_borderWidth.Settled || !_borderOpacity.Settled)
                        ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
                }
            }

            var pressed = enabled && (interaction.Held || (external & UiInteraction.Press) != 0);
            var shape = SampleShape(context, surface, pressed, selected) with
            { Background = fill, Foreground = ink, BorderColor = outline, BorderWidth = border };
            _elevation.Paint(context, surface, shape, options.Elevation ?? TStyle.DefaultElevation, interaction, external, options.ReducedMotion);
            shape.Paint(context, surface);
            PaintShapedButtonFeedback(context with { ReducedToggleMotion = options.ReducedMotion }, surface, shape,
                ink, interaction, external, useFocusRing: false);
            using var clip = shape.ClipContents(context, surface);
            var content = options.Content;
            ResolveLayout(context).Paint(context, surface, text, content is null ? textSize : _contentSize, ink,
                interaction, content, content is null ? default : ContentTypography(context.Theme));
        }
    }

    private static UiRoundedSurfaceStyle ButtonOutline(Material3SurfacePolygon outline, bool rightToLeft)
        => new(default, default, 0, default, default, RoundBottomCorners: true, Polygon: outline.ForDirection(rightToLeft));

    private static UiRoundedSurfaceStyle ButtonCorners(UiCornerRadii corners, Material3ButtonCornerKind kind, UiVector2 size)
    {
        corners = Material3SurfaceCorners.Fit(corners, size);
        var uniformRounded = corners.Uniform && kind == Material3ButtonCornerKind.Rounded;
        return new(default, default, uniformRounded ? corners.TopLeft : 0, default, default, RoundBottomCorners: true,
            Corners: uniformRounded ? null : corners, CutCorners: kind == Material3ButtonCornerKind.Cut);
    }

    private struct ButtonCornerMotion
    {
        private readonly record struct CornersByDirection(UiCornerRadii LeftToRight, UiCornerRadii RightToLeft,
            Material3ButtonCornerKind Kind);

        private MaterialEffectsSpring _progress;
        private CornersByDirection _from, _to;
        private bool _initialized;

        internal UiRoundedSurfaceStyle Sample(UiImmediateContext ui, UiVector2 size, UiCornerRadii corners,
            Material3ButtonCornerKind kind, bool snap, double damping, double stiffness,
            UiCornerRadii? rightToLeftCorners = null, bool rightToLeft = false)
        {
            var target = new CornersByDirection(corners, rightToLeftCorners ?? corners, kind);
            var time = ui.GetTime();
            if (!_initialized || snap || _to.Kind != kind)
            {
                _from = _to = target;
                _progress.Reset(1, time);
                _initialized = true;
            }
            else if (_to != target)
            {
                var (currentProgress, velocity) = _progress.Sample(time);
                if (_from == target)
                {
                    // The same contour is visible when the endpoints and direction are reversed.
                    (_from, _to) = (_to, _from);
                    _progress.Reset(1 - Math.Clamp(currentProgress, 0, 1), time, velocity: -velocity);
                }
                else
                {
                    _from = Interpolate(Math.Clamp(currentProgress, 0, 1));
                    _to = target;
                    _progress.Reset(0, time);
                }
            }
            var position = Math.Clamp(_progress.Advance(time, 1, snap, damping, stiffness, .001, .02), 0, 1);
            if (!_progress.Settled)
                ui.RequestFrameAt(time + UiTransitionOptions.DefaultFrameIntervalSeconds);
            var sample = rightToLeft ? Blend(_from.RightToLeft, _to.RightToLeft, position) : Blend(_from.LeftToRight, _to.LeftToRight, position);
            return ButtonCorners(sample, _to.Kind, size);
        }

        private CornersByDirection Interpolate(float progress) => new(
            Blend(_from.LeftToRight, _to.LeftToRight, progress), Blend(_from.RightToLeft, _to.RightToLeft, progress), _to.Kind);

        private static UiCornerRadii Blend(UiCornerRadii from, UiCornerRadii to, float amount) => new(
            float.Lerp(from.TopLeft, to.TopLeft, amount), float.Lerp(from.TopRight, to.TopRight, amount),
            float.Lerp(from.BottomRight, to.BottomRight, amount), float.Lerp(from.BottomLeft, to.BottomLeft, amount));
    }

    private readonly struct SizedActionPresentation<TStyle> : IUiButtonPresentation where TStyle : IActionButtonStyle
    {
        public static bool CanRetainMeasurement => true;

        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText) => Face(context).BeginText(context, hasText);
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
            => Face(context).Measure(context, textSize, requestedSize);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
            => Face(context).Paint<TStyle>(context, text, textSize, bounds, interaction, selected: false);

        private static SizedButtonFace Face(UiControlContext context) => ((SizedActionButton<TStyle>)context.PaintOwner!).Face;
    }

    private readonly struct SizedTogglePresentation<TStyle> : IUiTogglePresentation where TStyle : IActionButtonStyle
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.Checkbox;

        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText) => Face(context).BeginText(context, hasText);
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => new(Face(context).Measure(context, textSize, default), default, default);
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout with { Size = allocatedSize };
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => Face(context).Paint<TStyle>(context, text, textSize, bounds, interaction, value == true);

        private static SizedButtonFace Face(UiControlContext context) => ((SizedToggleButton<TStyle>)context.PaintOwner!).Face;
    }
}
