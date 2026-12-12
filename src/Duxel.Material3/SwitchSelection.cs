using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class SwitchWidget(string label, UiBinding<bool> value, Material3SwitchOptions options)
        : SelectionToggle<bool, UiBooleanToggleValue, SwitchPresentation>(label, value,
            (options ?? throw new ArgumentNullException(nameof(options))).Interaction, options.ThumbContent)
    {
        private UiFloatSpringAnimation _diameter, _offset;
        private float _thumbScale;

        internal void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction input, bool selected)
        {
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var track = Indicator(context, bounds, layout);
            var external = Feedback.Update(context, input);
            var pressed = context.IsEnabled && (input.Held || (external & UiInteraction.Press) != 0);
            var (trackFill, outline, thumb, icon) = Colors(context, in palette, selected);
            var content = options.ThumbContent;
            var naturalIcon = content is null ? default : MeasureIcon(context, content, 24);
            var hasContent = naturalIcon.X > 0 && naturalIcon.Y > 0;
            var scale = context.Immediate.ContentScale;
            var targetDiameter = pressed ? 28 : selected || hasContent ? 24 : 16;
            var diameter = targetDiameter * scale;
            var offset = (selected ? pressed ? 22 : 24 : pressed ? 2 : (32 - targetDiameter) / 2f) * scale;
            if (context.IsPresentationPass)
            {
                var ui = context.Immediate;
                var now = ui.GetTime();
                var spring = Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial);
                var snap = pressed || SnapSelection(context) || _thumbScale != scale;
                _thumbScale = scale;
                // Compose animates the thumb in pixels before truncating its measurement and placement.
                diameter = _diameter.Advance(now, diameter, snap, spring);
                offset = _offset.Advance(now, offset, snap, spring);
                if (_diameter.IsRunning || _offset.IsRunning)
                    ui.RequestFrameAt(now + 1d / 60);
            }
            var extent = Math.Clamp(MathF.Truncate(diameter) / scale, 0, track.Height);
            var left = Math.Clamp(MathF.Truncate(offset) / scale, 0, track.Width - extent);
            var x = context.RightToLeft ? track.Width - left - extent : left;
            var center = new UiVector2(track.X + x + extent / 2, track.Y + track.Height / 2);
            context.Frame(track, trackFill, outline, 16, outline == default ? 0 : 2);
            context.Circle(center, extent / 2, thumb);
            if (content is not null && hasContent)
            {
                var iconSize = extent == 24 ? naturalIcon : MeasureIcon(context, content, extent);
                UiMenuSlotLayout.RenderWidget(context, content,
                    new(center.X - iconSize.X / 2, center.Y - iconSize.Y / 2, iconSize.X, iconSize.Y), icon);
            }
            Feedback.Paint(context, track, 16, center, palette.OnSurface, input, external);
            PaintSelectionLabel(context, text, textSize, bounds, layout, in palette);
        }

        private static UiVector2 MeasureIcon(UiControlContext context, UiWidget content, float size)
            => context.Immediate.MeasureClippedLayoutDecoration(content, new(0, size, 0, size));

        private (UiColor Track, UiColor Border, UiColor Thumb, UiColor Icon) Colors(UiControlContext context,
            in Material3ColorScheme palette, bool selected)
        {
            var enabled = context.IsEnabled;
            if (context.Theme.ForcedColors is { } forced)
            {
                var accent = enabled && selected;
                var ink = !enabled ? forced.GrayText : accent ? forced.HighlightText : forced.ButtonText;
                return (accent ? forced.Highlight : forced.ButtonFace, ink, ink, accent ? forced.Highlight : forced.ButtonFace);
            }

            var container = palette.SurfaceContainerHighest ?? palette.SurfaceContainer;
            var custom = options.Colors;
            var fallback = (enabled, selected) switch
            {
                (true, true) => (palette.Primary, default(UiColor), palette.OnPrimary, palette.OnPrimaryContainer),
                (true, false) => (container, palette.Outline, palette.Outline, container),
                (false, true) => (Material3Theme.Blend(palette.Surface, palette.OnSurface, .12f), default(UiColor),
                    palette.Surface, Material3Theme.Blend(palette.Surface, palette.OnSurface, .38f)),
                (false, false) => (Material3Theme.Blend(palette.Surface, container, .12f),
                    Material3Theme.Blend(palette.Surface, palette.OnSurface, .12f),
                    Material3Theme.Blend(palette.Surface, palette.OnSurface, .38f),
                    Material3Theme.Blend(palette.Surface, container, .38f)),
            };
            var state = (enabled, selected) switch
            {
                (true, true) => custom?.On,
                (true, false) => custom?.Off,
                (false, true) => custom?.DisabledOn,
                (false, false) => custom?.DisabledOff,
            };
            return (state?.Track ?? fallback.Item1, state?.Outline ?? fallback.Item2,
                state?.Thumb ?? fallback.Item3, state?.Icon ?? fallback.Item4);
        }
    }

    private readonly struct SwitchPresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.Switch;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => MeasureIndicator(context, textSize, hasLabel, 52, 32, ((SwitchWidget)context.PaintOwner!).Feedback.Options.ReadOnly, slotInset: 0);
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout.CenterContent(allocatedSize);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => ((SwitchWidget)context.PaintOwner!).Paint(context, text, textSize, bounds, layout, interaction, value == true);
    }
}
