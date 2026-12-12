using System.Globalization;
using Duxel.Core;
using Duxel.Material3;

namespace Duxel.Gallery;

internal sealed class DocumentLibraryPage : IObserverPage, IObserverNaturalPage, IUiVirtualListSource
{
    internal const string PageTitle = "Document library";
    private const float RowHeight = 72;
    private readonly CompareInfo _comparison = CultureInfo.GetCultureInfo(GalleryText.RegionalCultureName).CompareInfo;
    private readonly Document[] _documents =
    [
        new("route", "Walking route", DocumentType.Pdf, 2458, new(2026, 11, 25), "The loop starts at the northern trailhead.", true, true),
        new("guide", "City guide", DocumentType.Pdf, 6246, new(2026, 11, 21), "Save the visitor-center opening hours for the first morning.", false, false),
        new("budget", "Expense tracker", DocumentType.Spreadsheet, 164, new(2026, 11, 27), "", false, false),
        new("tickets", "Train tickets", DocumentType.Pdf, 420, new(2026, 11, 22), "Show the outbound ticket before boarding.", true, true),
        new("gear", "Packing checklist", DocumentType.Spreadsheet, 96, new(2026, 11, 26), "", false, true),
        new("stay", "Lodge reservation", DocumentType.Pdf, 315, new(2026, 11, 24), "The lodge can hold bags before check-in.", false, true)
    ];
    private readonly List<Document> _visible = [];
    private readonly UiState<Material3SheetValue> _sheet = new(Material3SheetValue.Hidden);
    private readonly UiState<bool> _draftOffline = new(false);
    private readonly UiState<bool> _draftTripPack = new(false);
    private readonly UiState<bool> _draftReviewed = new(false);
    private readonly UiState<string> _review = new(string.Empty);
    private readonly UiState<string> _storage = new(string.Empty);
    private readonly UiState<string> _draftNotes = new(string.Empty);
    private readonly UiState<string> _results = new(string.Empty);
    private readonly UiState<string> _readiness = new(string.Empty);
    private readonly Material3SnackbarHostState _snackbars = new();
    private readonly UiVirtualList<DocumentLibraryPage> _list;
    private readonly UiWidget _details;
    private readonly UiWidget _root;
    private readonly string[] _sortLabels = [GalleryText.Get("Newest first"), GalleryText.Get("Name A to Z"), GalleryText.Get("Largest first")];
    private Document? _selected;
    private string _query = string.Empty;
    private DocumentType? _type;
    private bool _offlineOnly;
    private int _collection;
    private int _sort;
    private int _packed;
    private int _available;

    public DocumentLibraryPage()
    {
        _list = Dux.VirtualList(this, 0, new(ItemExtent: RowHeight, Height: 0));
        _list.AccessibleName = GalleryText.Get("Library documents");

        var photo = new UiImage(UiImageSource.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "Image", "alpine-lake.ppm")))
        {
            Size = new(226, 140), Fit = UiImageFit.Cover, CornerRadius = 16,
            AccessibleName = GalleryText.Get("An alpine lake beneath the mountains")
        };
        var trip = Dux.Column(new(Spacing: 7, MainAxisSize: UiMainAxisSize.Min),
            Material.Text(GalleryText.Get("Alpine lake weekend"), Material3TextStyle.HeadlineSmall),
            Material.Text(() => _readiness.Value, Material3TextStyle.BodyMedium),
            Dux.SizedBox(Material.LinearProgressIndicator(() => _packed == 0 ? 0 : (float)_available / _packed), width: 246),
            Material.FilledTonalButton(GalleryText.Get("Prepare trip pack"), PrepareTripPack));
        var checklist = Dux.Column(new(Spacing: 7, MainAxisSize: UiMainAxisSize.Min),
            Material.Text(GalleryText.Get("Before you leave"), Material3TextStyle.TitleMedium),
            Material.Text(() => _review.Value, Material3TextStyle.BodyMedium),
            Material.Text(() => _storage.Value, Material3TextStyle.BodyMedium),
            Dux.Wrap(new(Spacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
                Material.OutlinedButton(GalleryText.Get("Review next"), ReviewNext),
                new UiCopyButton(TripSummary, GalleryText.Get("Copy trip summary"), GalleryText.Get("Copied"), showHoverHint: true)));
        var hero = Material.Card(Dux.Wrap(new(Spacing: 18, RunSpacing: 14, CrossAlignment: UiWrapCrossAlignment.Center),
            photo, Dux.SizedBox(trip, width: 246), Dux.SizedBox(checklist, width: 236)),
            new Material3CardOptions(CornerRadius: 20) { Padding = new(16) });

        var tabs = Material.PrimaryTabRow(GalleryText.Get("Document collections"),
            new UiBinding<int>(() => _collection, value =>
            {
                _collection = value;
                UpdateResults(resetScroll: true);
            }), [GalleryText.Get("All documents"), GalleryText.Get("Trip pack")]);
        var search = Material.OutlinedTextField(GalleryText.Get("Find a document"),
            new UiBinding<string>(() => _query, value =>
            {
                _query = value;
                UpdateResults(resetScroll: true);
            }), width: 290);
        var sort = Material.ExposedDropdownMenuBox(GalleryText.Get("Sort documents"), _sortLabels,
            new UiBinding<string>(() => _sortLabels[_sort], label =>
            {
                var index = Array.IndexOf(_sortLabels, label);
                if (index < 0 || index == _sort)
                    return;
                _sort = index;
                UpdateResults(resetScroll: true);
            }), width: 198, outlined: true);
        var offline = Material.FilterChip(GalleryText.Get("Available offline"),
            new UiBinding<bool>(() => _offlineOnly, value =>
            {
                _offlineOnly = value;
                UpdateResults(resetScroll: true);
            }));
        _root = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            hero, tabs,
            Dux.Wrap(new(Spacing: 12, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center), search, sort),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6, CrossAlignment: UiWrapCrossAlignment.Center),
                TypeFilter(DocumentType.Pdf), TypeFilter(DocumentType.Spreadsheet), offline,
                Material.TextButton(GalleryText.Get("Clear filters"), ClearFilters)),
            Material.Text(() => _results.Value, Material3TextStyle.LabelLarge),
            Material.SnackbarHost(_snackbars),
            _list);

        var details = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            Material.Text(() => _selected?.Title ?? string.Empty, Material3TextStyle.TitleLarge),
            Material.Text(() => _selected?.Metadata ?? string.Empty, Material3TextStyle.BodyMedium),
            Material.Text(() => _selected?.Excerpt ?? string.Empty, Material3TextStyle.BodyLarge),
            Material.Switch(GalleryText.Get("Reviewed"), _draftReviewed.Binding),
            Material.Switch(GalleryText.Get("Include in trip pack"), _draftTripPack.Binding),
            Material.Switch(GalleryText.Get("Keep available offline"), _draftOffline.Binding),
            Material.OutlinedTextField(GalleryText.Get("Notes"), _draftNotes.Binding,
                new Material3TextFieldOptions(LineLimits: new(MinLines: 2, MaxLines: 3)), width: 400),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                Material.Button(GalleryText.Get("Save"), SaveDetails),
                Material.TextButton(GalleryText.Get("Cancel"), () => _sheet.Value = Material3SheetValue.Hidden)));
        _details = Material.ModalBottomSheet(GalleryText.Get("Document details"), _sheet.Binding,
            Dux.Padding(details, new(20, 8, 20, 16)),
            new(SkipPartiallyExpanded: true, MaxWidth: 540, ShowDragHandle: false) { ShowBuiltInHeader = true },
            closeLabel: GalleryText.Get("Close"));
        UpdateResults(resetScroll: false);
    }

    public string Title => PageTitle;
    public string Description => "Organize a trip pack, add notes, and make its documents available offline before leaving.";
    UiWidget IObserverNaturalPage.MeasureRoot => _root;
    public void Render(UiImmediateContext ui) => _root.Render(ui);
    public void RenderOverlays(UiImmediateContext ui) => _details.Render(ui);
    public void Dispose()
    {
        _root.Dispose();
        _details.Dispose();
    }

    private UiWidget TypeFilter(DocumentType type) => Material.FilterChip(TypeName(type),
        new UiBinding<bool>(() => _type == type, selected =>
        {
            _type = selected ? type : null;
            UpdateResults(resetScroll: true);
        }));

    private void ClearFilters()
    {
        _query = string.Empty;
        _type = null;
        _offlineOnly = false;
        UpdateResults(resetScroll: true);
    }

    private void OpenDetails(Document document)
    {
        _selected = document;
        _draftReviewed.Value = document.Settings.Reviewed;
        _draftOffline.Value = document.Offline;
        _draftTripPack.Value = document.TripPack;
        _draftNotes.Value = document.Notes;
        _sheet.Value = Material3SheetValue.Expanded;
    }

    private void SaveDetails()
    {
        _sheet.Value = Material3SheetValue.Hidden;
        if (_selected is not { } document)
            return;
        var previous = document.Settings;
        var settings = new DocumentSettings(_draftNotes.Value.Trim(), _draftOffline.Value, _draftTripPack.Value, _draftReviewed.Value);
        if (previous == settings)
            return;
        document.Settings = settings;
        UpdateResults(resetScroll: false);
        Notify(GalleryText.Format("Updated {0}.", document.Title), () => document.Settings = previous);
    }

    private void ReviewNext()
    {
        if (_documents.FirstOrDefault(document => document.TripPack && !document.Settings.Reviewed) is { } next)
        {
            OpenDetails(next);
            return;
        }
        _snackbars.Dismiss();
        _snackbars.ShowSnackbar(GalleryText.Get(_packed == 0
            ? "Add documents to the trip pack first." : "You reviewed every document in the trip pack."));
    }

    private string TripSummary()
    {
        var lines = new List<string> { GalleryText.Get("Alpine lake weekend"), _readiness.Value, _review.Value, _storage.Value };
        foreach (var document in _documents.Where(document => document.TripPack))
        {
            lines.Add($"[{(document.Settings.Reviewed ? "x" : " ")}] {document.Title} · {GalleryText.Get(document.Offline ? "Offline" : "Online only")}");
            lines.Add(document.Excerpt);
            if (document.Notes.Length != 0)
                lines.Add(document.Notes);
        }
        return string.Join(Environment.NewLine, lines);
    }

    private void PrepareTripPack()
    {
        var pending = _documents.Where(document => document.TripPack && !document.Offline).ToArray();
        if (pending.Length == 0)
        {
            _snackbars.Dismiss();
            _snackbars.ShowSnackbar(GalleryText.Get(_packed == 0
                ? "Add documents to the trip pack first." : "The trip pack is ready offline."));
            return;
        }
        foreach (var document in pending)
            document.Offline = true;
        UpdateResults(resetScroll: false);
        Notify(GalleryText.Format("{0} trip pack documents are now available offline.", pending.Length), () =>
        {
            foreach (var document in pending)
                document.Offline = false;
        });
    }

    private void Notify(string message, Action undo)
    {
        _snackbars.Dismiss();
        _snackbars.ShowSnackbar(message, actionLabel: GalleryText.Get("Undo"), onAction: () =>
        {
            undo();
            UpdateResults(resetScroll: false);
        }, dismissLabel: GalleryText.Get("Dismiss"), duration: Material3SnackbarDuration.Long);
    }

    private void UpdateResults(bool resetScroll)
    {
        _visible.Clear();
        _packed = _available = 0;
        var remainingKb = 0;
        var reviewed = 0;
        var query = _query.Trim();
        foreach (var document in _documents)
        {
            if (document.TripPack)
            {
                _packed++;
                if (document.Offline)
                    _available++;
                else
                    remainingKb += document.SizeKb;
                if (document.Settings.Reviewed)
                    reviewed++;
            }
            if ((_collection == 0 || document.TripPack) && (!_offlineOnly || document.Offline) &&
                (_type is null || document.Type == _type) &&
                (_comparison.IndexOf(document.Title, query, CompareOptions.IgnoreCase) >= 0 ||
                 _comparison.IndexOf(document.Notes, query, CompareOptions.IgnoreCase) >= 0))
                _visible.Add(document);
        }
        _visible.Sort(CompareDocuments);
        _readiness.Value = GalleryText.Format("{0} of {1} trip documents available offline", _available, _packed);
        _review.Value = GalleryText.Format("{0} of {1} reviewed", reviewed, _packed);
        _storage.Value = _packed == 0 ? GalleryText.Get("No documents in the trip pack") :
            remainingKb == 0 ? GalleryText.Get("Ready offline") : GalleryText.Format("To download · {0}", FormatSize(remainingKb));
        _results.Value = _visible.Count == 0
            ? GalleryText.Get("No documents match these filters.")
            : GalleryText.Format("Documents shown: {0} of {1}", _visible.Count, _collection == 0 ? _documents.Length : _packed);
        _list.ItemCount = _visible.Count;
        _list.Options = _list.Options with { Height = RowHeight * Math.Min(4, _visible.Count) };
        if (resetScroll)
            _list.Offset = 0;
        _list.Refresh();
    }

    private int CompareDocuments(Document left, Document right)
    {
        var byName = _comparison.Compare(left.Title, right.Title, CompareOptions.IgnoreCase);
        var byOrder = _sort switch
        {
            1 => byName,
            2 => right.SizeKb.CompareTo(left.SizeKb),
            _ => right.Updated.CompareTo(left.Updated)
        };
        return byOrder != 0 ? byOrder : byName != 0 ? byName : StringComparer.Ordinal.Compare(left.Id, right.Id);
    }

    private static string TypeName(DocumentType type) =>
        type == DocumentType.Pdf ? "PDF" : GalleryText.Get("Spreadsheet");

    private static string FormatSize(int sizeKb) => sizeKb >= 1024
        ? GalleryText.Format("{0:N1} MB", sizeKb / 1024.0)
        : GalleryText.Format("{0:N0} KB", sizeKb);

    private static string FormatMetadata(DocumentType type, int sizeKb, DateOnly updated)
    {
        return GalleryText.Format("{0} · {1} · {2}", TypeName(type), FormatSize(sizeKb),
            updated.ToString("d", CultureInfo.GetCultureInfo(GalleryText.RegionalCultureName)));
    }

    string IUiVirtualListSource.GetKey(int index) => _visible[index].Id;

    UiWidget IUiVirtualListSource.Create(int index)
    {
        var document = _visible[index];
        var offlineLabel = GalleryText.Get("Offline");
        return Material.ListItem(() => OpenDetails(document),
            Material.TextWithLayout(document.Title, new Material3TextLayoutOptions(MaxLines: 1, Overflow: Material3TextOverflow.Ellipsis)),
            document.Title,
            supportingContent: Material.TextWithLayout(document.Metadata,
                new Material3TextLayoutOptions(MaxLines: 1, Overflow: Material3TextOverflow.Ellipsis)),
            trailing: Material.Text(() => (document.Settings.Reviewed, document.Offline) switch
            {
                (true, true) => GalleryText.Get("Reviewed · Offline"),
                (true, false) => GalleryText.Get("Reviewed"),
                (false, true) => offlineLabel,
                _ => GalleryText.Get("Online only")
            }, Material3TextStyle.LabelMedium));
    }

    // A virtual row owns the widget for one immutable ID and reads its editable settings.
    void IUiVirtualListSource.Bind(UiWidget widget, int index) { }

    private enum DocumentType { Pdf, Spreadsheet }
    private readonly record struct DocumentSettings(string Notes, bool Offline, bool TripPack, bool Reviewed);

    private sealed class Document(string id, string name, DocumentType type, int sizeKb, DateOnly updated,
        string notes, bool offline, bool tripPack)
    {
        public string Id { get; } = id;
        public string Title { get; } = GalleryText.Get(name);
        public DocumentType Type { get; } = type;
        public int SizeKb { get; } = sizeKb;
        public DateOnly Updated { get; } = updated;
        public string Metadata { get; } = FormatMetadata(type, sizeKb, updated);
        public DocumentSettings Settings { get; set; } = new(notes.Length == 0 ? string.Empty : GalleryText.Get(notes), offline, tripPack, false);
        public string Excerpt { get; } = GalleryText.Get(id switch
        {
            "route" => "Lake loop · 8 km. Meet at the north gate at 09:00.",
            "guide" => "Visitor center · Open from 08:30 to 17:00.",
            "budget" => "Split the lodge and shuttle costs among four travelers.",
            "tickets" => "Outbound 07:15 · Coach 4, seats 12–15. Return 18:20.",
            "gear" => "Bring a raincoat, a headlamp and a spare battery.",
            "stay" => "Pine Lodge · Check in after 15:00, check out by 11:00.",
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        });
        public string Notes => Settings.Notes;
        public bool TripPack => Settings.TripPack;
        public bool Offline
        {
            get => Settings.Offline;
            set => Settings = Settings with { Offline = value };
        }
    }
}
