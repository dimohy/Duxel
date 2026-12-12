using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3ChipOptions DefaultChipOptions = new();
    private static readonly Material3ChipOptions LegacySelectionChipOptions = new() { ShowSelectionIcon = true };
    private static readonly Material3ButtonElevation FlatChipElevation = new();
    private static readonly Material3ButtonElevation ElevatedChipElevation = new(1, 1, 1, 3);

    public static UiWidget AssistChip(string label, Action onClick) => AssistChip(label, onClick, DefaultChipOptions);
    public static UiWidget ElevatedAssistChip(string label, Action onClick) => ElevatedAssistChip(label, onClick, DefaultChipOptions);
    public static UiWidget SuggestionChip(string label, Action onClick) => SuggestionChip(label, onClick, DefaultChipOptions);
    public static UiWidget ElevatedSuggestionChip(string label, Action onClick) => ElevatedSuggestionChip(label, onClick, DefaultChipOptions);
    public static UiWidget FilterChip(string label, UiBinding<bool> selected) => FilterChip(label, selected, LegacySelectionChipOptions);
    public static UiWidget ElevatedFilterChip(string label, UiBinding<bool> selected) => ElevatedFilterChip(label, selected, LegacySelectionChipOptions);
    public static UiWidget InputChip(string label, UiBinding<bool> selected) => InputChip(label, selected, LegacySelectionChipOptions);

    public static UiWidget AssistChip(string label, Action onClick, Material3ChipOptions options)
        => new ActionChip(label, onClick, new(options, ChipKind.Assist, elevated: false));
    public static UiWidget ElevatedAssistChip(string label, Action onClick, Material3ChipOptions options)
        => new ActionChip(label, onClick, new(options, ChipKind.Assist, elevated: true));
    public static UiWidget SuggestionChip(string label, Action onClick, Material3ChipOptions options)
        => new ActionChip(label, onClick, new(options, ChipKind.Suggestion, elevated: false));
    public static UiWidget ElevatedSuggestionChip(string label, Action onClick, Material3ChipOptions options)
        => new ActionChip(label, onClick, new(options, ChipKind.Suggestion, elevated: true));
    public static UiWidget FilterChip(string label, UiBinding<bool> selected, Material3ChipOptions options)
        => new SelectionChip(label, selected, new(options, ChipKind.Filter, elevated: false));
    public static UiWidget ElevatedFilterChip(string label, UiBinding<bool> selected, Material3ChipOptions options)
        => new SelectionChip(label, selected, new(options, ChipKind.Filter, elevated: true));
    public static UiWidget InputChip(string label, UiBinding<bool> selected, Material3ChipOptions options)
        => new SelectionChip(label, selected, new(options, ChipKind.Input, elevated: false));

    private enum ChipKind { Assist, Suggestion, Filter, Input }

    private sealed class ActionChip : MaterialPressButton<ActionChipPresentation>
    {
        internal ActionChip(string label, Action onClick, ChipFace face) : base(label, onClick)
        {
            Face = face;
            AdoptOwnedChildren(face.Children);
            Content = new(default, IconOnly: face.Options.LabelContent is not null);
            face.Connect(RequestFrame);
        }

        internal ChipFace Face { get; }
        protected override bool CanRetainMeasurement => Face.RetainsMeasurement;

        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(!Face.Options.Enabled);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }

        protected override void OnDispose()
        {
            Face.Dispose();
            base.OnDispose();
        }
    }

    private sealed class SelectionChip : MaterialPressToggle<UiReleaseButtonBehavior, SelectionChipPresentation>
    {
        internal SelectionChip(string label, UiBinding<bool> selected, ChipFace face) : base(label, selected)
        {
            Face = face;
            AdoptOwnedChildren(face.Children);
            Content = new(default, IconOnly: face.Options.LabelContent is not null);
            ReducedMotion = face.Options.ReducedMotion;
            face.Connect(RequestFrame);
        }

        internal ChipFace Face { get; }
        protected override bool CanRetainMeasurement => Face.RetainsMeasurement;

        protected override void RenderControl(UiImmediateContext ui)
        {
            ui.BeginDisabled(!Face.Options.Enabled);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }

        protected override void OnDispose()
        {
            Face.Dispose();
            base.OnDispose();
        }
    }

    private readonly struct ActionChipPresentation : IUiButtonPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiMediumTypeface, LabelLargeScale>(hasText);

        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
        {
            var size = ((ActionChip)context.PaintOwner!).Face.Measure(context, textSize);
            return new(MathF.Max(size.X, requestedSize.X), MathF.Max(size.Y, requestedSize.Y));
        }

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
            => ((ActionChip)context.PaintOwner!).Face.Paint(context, text, textSize, bounds, interaction, selected: false);
    }

    private readonly struct SelectionChipPresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.Checkbox;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => ActionChipPresentation.BeginText(context, hasText);
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
        {
            var owner = (SelectionChip)context.PaintOwner!;
            return new(owner.Face.Measure(context, textSize, owner.Value.Value), default, default);
        }
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 size) => layout with { Size = size };
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => ((SelectionChip)context.PaintOwner!).Face.Paint(context, text, textSize, bounds, interaction, value == true);
    }

    private sealed class ChipFace
    {
        private readonly ChipKind _kind;
        private readonly bool _elevated;
        private readonly UiEdgeInsets _padding;
        private readonly float _leadingGap, _trailingGap;
        private readonly UiWidget? _leading;
        private readonly bool _selectionIcon;
        private readonly bool _fixedSelectionIcon;
        private readonly bool _liveLeading, _liveTrailing;
        private ChipIconMotion _leadingMotion, _trailingMotion;
        private WeakReference<UiImmediateContext>? _slotContext;
        private int _slotFrame;
        private bool _retargetNextFrame;
        private (bool Leading, bool Trailing) _slotTargets;
        private IconFrame _slotSample;
        private IconSizes? _measuredIcons;
        private ButtonCornerMotion _corners;
        private ButtonElevationMotion _elevation;
        private UiControlInteraction? _source;
        private UiPaintGroup? _leadingPaint, _trailingPaint;

        internal ChipFace(Material3ChipOptions options, ChipKind kind, bool elevated)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
            ValidateShape(options.Shape);
            if (options.Shapes is { } shapes)
            {
                if (options.Shape is not null)
                    throw new ArgumentException("Specify either one outline or a set of expressive outlines.", nameof(options));
                ValidateShape(shapes.Rest);
                ValidateShape(shapes.Selected);
                ValidateShape(shapes.Pressed);
            }
            if (!ValidButtonElevation(options.Elevation) || !ValidSurfaceDimension(options.DraggedElevation) ||
                options.LeadingSpacing is { } leadingGap && !ValidSurfaceDimension(leadingGap) ||
                options.TrailingSpacing is { } trailingGap && !ValidSurfaceDimension(trailingGap))
                throw new ArgumentOutOfRangeException(nameof(options));
            ValidateBorder(options.Border);
            ValidateBorder(options.Colors?.Unselected?.Border);
            ValidateBorder(options.Colors?.Selected?.Border);
            ValidateBorder(options.Colors?.Disabled?.Border);
            ValidateBorder(options.Colors?.DisabledSelected?.Border);
            _kind = kind;
            _elevated = elevated;
            _leading = options.Avatar ?? options.LeadingIcon;
            _selectionIcon = kind is ChipKind.Filter or ChipKind.Input && options.ShowSelectionIcon && _leading is null;
            _fixedSelectionIcon = _selectionIcon && ReferenceEquals(options, LegacySelectionChipOptions);
            _liveLeading = options.LeadingContentVisible is not null || _selectionIcon && !_fixedSelectionIcon;
            _liveTrailing = options.TrailingIconVisible is not null;
            _padding = options.ContentPadding ?? (kind == ChipKind.Input
                ? new UiEdgeInsets(options.Avatar is not null || options.LeadingIcon is null && !_selectionIcon ? 4 : 8,
                    0, options.TrailingIcon is null ? 4 : 8, 0)
                : new(8, 0));
            new UiContainerOptions(Padding: _padding).Validate();
            _leadingGap = options.LeadingSpacing ?? (options.Shapes is not null && (_leading is not null || _selectionIcon) ? 4 : 8);
            _trailingGap = options.TrailingSpacing ?? (options.Shapes is not null && options.TrailingIcon is not null ? 4 : 8);
            var children = new List<UiKeyedWidget>(4);
            if (options.LabelContent is { } label)
                children.Add(new("label", label));
            if (options.LeadingIcon is { } leading)
                children.Add(new("leading", leading));
            if (options.TrailingIcon is { } trailing)
                children.Add(new("trailing", trailing));
            if (options.Avatar is { } avatar)
                children.Add(new("avatar", avatar));
            Children = children.ToArray();
        }

        private static void ValidateShape(Material3ChipShape? shape)
        {
            if (shape is null)
                return;
            if (shape.Radius is { } radius && !ValidSurfaceDimension(radius) ||
                (uint)shape.Kind > (uint)Material3ButtonCornerKind.Cut)
                throw new ArgumentOutOfRangeException(nameof(shape));
            if (shape.Radius.HasValue && shape.Corners is not null ||
                shape.Polygon is not null && (shape.Radius.HasValue || shape.Corners is not null || shape.Kind != Material3ButtonCornerKind.Rounded))
                throw new ArgumentException("Specify one chip contour.", nameof(shape));
            shape.Corners?.Validate();
        }

        private static void ValidateBorder(Material3SurfaceBorder? border)
        {
            if (border is not null && !ValidSurfaceDimension(border.Width))
                throw new ArgumentOutOfRangeException(nameof(border));
        }

        internal Material3ChipOptions Options { get; }
        internal UiKeyedWidget[] Children { get; }
        internal bool RetainsMeasurement => !TracksVisibility && Children.All(slot => slot.Widget.RetainsMeasurement);
        private bool Selectable => _kind is ChipKind.Filter or ChipKind.Input;
        private bool TracksVisibility => _liveLeading || _liveTrailing;

        internal void Connect(Action invalidate)
        {
            if (Options.InteractionSource is { } source)
                _source = new(source, invalidate);
        }

        internal void Dispose()
        {
            _source?.Dispose();
            _elevation.Dispose();
            _leadingPaint?.Dispose();
            _trailingPaint?.Dispose();
        }

        private readonly record struct IconFrame(ChipIconPresence Leading, ChipIconPresence Trailing);
        private readonly record struct IconSizes(UiVector2 Leading, UiVector2 Trailing);
        private readonly record struct Layout(IconSizes NaturalIcons, IconSizes VisibleIcons, UiVector2 Label, float Width, float Height);

        private IconFrame SampleIcons(UiControlContext context, bool selected)
        {
            var leading = (_leading is not null || _selectionIcon && selected) && (Options.LeadingContentVisible?.Value ?? true);
            var trailing = Options.TrailingIcon is not null && (Options.TrailingIconVisible?.Value ?? true);
            if (!TracksVisibility)
                return new(_fixedSelectionIcon ? new(1, selected ? 1 : 0) : ChipIconPresence.Immediate(leading),
                    ChipIconPresence.Immediate(trailing));

            var ui = context.Immediate;
            var frame = ui.GetFrameCount();
            var time = ui.GetTime();
            var targets = (leading, trailing);
            if (_slotContext is { } reference && reference.TryGetTarget(out var previous) && ReferenceEquals(previous, ui))
            {
                // Input can retarget the chip after layout in this frame. Keep paint and hit bounds together.
                if (frame == _slotFrame)
                {
                    _retargetNextFrame = _slotTargets != targets;
                    return _slotSample;
                }
            }
            else
            {
                (_slotContext ??= new(ui)).SetTarget(ui);
                _leadingMotion = default;
                _trailingMotion = default;
            }
            _slotFrame = frame;
            _slotTargets = targets;
            _retargetNextFrame = false;
            _measuredIcons = null;
            var snap = !Selectable || Options.ReducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var expressiveShape = Options.Shapes is not null;
            return _slotSample = new(
                _liveLeading ? _leadingMotion.Update(time, leading, snap, expressiveShape, context.Theme) : ChipIconPresence.Immediate(leading),
                _liveTrailing ? _trailingMotion.Update(time, trailing, snap, expressiveShape, context.Theme) : ChipIconPresence.Immediate(trailing));
        }

        private Layout MeasureContent(UiControlContext context, UiVector2 text, float width, float height, IconFrame icons,
            IconSizes? measuredIcons = null)
        {
            var available = width;
            width = MathF.Max(0, width - _padding.Left - _padding.Right - _leadingGap - _trailingGap);
            height = MathF.Max(0, height - _padding.Top - _padding.Bottom);
            var naturalLeading = measuredIcons?.Leading ?? (icons.Leading.Width > 0
                ? _selectionIcon ? new UiVector2(MathF.Min(18, width), MathF.Min(18, height)) : MeasureSlot(_leading, width, height)
                : default);
            var leading = VisibleSize(naturalLeading, icons.Leading.Width, width, height);
            var naturalTrailing = measuredIcons?.Trailing ?? (icons.Trailing.Width > 0
                ? MeasureSlot(Options.TrailingIcon, width - leading.X, height) : default);
            var trailing = VisibleSize(naturalTrailing, icons.Trailing.Width, width - leading.X, height);
            var labelWidth = MathF.Max(0, width - leading.X - trailing.X);
            UiVector2 label;
            if (Options.LabelContent is { } content)
            {
                using var typography = context.BeginTextDefaults(ToTextDefaults(context.Theme, Material3TextStyle.LabelLarge));
                label = MeasureSlot(content, labelWidth, height);
            }
            else
            {
                // Compare in the same order used for measurement. Subtracting
                // padding and icons from the allocated width can lose one ULP
                // and ellipsize a perfectly fitting label.
                var full = WidthWithSlots(text.X) <= available;
                label = new(full ? text.X : MathF.Min(text.X, labelWidth), MathF.Min(text.Y, height));
            }
            return new(new(naturalLeading, naturalTrailing), new(leading, trailing), label,
                WidthWithSlots(label.X),
                MathF.Max(32, _padding.Top + MathF.Max(label.Y, MathF.Max(leading.Y, trailing.Y)) + _padding.Bottom));

            float WidthWithSlots(float size) =>
                _padding.Left + leading.X + _leadingGap + size + _trailingGap + trailing.X + _padding.Right;

            UiVector2 MeasureSlot(UiWidget? slot, float available, float cross)
                => slot is null || available <= 0 || cross <= 0 ? default
                    : context.Immediate.MeasureClippedLayoutDecoration(slot, new(0, available, 0, cross));

            static UiVector2 VisibleSize(UiVector2 natural, float progress, float available, float cross)
                => progress <= 0 ? default : new(MathF.Min(available, natural.X * progress), MathF.Min(cross, natural.Y));
        }

        internal UiVector2 Measure(UiControlContext context, UiVector2 text, bool selected = false)
        {
            var icons = SampleIcons(context, selected);
            var limits = context.LayoutConstraints;
            var layout = MeasureContent(context, text, Selectable ? MathF.Min(1000, limits.MaxWidth) : limits.MaxWidth, limits.MaxHeight, icons);
            if (TracksVisibility)
                _measuredIcons = layout.NaturalIcons;
            var minimum = InteractiveLayoutSize(context);
            return new(MathF.Max(minimum, layout.Width), MathF.Max(minimum, layout.Height));
        }

        internal void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiButtonInteraction input, bool selected)
        {
            var icons = SampleIcons(context, selected);
            if (_retargetNextFrame || !_leadingMotion.Settled || !_trailingMotion.Settled)
                context.Immediate.RequestFrameAt(context.Immediate.GetTime() + UiTransitionOptions.DefaultFrameIntervalSeconds);
            var layout = MeasureContent(context, textSize, bounds.Width, bounds.Height, icons, _measuredIcons);
            var width = MathF.Min(bounds.Width, layout.Width);
            var height = MathF.Min(bounds.Height, layout.Height);
            if (width <= 0 || height <= 0)
                return;
            var surface = new UiRect(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
            var external = _source?.Update(context.Immediate, input, context.IsEnabled) ?? UiInteraction.None;
            var pressed = context.IsEnabled && (input.Held || (external & UiInteraction.Press) != 0);
            var appearance = ResolveColors(context, selected);
            var shape = Shape(context, new(width, height), selected, pressed) with
            {
                Background = appearance.Container,
                Foreground = appearance.Label,
                BorderColor = appearance.Border,
                BorderWidth = appearance.Stroke,
            };
            if (Options.ReducedMotion)
                context = context with { ReducedToggleMotion = true };
            _elevation.Paint(context, surface, shape, Options.Elevation ?? (_elevated ? ElevatedChipElevation : FlatChipElevation),
                input, external, context.ReducedToggleMotion, Options.DraggedElevation);
            shape.Paint(context, surface);
            PaintShapedButtonFeedback(context, surface, shape, appearance.Label, input, external, useFocusRing: false);
            using var clip = shape.ClipContents(context, surface);

            var y = surface.Y + _padding.Top + MathF.Max(0, surface.Height - _padding.Top - _padding.Bottom) / 2;
            var leadingStart = _padding.Left;
            var trailingEnd = surface.Width - _padding.Right;
            var leading = Place(leadingStart, layout.VisibleIcons.Leading);
            var label = Place(leadingStart + layout.VisibleIcons.Leading.X + _leadingGap, layout.Label);
            var trailing = Place(trailingEnd - layout.VisibleIcons.Trailing.X, layout.VisibleIcons.Trailing);
            if (leading.Width > 0 && leading.Height > 0 && icons.Leading.Opacity > 0)
            {
                using var slot = context.Clip(leading);
                var full = Place(leadingStart, layout.NaturalIcons.Leading);
                if (_leading is { } widget)
                    PaintIcon(context, widget, full, Options.Avatar is not null ? appearance.Label : appearance.Leading,
                        icons.Leading.Opacity, Options.Avatar is not null, ref _leadingPaint);
                else if (_selectionIcon)
                    Symbol(Material3Symbol.Check).Paint(context, full, Material3Theme.WithOpacity(appearance.Leading, icons.Leading.Opacity), input);
            }
            if (Options.LabelContent is { } labelWidget)
            {
                using var typography = context.BeginTextDefaults(ToTextDefaults(context.Theme, Material3TextStyle.LabelLarge));
                UiMenuSlotLayout.RenderWidget(context, labelWidget, label, appearance.Label);
            }
            else if (label.Width > 0)
            {
                if (textSize.X > label.Width)
                    (text, textSize) = context.FitTextWithEllipsis(text, label.Width);
                context.TypographyButtonText(text, label, textSize, appearance.Label);
            }
            if (Options.TrailingIcon is { } trailingWidget && trailing.Width > 0 && trailing.Height > 0 && icons.Trailing.Opacity > 0)
            {
                using var slot = context.Clip(trailing);
                var full = Place(trailingEnd - layout.NaturalIcons.Trailing.X, layout.NaturalIcons.Trailing);
                PaintIcon(context, trailingWidget, full, appearance.Trailing, icons.Trailing.Opacity, avatar: false, ref _trailingPaint);
            }

            UiRect Place(float offset, UiVector2 size) => new(
                surface.X + (context.RightToLeft ? surface.Width - offset - size.X : offset), y - size.Y / 2, size.X, size.Y);
        }

        private static void PaintIcon(UiControlContext context, UiWidget widget, UiRect bounds, UiColor color,
            float opacity, bool avatar, ref UiPaintGroup? group)
        {
            var radius = MathF.Min(bounds.Width, bounds.Height) / 2;
            using var clip = avatar ? context.RoundedClip(bounds, radius) : default;
            if (avatar && !context.IsEnabled && !context.Theme.ForcedColors.HasValue)
                opacity *= .38f;
            if (opacity >= 1)
                UiMenuSlotLayout.RenderWidget(context, widget, bounds, color);
            else
            {
                using var defaults = context.BeginTextDefaults(new(Color: color));
                var ui = context.Immediate;
                ui.PushStyleColor(UiStyleColor.Text, color);
                try { ui.RenderCompositedLayoutDecoration(widget, bounds, group ??= new(), opacity, bounds); }
                finally { ui.PopStyleColor(); }
            }
        }

        private UiRoundedSurfaceStyle Shape(UiControlContext context, UiVector2 size, bool selected, bool pressed)
        {
            var shapes = Options.Shapes;
            var shape = Options.Shape ?? (pressed ? shapes?.Pressed : selected ? shapes?.Selected : shapes?.Rest);
            if (shape?.Polygon is { } outline)
                return ButtonOutline(outline, context.RightToLeft);
            var themeShapes = Material3Theme.Shapes(context.Theme);
            var themeShape = shape is not null || shapes is not null && selected && !pressed ? null
                : shapes is null || pressed ? themeShapes?.Small : themeShapes?.Medium;
            var radius = shape?.Radius ?? (shapes is null || pressed ? 8 : selected ? MathF.Min(size.X, size.Y) / 2 : 12);
            var corners = shape?.Corners?.ResolveUnfitted(size, context.RightToLeft)
                ?? themeShape?.Resolve(size, context.RightToLeft) ?? new UiCornerRadii(radius, radius, radius, radius);
            var kind = shape?.Kind ?? (themeShape?.CutCorners == true ? Material3ButtonCornerKind.Cut : Material3ButtonCornerKind.Rounded);
            if (shapes is null || !context.IsPresentationPass || shapes.Rest?.Polygon is not null ||
                shapes.Selected?.Polygon is not null || shapes.Pressed?.Polygon is not null)
                return ButtonCorners(corners, kind, size);
            var (damping, stiffness) = Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial);
            return _corners.Sample(context.Immediate, size, corners, kind, Options.ReducedMotion || SnapSelection(context),
                damping, stiffness);
        }

        private readonly record struct Palette(UiColor Container, UiColor Label, UiColor Leading, UiColor Trailing, UiColor Border, float Stroke);

        private Palette ResolveColors(UiControlContext context, bool selected)
        {
            var enabled = context.IsEnabled;
            if (context.Theme.ForcedColors is { } contrast)
            {
                var accent = enabled && selected;
                var ink = !enabled ? contrast.GrayText : accent ? contrast.HighlightText : contrast.ButtonText;
                return new(accent ? contrast.Highlight : contrast.ButtonFace, ink, ink, ink, ink, 1);
            }
            var palette = Material3Theme.Colors(context.Theme);
            var state = (enabled, selected) switch
            {
                (true, true) => Options.Colors?.Selected,
                (true, false) => Options.Colors?.Unselected,
                (false, true) => Options.Colors?.DisabledSelected,
                _ => Options.Colors?.Disabled,
            };
            var disabledInk = Material3Theme.WithOpacity(palette.OnSurface, .38f);
            var neutral = palette.OnSurfaceVariant ?? palette.OnSurface;
            var selectedInk = palette.OnSecondaryContainer ?? palette.OnPrimaryContainer;
            var label = !enabled ? disabledInk : selected ? selectedInk : _kind == ChipKind.Assist ? palette.OnSurface : neutral;
            var leading = !enabled ? disabledInk : selected ? _kind == ChipKind.Input ? palette.Primary : selectedInk
                : _kind == ChipKind.Input || Options.Shapes is not null && Selectable ? neutral : palette.Primary;
            var trailing = !enabled ? disabledInk : _kind == ChipKind.Assist ? palette.Primary : label;
            var fill = !enabled ? selected || _elevated ? Material3Theme.WithOpacity(palette.OnSurface, .12f) : default
                : selected ? palette.SecondaryContainer ?? palette.PrimaryContainer
                : _elevated ? palette.SurfaceContainerLow ?? palette.SurfaceContainer : default;
            var border = state?.Border ?? Options.Border;
            var outline = enabled ? palette.OutlineVariant ?? palette.Outline : Material3Theme.WithOpacity(palette.OnSurface, .12f);
            return new(state?.Container ?? fill, state?.Label ?? label, state?.LeadingIcon ?? leading,
                state?.TrailingIcon ?? trailing, border?.Color ?? outline, border?.Width ?? (_elevated || selected ? 0 : 1));
        }
    }
}
