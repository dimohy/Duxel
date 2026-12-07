namespace Duxel.Core;

public static partial class Fluent
{
    public static UiDataGrid<T> DataGrid<T>(IReadOnlyList<T> rows, Func<T, string> getKey,
        IReadOnlyList<UiDataGridColumn<T>> columns, UiDataGridOptions? options = null) => new(rows, getKey, columns, options);
}
