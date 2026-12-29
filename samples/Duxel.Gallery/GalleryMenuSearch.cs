using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class GalleryMenuSearch : GalleryChoice
{
    private readonly Entry[] _index;
    private readonly Rows _rows;
    private string _query = string.Empty;
    private bool _searching;
    private GalleryFilter _filter;

    internal GalleryMenuSearch(UiWidget navigation, IReadOnlyList<GalleryDestination> destinations,
        IReadOnlyDictionary<string, string> apiNames, Action<string> open)
        : this(navigation, destinations, apiNames, new Rows(open)) { }

    private GalleryMenuSearch(UiWidget navigation, IReadOnlyList<GalleryDestination> destinations,
        IReadOnlyDictionary<string, string> apiNames, Rows rows)
        : base([navigation, Dux.VirtualList(rows, 0, new(ItemExtent: 38, Overscan: 2)),
            Dux.Padding(Fluent.Caption1(GalleryText.Get("No matching menu items")), new(8))])
    {
        _rows = rows;
        Children[1].AccessibleName = GalleryText.Get("Gallery menu search results");
        _index = destinations.Select(item => new Entry(item, apiNames.GetValueOrDefault(item.Page))).ToArray();
    }

    internal string Query => _query;
    internal bool NavigationVisible => ArrangedIndex == 0;

    internal void SetFilter(GalleryFilter filter)
    {
        if (_filter == filter) return;
        _filter = filter;
        if (_searching) RefreshMatches();
    }

    internal void SetQuery(string query)
    {
        if (query == _query)
            return;
        _query = query;
        RefreshMatches();
    }

    private void RefreshMatches()
    {
        var search = UiTextNormalization.Compatibility(_query).Trim();
        var terms = search.Split(null as char[], StringSplitOptions.RemoveEmptyEntries);
        _searching = terms.Length > 0;
        _rows.Matches = _searching ? _index.Where(entry =>
            (_filter == GalleryFilter.All || entry.Destination.Filter == _filter) &&
            terms.All(term => entry.Searchable.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(entry => entry.Rank(search)).ToArray() : [];
        var results = (UiVirtualList<Rows>)Children[1];
        results.ItemCount = _rows.Matches.Length;
        results.Refresh();
        results.Offset = 0;
        Select(!_searching ? 0 : _rows.Matches.Length > 0 ? 1 : 2);
    }

    internal void OpenFirst(string query)
    {
        SetQuery(query);
        if (_rows.Matches.Length > 0)
            _rows.Open(0);
    }

    private sealed class Entry(GalleryDestination destination, string? apiText)
    {
        internal GalleryDestination Destination => destination;
        internal string Searchable { get; } = UiTextNormalization.Compatibility(string.Join(' ', destination.Label, destination.Key, destination.Page,
            destination.Section, destination.Category, apiText));

        internal int Rank(string query)
        {
            var comparison = StringComparison.OrdinalIgnoreCase;
            if (destination.Label.Equals(query, comparison) || destination.Key.Equals(query, comparison))
                return 0;
            var qualifier = query.LastIndexOf('.');
            if (qualifier >= 0 && destination.Label.AsSpan().Equals(query.AsSpan(qualifier + 1), comparison))
                return 0;
            if (destination.Label.StartsWith(query, comparison) || destination.Key.StartsWith(query, comparison))
                return 1;
            return destination.Label.Contains(query, comparison) ? 2 : 3;
        }
    }

    private sealed class Rows(Action<string> open) : IUiVirtualListSource
    {
        internal Entry[] Matches { get; set; } = [];
        internal void Open(int index) => open(Matches[index].Destination.Key);
        public string GetKey(int index) => Matches[index].Destination.Key;
        public void Bind(UiWidget widget, int index) { }
        public UiWidget Create(int index)
        {
            var item = Matches[index].Destination;
            var location = item.Section.Length > 0 ? item.Section : item.Category;
            var label = GalleryText.Format("{0} · {1}", item.Label, location);
            return new UiButton<UiReleaseButtonBehavior, ResultPresentation>(label, () => open(item.Key));
        }
    }

    private readonly struct ResultPresentation : IUiButtonPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiRegularTypeface, UiFluentType300>(hasText);
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 requestedSize)
            => UiFluentButtonPresentation.Measure(context, textSize, requestedSize);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
        {
            var color = UiFluentSubtleButtonAppearance.Paint(context, bounds, interaction);
            using var clip = context.Clip(new(bounds.X + 12, bounds.Y, MathF.Max(0, bounds.Width - 24), bounds.Height));
            context.TypographyButtonText(text, new(bounds.X + 12, bounds.Y, textSize.X, bounds.Height), textSize, color);
        }
    }
}
