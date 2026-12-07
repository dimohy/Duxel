using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides the visible face of a drag handle in one interaction state.</summary>
[UiDslOptions]
public sealed record Material3DragHandleAppearance(float? Width = null, float? Height = null, UiColor? Color = null,
    float? CornerRadius = null, Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null);

/// <summary>Defaults to the Material 3 face for each state. The hit area fits all three faces.</summary>
[UiDslOptions]
public sealed record Material3DragHandleOptions(Material3DragHandleAppearance? Rest = null,
    Material3DragHandleAppearance? Pressed = null, Material3DragHandleAppearance? Dragged = null, bool ReducedMotion = false);

public static partial class Material
{
    private static readonly Material3DragHandleOptions DefaultDragHandle = new();

    /// <summary>A vertical handle that changes a horizontal size or position in layout units.</summary>
    public static UiWidget VerticalDragHandle(string label, UiBinding<float> value, float minimum = 0, float maximum = 100,
        float unitsPerPixel = 1)
        => VerticalDragHandle(label, value, DefaultDragHandle, minimum, maximum, unitsPerPixel);

    /// <summary>Customizes the resting, pressed and dragged faces and optionally shares interaction state.</summary>
    public static UiWidget VerticalDragHandle(string label, UiBinding<float> value, Material3DragHandleOptions options,
        float minimum = 0, float maximum = 100, float unitsPerPixel = 1, UiInteractionSource? interactionSource = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var rest = DragHandleFace.Resolve(options.Rest, new(4, 48), float.MaxValue);
        var pressed = DragHandleFace.Resolve(options.Pressed, new(12, 52), 12);
        var dragged = DragHandleFace.Resolve(options.Dragged, new(12, 52), 12);
        return new VerticalDragHandleWidget(label, value, minimum, maximum, unitsPerPixel, rest, pressed, dragged,
            options.ReducedMotion, interactionSource);
    }

    private readonly record struct DragHandleFace(UiVector2 Size, UiColor? Color, float Radius,
        Material3SurfaceCorners? Corners, UiPolygon? Polygon)
    {
        internal static DragHandleFace Resolve(Material3DragHandleAppearance? face, UiVector2 size, float radius)
        {
            if (face is null)
                return new(size, null, radius, null, null);
            size = new(face.Width ?? size.X, face.Height ?? size.Y);
            radius = face.CornerRadius ?? radius;
            if (!float.IsFinite(size.X) || size.X <= 0 || !float.IsFinite(size.Y) || size.Y <= 0 ||
                !ValidSurfaceDimension(radius))
                throw new ArgumentOutOfRangeException(nameof(face), "The drag handle face needs finite, positive dimensions and a nonnegative radius.");
            if (face.Corners is not null && face.Polygon is not null ||
                face.CornerRadius.HasValue && (face.Corners is not null || face.Polygon is not null))
                throw new ArgumentException("Specify one drag handle outline.", nameof(face));
            face.Corners?.Validate();
            return new(size, face.Color, radius, face.Corners, face.Polygon?.Outline);
        }
    }

    private sealed class VerticalDragHandleWidget : UiSlider<UiFluentSliderBehavior, VerticalDragHandlePresentation>
    {
        private readonly DragHandleFace _rest, _pressed, _dragged;
        private readonly bool _reducedMotion;
        private readonly UiControlInteraction? _interaction;
        private MaterialRipple? _ripple;
        private bool _pointerDragged;

        internal VerticalDragHandleWidget(string label, UiBinding<float> value, float minimum, float maximum, float unitsPerPixel,
            DragHandleFace rest, DragHandleFace pressed, DragHandleFace dragged, bool reducedMotion, UiInteractionSource? source)
            : base(label, value, minimum, maximum)
        {
            Options = new(minimum, maximum)
            {
                PointerUnitsPerPixel = unitsPerPixel,
                Stepping = UiSliderStepping.IncludeEndpoints,
                CoalescePointerMoves = true
            };
            _rest = rest;
            _pressed = pressed;
            _dragged = dragged;
            _reducedMotion = reducedMotion;
            Size = new(MathF.Max(48, MathF.Max(rest.Size.X, MathF.Max(pressed.Size.X, dragged.Size.X))),
                MathF.Max(48, MathF.Max(rest.Size.Y, MathF.Max(pressed.Size.Y, dragged.Size.Y))));
            _interaction = source is null ? null : new(source, RequestFrame);
            AttachOverlay(null, PaintFace);
        }

        private void PaintFace(UiImmediateContext ui, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction slider, UiSliderInteraction? other)
        {
            const int left = (int)UiMouseButton.Left;
            var context = new UiControlContext(ui);
            var enabled = context.IsEnabled;
            var held = enabled && ui.IsHostWindowActive && slider.Control.Held && ui.IsMouseDown(left);
            _pointerDragged = held && (_pointerDragged && !ui.IsMouseClicked(left) || ui.GetMouseDragDelta(left, 0).X != 0);
            var input = slider.Control with { Held = held };
            var external = _interaction?.Update(ui, input with { Focused = input.FocusVisible }, enabled, _pointerDragged)
                ?? UiInteraction.None;
            var dragged = _pointerDragged || (external & UiInteraction.Drag) != 0;
            var active = dragged || held || (external & UiInteraction.Press) != 0;
            var face = dragged ? _dragged : active ? _pressed : _rest;
            var width = MathF.Min(bounds.Width, face.Size.X);
            var height = MathF.Min(bounds.Height, face.Size.Y);
            var bar = new UiRect(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2,
                width, height);
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var ink = face.Color ?? (active ? colors.OnSurface : colors.Outline);
            if (!enabled)
                ink = forced?.GrayText ?? Material3Theme.WithOpacity(ink, .38f);
            else if (forced is { } contrast)
                ink = active ? contrast.Highlight : contrast.CanvasText;

            var corners = face.Corners?.Resolve(new(width, height), context.RightToLeft);
            var style = new UiRoundedSurfaceStyle(ink, colors.Surface, corners.HasValue || face.Polygon is not null ? 0 : face.Radius,
                default, default, RoundBottomCorners: true, Corners: corners, Polygon: face.Polygon);
            style.Paint(context, bar);
            var rippleLayers = _pointerDragged ? external | UiInteraction.Drag : external;
            MaterialRipple.Paint(ref _ripple, context, bar, style, colors.Surface, input, rippleLayers, enabled,
                useFocusRing: false, reducedMotion: _reducedMotion);
            if (enabled && (held || input.Hovered))
                context.SetMouseCursor(UiMouseCursor.ResizeEW);
            if (enabled && input.FocusVisible)
                context.FocusOutline(bounds, 6);
        }

        protected override void OnDispose()
        {
            _interaction?.Dispose();
            base.OnDispose();
        }
    }

    private readonly struct VerticalDragHandlePresentation : IUiSliderPresentation
    {
        public static bool CanRetainMeasurement => true;

        public static UiSliderLayout Measure(UiControlContext context, UiSliderOptions options, UiVector2 requestedSize)
            => new(requestedSize, default, 0, 0);

        public static UiSliderLayout Arrange(UiControlContext context, UiSliderLayout layout, UiSliderOptions options, UiVector2 allocatedSize)
            => layout with { Size = allocatedSize };

        public static void Paint(UiControlContext context, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction interaction) { }
    }
}
