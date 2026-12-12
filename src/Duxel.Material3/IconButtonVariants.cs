using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The width of the icon button face within its interactive target.</summary>
public enum Material3IconButtonWidth { Uniform, Narrow, Wide }

/// <summary>How keyboard focus is shown on a Material icon button.</summary>
public enum Material3IconButtonFocusIndication { StateLayer, InsetRing }

/// <summary>Logical corners for the resting, pressed, and checked faces.</summary>
[UiDslOptions]
public sealed record Material3IconButtonShapes(Material3ButtonShapePreset Preset = Material3ButtonShapePreset.Round,
    Material3SurfaceCorners? Rest = null, Material3SurfaceCorners? Pressed = null, Material3SurfaceCorners? Checked = null)
{
    [UiDslOptions] public Material3ButtonCornerKind RestKind { get; init; }
    [UiDslOptions] public Material3ButtonCornerKind PressedKind { get; init; }
    [UiDslOptions] public Material3ButtonCornerKind CheckedKind { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? RestOutline { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? PressedOutline { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? CheckedOutline { get; init; }
}

/// <summary>Overrides the six enabled, disabled, and checked colors.</summary>
[UiDslOptions]
public sealed record Material3IconButtonColors(UiColor? Container = null, UiColor? Content = null,
    UiColor? DisabledContainer = null, UiColor? DisabledContent = null,
    UiColor? CheckedContainer = null, UiColor? CheckedContent = null);

/// <summary>Material 3 expressive icon button sizing and appearance.</summary>
[UiDslOptions]
public sealed record Material3IconButtonOptions(Material3ButtonSize Size = Material3ButtonSize.Small,
    Material3IconButtonWidth Width = Material3IconButtonWidth.Uniform)
{
    [UiDslOptions] public Material3IconButtonShapes? Shapes { get; init; }
    [UiDslOptions] public Material3IconButtonColors? Colors { get; init; }
    [UiDslOptions] public Material3SurfaceBorder? Border { get; init; }
    [UiDslOptions] public Material3Symbol? CheckedSymbol { get; init; }
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
    [UiDslOptions] public Material3IconButtonFocusIndication FocusIndication { get; init; }
    /// <summary>Changes the outline on press and selection. False keeps the resting outline in every state.</summary>
    [UiDslOptions] public bool AnimateShape { get; init; } = true;
    [UiDslOptions] public bool Enabled { get; init; } = true;
    [UiDslOptions] public bool ReducedMotion { get; init; }
    /// <summary>Minimum layout and input size in DIPs. Zero reserves only the visible face.</summary>
    [UiDslOptions] public float MinimumTargetSize { get; init; } = 48;
    /// <summary>Uses the theme's recommended icon and border colors in the standard and outlined variants.</summary>
    [UiDslOptions] public bool? Vibrant { get; init; }
    /// <summary>Decorative content owned by the button, within the token's icon bounds.</summary>
    [UiDslOptions] public UiWidget? Content { get; init; }
    [UiDslOptions] public UiWidget? CheckedContent { get; init; }
}

public static partial class Material
{
    public static UiWidget IconButton(string label, Material3Symbol symbol, Action onClick, Material3IconButtonOptions options)
        => IconButton(label, Symbol(symbol), onClick, options);
    public static UiWidget IconButton(string label, UiMenuIcon icon, Action onClick, Material3IconButtonOptions options)
        => CreateIconAction(label, icon, onClick, options, IconButtonStyle.Standard);
    public static UiWidget FilledIconButton(string label, Material3Symbol symbol, Action onClick, Material3IconButtonOptions options)
        => CreateIconAction(label, Symbol(symbol), onClick, options, IconButtonStyle.Filled);
    public static UiWidget FilledTonalIconButton(string label, Material3Symbol symbol, Action onClick, Material3IconButtonOptions options)
        => CreateIconAction(label, Symbol(symbol), onClick, options, IconButtonStyle.Tonal);
    public static UiWidget OutlinedIconButton(string label, Material3Symbol symbol, Action onClick, Material3IconButtonOptions options)
        => CreateIconAction(label, Symbol(symbol), onClick, options, IconButtonStyle.Outlined);

    public static UiWidget IconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected, Material3IconButtonOptions options)
        => CreateIconToggle(label, Symbol(symbol), selected, options, IconButtonStyle.Standard);
    public static UiWidget FilledIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected, Material3IconButtonOptions options)
        => CreateIconToggle(label, Symbol(symbol), selected, options, IconButtonStyle.Filled);
    public static UiWidget FilledTonalIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected, Material3IconButtonOptions options)
        => CreateIconToggle(label, Symbol(symbol), selected, options, IconButtonStyle.Tonal);
    public static UiWidget OutlinedIconToggleButton(string label, Material3Symbol symbol, UiBinding<bool> selected, Material3IconButtonOptions options)
        => CreateIconToggle(label, Symbol(symbol), selected, options, IconButtonStyle.Outlined);

    private enum IconButtonStyle { Standard, Filled, Tonal, Outlined }

    private static UiWidget CreateIconAction(string label, UiMenuIcon icon, Action onClick, Material3IconButtonOptions options, IconButtonStyle style)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return new ExpressiveIconAction(label, onClick, new IconButtonFace(options, style, icon));
    }

    private static UiWidget CreateIconToggle(string label, UiMenuIcon icon, UiBinding<bool> selected, Material3IconButtonOptions options, IconButtonStyle style)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        return new ExpressiveIconToggle(label, selected, new IconButtonFace(options, style, icon));
    }

    private readonly record struct IconButtonMetrics(float Height, float Icon, float Narrow, float Uniform, float Wide,
        float Square, float Pressed, float Outline)
    {
        internal static IconButtonMetrics For(Material3ButtonSize size) => size switch
        {
            Material3ButtonSize.ExtraSmall => new(32, 20, 28, 32, 40, 12, 8, 1),
            Material3ButtonSize.Small => new(40, 24, 32, 40, 52, 12, 8, 1),
            Material3ButtonSize.Medium => new(56, 24, 48, 56, 72, 16, 12, 1),
            Material3ButtonSize.Large => new(96, 32, 64, 96, 128, 28, 16, 2),
            Material3ButtonSize.ExtraLarge => new(136, 40, 104, 136, 184, 28, 16, 3),
            _ => throw new ArgumentOutOfRangeException(nameof(size))
        };

        internal UiVector2 Face(Material3IconButtonWidth width) => new(width switch
        {
            Material3IconButtonWidth.Uniform => Uniform,
            Material3IconButtonWidth.Narrow => Narrow,
            Material3IconButtonWidth.Wide => Wide,
            _ => throw new ArgumentOutOfRangeException(nameof(width))
        }, Height);
    }

    private sealed class IconButtonFace
    {
        private readonly IconButtonStyle _style;
        private readonly UiMenuIcon _icon;
        private readonly UiMenuIcon _checkedIcon;
        private readonly IconButtonMetrics _metrics;
        private readonly UiVector2 _face;
        private UiControlInteraction? _source;
        private ButtonCornerMotion _shapeMotion;

        internal IconButtonFace(Material3IconButtonOptions options, IconButtonStyle style, UiMenuIcon icon)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (icon.IsEmpty && options.Content is null)
                throw new ArgumentException("An icon or decorative content is required.", nameof(icon));
            if (options.Shapes is { } shapes)
            {
                if ((uint)shapes.Preset > (uint)Material3ButtonShapePreset.Square ||
                    (uint)shapes.RestKind > (uint)Material3ButtonCornerKind.Cut ||
                    (uint)shapes.PressedKind > (uint)Material3ButtonCornerKind.Cut ||
                    (uint)shapes.CheckedKind > (uint)Material3ButtonCornerKind.Cut)
                    throw new ArgumentOutOfRangeException(nameof(options));
                shapes.Rest?.Validate();
                shapes.Pressed?.Validate();
                shapes.Checked?.Validate();
            }
            if (options.Border is { } border && !ValidSurfaceDimension(border.Width))
                throw new ArgumentOutOfRangeException(nameof(options));
            if (!ValidSurfaceDimension(options.MinimumTargetSize))
                throw new ArgumentOutOfRangeException(nameof(options.MinimumTargetSize));
            if ((uint)options.FocusIndication > (uint)Material3IconButtonFocusIndication.InsetRing)
                throw new ArgumentOutOfRangeException(nameof(options));
            Options = options;
            _style = style;
            _icon = icon;
            _checkedIcon = options.CheckedSymbol is { } symbol ? Symbol(symbol) : icon;
            _metrics = IconButtonMetrics.For(options.Size);
            _face = _metrics.Face(options.Width);
        }

        internal Material3IconButtonOptions Options { get; }
        internal UiVector2 Target(UiControlContext context)
        {
            var minimum = InteractiveLayoutSize(context, Options.MinimumTargetSize);
            return new(MathF.Max(minimum, _face.X), MathF.Max(minimum, _face.Y));
        }
        internal UiVector2 FaceInset(UiVector2 size) => new(MathF.Max(0, (size.X - _face.X) * .5f), MathF.Max(0, (size.Y - _face.Y) * .5f));
        internal void Connect(Action invalidate)
        {
            if (Options.InteractionSource is { } source)
                _source = new(source, invalidate);
        }
        internal void Disconnect() => _source?.Dispose();

        internal void Paint(UiControlContext context, UiRect bounds, UiButtonInteraction interaction, bool? value)
        {
            var external = _source?.Update(context.Immediate, interaction, context.IsEnabled) ?? UiInteraction.None;
            var pressed = context.IsEnabled && (interaction.Held || (external & UiInteraction.Press) != 0);
            var selected = value == true;
            var width = MathF.Min(_face.X, bounds.Width);
            var height = MathF.Min(_face.Y, bounds.Height);
            if (width <= 0 || height <= 0)
                return;
            var surface = new UiRect(bounds.X + (bounds.Width - width) * .5f, bounds.Y + (bounds.Height - height) * .5f, width, height);
            var shape = Shape(context, surface, pressed, selected, value.HasValue);
            var (fill, ink, border, stroke) = Colors(context, value, pressed || interaction.Hovered);
            shape = shape with { Background = fill, Foreground = ink, BorderColor = border, BorderWidth = stroke };
            shape.Paint(context, surface);
            if (Options.ReducedMotion)
                context = context with { ReducedToggleMotion = true };
            PaintShapedButtonFeedback(context, surface, shape, ink, interaction, external,
                useFocusRing: Options.FocusIndication == Material3IconButtonFocusIndication.InsetRing);
            var size = MathF.Min(_metrics.Icon, MathF.Min(width, height));
            var iconBounds = new UiRect(surface.X + (width - size) * .5f, surface.Y + (height - size) * .5f, size, size);
            using var clip = shape.ClipContents(context, surface);
            var child = selected ? Options.CheckedContent ?? Options.Content : Options.Content;
            if (child is not null)
                UiMenuSlotLayout.RenderWidget(context, child, iconBounds, ink);
            else
                (selected ? _checkedIcon : _icon).Paint(context, iconBounds, ink, interaction);
        }

        private UiRoundedSurfaceStyle Shape(UiControlContext context, UiRect surface, bool pressed, bool selected, bool toggle)
        {
            var ui = context.Immediate;
            var size = new UiVector2(surface.Width, surface.Height);
            var full = MathF.Min(size.X, size.Y) * .5f;
            var shapes = Options.Shapes;
            pressed &= Options.AnimateShape;
            selected &= Options.AnimateShape;
            var rtl = context.RightToLeft;
            if ((pressed ? shapes?.PressedOutline : selected ? shapes?.CheckedOutline : shapes?.RestOutline) is { } outline)
                return ButtonOutline(outline, rtl);
            var square = (shapes?.Preset == Material3ButtonShapePreset.Square) != selected;
            var radius = pressed ? _metrics.Pressed : square ? _metrics.Square : full;
            var custom = pressed ? shapes?.Pressed : selected ? shapes?.Checked : shapes?.Rest;
            var kind = pressed ? shapes?.PressedKind : selected ? shapes?.CheckedKind : shapes?.RestKind;
            var useThemeShape = custom is null && kind != Material3ButtonCornerKind.Cut && (pressed || square);
            var themeShape = useThemeShape ? Material3Theme.ButtonShape(context.Theme, Options.Size, pressed) : null;
            var corners = custom?.ResolveUnfitted(size, rightToLeft: false) ??
                themeShape?.Resolve(size, rightToLeft: false) ?? new UiCornerRadii(radius, radius, radius, radius);
            var mirrored = custom?.ResolveUnfitted(size, rightToLeft: true) ??
                themeShape?.Resolve(size, rightToLeft: true) ?? corners;
            var family = themeShape?.CutCorners == true ? Material3ButtonCornerKind.Cut : kind ?? Material3ButtonCornerKind.Rounded;
            if (!Options.AnimateShape || shapes?.RestOutline is not null || shapes?.PressedOutline is not null ||
                (toggle && shapes?.CheckedOutline is not null))
                return ButtonCorners(rtl ? mirrored : corners, family, size);
            var snap = Options.ReducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var (damping, stiffness) = Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects);
            return _shapeMotion.Sample(ui, size, corners, family, snap, damping, stiffness, mirrored, rtl);
        }

        private (UiColor Fill, UiColor Ink, UiColor Border, float Stroke) Colors(UiControlContext context, bool? value, bool active)
        {
            var theme = context.Theme;
            var selected = value == true;
            if (theme.ForcedColors is { } forced)
            {
                var highlight = context.IsEnabled && (selected || active);
                var contrast = !context.IsEnabled ? forced.GrayText : highlight ? forced.HighlightText : forced.ButtonText;
                return (highlight ? forced.Highlight : forced.ButtonFace, contrast, contrast, 1);
            }
            var colors = Material3Theme.Colors(theme);
            var vibrant = Options.Vibrant ?? value.HasValue;
            var inherited = context.TextDefaults.Color ?? theme.Text;
            var neutral = vibrant ? colors.OnSurfaceVariant ?? colors.OnSurface : inherited;
            var border = vibrant ? colors.OutlineVariant ?? colors.Outline : inherited;
            var stroke = _style == IconButtonStyle.Outlined && !selected ? _metrics.Outline : 0;
            var (fill, ink) = _style switch
            {
                IconButtonStyle.Filled when value == false => (colors.SurfaceContainer, colors.OnSurfaceVariant ?? colors.OnSurface),
                IconButtonStyle.Filled => (colors.Primary, colors.OnPrimary),
                IconButtonStyle.Tonal when selected => (colors.Secondary ?? colors.Primary, colors.OnSecondary ?? colors.OnPrimary),
                IconButtonStyle.Tonal => (colors.SecondaryContainer ?? colors.PrimaryContainer, colors.OnSecondaryContainer ?? colors.OnPrimaryContainer),
                IconButtonStyle.Outlined when selected => (colors.InverseSurface ?? colors.OnSurface, colors.InverseOnSurface ?? colors.Surface),
                IconButtonStyle.Standard when selected => (default, colors.Primary),
                _ => (default, neutral)
            };
            var custom = Options.Colors;
            if (!context.IsEnabled)
            {
                var filled = _style is IconButtonStyle.Filled or IconButtonStyle.Tonal;
                fill = custom?.DisabledContainer ?? (filled
                    ? Material3Theme.WithOpacity(colors.OnSurface, .1f) : default);
                var disabledInk = filled ? colors.OnSurface : custom?.Content ?? (vibrant ? colors.OnSurface : inherited);
                ink = custom?.DisabledContent ?? DisabledColor(disabledInk);
                border = DisabledColor(border);
            }
            else if (custom is not null)
            {
                var container = selected ? custom.CheckedContainer : custom.Container;
                var content = selected ? custom.CheckedContent : custom.Content;
                var useContainerRole = selected ? _style != IconButtonStyle.Standard
                    : _style == IconButtonStyle.Tonal || (_style == IconButtonStyle.Filled && !value.HasValue);
                fill = container ?? fill;
                ink = content ?? (useContainerRole && container.HasValue ? SurfaceContentColor(in colors, fill, inherited) : ink);
            }
            return Options.Border is { } specified
                ? (fill, ink, specified.Color ?? border, specified.Width)
                : (fill, ink, border, stroke);

            static UiColor DisabledColor(UiColor color) => Material3Theme.WithOpacity(new(color.Rgba | 0xff000000), .38f);
        }
    }

    private sealed class ExpressiveIconAction : MaterialPressButton<ExpressiveIconActionPresentation>
    {
        internal ExpressiveIconAction(string label, Action onClick, IconButtonFace face) : base(label, onClick)
        {
            Face = face;
            if (face.Options.Content is { } content)
                OwnChild("content", content);
            Content = new(default, IconOnly: true);
            face.Connect(RequestFrame);
        }

        internal IconButtonFace Face { get; }
        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft) => Face.FaceInset(size);
        internal override bool HasDirectContactLayoutBounds => true;

        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(!Face.Options.Enabled);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }

        protected override void OnDispose()
        {
            Face.Disconnect();
            base.OnDispose();
        }
    }

    private readonly struct ExpressiveIconActionPresentation : IUiButtonPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
        {
            var target = ((ExpressiveIconAction)context.PaintOwner!).Face.Target(context);
            return new(MathF.Max(target.X, requestedSize.X), MathF.Max(target.Y, requestedSize.Y));
        }
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
            => ((ExpressiveIconAction)context.PaintOwner!).Face.Paint(context, bounds, interaction, null);
    }

    private sealed class ExpressiveIconToggle : MaterialPressToggle<UiReleaseButtonBehavior, ExpressiveIconTogglePresentation>
    {
        internal ExpressiveIconToggle(string label, UiBinding<bool> selected, IconButtonFace face) : base(label, selected)
        {
            Face = face;
            var content = face.Options.Content;
            var checkedContent = face.Options.CheckedContent;
            if (content is not null)
                ValidateOwnedChild("content", content);
            if (checkedContent is not null && !ReferenceEquals(content, checkedContent))
                ValidateOwnedChild("checked", checkedContent);
            if (content is not null)
                OwnChild("content", content);
            if (checkedContent is not null && !ReferenceEquals(content, checkedContent))
                OwnChild("checked", checkedContent);
            Content = new(default, IconOnly: true);
            face.Connect(RequestFrame);
        }

        internal IconButtonFace Face { get; }
        internal override UiVector2? InteractiveContentOffset(UiVector2 size, bool rightToLeft) => Face.FaceInset(size);
        internal override bool HasDirectContactLayoutBounds => true;

        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(!Face.Options.Enabled);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }

        protected override void OnDispose()
        {
            Face.Disconnect();
            base.OnDispose();
        }
    }

    private readonly struct ExpressiveIconTogglePresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => new(((ExpressiveIconToggle)context.PaintOwner!).Face.Target(context), default, default);
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout with { Size = allocatedSize };
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => ((ExpressiveIconToggle)context.PaintOwner!).Face.Paint(context, bounds, interaction, value);
    }
}
