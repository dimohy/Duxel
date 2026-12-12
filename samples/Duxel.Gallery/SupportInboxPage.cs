using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class SupportInboxPage : IObserverPage, IObserverNaturalPage
{
    internal const string PageTitle = "Support inbox";
    private readonly Ticket[] _tickets =
    [
        new(1048, "Hana Kim", "Missing export", "The export completed, but where did the PDF go?", true),
        new(1047, "Seo-jun Lee", "Changing my plan", "Can I change my plan without losing saved projects?", false),
        new(1046, "Ji-woo Park", "Keyboard navigation", "How do I move between tabs without a mouse?", false) { Assigned = true },
        new(1045, "Dimoi", "Invoice received", "The corrected invoice arrived. Thank you!", false) { Resolved = true, Assigned = true }
    ];
    private readonly string[] _folders = [GalleryText.Get("Inbox"), GalleryText.Get("My queue"), GalleryText.Get("Resolved")];
    private readonly GalleryWorkspaceBody _body;
    private readonly UiWidget _root;
    private readonly UiState<string> _message = new(string.Empty);
    private Ticket _selected;
    private string _query = string.Empty;
    private int _folder;

    public SupportInboxPage()
    {
        _selected = _tickets[0];
        _body = new(752, Tickets);
        var search = GalleryText.Get("Search tickets");
        var tools = Dux.Wrap(new(Spacing: 14, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
            Fluent.SearchBox(search, new UiBinding<string>(() => _query, value =>
            {
                _query = value;
                Refresh();
            }), options: new(Width: 236, Placeholder: search, ClearLabel: GalleryText.Get("Clear search"))),
            Fluent.TabList(GalleryText.Get("Ticket folders"), _folders,
                new UiBinding<string?>(() => _folders[_folder], selected =>
                {
                    var index = Array.IndexOf(_folders, selected);
                    if (index < 0) return;
                    _folder = index;
                    Refresh();
                })));
        _root = Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            tools, _body);
    }

    public string Title => PageTitle;
    public string Description => "Claim a ticket, draft a reply and resolve it. Replies stay in this example and are never sent.";
    UiWidget IObserverNaturalPage.MeasureRoot => _root;
    public void PrepareContent(UiImmediateContext ui) => _body.Prepare(ui);
    public void Render(UiImmediateContext ui) => _root.Render(ui);
    public void Dispose() => _root.Dispose();

    private void Refresh()
    {
        _message.Value = string.Empty;
        _body.InvalidateView();
    }

    private UiWidget Tickets(bool stacked)
    {
        var query = _query.Trim();
        bool Match(Ticket ticket) => (_folder switch
        {
            1 => ticket.Assigned && !ticket.Resolved,
            2 => ticket.Resolved,
            _ => !ticket.Resolved
        }) && (ticket.Subject.Contains(query, StringComparison.OrdinalIgnoreCase)
            || ticket.Author.Contains(query, StringComparison.OrdinalIgnoreCase)
            || ticket.Request.Contains(query, StringComparison.OrdinalIgnoreCase)
            || ticket.Number.ToString().Contains(query, StringComparison.Ordinal)
            || ticket.Replies.Any(reply => reply.Contains(query, StringComparison.OrdinalIgnoreCase)));

        var visible = _tickets.Where(Match).ToArray();
        if (visible.Length == 0)
            return Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
                Fluent.Subtitle1(GalleryText.Get("No matching tickets")),
                Fluent.Button(GalleryText.Get("Show inbox"), () =>
                {
                    _query = string.Empty;
                    _folder = 0;
                    Refresh();
                }));
        if (!visible.Contains(_selected)) _selected = visible[0];

        var queue = Dux.Column(new(Spacing: 9, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            [Dux.Row(new(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Fluent.Subtitle1(_folders[_folder]), Fluent.CounterBadge(() => new(visible.Length))), .. visible.Select(Row)]);
        return GalleryWorkspaceBody.Columns(stacked, queue, Conversation(_selected), 292);
    }

    private UiWidget Row(Ticket ticket)
    {
        var selected = ticket == _selected;
        var card = Fluent.Card(GalleryText.Format("Open ticket {0}", ticket.Number), Dux.Column(new(Spacing: 7, MainAxisSize: UiMainAxisSize.Min),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 5, CrossAlignment: UiWrapCrossAlignment.Center),
                Fluent.Avatar(ticket.Author, new(UiAvatarSize.Size24, Color: UiAvatarColor.Colorful)),
                Fluent.Caption1(ticket.Author), Fluent.Caption1($"#{ticket.Number}"), Status(ticket)),
            Dux.InlineText([new(ticket.Subject, selected ? UiInlineTextWeight.Bold : UiInlineTextWeight.Regular)])),
            new(Appearance: selected ? UiCardAppearance.Subtle : UiCardAppearance.Outline));
        card.Selection = new UiBinding<bool>(() => _selected == ticket, active =>
        {
            if (!active) return;
            _selected = ticket;
            Refresh();
        });
        return card;
    }

    private static UiWidget Status(Ticket ticket)
    {
        var (name, color) = ticket switch
        {
            { Resolved: true } => ("Resolved", UiBadgeColor.Success),
            { Assigned: true } => ("My ticket", UiBadgeColor.Brand),
            { Urgent: true } => ("Urgent", UiBadgeColor.Danger),
            _ => ("Unassigned", UiBadgeColor.Informative)
        };
        return Fluent.Badge(GalleryText.Get(name), new(Appearance: UiBadgeAppearance.Tint, Color: color));
    }

    private UiWidget Conversation(Ticket ticket)
    {
        var content = new List<UiWidget>
        {
            Dux.Wrap(new(Spacing: 10, RunSpacing: 6, CrossAlignment: UiWrapCrossAlignment.Center),
                Fluent.Title3(ticket.Subject), Status(ticket),
                new UiCopyButton(ticket.Transcript, GalleryText.Get("Copy conversation"), GalleryText.Get("Copied"), showHoverHint: true)),
            Fluent.Caption1($"#{ticket.Number}   ·   {ticket.Author}"),
            Dux.InlineText([new(ticket.Request)]),
            Fluent.Divider()
        };
        foreach (var reply in ticket.Replies)
            content.Add(Dux.InlineText([new(GalleryText.Get("My reply") + "   ", UiInlineTextWeight.Bold), new(reply)]));

        if (ticket.Resolved)
            content.Add(Fluent.Button(GalleryText.Get("Reopen ticket"), () => ChangeFolder(ticket, false)));
        else
        {
            if (!ticket.Assigned)
                content.Add(Fluent.Button(GalleryText.Get("Assign to me"), () =>
                {
                    ticket.Assigned = true;
                    Refresh();
                }));
            content.Add(Fluent.Subtitle2(GalleryText.Get("Draft reply")));
            content.Add(Fluent.Textarea(GalleryText.Get("Draft reply"), ticket.Draft.Binding, 1200, 386, 104));
            content.Add(Dux.Wrap(new(Spacing: 8, RunSpacing: 7),
                new UiButton<UiReleaseButtonBehavior, UiFluentButtonPresentation<UiFluentPrimaryButtonAppearance>>(
                    GalleryText.Get("Add reply"), () => Reply(ticket)),
                Fluent.Button(GalleryText.Get("Discard draft"), () =>
                {
                    ticket.Draft.Value = string.Empty;
                    _message.Value = GalleryText.Get("Draft discarded.");
                }),
                Fluent.Button(GalleryText.Get("Resolve ticket"), () => ChangeFolder(ticket, true))));
            content.Add(Fluent.Body1(() => _message.Value));
        }
        return Fluent.Card(ticket.Subject, Dux.Column(new(Spacing: 13, MainAxisSize: UiMainAxisSize.Min,
            CrossAxisAlignment: UiCrossAxisAlignment.Stretch), content.ToArray()));
    }

    private void Reply(Ticket ticket)
    {
        var reply = ticket.Draft.Value.Trim();
        if (reply.Length == 0)
        {
            _message.Value = GalleryText.Get("Write a reply first.");
            return;
        }
        ticket.Assigned = true;
        ticket.Replies.Add(reply);
        ticket.Draft.Value = string.Empty;
        Refresh();
    }

    private void ChangeFolder(Ticket ticket, bool resolve)
    {
        if (resolve && ticket.Draft.Value.Trim().Length > 0)
        {
            _message.Value = GalleryText.Get("Add or discard your draft first.");
            return;
        }
        if (resolve && ticket.Replies.Count == 0)
        {
            _message.Value = GalleryText.Get("Add a reply before resolving this ticket.");
            return;
        }
        ticket.Resolved = resolve;
        _folder = resolve ? 2 : 1;
        _query = string.Empty;
        Refresh();
    }

    private sealed class Ticket(int number, string author, string subject, string request, bool urgent)
    {
        public int Number { get; } = number;
        public string Author { get; } = GalleryText.Get(author);
        public string Subject { get; } = GalleryText.Get(subject);
        public string Request { get; } = GalleryText.Get(request);
        public bool Urgent { get; } = urgent;
        public bool Assigned { get; set; }
        public bool Resolved { get; set; }
        public UiState<string> Draft { get; } = new(string.Empty);
        public List<string> Replies { get; } = [];
        public string Transcript() => string.Join(Environment.NewLine,
            (string[])[$"#{Number} {Subject}", $"{Author} · {Request}", .. Replies.Select(reply => $"{GalleryText.Get("My reply")} · {reply}")]);
    }
}
