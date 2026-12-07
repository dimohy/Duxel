using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class MaterialListItem(ListItemSlots content, UiContainerOptions layoutOptions, Material3ListItemOptions options,
        bool segmented, bool legacy, bool enabled, SurfaceActivation? activation, Action? onLongClick)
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

        internal override bool AllowsVisualOverflow => activation?.InteractionSource is not null || options.Elevation is { Resting: > 0 };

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
                interactive, Material3Theme.IsExpressive(context.Theme), options.ReducedMotion);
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
            var expressive = Material3Theme.IsExpressive(theme);
            var damping = expressive ? .6 : .9;
            var stiffness = expressive ? 800 : 1400;
            var paint = ResolveColors(theme, selected, active, dragged);
            if (forced is { } contrast)
            {
                var container = selected && active ? contrast.Highlight : contrast.Canvas;
                var ink = !active ? contrast.GrayText : selected ? contrast.HighlightText : contrast.CanvasText;
                paint = new(container, ink, ink, ink, ink, ink);
            }
            if (snap)
                _colorMotion = null;
            else if (_paintedColors is { } previous && previous != paint)
                _colorMotion ??= new(previous, ui.GetTime());
            content.Paint = _colorMotion?.Sample(ui, paint, snap: false) ?? paint;
            _paintedColors = content.Paint;

            var size = new UiVector2(layout.Surface.Width, layout.Surface.Height);
            var customShape = ResolveShape(state, selected, out var target, size, context.RightToLeft);
            var polygon = customShape?.Polygon?.Outline;
            var cut = customShape?.CutCorners == true;
            var corners = AnimateCorners(ui, target, size, snap || _hadPolygon || polygon is not null || _cutCorners != cut, damping, stiffness);
            _hadPolygon = polygon is not null;
            _cutCorners = cut;
            var elevation = dragged ? options.Elevation?.Dragged ?? 8 : options.Elevation?.Resting ?? 0;
            var shadowOptions = forced.HasValue ? default : MaterialSurfaceShadow(MathF.Max(0,
                _elevation.Update(ui, elevation, snap, damping, stiffness)));
            var shadow = shadowOptions == default ? null : _shadow ??= new(shadowOptions);
            var uniform = corners.Uniform && !cut && polygon is null;
            var style = new UiRoundedSurfaceStyle(content.Paint.Container, content.Paint.Headline, uniform ? corners.TopLeft : 0,
                shadowOptions, default, RoundBottomCorners: true, Polygon: polygon,
                Corners: uniform || polygon is not null ? null : corners, CutCorners: cut);

            if (!enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try { ui.RenderContainer<UiPlainContainerPresentation>(Child, layout, style, shadow, activation is null ? null : this,
                analyticShadow: cut); }
            finally { if (!enabled) ui.PopItemFlag(); }
        }

        private ListItemPaint ResolveColors(UiTheme theme, bool selected, bool active, bool dragged)
        {
            var scheme = Material3Theme.Colors(theme);
            var normalFill = options.ContainerColor ?? (legacy && segmented ? scheme.SurfaceContainer : scheme.Surface);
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
            var headline = options.ContentColor ?? (legacy ? theme.Text : scheme.OnSurface);
            var supportingInk = options.SupportingColor ?? (legacy ? headline : scheme.OnSurfaceVariant ?? headline);
            var slotInk = legacy ? supportingInk : scheme.OnSurfaceVariant ?? headline;
            return new ListItemPaint(normalFill, headline, slotInk, slotInk, slotInk, supportingInk).With(options.Colors?.Resting);
        }

        private Material3ListItemShape? ResolveShape(UiInteraction state, bool selected, out UiCornerRadii target, UiVector2 size, bool rtl)
        {
            if (options.CornerRadius is { } exact)
            {
                target = new(exact, exact, exact, exact);
                return null;
            }
            if (legacy)
            {
                target = segmented ? new(12, 12, 12, 12) : default;
                return null;
            }

            var shapes = options.Shapes;
            float? radius = 16;
            Material3ListItemShape? shape;
            if ((state & UiInteraction.Press) != 0)
                shape = shapes?.Pressed;
            else if ((state & UiInteraction.Drag) != 0)
                shape = shapes?.Dragged;
            else if (selected)
                shape = shapes?.Selected;
            else if ((state & UiInteraction.Focus) != 0)
                shape = shapes?.Focused;
            else if ((state & UiInteraction.Hover) != 0)
            {
                shape = shapes?.Hovered;
                radius = 12;
            }
            else
            {
                shape = shapes?.Resting;
                radius = null;
            }
            radius = shape?.CornerRadius ?? radius;
            var top = radius ?? (segmented && options.Position is Material3ListItemPosition.Single or Material3ListItemPosition.First ? 16 : 4);
            var bottom = radius ?? (segmented && options.Position is Material3ListItemPosition.Single or Material3ListItemPosition.Last ? 16 : 4);
            target = shape?.Corners?.Resolve(size, rtl) ?? new(top, top, bottom, bottom);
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

