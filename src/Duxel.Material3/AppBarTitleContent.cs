using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private readonly record struct AppBarTitlePhase(UiWidget Widget, AppBarTitle? Title = null, AppBarTitle? Subtitle = null)
    {
        internal void SetPresence(float opacity, bool active)
        {
            if (Widget is AppBarCustomTitlePhase custom)
            {
                custom.SetPresence(opacity, active);
                return;
            }

            Title!.Alpha = opacity;
            Title.Publish = active;
            if (Subtitle is { } subtitle)
            {
                subtitle.Alpha = opacity;
                subtitle.Publish = active;
            }
        }
    }

    private sealed class AppBarStyledTitle(UiWidget child, Material3TextStyle style, UiColor? color, bool secondary = false)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(child)
    {
        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var defaults = context.BeginTextDefaults(ToTextDefaults(context.Theme, style));
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var theme = ui.GetStyle();
            var ink = AppBarContentInk(theme, color, secondary);
            using var defaults = ui.BeginTextDefaults(ToTextDefaults(theme, style) with { Color = ink });
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try { base.RenderControl(ui); }
            finally { ui.PopStyleColor(); }
        }
    }

    private sealed class AppBarCustomTitlePhase(UiWidget content, UiLayoutSlotNavigation navigation)
        : UiArrangedChildrenWidget([content])
    {
        private UiTextBaselines _baselines;
        private UiPaintGroup? _paint;
        private float _opacity;
        private bool _active;

        internal void SetPresence(float opacity, bool active) => (_opacity, _active) = (opacity, active);

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var size = base.MeasureContent(context);
            context.SetMeasuredTextBaselines(_baselines);
            return size;
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var size = context.MeasureConstrained(content, context.LayoutConstraints, out _baselines);
            bounds[0] = new(0, 0, size.X, size.Y);
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            if (_active)
            {
                UiLayoutSlotPaint? paint = _opacity < 1 ? new(_paint ??= new(), _opacity, root) : null;
                ui.RenderStatefulLayoutSlot(content, root, navigation, paint);
            }
            else if (_opacity > 0)
                ui.RenderCompositedLayoutDecoration(content, root, _paint ??= new(), _opacity, root);
        }

        private protected override void ReleaseOwnedResources()
        {
            _paint?.Dispose();
            _paint = null;
            base.ReleaseOwnedResources();
        }
    }
}
