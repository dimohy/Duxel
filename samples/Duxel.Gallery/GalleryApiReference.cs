using Duxel.Core;

namespace Duxel.Gallery;

internal enum ApiRole { Value, Binding, Function, Callback, Options, Command }
internal readonly record struct GalleryApiMember(string Name, string Declaration, ApiRole Role, string? Choices);
internal sealed record GalleryApiEntry(string[] Signatures, GalleryApiMember[][] Overloads, string[] RelatedTypes)
{
    internal IEnumerable<GalleryApiMember> Parameters => Overloads.SelectMany(group => group).Distinct();
}

internal sealed class GalleryApiReference : UiWidget
{
    private readonly string[] _keys;
    private readonly string _description;
    private readonly Func<string, string?> _example;
    private readonly UiState<int> _selected = new(0);
    private readonly UiState<string> _filter = new(string.Empty);
    private readonly UiWidget _root;

    internal GalleryApiReference(string[] keys, string description, Func<string, string?> example, Action back)
    {
        _keys = keys;
        _description = description;
        _example = example;
        var search = GalleryText.Get("Find a parameter or property");
        var toolbar = Dux.Wrap(new(Spacing: 12, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
            Widget.Button(GalleryText.Get("Back to example"), back),
            Widget.Text(GalleryText.Get("API reference"), UiTextRole.Title),
            Fluent.SearchBox(search, _filter.Binding, options: new(Width: 260, Placeholder: search,
                ClearLabel: GalleryText.Get("Clear search"))));
        var content = Dux.ScrollView(new Details(this));
        content.AccessibleName = GalleryText.Get("API reference");
        var children = new List<UiWidget> { toolbar };
        if (keys.Length > 1)
            children.Add(Dux.Wrap(new(Spacing: 8, RunSpacing: 6), keys.Select((key, index) =>
                (UiWidget)Fluent.ToggleButton(key, new(() => _selected.Value == index, selected =>
                {
                    if (!selected) return;
                    _filter.Value = string.Empty;
                    _selected.Value = index;
                    content.Offset = default;
                }))).ToArray()));
        children.Add(Dux.Expanded(content));
        _root = Dux.Column(new(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Stretch), children.ToArray());
        OwnChild("reference", _root);
    }

    protected override IUiView Build(UiBuildContext context) => context.Child("reference", () => _root);

    private static UiInlineText Describe(string api, GalleryApiMember member)
    {
        var text = member.Declaration;
        var index = text.IndexOf(" " + member.Name, StringComparison.Ordinal);
        var runs = new List<UiInlineTextRun>();
        if (index < 0)
            runs.AddRange(UiInlineTextRun.Code(text));
        else
        {
            runs.AddRange(UiInlineTextRun.Code(text[..(index + 1)]));
            runs.Add(new(member.Name, UiInlineTextWeight.Bold));
            runs.AddRange(UiInlineTextRun.Code(text[(index + 1 + member.Name.Length)..]));
        }
        var help = GalleryApiGuide.Help(api, member);
        if (!string.IsNullOrEmpty(help)) runs.Add(new("   " + help));
        if (member.Choices is { Length: > 0 } choices)
        {
            runs.Add(new("   "));
            runs.AddRange(UiInlineTextRun.Code(choices));
        }
        return Dux.InlineText(runs);
    }

    private sealed class Details(GalleryApiReference owner) : UiWidget
    {
        protected override IUiView Build(UiBuildContext context)
        {
            var index = context.Watch(owner._selected);
            var query = context.Watch(owner._filter).Trim();
            return context.Child(index + "/" + query, () => owner.Content(owner._keys[index], query));
        }
    }

    private UiWidget Content(string key, string query)
    {
        var api = GalleryApiIndex.Find(key) ?? throw new InvalidOperationException("Missing Gallery API " + key);
        var list = new List<UiWidget>
        {
            Widget.Text(key, UiTextRole.Title),
            new UiInlineText([new(GalleryText.Get(_description))])
        };
        if (query.Length == 0)
        {
            list.Add(Widget.Text(GalleryText.Get("Calling the API"), UiTextRole.Subtitle));
            list.Add(GallerySample.InlineCode(GalleryApiGuide.Imports(key) + "\n\n" +
                string.Join("\n\n", api.Signatures), localize: false));
            var example = _example(key);
            if (!string.IsNullOrWhiteSpace(example))
            {
                list.Add(Dux.Wrap(new(Spacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
                    Widget.Text(GalleryText.Get("Example call"), UiTextRole.Subtitle),
                    new UiCopyButton(() => example, GalleryText.Get("Copy example"), GalleryText.Get("Copied"), showHoverHint: true)));
                list.Add(GallerySample.InlineCode(example, localize: false));
            }
        }

        var count = 0;
        bool Matches(GalleryApiMember member) => query.Length == 0 ||
            member.Declaration.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            member.Choices?.Contains(query, StringComparison.OrdinalIgnoreCase) == true ||
            GalleryApiGuide.Help(key, member).Contains(query, StringComparison.OrdinalIgnoreCase);
        static bool Interactive(GalleryApiMember member) => member.Role is ApiRole.Callback or ApiRole.Binding or ApiRole.Function;
        void Section(string title, IEnumerable<GalleryApiMember> source)
        {
            var members = source.ToArray();
            if (members.Length == 0) return;
            count += members.Length;
            list.Add(Fluent.Divider());
            list.Add(Widget.Text(title, UiTextRole.Subtitle));
            foreach (var member in members)
                list.Add(Describe(key, member));
        }
        var parameters = api.Parameters.Where(Matches).ToArray();
        Section(GalleryText.Get("State and callbacks"), parameters.Where(Interactive));
        Section(GalleryText.Get("Parameters and defaults"), parameters.Where(p => !Interactive(p)));
        foreach (var type in api.RelatedTypes)
        {
            var members = GalleryApiIndex.Members(type);
            Section(type, type.Contains(query, StringComparison.OrdinalIgnoreCase) ? members : members.Where(Matches));
        }
        if (query.Length > 0 && count == 0) list.Add(Widget.Text(GalleryText.Get("No matching members")));
        return Dux.Padding(Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min,
            CrossAxisAlignment: UiCrossAxisAlignment.Stretch), list.ToArray()), new(0, 4, 14, 18));
    }
}
