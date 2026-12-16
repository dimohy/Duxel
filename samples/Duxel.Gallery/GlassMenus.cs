using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    internal static GlassDemo[] DropdownMenu() =>
    [
        Demo("Options", () => Glass.DropdownMenu(GalleryText.Get("Options"), [
            new("rename", GalleryText.Get("Rename"), Icon: GlassIcons.Edit), new("duplicate", GalleryText.Get("Duplicate"), Icon: GlassIcons.Copy),
            new("share", GalleryText.Get("Share"), Icon: GlassIcons.Share), GlassMenuItem.Separator("divider"),
            new("delete", GalleryText.Get("Delete"), Destructive: true, Icon: GlassIcons.Trash)
        ], options: new(Placement: new(Over: GlassOver.Center), Trigger: new(GlassSize.Large, Icon: GlassIcons.ChevronDown)))),
        Demo("Stretch", () => Glass.DropdownMenu(GalleryText.Get("Actions"), [
            new("rename", GalleryText.Get("Rename"), Icon: GlassIcons.Edit),
            new("duplicate", GalleryText.Get("Duplicate"), Icon: GlassIcons.Copy),
            new("share", GalleryText.Get("Share"), Icon: GlassIcons.Share),
            GlassMenuItem.Separator("divider"), new("delete", GalleryText.Get("Delete"), Destructive: true, Icon: GlassIcons.Trash)
        ], options: new(Trigger: new(GlassSize.Large, Icon: GlassIcons.ChevronDown)))),
        Demo("Toolbar", () =>
        {
            var options = Glass.DropdownMenu(GalleryText.Get("More"), [
                new("read", GalleryText.Get("Mark as read"), Icon: GlassIcons.Mail),
                new("label", GalleryText.Get("Add label"), Icon: GlassIcons.Folder),
                new("mute", GalleryText.Get("Mute thread"), Icon: GlassIcons.Bell),
                GlassMenuItem.Separator("divider"), new("delete", GalleryText.Get("Delete"), Destructive: true, Icon: GlassIcons.Trash)
            ], options: new(Placement: new(Over: GlassOver.Center), Trigger: new(Icon: GlassIcons.More, IconOnly: true)));
            return Glass.ButtonGroup(GalleryText.Get("Message"), [
                GlassGroupItem.Content("back", Glass.Button(GalleryText.Get("Back"), () => { },
                    new(Appearance: new(GlassMaterial.Tinted, Color: new(24, 24, 26)), Icon: GlassIcons.Left, IconOnly: true))),
                GlassGroupItem.Content("actions", Glass.ButtonGroup(GalleryText.Get("Message actions"), [
                    new("archive", GalleryText.Get("Archive"), GlassIcons.Archive, Reveal: true, ShowFromWidth: 440),
                    new("report", GalleryText.Get("Report"), GlassIcons.Flag, Reveal: true, ShowFromWidth: 440),
                    new("snooze", GalleryText.Get("Snooze"), GlassIcons.Clock, Reveal: true, ShowFromWidth: 440)])),
                GlassGroupItem.Content("more", options)
            ], options: new(Separate: true));
        }),
        PersistentDropdown()
    ];

    internal static GlassDemo[] Menu() =>
    [
        Demo("Submenus", () => Glass.Menu(GalleryText.Get("More"), [
            new("save", GalleryText.Get("Save to library"), Icon: GlassIcons.Save),
            new("share", GalleryText.Get("Share"), Icon: GlassIcons.Share),
            new("download", GalleryText.Get("Download"), Icon: GlassIcons.Download),
            GlassMenuItem.Submenu("move", GalleryText.Get("Move to"),
                new("favorites", GalleryText.Get("Favourites")), new("archive", GalleryText.Get("Archive")),
                new("folder", GalleryText.Get("New folder…"))) with { Icon = GlassIcons.Folder },
            GlassMenuItem.Separator("divider"), new("delete", GalleryText.Get("Delete"), Destructive: true, Icon: GlassIcons.Trash)
        ], options: new(Placement: new(Align: GlassAlignment.Center), Trigger: new(GlassSize.Large, Icon: GlassIcons.More, IconOnly: true)))),
        Demo("Placement", () =>
        {
            UiWidget Side(string label, GlassSide side, UiMenuIcon arrow) => Glass.Menu(label, [
                new("rename", GalleryText.Get("Rename")), new("duplicate", GalleryText.Get("Duplicate")), new("archive", GalleryText.Get("Archive"))
            ], options: new(Placement: new(side), Trigger: new(GlassSize.Large, Icon: arrow, IconOnly: true)));
            return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Side(GalleryText.Get("Top"), GlassSide.Top, GlassIcons.Up),
                Dux.Row(new(Spacing: 64, MainAxisSize: UiMainAxisSize.Min),
                    Side(GalleryText.Get("Left"), GlassSide.Left, GlassIcons.Left), Side(GalleryText.Get("Right"), GlassSide.Right, GlassIcons.Right)),
                Side(GalleryText.Get("Bottom"), GlassSide.Bottom, GlassIcons.Down));
        }),
        Demo("View", () =>
        {
            var sidebar = new UiState<bool>(true);
            var preview = new UiState<bool>(false);
            var sort = new UiState<string?>("name");
            var order = new UiMenuRadioGroup(GalleryText.Get("Sort by"), sort.Binding);
            return Glass.Menu(GalleryText.Get("View"), [
                GlassMenuItem.Heading("show", GalleryText.Get("Show")),
                GlassMenuItem.Check("sidebar", GalleryText.Get("Sidebar"), sidebar.Binding),
                GlassMenuItem.Check("preview", GalleryText.Get("Preview"), preview.Binding),
                GlassMenuItem.Separator("group"), GlassMenuItem.Heading("sort", GalleryText.Get("Sort by")),
                GlassMenuItem.Radio("name", GalleryText.Get("Name"), order), GlassMenuItem.Radio("date", GalleryText.Get("Date modified"), order),
                GlassMenuItem.Radio("size", GalleryText.Get("Size"), order), GlassMenuItem.Separator("end"),
                new("refresh", GalleryText.Get("Refresh"), Icon: GlassIcons.Refresh, Shortcut: "Ctrl+R")
            ], options: new(Placement: new(), Width: 224, Trigger: new(GlassSize.Large, Icon: GlassIcons.Adjust, IconPosition: GlassIconPosition.Start)));
        }),
        MessageTools(),
        FolderMenu()
    ];

    internal static GlassDemo[] Popover() =>
    [
        Demo("Remind me", () =>
        {
            string choice = GalleryText.Get("Remind me");
            GlassDialogAction Pick(string label, UiMenuIcon icon) => new(label, OnClick: () => choice = label, Icon: icon);
            return Glass.Popover(choice, choice, [
                Pick(GalleryText.Get("In an hour"), GlassIcons.Clock),
                Pick(GalleryText.Get("Tonight at 8"), GlassIcons.Moon),
                Pick(GalleryText.Get("Tomorrow morning"), GlassIcons.Sun)
            ], new(Description: GalleryText.Get("We’ll send one notification at the time you choose."), Stack: true,
                ReadTrigger: () => choice, AlignActionsStart: true,
                Trigger: new(GlassSize.Large, Icon: GlassIcons.Clock, IconPosition: GlassIconPosition.Start)));
        }),
        ModalPopover()
    ];
}
