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
    /// <summary>Overrides the resting corners with a closed, normalized outline.</summary>
    [UiDslOptions] public Material3SurfacePolygon? RestOutline { get; init; }
    /// <summary>Overrides the pressed corners with a closed, normalized outline.</summary>
    [UiDslOptions] public Material3SurfacePolygon? PressedOutline { get; init; }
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
    [UiDslOptions] public Material3SurfaceBorder? Border { get; init; }
    [UiDslOptions] public Material3ButtonElevation? Elevation { get; init; }
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
    /// <summary>Optional logical start, top, end, and bottom content insets.</summary>
    [UiDslOptions] public UiEdgeInsets? ContentPadding { get; init; }
    /// <summary>Decorative content in place of the visible label. The button owns this widget and retains its accessible label.</summary>
    [UiDslOptions] public UiWidget? Content { get; init; }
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

    private static UiWidget SizedButton<TStyle>(string label, Action onClick, Material3ButtonOptions options)
        where TStyle : IActionButtonStyle
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        ArgumentNullException.ThrowIfNull(onClick);
        ArgumentNullException.ThrowIfNull(options);
        var shapes = options.Shapes;
        if (shapes is not null && (shapes.Preset is not (Material3ButtonShapePreset.Round or Material3ButtonShapePreset.Square) ||
            (uint)shapes.RestKind > (uint)Material3ButtonCornerKind.Cut ||
            (uint)shapes.PressedKind > (uint)Material3ButtonCornerKind.Cut))
            throw new ArgumentOutOfRangeException(nameof(options));
        shapes?.Rest?.Validate();
        shapes?.Pressed?.Validate();
        var metrics = ButtonSizeMetrics.For(options.Size);
        var padding = options.ContentPadding ?? new UiEdgeInsets(metrics.HorizontalPadding, metrics.VerticalPadding);
        if (!ValidSurfaceDimension(padding.Left) || !ValidSurfaceDimension(padding.Right) ||
            !ValidSurfaceDimension(padding.Top) || !ValidSurfaceDimension(padding.Bottom) ||
            !float.IsFinite(padding.Left + padding.Right) || !float.IsFinite(padding.Top + padding.Bottom) ||
            options.Border is { } border && !ValidSurfaceDimension(border.Width) ||
            !ValidButtonElevation(options.Elevation))
            throw new ArgumentOutOfRangeException(nameof(options), "Button padding, border, and elevations must be finite and nonnegative.");
        return new SizedActionButton<TStyle>(label, onClick, options, new(metrics, padding,
            options.LeadingIcon is { } leading ? Symbol(leading) : default,
            options.TrailingIcon is { } trailing ? Symbol(trailing) : default));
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

        internal UiVector2 Measure(UiVector2 text) => new(
            MathF.Max(58, text.X + HorizontalPadding + IconCount * (Metrics.IconSize + Metrics.IconSpacing)),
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
        private static readonly Material3ButtonElevation? DefaultElevation = TStyle.HasElevation ? RaisedButtonElevation : null;
        private MaterialEffectsSpring _shapeProgress;
        private ButtonElevationMotion _elevation;
        private readonly UiControlInteraction? _interactionSource;

        internal SizedActionButton(string label, Action onClick, Material3ButtonOptions options, SizedButtonContent layout)
            : base(label, onClick)
        {
            Options = options;
            Layout = layout;
            if (options.Content is { } child)
            {
                OwnChild("content", child);
                Content = new(default, IconOnly: true);
            }
            if (options.InteractionSource is { } source)
                _interactionSource = new(source, RequestFrame);
        }

        internal Material3ButtonOptions Options { get; }
        internal SizedButtonContent Layout { get; }
        internal UiVector2 ContentSize { get; set; }
        protected override bool CanRetainMeasurement => Options.Content is null;
        internal float TargetInset { get; set; }
        internal UiVector2 FaceInset(float height) => new(0, MathF.Min(TargetInset, height * .5f));
        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft)
            => FaceInset(size.Y);

        internal UiInteraction ObserveInteraction(UiControlContext context, UiButtonInteraction interaction)
            => _interactionSource?.Update(context.Immediate, interaction, context.IsEnabled) ?? UiInteraction.None;

        protected override void OnDispose()
        {
            _interactionSource?.Dispose();
            _elevation.Dispose();
            base.OnDispose();
        }

        internal void PaintElevation(UiControlContext context, UiRect surface, UiRoundedSurfaceStyle shape,
            UiButtonInteraction interaction, UiInteraction external)
            => _elevation.Paint(context, surface, shape, Options.Elevation ?? DefaultElevation,
                interaction, external, Options.ReducedMotion);

        internal UiRoundedSurfaceStyle SampleShape(UiControlContext context, UiRect surface, bool held)
        {
            var size = new UiVector2(surface.Width, surface.Height);
            var shapes = Options.Shapes;
            if ((held ? shapes?.PressedOutline : shapes?.RestOutline) is { } outline)
                return ButtonOutline(outline, context.RightToLeft);
            var restingRadius = shapes?.Preset == Material3ButtonShapePreset.Square
                ? Layout.Metrics.SquareRadius : MathF.Min(size.X, size.Y) * .5f;
            var rest = shapes?.Rest?.ResolveUnfitted(size, context.RightToLeft) ?? Uniform(restingRadius);
            var pressed = shapes?.Pressed?.ResolveUnfitted(size, context.RightToLeft) ?? Uniform(Layout.Metrics.PressedRadius);
            var restKind = shapes?.RestKind ?? Material3ButtonCornerKind.Rounded;
            var pressedKind = shapes?.PressedKind ?? Material3ButtonCornerKind.Rounded;
            if (shapes?.RestOutline is not null || shapes?.PressedOutline is not null)
                return ButtonCorners(held ? pressed : rest, held ? pressedKind : restKind, size);
            var ui = context.Immediate;
            var now = ui.GetTime();
            var target = held ? 1 : 0;
            var snap = Options.ReducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue ||
                rest == pressed && restKind == pressedKind;
            // AndroidX drives both shape endpoints with the non-overshooting DefaultEffects spring.
            var progress = _shapeProgress.Advance(now, target, snap, 1, 1600, .001, .02);
            if (!_shapeProgress.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            var weight = Math.Clamp(progress, 0, 1);
            if (restKind != pressedKind)
            {
                // The reference switches between different shape families at the interpolation midpoint.
                var usePressed = weight >= .5f;
                return ButtonCorners(usePressed ? pressed : rest, usePressed ? pressedKind : restKind, size);
            }
            return ButtonCorners(new(
                float.Lerp(rest.TopLeft, pressed.TopLeft, weight), float.Lerp(rest.TopRight, pressed.TopRight, weight),
                float.Lerp(rest.BottomRight, pressed.BottomRight, weight), float.Lerp(rest.BottomLeft, pressed.BottomLeft, weight)),
                restKind, size);

            static UiCornerRadii Uniform(float radius) => new(radius, radius, radius, radius);
        }

        internal UiTextDefaults ContentTypography => ToTextDefaults(Options.Size switch
        {
            Material3ButtonSize.Medium => Material3TextStyle.TitleMedium,
            Material3ButtonSize.Large => Material3TextStyle.HeadlineSmall,
            Material3ButtonSize.ExtraLarge => Material3TextStyle.HeadlineLarge,
            _ => Material3TextStyle.LabelLarge
        });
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
        private MaterialEffectsSpring _progress;
        private (UiCornerRadii Corners, Material3ButtonCornerKind Kind) _from, _to;
        private bool _initialized;

        internal UiRoundedSurfaceStyle Sample(UiImmediateContext ui, UiVector2 size, UiCornerRadii corners,
            Material3ButtonCornerKind kind, bool snap)
        {
            var target = (corners, kind);
            var time = ui.GetTime();
            if (!_initialized || snap)
            {
                _from = _to = target;
                _progress.Reset(1, time);
                _initialized = true;
            }
            else if (_to != target)
            {
                _from = Interpolate(Math.Clamp(_progress.SamplePosition(time), 0, 1));
                _to = target;
                _progress.Reset(0, time);
            }
            var position = Math.Clamp(_progress.Advance(time, 1, snap, 1, 1600, .001, .02), 0, 1);
            if (!_progress.Settled)
                ui.RequestFrameAt(time + UiTransitionOptions.DefaultFrameIntervalSeconds);
            var (sample, family) = Interpolate(position);
            return ButtonCorners(sample, family, size);
        }

        private (UiCornerRadii Corners, Material3ButtonCornerKind Kind) Interpolate(float progress)
        {
            if (_from.Kind != _to.Kind)
                return progress < .5f ? _from : _to;
            var from = _from.Corners;
            var to = _to.Corners;
            return (new(float.Lerp(from.TopLeft, to.TopLeft, progress), float.Lerp(from.TopRight, to.TopRight, progress),
                float.Lerp(from.BottomRight, to.BottomRight, progress), float.Lerp(from.BottomLeft, to.BottomLeft, progress)), _to.Kind);
        }
    }

    private readonly struct SizedActionPresentation<TStyle> : IUiButtonPresentation where TStyle : IActionButtonStyle
    {
        public static bool CanRetainMeasurement => true;
        private static SizedActionButton<TStyle> Owner(UiControlContext context) => (SizedActionButton<TStyle>)context.PaintOwner!;

        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => Owner(context).Options.Size switch
            {
                Material3ButtonSize.Medium => context.BeginTypography<UiSemiboldTypeface, TitleMediumScale>(hasText),
                Material3ButtonSize.Large => context.BeginTypography<UiRegularTypeface, HeadlineSmallScale>(hasText),
                Material3ButtonSize.ExtraLarge => context.BeginTypography<UiRegularTypeface, HeadlineLargeScale>(hasText),
                _ => context.BeginTypography<UiSemiboldTypeface, LabelLargeScale>(hasText)
            };

        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
        {
            var owner = Owner(context);
            if (owner.Options.Content is { } child)
            {
                using var defaults = context.BeginTextDefaults(owner.ContentTypography);
                textSize = context.Immediate.MeasureClippedLayoutDecoration(child, new(0, float.PositiveInfinity, 0, float.PositiveInfinity));
                owner.ContentSize = textSize;
            }
            var face = owner.Layout.Measure(textSize);
            var height = MathF.Max(face.Y, requestedSize.Y);
            owner.TargetInset = MathF.Max(0, (48 - height) * .5f);
            return new(MathF.Max(face.X, requestedSize.X), MathF.Max(48, height));
        }

        public static void Paint(UiControlContext context, string text, UiVector2 textSize,
            UiRect bounds, UiButtonInteraction interaction)
        {
            var owner = Owner(context);
            if (owner.Options.ReducedMotion)
                context = context with { ReducedToggleMotion = true };
            PaintButton<TStyle>(context, text, textSize, bounds, interaction, selection: null, sizedButton: owner);
        }
    }
}
