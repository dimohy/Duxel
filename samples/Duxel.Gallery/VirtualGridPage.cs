using System.Globalization;
using System.Text;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class VirtualGridPage : IObserverPage, IObserverNaturalPage
{
    private readonly UiWidget _root;
    private readonly Cells _cells = new(GalleryText.Get("Row {0:N0}, column {1:N0}"), GalleryText.Get("Cell value"));
    private readonly UiWidget _editor = Widget.TextField(GalleryText.Get("Cell value"), new UiState<string>("").Binding,
        maxLength: 196, width: 196);
    public string Title => "가상 그리드";
    public string Description => "The grid creates only cells near the viewport in a billion rows and columns. Cell edits survive scrolling away.";
    UiWidget IObserverNaturalPage.MeasureRoot => _root;

    internal VirtualGridPage()
    {
        var grid = Dux.VirtualGrid(_cells, 1_000_000_000, 1_000_000_000,
            new(ColumnWidth : 200, Width : 960, Height : 320) { RowExtents = _cells, OwnsWheelInput = true });
        grid.AccessibleName = GalleryText.Get("Virtual grid example");
        _root = Dux.Column(new(Spacing : 12, MainAxisSize : UiMainAxisSize.Min),
            Dux.Wrap(new(Spacing : 12, RunSpacing : 12),
                Widget.Button(GalleryText.Get("First row and column"), () => grid.Offset = default),
                Widget.Button(GalleryText.Get("Last row and column"), () => grid.Offset = new(double.MaxValue, double.MaxValue))),
            Widget.Text(() => string.Format(GalleryText.Get("Realized cells: {0:N0} · Horizontal: {1:N2} · Vertical: {2:N2}"),
                grid.RealizedCount, grid.Offset.X, grid.Offset.Y)),
            grid);
    }

    void IObserverNaturalPage.PrepareContent(UiImmediateContext ui) =>
        _cells.RowHeight = MathF.Ceiling(_editor.MeasureConstrained(ui, new UiBoxConstraints()).Y) + 4;

    public void Render(UiImmediateContext ui) => _root.Render(ui);
    public void Dispose()
    {
        _editor.Dispose();
        _root.Dispose();
    }

    private sealed class Cells(string cellNameFormat, string cellLabel) : IUiVirtualGridSource, IUiVirtualListExtentIndex
    {
        internal float RowHeight = 44;
        public double GetBoundary(int index) => (double)index * RowHeight;
        public int FindIndexByKey(string key, int itemCount) =>
            int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int row) && row < itemCount ? row : -1;

        private readonly Dictionary<(int Row, int Column), string> _edits = [];
        private readonly CompositeFormat _cellName = CompositeFormat.Parse(cellNameFormat);

        public string GetKey(int row, int column) => string.Create(CultureInfo.InvariantCulture, $"{row}:{column}");

        public string GetAccessibleCellName(int row, int column) =>
            string.Format(CultureInfo.InvariantCulture, _cellName, row + 1, column + 1);

        public UiWidget Create(int row, int column)
        {
            var cell = (row, column);
            var initial = GetAccessibleCellName(row, column);
            var editor = Widget.TextField(cellLabel, new UiBinding<string>(
                () => _edits.GetValueOrDefault(cell, initial), value => _edits[cell] = value), maxLength: 196, width: 196);
            editor.AccessibleName = initial;
            return Dux.Padding(editor, new UiEdgeInsets(2));
        }

        public void Bind(UiWidget widget, int row, int column) { }
    }
}
