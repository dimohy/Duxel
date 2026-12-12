using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides the visible face of a drag handle in one interaction state.</summary>
[UiDslOptions]
public sealed record Material3DragHandleAppearance(float? Width = null, float? Height = null, UiColor? Color = null,
    float? CornerRadius = null, Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null);

/// <summary>Defaults to the Material 3 face for each state.</summary>
[UiDslOptions]
public sealed record Material3DragHandleOptions(Material3DragHandleAppearance? Rest = null,
    Material3DragHandleAppearance? Pressed = null, Material3DragHandleAppearance? Dragged = null, bool ReducedMotion = false)
{
    /// <summary>The minimum layout size in both axes. Set to zero to size the target to the face.</summary>
    [UiDslOptions] public float MinimumTargetSize { get; init; } = 48;
}

public static partial class Material
{
    private static readonly Material3DragHandleOptions DefaultDragHandle = new();

    /// <summary>Shows a handle whose drag state is supplied by the caller through the interaction source.</summary>
    public static UiWidget VerticalDragHandle(Material3DragHandleOptions? options = null, UiInteractionSource? interactionSource = null)
        => new VerticalDragHandleIndicator(DragHandleFaces.Resolve(options ?? DefaultDragHandle), interactionSource ?? new());

    /// <summary>A vertical handle that changes a horizontal size or position in layout units.</summary>
    public static UiWidget VerticalDragHandle(string label, UiBinding<float> value, float minimum = 0, float maximum = 100,
        float unitsPerPixel = 1)
        => VerticalDragHandle(label, value, DefaultDragHandle, minimum, maximum, unitsPerPixel);

    /// <summary>Customizes the resting, pressed and dragged faces and optionally shares interaction state.</summary>
    public static UiWidget VerticalDragHandle(string label, UiBinding<float> value, Material3DragHandleOptions options,
        float minimum = 0, float maximum = 100, float unitsPerPixel = 1, UiInteractionSource? interactionSource = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new VerticalDragHandleWidget(label, value, minimum, maximum, unitsPerPixel,
            DragHandleFaces.Resolve(options), interactionSource);
    }

    private readonly record struct DragHandleFace(UiVector2 Size, UiColor? Color, float? Radius,
        Material3SurfaceCorners? Corners, Material3SurfacePolygon? Polygon)
    {
        internal static DragHandleFace Resolve(Material3DragHandleAppearance? face, UiVector2 size)
        {
            if (face is null)
                return new(size, null, null, null, null);
            size = new(face.Width ?? size.X, face.Height ?? size.Y);
            if (!float.IsFinite(size.X) || size.X <= 0 || !float.IsFinite(size.Y) || size.Y <= 0 ||
                (face.CornerRadius is { } radius && !ValidSurfaceDimension(radius)))
                throw new ArgumentOutOfRangeException(nameof(face), "The drag handle face needs finite, positive dimensions and a nonnegative radius.");
            if (face.Corners is not null && face.Polygon is not null ||
                face.CornerRadius.HasValue && (face.Corners is not null || face.Polygon is not null))
                throw new ArgumentException("Specify one drag handle outline.", nameof(face));
            face.Corners?.Validate();
            return new(size, face.Color, face.CornerRadius, face.Corners, face.Polygon);
        }

        internal void Paint(ref MaterialRipple? ripple, UiControlContext context, UiRect bounds, bool active,
            UiButtonInteraction indication, UiInteraction layers, bool reducedMotion, UiColor rippleInk)
        {
            var width = MathF.Min(bounds.Width, Size.X);
            var height = MathF.Min(bounds.Height, Size.Y);
            var bar = new UiRect(bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2, width, height);
            var colors = Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var ink = Color ?? (active ? colors.OnSurface : colors.Outline);
            if (!context.IsEnabled)
                ink = forced?.GrayText ?? Material3Theme.WithOpacity(ink, .38f);
            else if (forced is { } contrast)
                ink = active ? contrast.Highlight : contrast.CanvasText;

            var themeShape = active && Radius is null && Corners is null && Polygon is null
                ? Material3Theme.Shapes(context.Theme)?.Medium : null;
            var size = new UiVector2(width, height);
            var corners = Corners?.Resolve(size, context.RightToLeft) ?? themeShape?.Resolve(size, context.RightToLeft);
            var polygon = Polygon?.ForDirection(context.RightToLeft);
            var radius = corners.HasValue || polygon is not null ? 0 : Radius ?? (active ? 12 : float.MaxValue);
            var style = new UiRoundedSurfaceStyle(ink, rippleInk, radius,
                default, default, RoundBottomCorners: true, Corners: corners, Polygon: polygon,
                CutCorners: themeShape?.CutCorners == true);
            style.Paint(context, bar);
            MaterialRipple.Paint(ref ripple, context, bar, style, rippleInk, indication, layers, context.IsEnabled,
                useFocusRing: false, reducedMotion: reducedMotion);
        }
    }

    private readonly record struct DragHandleFaces(DragHandleFace Rest, DragHandleFace Pressed, DragHandleFace Dragged,
        float MinimumTarget, bool ReducedMotion)
    {
        internal static DragHandleFaces Resolve(Material3DragHandleOptions options)
        {
            if (!ValidSurfaceDimension(options.MinimumTargetSize))
                throw new ArgumentOutOfRangeException(nameof(options), "A drag handle minimum target must be finite and nonnegative.");
            return new(DragHandleFace.Resolve(options.Rest, new(4, 48)),
                DragHandleFace.Resolve(options.Pressed, new(12, 52)),
                DragHandleFace.Resolve(options.Dragged, new(12, 52)), options.MinimumTargetSize, options.ReducedMotion);
        }

        internal DragHandleFace Face(bool pressed, bool dragged) => dragged ? Dragged : pressed ? Pressed : Rest;

        internal UiVector2 Target(UiVector2 face) => new(MathF.Max(MinimumTarget, face.X), MathF.Max(MinimumTarget, face.Y));

        internal UiVector2 LargestTarget => Target(new(MathF.Max(Rest.Size.X, MathF.Max(Pressed.Size.X, Dragged.Size.X)),
            MathF.Max(Rest.Size.Y, MathF.Max(Pressed.Size.Y, Dragged.Size.Y))));
    }

    private sealed class VerticalDragHandleIndicator : UiControlWidget
    {
        private readonly DragHandleFaces _faces;
        private readonly UiInteractionSource _source;
        private readonly UiControlInteraction _interaction;
        private MaterialRipple? _ripple;
        private bool _pressed, _dragged;

        internal VerticalDragHandleIndicator(DragHandleFaces faces, UiInteractionSource source)
        {
            _faces = faces;
            _source = source;
            _dragged = (source.Active & UiInteraction.Drag) != 0;
            _interaction = new(source, RequestFrame);
            _source.Changed += SourceChanged;
        }

        protected override bool CanRetainMeasurement => true;

        protected override UiVector2 MeasureContent(UiControlContext context) => _faces.Target(_faces.Face(_pressed, _dragged).Size);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var face = _faces.Face(_pressed, _dragged);
            var active = _pressed || _dragged;
            var target = _faces.Target(face.Size);
            var size = context.ConstrainToLayout(target);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var hovered = context.IsEnabled && ui.IsHostWindowActive && ui.IsPointerOverPassiveControl(
                PrimaryInputId("##vertical-drag-handle"), bounds);
            const int left = (int)UiMouseButton.Left;
            var pressed = hovered && !ui.DirectContactCancelled && ui.IsMouseDown(left) && (_pressed || ui.IsMouseClicked(left));
            if (pressed != _pressed)
            {
                _pressed = pressed;
                var next = _faces.Face(pressed, _dragged);
                // Keep the face and its allocation in sync when a state change needs a new layout.
                if (target != _faces.Target(next.Size))
                    InvalidateState();
                else
                {
                    face = next;
                    active = pressed || _dragged;
                }
            }
            // Local press changes the face. Only interactions emitted on the shared
            // source (including caller-owned drag) feed the indication.
            var indication = new UiButtonInteraction(false, hovered, false);
            var layers = _interaction.Update(ui, indication, context.IsEnabled);
            face.Paint(ref _ripple, context, bounds, active, indication, layers,
                _faces.ReducedMotion, context.TextDefaults.Color ?? context.Theme.Text);
            ui.FinishLayoutBox(origin, size);
        }

        private void SourceChanged()
        {
            var dragged = (_source.Active & UiInteraction.Drag) != 0;
            if (_dragged == dragged)
                return;
            _dragged = dragged;
            InvalidateState();
        }

        protected override void OnDispose()
        {
            _source.Changed -= SourceChanged;
            _interaction.Dispose();
            base.OnDispose();
        }
    }

    private sealed class VerticalDragHandleWidget : UiSlider<UiFluentSliderBehavior, VerticalDragHandlePresentation>
    {
        private readonly DragHandleFaces _faces;
        private readonly UiControlInteraction? _interaction;
        private MaterialRipple? _ripple;

        internal VerticalDragHandleWidget(string label, UiBinding<float> value, float minimum, float maximum, float unitsPerPixel,
            DragHandleFaces faces, UiInteractionSource? source)
            : base(label, value, minimum, maximum)
        {
            Options = new(minimum, maximum)
            {
                PointerUnitsPerPixel = unitsPerPixel,
                Stepping = UiSliderStepping.IncludeEndpoints,
                CoalescePointerMoves = true
            };
            _faces = faces;
            Size = faces.LargestTarget;
            _interaction = source is null ? null : new(source, RequestFrame);
            AttachOverlay(null, PaintFace);
        }

        private void PaintFace(UiImmediateContext ui, UiRect bounds, UiSliderLayout layout,
            UiSliderOptions options, UiSliderInteraction slider, UiSliderInteraction? other)
        {
            var context = new UiControlContext(ui);
            var enabled = context.IsEnabled;
            var held = slider.PointerInteraction != UiInteraction.None;
            var pointerDragged = slider.PointerInteraction == UiInteraction.Drag;
            var input = slider.Control with { Held = held };
            var external = _interaction?.Update(ui, input with { Focused = input.FocusVisible }, enabled, pointerDragged)
                ?? UiInteraction.None;
            var dragged = pointerDragged || (external & UiInteraction.Drag) != 0;
            var active = dragged || held || (external & UiInteraction.Press) != 0;
            var rippleLayers = pointerDragged ? external | UiInteraction.Drag : external;
            _faces.Face(active, dragged).Paint(ref _ripple, context, bounds, active, input, rippleLayers,
                _faces.ReducedMotion, Material3Theme.Colors(context.Theme).Surface);
            if (enabled && (held || input.Hovered))
                context.SetMouseCursor(UiMouseCursor.ResizeEW);
            if (enabled && input.FocusVisible && MaterialRipple.UsesLegacyFocus(context))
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
