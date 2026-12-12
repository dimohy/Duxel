namespace Duxel.Core;

internal interface IUiOptionSelectionView
{
    bool Multiple
    {
        get;
    }
    bool IsSelected(int row);
    bool Editable
    {
        get;
    }
    string? EmptyText
    {
        get;
    }
    bool Navigated
    {
        get; set;
    }
    void Synchronize();
    int FirstSelected();
    int Search(string text, double now, int focused);
    bool HasSearch(double now);
    void ResetSearch();
    void Activate(int index);
}

/// <summary>Projects visible rows onto one canonical selection without discarding hidden selections.</summary>
internal sealed class UiFilteredOptionSelection(UiOptionSelection source) : IUiOptionSelectionView
{
    internal bool ExcludeSelected;
    private long _selectionRevision = -1;
    private string? _filter;
    private int[] _indices = [];
    private int[] _rows = [];
    internal bool HadFocus;
    internal UiVector2? EditorAnchorPress;
    internal UiState.PopupPointerState SecondaryAnchorPointer;
    internal int HandledDismissalVersion;
    internal string? LastText;
    internal readonly List<UiKeyEvent> EditorKeys = [];
    internal readonly List<UiCharEvent> EditorCharacters = [];
    internal UiMenuOption[] Items { get; private set; } = [];
    internal string CurrentFilter => _filter ?? string.Empty;
    public bool Multiple => source.Multiple;
    public bool Editable => true;
    internal string EmptyText { get; set; } = "No matches";
    string? IUiOptionSelectionView.EmptyText => _indices.Length == 0 ? EmptyText : null;
    public bool Navigated
    {
        get; set;
    }
    internal ReadOnlySpan<int> VisibleIndices => _indices;
    internal void Filter(string filter)
    {
        source.Synchronize();
        if (_filter == filter && (!ExcludeSelected || _selectionRevision == source.Revision))
            return;
        _filter = filter;
        _selectionRevision = source.Revision;
        _indices = Enumerable.Range(0, source.Options.Length)
            .Where(i => (!ExcludeSelected || !source.Selected[i]) && source.Options[i].Text.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
        _rows = source.MenuItems.Length == source.Options.Length ? _indices : IncludeContentRows();
        Items = Array.ConvertAll(_rows, row => source.MenuItems[row]);
        Navigated = false;
    }
    private int[] IncludeContentRows()
    {
        var rows = new int[_indices.Length + source.MenuItems.Length - source.Options.Length];
        var visible = 0;
        var length = 0;
        for (var row = 0; row < source.MenuItems.Length; row++)
        {
            var option = source.OptionAtRow(row);
            if (option < 0)
                rows[length++] = row;
            else if (visible < _indices.Length && option == _indices[visible])
            {
                rows[length++] = row;
                visible++;
            }
        }
        return rows;
    }
    public void Synchronize() => source.Synchronize();
    public bool IsSelected(int row) => source.IsRowSelected(_rows[row]);
    public int FirstSelected()
    {
        for (var i = 0; i < Items.Length; i++)
            if (Items[i].Enabled && IsSelected(i))
                return i;
        return -1;
    }
    public int Search(string text, double now, int focused) => focused;
    public bool HasSearch(double now) => false;
    public void ResetSearch()
    {
    }
    public void Activate(int index) => source.Activate(source.OptionAtRow(_rows[index]));
}
