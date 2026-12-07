using Duxel.Core;
using Duxel.Material3;

namespace Duxel.Samples;

public static partial class DemoScrollWidgets
{
    public static UiWidget VerticalViewport(string label, UiWidget primary, UiWidget trailing,
        UiBinding<bool> absorbSpeed, UiBinding<float>? outerOffset = null)
        => new DemoVerticalScroll(label, primary, trailing, absorbSpeed, outerOffset);

    public static UiWidget RefreshList(string rowFormat)
        => Dux.VirtualList(new RefreshRows(rowFormat), 1_000_000, new(36) { AllowMouseContentDrag = true });

    public static UiWidget RefreshGrid(string cellFormat)
        => Dux.VirtualGrid(new RefreshRows(cellFormat), 1_000_000, 2, new(36, 164) { AllowMouseContentDrag = true });

    private sealed class RefreshRows(string format) : IUiVirtualListSource, IUiVirtualGridSource
    {
        public string GetKey(int index) => GetKey(index, 0);
        public string GetKey(int row, int column) => FormattableString.Invariant($"{row}:{column}");
        public UiWidget Create(int index) => Create(index, 0);
        public UiWidget Create(int row, int column)
            => Dux.Padding(Material.Text(string.Format(format, row + 1, column + 1)), new UiEdgeInsets(10, 6, 4, 4));
        public void Bind(UiWidget widget, int index) { }
        public void Bind(UiWidget widget, int row, int column) { }
    }
}

public sealed class DemoVerticalScroll(string label, UiWidget primary, UiWidget trailing,
    UiBinding<bool> absorbSpeed, UiBinding<float>? outerOffset = null)
    : UiDragViewport(label, [primary, trailing], horizontal: false), IUiNestedScrollConnection
{
    private UiVerticalScrollViewport? _scroll;

    public float Offset => _scroll?.Offset ?? 0;
    public double ReleaseSpeed { get; private set; }

    public double OnPreFling(UiScrollAxis axis, double availableVelocity)
    {
        ReleaseSpeed = availableVelocity;
        return absorbSpeed.Value ? availableVelocity : 0;
    }

    protected override bool DragEnabled => false;
    protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft) { }
    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.ConstrainToLayout(new(430, 212));

    protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
    {
        const float primaryHeight = 176, trailingHeight = 242, gap = 10;
        var viewport = _scroll ??= new() { Connection = this };
        using (var scope = viewport.Begin(ui, bounds,
            MathF.Max(0, primaryHeight + gap + trailingHeight - bounds.Height), allowMouseContentDrag: true))
        {
            var top = bounds.Y - scope.Offset;
            RenderChild(ui, 0, new(bounds.X, top, bounds.Width, primaryHeight), bounds);
            RenderChild(ui, 1, new(bounds.X, top + primaryHeight + gap, bounds.Width, trailingHeight), bounds);
        }
        if (outerOffset is not null && outerOffset.Value != viewport.Offset)
            outerOffset.Value = viewport.Offset;
    }

    protected override void OnDispose() => _scroll?.Dispose();
}
