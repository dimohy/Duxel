using Duxel.Core;

namespace Duxel.Material3;

public enum Material3SplitButtonSize { ExtraSmall, Small, Medium, Large, ExtraLarge }
public enum Material3SplitButtonStyle { Filled, Tonal, Outlined, Elevated }

/// <summary>Logical corner sizes and optional closed outlines for one half of a split button.</summary>
[UiDslOptions]
public sealed record Material3SplitButtonShapes(Material3SurfaceCorners? Rest = null,
    Material3SurfaceCorners? Pressed = null, Material3SurfaceCorners? Checked = null)
{
    [UiDslOptions] public Material3ButtonCornerKind RestKind { get; init; }
    [UiDslOptions] public Material3ButtonCornerKind PressedKind { get; init; }
    [UiDslOptions] public Material3ButtonCornerKind CheckedKind { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? RestOutline { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? PressedOutline { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? CheckedOutline { get; init; }
}

/// <summary>Independent appearance and input state for the leading or trailing half.</summary>
[UiDslOptions]
public sealed record Material3SplitButtonPartOptions(Material3SplitButtonShapes? Shapes = null,
    Material3ButtonColors? Colors = null, Material3SurfaceBorder? Border = null,
    UiEdgeInsets? ContentPadding = null, UiInteractionSource? InteractionSource = null,
    Material3Symbol? Symbol = null, bool Enabled = true)
{
    [UiDslOptions] public Material3ButtonElevation? Elevation { get; init; }

    /// <summary>Decorative content in place of the part's label and symbol. The label remains its accessible name.</summary>
    [UiDslOptions] public UiWidget? Content { get; init; }
}

/// <summary>The size, style, and configuration of a split button.</summary>
[UiDslOptions]
public sealed record Material3SplitButtonOptions(Material3SplitButtonSize Size = Material3SplitButtonSize.Small,
    Material3SplitButtonStyle Style = Material3SplitButtonStyle.Filled,
    Material3SplitButtonPartOptions? Leading = null, Material3SplitButtonPartOptions? Trailing = null)
{
    [UiDslOptions] public bool ReducedMotion { get; init; }
    [UiDslOptions] public bool? TrailingIconOnly { get; init; }
    [UiDslOptions] public float Spacing { get; init; } = 2;
    [UiDslOptions] public float MinimumInteractiveSize { get; init; } = 48;
}

public static partial class Material
{
    /// <summary>Gives the trailing slot priority for width and arranges both slots at equal height.</summary>
    public static UiWidget SplitButtonLayout(UiWidget leadingButton, UiWidget trailingButton,
        float spacing = 2, float minimumInteractiveSize = 48)
    {
        ArgumentNullException.ThrowIfNull(leadingButton);
        ArgumentNullException.ThrowIfNull(trailingButton);
        if (!float.IsFinite(spacing) || spacing < 0)
            throw new ArgumentOutOfRangeException(nameof(spacing));
        if (!float.IsFinite(minimumInteractiveSize) || minimumInteractiveSize < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumInteractiveSize));
        return new SplitLayout(leadingButton, trailingButton, spacing, minimumInteractiveSize);
    }

    /// <summary>A small filled split button with two independently invokable actions.</summary>
    public static UiWidget SplitButtonLayout(string leadingLabel, Action onLeading, string trailingLabel, Action onTrailing,
        float spacing = 2, float minimumInteractiveSize = 48)
        => CreateSplitPair(leadingLabel, onLeading, trailingLabel, onTrailing, null, Material3SplitButtonSize.Small,
            Material3SplitButtonStyle.Filled, true, true, false, false, null, null, spacing, minimumInteractiveSize);

    /// <summary>A split button with two actions and a Material size and style preset.</summary>
    public static UiWidget SplitButtonLayout(string leadingLabel, Action onLeading, string trailingLabel, Action onTrailing,
        Material3SplitButtonSize size, Material3SplitButtonStyle style = Material3SplitButtonStyle.Filled,
        bool leadingEnabled = true, bool trailingEnabled = true, bool reducedMotion = false, bool trailingIconOnly = false,
        Material3Symbol? leadingSymbol = null, Material3Symbol? trailingSymbol = null)
        => CreateSplitPair(leadingLabel, onLeading, trailingLabel, onTrailing, null, size, style,
            leadingEnabled, trailingEnabled, reducedMotion, trailingIconOnly, leadingSymbol, trailingSymbol);

    /// <summary>A split button with an independent leading action and a bound trailing toggle.</summary>
    public static UiWidget SplitButtonLayout(string leadingLabel, Action onLeading, string trailingLabel, UiBinding<bool> trailingChecked,
        Material3SplitButtonSize size = Material3SplitButtonSize.Small, Material3SplitButtonStyle style = Material3SplitButtonStyle.Filled,
        bool leadingEnabled = true, bool trailingEnabled = true, bool reducedMotion = false, bool trailingIconOnly = true,
        Material3Symbol? leadingSymbol = null, Material3Symbol? trailingSymbol = null)
    {
        ArgumentNullException.ThrowIfNull(trailingChecked);
        return CreateSplitPair(leadingLabel, onLeading, trailingLabel, null, trailingChecked, size, style,
            leadingEnabled, trailingEnabled, reducedMotion, trailingIconOnly, leadingSymbol, trailingSymbol);
    }

    public static UiWidget SplitButtonLayout(string leadingLabel, Action onLeading, string trailingLabel, Action onTrailing,
        Material3SplitButtonOptions options)
        => CreateConfiguredSplitPair(leadingLabel, onLeading, trailingLabel, onTrailing, null, options);

    public static UiWidget SplitButtonLayout(string leadingLabel, Action onLeading, string trailingLabel,
        UiBinding<bool> trailingChecked, Material3SplitButtonOptions options)
    {
        ArgumentNullException.ThrowIfNull(trailingChecked);
        return CreateConfiguredSplitPair(leadingLabel, onLeading, trailingLabel, null, trailingChecked, options);
    }

    private static UiWidget CreateConfiguredSplitPair(string leadingLabel, Action onLeading, string trailingLabel, Action? onTrailing,
        UiBinding<bool>? trailingChecked, Material3SplitButtonOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return CreateSplitPair(leadingLabel, onLeading, trailingLabel, onTrailing, trailingChecked, options.Size, options.Style,
            options.Leading?.Enabled ?? true, options.Trailing?.Enabled ?? true, options.ReducedMotion,
            options.TrailingIconOnly ?? (trailingChecked is not null), options.Leading?.Symbol, options.Trailing?.Symbol,
            options.Spacing, options.MinimumInteractiveSize, options.Leading, options.Trailing);
    }

    private static UiWidget CreateSplitPair(string leadingLabel, Action onLeading, string trailingLabel, Action? onTrailing,
        UiBinding<bool>? trailingChecked, Material3SplitButtonSize size, Material3SplitButtonStyle style, bool leadingEnabled,
        bool trailingEnabled, bool reducedMotion, bool trailingIconOnly, Material3Symbol? leadingSymbol, Material3Symbol? trailingSymbol,
        float spacing = 2, float minimumInteractiveSize = 48,
        Material3SplitButtonPartOptions? leadingOptions = null, Material3SplitButtonPartOptions? trailingOptions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(leadingLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(trailingLabel);
        ArgumentNullException.ThrowIfNull(onLeading);
        if (trailingChecked is null)
            ArgumentNullException.ThrowIfNull(onTrailing);
        if (!Enum.IsDefined(style))
            throw new ArgumentOutOfRangeException(nameof(style));
        if (!float.IsFinite(spacing) || spacing < 0)
            throw new ArgumentOutOfRangeException(nameof(spacing));
        if (!float.IsFinite(minimumInteractiveSize) || minimumInteractiveSize < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumInteractiveSize));
        var dimensions = SplitDimensions.For(size);
        ValidatePart(leadingOptions);
        ValidatePart(trailingOptions);
        if (leadingOptions?.Content is { } leadingContent && ReferenceEquals(leadingContent, trailingOptions?.Content))
            throw new ArgumentException("Each split button part must have its own content widget.");
        var leadingIcon = leadingSymbol is { } lead ? Symbol(lead) : default;
        var trailingIcon = trailingSymbol is { } tail ? Symbol(tail) : default;
        var leadingVertical = VerticalPadding(leadingOptions);
        var trailingVertical = VerticalPadding(trailingOptions);
        var iconHeight = MathF.Max(leadingVertical + (leadingIcon.IsEmpty ? 0 : dimensions.LeadingIcon),
            trailingVertical + (trailingIconOnly || !trailingIcon.IsEmpty ? dimensions.TrailingIcon : 0));
        var labelPadding = trailingIconOnly ? leadingVertical : MathF.Max(leadingVertical, trailingVertical);
        var faceSizing = new SplitFaceSizing(MathF.Max(dimensions.Height, iconHeight), labelPadding);
        var leading = new SplitPart(leadingLabel, onLeading, null, dimensions, style, true, leadingEnabled,
            reducedMotion, false, leadingIcon, minimumInteractiveSize, faceSizing, leadingOptions);
        var trailing = new SplitPart(trailingLabel, onTrailing, trailingChecked, dimensions, style, false, trailingEnabled,
            reducedMotion, trailingIconOnly, trailingIcon, minimumInteractiveSize, faceSizing, trailingOptions);
        leading.AttachContent();
        trailing.AttachContent();
        return new SplitLayout(leading, trailing, spacing, minimumInteractiveSize);

        static float VerticalPadding(Material3SplitButtonPartOptions? part)
            => part?.ContentPadding is { } padding ? padding.Top + padding.Bottom : 0;
    }

    private static void ValidatePart(Material3SplitButtonPartOptions? options)
    {
        options?.Shapes?.Rest?.Validate();
        options?.Shapes?.Pressed?.Validate();
        options?.Shapes?.Checked?.Validate();
        if (options?.Shapes is { } shapes &&
                (!Enum.IsDefined(shapes.RestKind) || !Enum.IsDefined(shapes.PressedKind) || !Enum.IsDefined(shapes.CheckedKind)) ||
            !ValidButtonElevation(options?.Elevation) ||
            options?.Border is { } border && !ValidSurfaceDimension(border.Width) ||
            options?.ContentPadding is { } padding &&
            (!ValidSurfaceDimension(padding.Left) || !ValidSurfaceDimension(padding.Right) ||
             !ValidSurfaceDimension(padding.Top) || !ValidSurfaceDimension(padding.Bottom) ||
             !float.IsFinite(padding.Left + padding.Right) || !float.IsFinite(padding.Top + padding.Bottom)))
            throw new ArgumentOutOfRangeException(nameof(options));
    }

    // AndroidX Material 3 1.5.0 SplitButton*Tokens, ShapeTokens and Button*Tokens.
    private readonly record struct SplitDimensions(float Height, float LeadingStart, float LeadingEnd, float TrailingPadding,
        float LeadingIcon, float TrailingIcon, float InnerCorner, float PressedCorner)
    {
        internal static SplitDimensions For(Material3SplitButtonSize size) => size switch
        {
            Material3SplitButtonSize.ExtraSmall => new(32, 12, 10, 13, 20, 22, 4, 8),
            Material3SplitButtonSize.Small => new(40, 16, 12, 13, 20, 22, 4, 12),
            Material3SplitButtonSize.Medium => new(56, 24, 24, 15, 24, 26, 4, 12),
            Material3SplitButtonSize.Large => new(96, 48, 48, 29, 32, 38, 8, 20),
            Material3SplitButtonSize.ExtraLarge => new(136, 64, 64, 43, 40, 50, 12, 20),
            _ => throw new ArgumentOutOfRangeException(nameof(size)),
        };
    }

    private readonly record struct SplitFaceSizing(float MinHeight, float LabelPadding)
    {
        internal float Height(float lineHeight) => MathF.Max(MinHeight, lineHeight + LabelPadding);
    }

    private sealed class SplitLayout(UiWidget leading, UiWidget trailing, float spacing, float minimum)
        : UiArrangedChildrenWidget([leading, trailing])
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var trailingSize = context.MeasureConstrained(trailing, new(0, limits.MaxWidth, 0, limits.MaxHeight));
            var gap = MathF.Min(spacing, MathF.Max(0, limits.MaxWidth - trailingSize.X));
            var availableLeading = MathF.Max(0, limits.MaxWidth - trailingSize.X - gap);
            var leadingSize = context.MeasureConstrained(leading, new(0, availableLeading, 0, limits.MaxHeight));
            var height = MathF.Max(leadingSize.Y, trailingSize.Y);
            if (leading is SplitPart leadingPart && trailing is SplitPart trailingPart)
            {
                var faceHeight = MathF.Max(leadingPart.NaturalFaceHeight, trailingPart.NaturalFaceHeight);
                leadingPart.ArrangedFaceHeight = trailingPart.ArrangedFaceHeight = faceHeight;
            }
            var visualWidth = leadingSize.X + gap + trailingSize.X;
            var size = limits.Constrain(new(MathF.Max(minimum, visualWidth), MathF.Max(minimum, height)));
            var start = (size.X - visualWidth) / 2;
            var y = (size.Y - height) / 2;
            bounds[0] = new(context.RightToLeft ? start + trailingSize.X + gap : start, y, leadingSize.X, height);
            bounds[1] = new(context.RightToLeft ? start : start + leadingSize.X + gap, y, trailingSize.X, height);
            return size;
        }
    }

    private sealed class SplitPart(string label, Action? activate, UiBinding<bool>? checkedState, SplitDimensions sizes,
        Material3SplitButtonStyle style, bool leading, bool enabled, bool reducedMotion, bool iconOnly,
        UiMenuIcon icon, float minimumInteractiveSize, SplitFaceSizing faceSizing, Material3SplitButtonPartOptions? options) : UiControlWidget
    {
        private ButtonCornerMotion _shapeMotion;
        private ButtonElevationMotion _elevation;
        private MaterialRipple? _ripple;
        private UiControlInteraction? _source;

        protected override bool CanRetainMeasurement => options?.Content is null;
        internal float NaturalFaceHeight { get; private set; }
        internal float ArrangedFaceHeight { get; set; }
        private static UiTextDefaults ContentTypography(in UiTheme theme) => ToTextDefaults(theme, Material3TextStyle.LabelLarge);
        private float StartPadding => options?.ContentPadding?.Left ?? (leading ? sizes.LeadingStart : sizes.TrailingPadding);
        private float EndPadding => options?.ContentPadding?.Right ?? (leading ? sizes.LeadingEnd : sizes.TrailingPadding);
        private float TopPadding => options?.ContentPadding?.Top ?? 0;
        private float BottomPadding => options?.ContentPadding?.Bottom ?? 0;
        private float IconSize => leading ? sizes.LeadingIcon : sizes.TrailingIcon;
        private readonly string _text = iconOnly || options?.Content is not null ? string.Empty : UiImmediateContext.GetDisplayLabel(label);

        internal void AttachContent()
        {
            if (options?.Content is { } content)
                OwnChild("content", content);
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var typography = context.BeginTypography<UiMediumTypeface, LabelLargeScale>();
            return MeasurePart(context, _text.Length == 0 ? default : context.MeasureText(_text), typography.LineHeight);
        }

        private UiVector2 MeasurePart(UiControlContext context, UiVector2 textSize, float lineHeight)
        {
            NaturalFaceHeight = faceSizing.Height(lineHeight);
            var minWidth = InteractiveLayoutSize(context);
            var minHeight = InteractiveLayoutSize(context, minimumInteractiveSize);
            if (options?.Content is { } content)
            {
                var limits = context.LayoutConstraints;
                using var defaults = context.BeginTextDefaults(ContentTypography(context.Theme));
                var decoration = context.Immediate.MeasureClippedLayoutDecoration(content,
                    new(0, MathF.Max(0, limits.MaxWidth - StartPadding - EndPadding),
                        0, MathF.Max(0, limits.MaxHeight - TopPadding - BottomPadding)));
                NaturalFaceHeight = MathF.Max(NaturalFaceHeight, decoration.Y + TopPadding + BottomPadding);
                return new(MathF.Max(minWidth, decoration.X + StartPadding + EndPadding), MathF.Max(minHeight, NaturalFaceHeight));
            }
            var iconWidth = iconOnly ? IconSize : icon.IsEmpty ? 0 : IconSize + 8;
            return new(MathF.Max(minWidth, textSize.X + iconWidth + StartPadding + EndPadding),
                MathF.Max(minHeight, NaturalFaceHeight));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui, _text.Length > 0);
            var id = PrimaryInputId(label);
            var binding = checkedState;
            var selected = binding?.Value ?? false;
            UiButtonInteraction input;
            using (var typography = context.BeginTypography<UiMediumTypeface, LabelLargeScale>())
            {
                var textSize = _text.Length == 0 ? default : context.MeasureText(_text);
                var size = context.ConstrainToLayout(MeasurePart(context, textSize, typography.LineHeight));
                if (size.X <= 0 || size.Y <= 0)
                    return;
                var origin = ui.AllocateLayoutBox(size);
                var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
                if (!enabled)
                    ui.PushItemFlag(UiItemFlags.Disabled, true);
                try
                {
                    string resolved;
                    input = binding is null
                        ? ui.ProcessPlacedButton<UiReleaseButtonBehavior>(context, id, bounds, out resolved)
                        : ui.ProcessPlacedToggle<UiReleaseButtonBehavior>(context, id, bounds, out resolved);
                    if (binding is not null && input.Activated)
                        selected = !selected;
                    Paint(ui, context, textSize, bounds, input, selected);
                    if (binding is null)
                        ui.PublishPlacedButton<UiReleaseButtonBehavior>(resolved, label, bounds);
                    else
                        ui.PublishPlacedToggle<UiReleaseButtonBehavior>(resolved, label, bounds, UiAccessibilityRole.Button, selected);
                }
                finally
                {
                    if (!enabled)
                        ui.PopItemFlag();
                }
            }
            if (input.Activated)
            {
                using var activation = ui.BeginControlActivation(id);
                if (binding is null)
                    activate?.Invoke();
                else
                    binding.Value = selected;
            }
        }

        private void Paint(UiImmediateContext ui, UiControlContext context, UiVector2 textSize, UiRect bounds,
            UiButtonInteraction input, bool selected)
        {
            var external = options?.InteractionSource is { } source
                ? (_source ??= new(source, RequestFrame)).Update(ui, input, context.IsEnabled)
                : UiInteraction.None;
            var pressed = context.IsEnabled && (input.Held || (external & UiInteraction.Press) != 0);
            var faceHeight = MathF.Min(bounds.Height, MathF.Max(NaturalFaceHeight, ArrangedFaceHeight));
            var face = bounds with { Y = bounds.Y + (bounds.Height - faceHeight) / 2, Height = faceHeight };
            var outer = MathF.Min(face.Width, face.Height) / 2;
            var forced = context.Theme.ForcedColors;
            var rtl = context.RightToLeft;
            var shape = SampleShape(context, face, outer, pressed, selected);
            var palette = Material3Theme.Colors(context.Theme);
            var (fill, ink, border) = style switch
            {
                Material3SplitButtonStyle.Tonal => Tonal.Resolve(palette),
                Material3SplitButtonStyle.Outlined => Outlined.Resolve(palette),
                Material3SplitButtonStyle.Elevated => Elevated.Resolve(palette),
                _ => Filled.Resolve(palette),
            };
            var stroke = style == Material3SplitButtonStyle.Outlined ? 1f : 0f;
            if (forced is { } contrast)
            {
                fill = selected ? contrast.Highlight : contrast.ButtonFace;
                ink = !context.IsEnabled ? contrast.GrayText : selected ? contrast.HighlightText : contrast.ButtonText;
                border = ink;
                stroke = 1;
            }
            else if (!context.IsEnabled)
            {
                fill = stroke > 0 ? default : Material3Theme.WithOpacity(palette.OnSurface, .12f);
                ink = Material3Theme.WithOpacity(palette.OnSurface, .38f);
                border = Material3Theme.WithOpacity(palette.OnSurface, .12f);
            }
            if (!forced.HasValue)
            {
                if (options?.Colors is { } custom)
                {
                    fill = (context.IsEnabled ? custom.Container : custom.DisabledContainer) ?? fill;
                    ink = (context.IsEnabled ? custom.Content : custom.DisabledContent) ?? ink;
                }
                if (options?.Border is { } outline)
                {
                    stroke = outline.Width;
                    border = outline.Color ?? (context.IsEnabled ? palette.Outline : Material3Theme.WithOpacity(palette.OnSurface, .12f));
                }
                if (selected)
                    fill = fill.Rgba >> 24 == 0 ? Material3Theme.WithOpacity(ink, .1f) : Material3Theme.Blend(fill, ink, .1f);
            }

            var elevation = options?.Elevation ?? (style switch
            {
                Material3SplitButtonStyle.Elevated => RaisedButtonElevation,
                Material3SplitButtonStyle.Outlined => null,
                _ => FlatButtonElevation
            });
            _elevation.Paint(context, face, shape, elevation, input, external, reducedMotion);

            using var clip = context.Clip(face);
            shape = shape with { Background = fill, Foreground = ink, BorderColor = border, BorderWidth = stroke };
            shape.Paint(context, face);
            PaintShapedButtonFeedback(ref _ripple, context with { ReducedToggleMotion = reducedMotion }, face, shape, ink, input, external);

            using var outlineClip = shape.ClipContents(context, face);
            var contentWidth = face.Width - StartPadding - EndPadding;
            var contentHeight = face.Height - TopPadding - BottomPadding;
            if (contentWidth <= 0 || contentHeight <= 0)
                return;

            if (options?.Content is { } content)
            {
                using var defaults = context.BeginTextDefaults(ContentTypography(context.Theme) with { Color = ink });
                var decoration = ui.MeasureClippedLayoutDecoration(content, new(0, contentWidth, 0, contentHeight));
                var decorationStart = StartPadding + (contentWidth - decoration.X) * .5f;
                var y = face.Y + TopPadding + (contentHeight - decoration.Y) * .5f;
                UiMenuSlotLayout.RenderWidget(context, content, Place(decorationStart, decoration.X, y, decoration.Y), ink);
                return;
            }

            var preferredIconSize = iconOnly || !icon.IsEmpty ? IconSize : 0;
            var iconSize = MathF.Min(preferredIconSize, MathF.Min(contentWidth, contentHeight));
            var gap = !iconOnly && !icon.IsEmpty && textSize.X > 0 ? MathF.Min(8, contentWidth - iconSize) : 0;
            var labelWidth = iconOnly ? 0 : MathF.Min(textSize.X, contentWidth - iconSize - gap);
            var slack = MathF.Max(0, (contentWidth - iconSize - gap - labelWidth) * .5f);
            var corners = shape.Corners ?? default;
            var left = corners.TopLeft * .5f + corners.BottomLeft * .5f;
            var right = corners.TopRight * .5f + corners.BottomRight * .5f;
            var correction = MathF.Round(Math.Clamp(.11f * (rtl ? right - left : left - right), -StartPadding, EndPadding));
            var fits = iconSize == preferredIconSize && labelWidth == textSize.X && (gap == 8 || gap == 0);
            var position = StartPadding + slack + (fits ? correction : Math.Clamp(correction, -slack, slack));
            var contentY = face.Y + TopPadding;
            var iconBounds = Place(position, iconSize, contentY + (contentHeight - iconSize) * .5f, iconSize);
            if (iconOnly)
            {
                if (icon.IsEmpty)
                    PaintChevron(context, iconBounds, ink, selected);
                else
                    icon.Paint(context, iconBounds, ink, input);
                return;
            }
            if (!icon.IsEmpty)
                icon.Paint(context, iconBounds, ink, input);
            if (labelWidth > 0)
            {
                var label = Place(position + iconSize + gap, labelWidth, contentY, contentHeight);
                var textX = rtl ? label.X + label.Width - textSize.X : label.X;
                using var labelClip = labelWidth < textSize.X ? context.Clip(label) : default;
                context.TypographyButtonText(_text, label with { X = textX, Width = textSize.X }, textSize, ink);
            }

            UiRect Place(float start, float width, float y, float height)
                => new(rtl ? face.X + face.Width - start - width : face.X + start, y, width, height);
        }

        private UiRoundedSurfaceStyle SampleShape(UiControlContext context, UiRect face, float outer,
            bool pressed, bool selected)
        {
            var configured = options?.Shapes;
            var rtl = context.RightToLeft;
            if ((pressed ? configured?.PressedOutline : selected ? configured?.CheckedOutline : configured?.RestOutline) is { } outline)
                return ButtonOutline(outline, rtl);
            var size = new UiVector2(face.Width, face.Height);
            var desired = pressed ? configured?.Pressed : selected ? configured?.Checked : configured?.Rest;
            var kind = (pressed ? configured?.PressedKind : selected ? configured?.CheckedKind : configured?.RestKind)
                ?? Material3ButtonCornerKind.Rounded;
            var inner = pressed ? sizes.PressedCorner : selected ? outer : sizes.InnerCorner;
            inner = MathF.Min(inner, outer);
            var corners = desired?.ResolveUnfitted(size, rightToLeft: false) ?? SizesCorners(outer, inner, leading);
            var mirrored = desired?.ResolveUnfitted(size, rightToLeft: true) ?? SizesCorners(outer, inner, !leading);
            if (configured?.RestOutline is not null || configured?.PressedOutline is not null ||
                checkedState is not null && configured?.CheckedOutline is not null)
                return ButtonCorners(rtl ? mirrored : corners, kind, size);
            var ui = context.Immediate;
            var snap = reducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue || !context.IsEnabled;
            var (damping, stiffness) = Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects);
            return _shapeMotion.Sample(ui, size, corners, kind, snap, damping, stiffness, mirrored, rtl);
        }

        private static UiCornerRadii SizesCorners(float outer, float inner, bool outerLeft)
            => outerLeft ? new(outer, inner, inner, outer) : new(inner, outer, outer, inner);

        private static void PaintChevron(UiControlContext context, UiRect rect, UiColor ink, bool up)
        {
            var edge = up ? .62f : .38f;
            var point = up ? .38f : .62f;
            MarkLine(context, rect, ink, .25f, edge, .5f, point);
            MarkLine(context, rect, ink, .5f, point, .75f, edge);
        }

        protected override void OnDispose()
        {
            _elevation.Dispose();
            _source?.Dispose();
            activate = null;
            checkedState = null;
            base.OnDispose();
        }
    }
}
