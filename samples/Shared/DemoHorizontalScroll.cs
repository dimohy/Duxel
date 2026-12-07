using Duxel.Core;

namespace Duxel.Samples;

public static partial class DemoScrollWidgets
{
    public static UiWidget HorizontalViewport(string label, UiWidget primary, UiWidget trailing,
        UiBinding<bool> absorbSpeed, UiBinding<float>? outerOffset = null)
        => new DemoHorizontalScroll(label, primary, trailing, absorbSpeed, outerOffset);
}

public sealed class DemoHorizontalScroll(string label, UiWidget primary, UiWidget trailing,
    UiBinding<bool> absorbSpeed, UiBinding<float>? outerOffset = null)
    : UiDragViewport(label, [primary, trailing], horizontal: true), IUiNestedScrollConnection
{
    private UiHorizontalScrollViewport? _scroll;

    public double Offset => _scroll?.Offset ?? 0;
    public double Offered { get; private set; }
    public double Consumed { get; private set; }
    public double ReleaseSpeed { get; private set; }
    public double RemainingSpeed { get; private set; }

    public double OnPreFling(UiScrollAxis axis, double availableVelocity)
    {
        ReleaseSpeed = availableVelocity;
        RemainingSpeed = 0;
        return absorbSpeed.Value ? availableVelocity : 0;
    }

    public double OnPostFling(UiScrollAxis axis, double consumedVelocity, double availableVelocity)
    {
        RemainingSpeed = availableVelocity;
        return 0;
    }

    public double OnPreScroll(UiScrollAxis axis, UiNestedScrollSource source, double available)
    {
        Offered = available;
        return 0;
    }

    public double OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available)
    {
        Consumed = consumed;
        return 0;
    }

    protected override bool DragEnabled => false;
    protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft) { }
    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.ConstrainToLayout(new(430, 144));

    protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
    {
        const float primaryWidth = 370, trailingWidth = 216, gap = 12;
        var rtl = context.RightToLeft;
        var viewport = _scroll ??= new() { Connection = this };
        using (var scope = viewport.Begin(ui, bounds, Math.Max(0, primaryWidth + gap + trailingWidth - bounds.Width), rtl))
        {
            var offset = (float)scope.Offset;
            var first = rtl ? bounds.X + bounds.Width - primaryWidth + offset : bounds.X - offset;
            var second = rtl ? first - gap - trailingWidth : first + primaryWidth + gap;
            RenderChild(ui, 0, new(first, bounds.Y, primaryWidth, bounds.Height), bounds);
            RenderChild(ui, 1, new(second, bounds.Y, trailingWidth, bounds.Height), bounds);
        }
        if (outerOffset is not null && outerOffset.Value != (float)viewport.Offset)
            outerOffset.Value = (float)viewport.Offset;
    }
}
