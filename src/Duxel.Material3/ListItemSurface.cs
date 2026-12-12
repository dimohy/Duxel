using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class MaterialListItem(ListItemSlots content, UiContainerOptions layoutOptions, Material3ListItemOptions options,
        bool segmented, bool classic, bool enabled, SurfaceActivation? activation, Action? onLongClick)
        : UiContainerBox<ListItemBoxLayout, UiPlainContainerPresentation>(content, layoutOptions), IUiSurfaceInput
    {
        private MaterialRipple? _ripple;
        private UiControlInteraction? _interactions;
        private UiBoxShadow? _shadow;
        private UiInteraction _visualState;
        private MaterialEffectsSpring _topLeft, _topRight, _bottomRight, _bottomLeft, _elevation;
        private ListItemPaint? _paintedColors;
        private ListItemColorMotion? _colorMotion;
        private bool _hadPolygon, _cutCorners;
        private double? _holdDeadline;
        private UiVector2 _holdOrigin;
        private bool _heldActionRan;
        private int _pressFrame;

        private bool CanElevate => activation?.InteractionSource is not null || options.Elevation is { Resting: > 0 };
        internal override bool AllowsVisualOverflow => base.AllowsVisualOverflow || CanElevate || options.ShadowElevation is > 0;
        internal override bool WillPaintAboveSiblings(UiImmediateContext ui) => !classic && CanElevate && SampleElevation(ui) > 0;

        string IUiSurfaceInput.Label => activation!.Label;
        bool IUiSurfaceInput.Enabled => enabled;
        UiSurfaceInputKind IUiSurfaceInput.Kind => activation!.Kind;
        bool IUiSurfaceInput.Value => activation?.State?.Value == true;
        UiAccessibilityRole IUiSurfaceInput.AccessibilityRole => activation!.Kind switch
        {
            UiSurfaceInputKind.Select => UiAccessibilityRole.RadioButton,
            UiSurfaceInputKind.Toggle => UiAccessibilityRole.Checkbox,
            _ => UiAccessibilityRole.Button
        };

        void IUiSurfaceInput.Activate() => activation!.Activate();
        Action? IUiSurfaceInput.LongPressAction => onLongClick;
        string? IUiSurfaceInput.LongPressLabel => options.LongClickLabel;

        UiSurfaceLongPress IUiSurfaceInput.TrackLongPress(UiImmediateContext ui, UiButtonInteraction interaction)
        {
            if (onLongClick is null)
                return UiSurfaceLongPress.None;
            var frame = ui.GetFrameCount();
            if (!ui.IsControlEnabled || !ui.IsHostWindowActive || frame - _pressFrame > 1)
            {
                _holdDeadline = null;
                _heldActionRan = false;
            }
            _pressFrame = frame;
            var mouseDown = ui.IsMouseDown((int)UiMouseButton.Left);
            var mouseReleased = ui.IsMouseReleased((int)UiMouseButton.Left);
            if (interaction.Held && mouseDown && ui.IsMouseClicked((int)UiMouseButton.Left))
            {
                _holdOrigin = ui.GetMousePos();
                _holdDeadline = ui.GetTime() + .5;
                _heldActionRan = false;
            }
            if (_holdDeadline is { } deadline)
            {
                var point = ui.GetMousePos();
                var tooFar = float.Hypot(point.X - _holdOrigin.X, point.Y - _holdOrigin.Y) > 8;
                if (!interaction.Hovered || tooFar || !(interaction.Held && mouseDown || interaction.Activated && mouseReleased))
                    _holdDeadline = null;
                else if (ui.GetTime() >= deadline)
                {
                    _holdDeadline = null;
                    _heldActionRan = mouseDown;
                    return UiSurfaceLongPress.Activate;
                }
                else
                    ui.RequestFrameAt(deadline);
            }
            if (mouseDown)
                return UiSurfaceLongPress.None;
            var suppress = _heldActionRan;
            _heldActionRan = false;
            _holdDeadline = null;
            return suppress ? UiSurfaceLongPress.SuppressClick : UiSurfaceLongPress.None;
        }

        void IUiSurfaceInput.PaintInteraction(UiImmediateContext ui, UiControlContext context, UiRect surface,
            UiRoundedSurfaceStyle style, UiButtonInteraction input)
        {
            var interactive = enabled && context.IsEnabled && ui.IsHostWindowActive;
            var external = activation!.InteractionSource is { } source
                ? (_interactions ??= new(source, RequestFrame)).Update(ui, input, interactive) : UiInteraction.None;
            var visual = interactive ? external |
                (input.Held ? UiInteraction.Press : UiInteraction.None) |
                (input.Hovered && !ui.IsTouchContact ? UiInteraction.Hover : UiInteraction.None) |
                (input.Focused ? UiInteraction.Focus : UiInteraction.None) : UiInteraction.None;
            if (_visualState != visual)
            {
                _visualState = visual;
                ui.RequestFrameAt(ui.GetTime());
            }
            MaterialRipple.Paint(ref _ripple, context, surface, style, style.Foreground, input, external,
                interactive, Material3Theme.IsExpressive(context.Theme), options.ReducedMotion, patternedTouch: true);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            var theme = context.Theme;
            var selected = activation?.State?.Value == true;
            var active = enabled && context.IsEnabled;
            var forced = theme.ForcedColors;
            var state = active && ui.IsHostWindowActive ? _visualState : UiInteraction.None;
            var dragged = (state & UiInteraction.Drag) != 0;
            var snap = options.ReducedMotion || ui.HostPrefersReducedMotion || forced.HasValue;
            var (damping, stiffness) = Material3Theme.Spring(theme, Material3SpringRole.FastSpatial);
            var paint = ResolveColors(theme, selected, active, dragged);
            if (forced is { } contrast)
            {
                var container = selected && active ? contrast.Highlight : contrast.Canvas;
                var ink = !active ? contrast.GrayText : selected ? contrast.HighlightText : contrast.CanvasText;
                paint = new(container, ink, ink, ink, ink, ink);
            }
            var tonal = AddSurfaceElevation(ui, options.TonalElevation ?? 0);
            if (classic && !forced.HasValue)
                paint = paint with { Container = ElevatedSurfaceColor(Material3Theme.Colors(theme), paint.Container, tonal) };
            if (snap)
                _colorMotion = null;
            else if (_paintedColors is { } previous && previous != paint)
                _colorMotion ??= new(previous, ui.GetTime());
            content.Paint = _colorMotion?.Sample(ui, paint, snap: false) ?? paint;
            _paintedColors = content.Paint;

            var size = new UiVector2(layout.Surface.Width, layout.Surface.Height);
            var customShape = ResolveShape(state, selected, Material3Theme.Shapes(theme), size, context.RightToLeft,
                out var target, out var cut);
            var polygon = customShape?.Polygon?.Outline;
            var corners = AnimateCorners(ui, target, size, snap || _hadPolygon || polygon is not null || _cutCorners != cut, damping, stiffness);
            _hadPolygon = polygon is not null;
            _cutCorners = cut;
            var shadowOptions = UiAndroidElevationShadow.Create(SampleElevation(ui));
            var shadow = shadowOptions == default ? null : _shadow ??= new(shadowOptions);
            var uniform = corners.Uniform && !cut && polygon is null;
            var style = new UiRoundedSurfaceStyle(content.Paint.Container, content.Paint.Headline, uniform ? corners.TopLeft : 0,
                shadowOptions, default, RoundBottomCorners: true, Polygon: polygon,
                Corners: uniform || polygon is not null ? null : corners, CutCorners: cut);

            using var tone = classic ? ui.BeginSurfaceTonalScope(tonal) : (UiImmediateContext.SurfaceTonalScope?)null;
            if (!enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try
            {
                ui.RenderContainer<UiPlainContainerPresentation>(Child, layout, style, shadow, activation is null ? null : this,
                    analyticShadow: cut);
            }
            finally { if (!enabled) ui.PopItemFlag(); }
        }

        private float SampleElevation(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            if (context.Theme.ForcedColors.HasValue)
                return 0;
            if (classic)
                return options.ShadowElevation ?? 0;
            if (!CanElevate)
                return 0;
            var dragged = enabled && context.IsEnabled && ui.IsHostWindowActive && (_visualState & UiInteraction.Drag) != 0;
            var target = dragged ? options.Elevation?.Dragged ?? 8 : options.Elevation?.Resting ?? 0;
            var snap = options.ReducedMotion || ui.HostPrefersReducedMotion;
            return MathF.Max(0, _elevation.Update(ui, target, snap,
                Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial)));
        }

        private ListItemPaint ResolveColors(UiTheme theme, bool selected, bool active, bool dragged)
        {
            var scheme = Material3Theme.Colors(theme);
            var normalFill = options.ContainerColor ?? scheme.Surface;
            if (!active)
            {
                var disabled = Material3Theme.WithOpacity(options.ContentColor ?? scheme.OnSurface, .38f);
                var supporting = Material3Theme.WithOpacity(options.SupportingColor ?? options.ContentColor ?? scheme.OnSurface, .38f);
                return new ListItemPaint(normalFill, disabled, disabled, disabled, disabled, supporting).With(options.Colors?.Disabled);
            }
            if (dragged || selected)
            {
                var container = dragged ? scheme.TertiaryContainer ?? scheme.SecondaryContainer ?? scheme.PrimaryContainer
                    : options.SelectedContainerColor ?? scheme.SecondaryContainer ?? scheme.PrimaryContainer;
                var ink = options.ContentColor ?? (dragged ? scheme.OnTertiaryContainer : scheme.OnSecondaryContainer) ?? scheme.OnPrimaryContainer;
                return new ListItemPaint(container, ink, ink, ink, ink, options.SupportingColor ?? ink)
                    .With(dragged ? options.Colors?.Dragged : options.Colors?.Selected);
            }
            var headline = options.ContentColor ?? scheme.OnSurface;
            var slotInk = scheme.OnSurfaceVariant ?? headline;
            var supportingInk = options.SupportingColor ?? slotInk;
            return new ListItemPaint(normalFill, headline, slotInk, slotInk, slotInk, supportingInk).With(options.Colors?.Resting);
        }

        private Material3ListItemShape? ResolveShape(UiInteraction state, bool selected, Material3ThemeShapes? themeShapes,
            UiVector2 size, bool rtl, out UiCornerRadii target, out bool cut)
        {
            cut = false;
            if (options.CornerRadius is { } exact)
            {
                target = new(exact, exact, exact, exact);
                return null;
            }
            if (classic)
            {
                target = default;
                return null;
            }

            var shapes = options.Shapes;
            var presentation = (state, selected) switch
            {
                _ when (state & UiInteraction.Press) != 0 => (shapes?.Pressed, themeShapes?.Large, 16f),
                _ when (state & UiInteraction.Drag) != 0 => (shapes?.Dragged, themeShapes?.Large, 16f),
                (_, true) => (shapes?.Selected, themeShapes?.Large, 16f),
                _ when (state & UiInteraction.Focus) != 0 => (shapes?.Focused, themeShapes?.Large, 16f),
                _ when (state & UiInteraction.Hover) != 0 => (shapes?.Hovered, themeShapes?.Medium, 12f),
                _ => (shapes?.Resting, themeShapes?.ExtraSmall, 4f)
            };
            var (shape, token, radius) = presentation;
            target = token?.ResolveUnfitted(size, rtl) ?? new(radius, radius, radius, radius);
            const UiInteraction shapedStates = UiInteraction.Press | UiInteraction.Drag | UiInteraction.Focus | UiInteraction.Hover;
            if (segmented && !selected && (state & shapedStates) == 0 && options.Position != Material3ListItemPosition.Middle)
            {
                var outer = themeShapes?.Large?.ResolveUnfitted(size, rtl) ?? new(16, 16, 16, 16);
                target = options.Position switch
                {
                    Material3ListItemPosition.First => new(outer.TopLeft, outer.TopRight, target.BottomRight, target.BottomLeft),
                    Material3ListItemPosition.Last => new(target.TopLeft, target.TopRight, outer.BottomRight, outer.BottomLeft),
                    _ => outer
                };
            }

            if (shape?.CornerRadius is { } explicitRadius)
                target = new(explicitRadius, explicitRadius, explicitRadius, explicitRadius);
            else if (shape?.Corners is { } explicitCorners)
                target = explicitCorners.ResolveUnfitted(size, rtl);
            cut = shape?.CutCorners ?? token?.CutCorners ?? false;
            return shape;
        }

        private UiCornerRadii AnimateCorners(UiImmediateContext ui, UiCornerRadii target, UiVector2 size, bool snap, double damping, double stiffness)
        {
            var now = ui.GetTime();
            var result = new UiCornerRadii(Sample(ref _topLeft, target.TopLeft), Sample(ref _topRight, target.TopRight),
                Sample(ref _bottomRight, target.BottomRight), Sample(ref _bottomLeft, target.BottomLeft));
            if (!_topLeft.Settled || !_topRight.Settled || !_bottomRight.Settled || !_bottomLeft.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return Material3SurfaceCorners.Fit(result, size);

            float Sample(ref MaterialEffectsSpring spring, float value)
                => MathF.Max(0, spring.Advance(now, value, snap, damping, stiffness, .02, .1));
        }

        protected override void OnDispose()
        {
            _interactions?.Dispose();
            _shadow?.Dispose();
            base.OnDispose();
        }
    }
}

