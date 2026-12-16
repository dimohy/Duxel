using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    internal static GlassDemo[] Dialog() =>
    [
        Demo("Form", () =>
        {
            var dialog = new GlassDialogController();
            var name = GalleryText.Get("Spring launch");
            var draft = new UiState<string>(name);
            dialog.Changed += (open, _) => { if (open) draft.Value = name; };
            bool Valid() => !string.IsNullOrWhiteSpace(draft.Value);
            void Save() => name = draft.Value.Trim();
            var input = Glass.Input(GalleryText.Get("Board name"), draft.Binding,
                new(Required: true, Clearable: false, Size: GlassSize.Large, Width: 420, Plain: true,
                    Editing: new(UiInputTextFlags.AutoSelectAll), OnSubmit: _ =>
                {
                    if (Valid()) { Save(); dialog.Close("save"); }
                }));
            return Glass.Dialog(name, GalleryText.Get("Rename board"), [
                new(GalleryText.Get("Cancel")), new(GalleryText.Get("Save"), GlassActionStyle.Primary, "save", Save, Submit: true)
            ], new(Description: GalleryText.Get("The new name is visible to your team."), ReadTrigger: () => name, CanSubmit: Valid,
                Trigger: new(GlassSize.Large, Icon: GlassIcons.Edit, IconPosition: GlassIconPosition.Start)), input, dialog);
        }),
        Demo("Stack", () =>
        {
            var prompt = new GlassDialogController();
            var result = new UiState<string?>(null);
            prompt.Changed += (open, answer) =>
            {
                if (!open) result.Value = answer.ReturnValue switch
                {
                    "save" => GalleryText.Get("Saved and closed"),
                    "discard" => GalleryText.Get("Closed without saving"),
                    _ => null
                };
            };
            var trigger = Glass.Button(() => result.Value ?? GalleryText.Get("Close draft"), () =>
            {
                if (result.Value != null) result.Value = null;
                else prompt.Show();
            }, new(GlassSize.Large, Icon: GlassIcons.Close, IconPosition: GlassIconPosition.Start));
            var confirm = Glass.Dialog("", GalleryText.Get("Save changes before closing?"), [
                new(GalleryText.Get("Cancel")), new(GalleryText.Get("Discard"), GlassActionStyle.Destructive, "discard"),
                new(GalleryText.Get("Save"), GlassActionStyle.Primary, "save")
            ], new(Description: GalleryText.Get("Discarding this draft removes your edits."),
                Alert: true, ExternalTrigger: true, Stack: true), controller: prompt);
            return Dux.Column(new(MainAxisSize: UiMainAxisSize.Min), trigger, confirm);
        }),
        Demo("Alert", () =>
        {
            var dialog = new GlassDialogController();
            var remember = new UiState<bool>(false);
            bool emptied = false, suppress = false;
            void Empty()
            {
                if (emptied) { emptied = false; return; }
                if (suppress) emptied = true;
                else { remember.Value = false; dialog.Show(); }
            }
            var trigger = Glass.Button(() => emptied ? GalleryText.Get("Restore items") : GalleryText.Get("Empty trash"), Empty,
                new(GlassSize.Large, Icon: GlassIcons.Trash, IconPosition: GlassIconPosition.Start));
            var confirmation = Glass.Dialog("", GalleryText.Get("Empty the trash?"), [
                new(GalleryText.Get("Cancel")), new(GalleryText.Get("Empty trash"), GlassActionStyle.Primary, "confirm",
                    () => { emptied = true; suppress = remember.Value; })
            ], new(Alert: true, ExternalTrigger: true, Icon: GlassIcons.Trash,
                Description: GalleryText.Get("This demo removes three sample boards. Restore them to try again.")),
                Glass.Checkbox(GalleryText.Get("Do not ask again"), remember.Binding), dialog);
            return Dux.Column(new(MainAxisSize: UiMainAxisSize.Min), trigger, confirmation);
        }),
        Demo("Inline", () =>
        {
            UiRect bounds = default;
            bool copied = false;
            UiColor[] swatches = [
                new(0, 125, 255), new(255, 104, 54), new(255, 213, 24), new(48, 209, 88),
                new(184, 91, 237), new(255, 52, 91), new(91, 208, 252), new(255, 159, 10)];
            UiWidget Tile(UiColor color) => new UiViewHost(new UiView(ui =>
            {
                var p = ui.GetCursorScreenPos();
                var s = ui.GetContentRegionAvail();
                var area = new UiRect(p.X, p.Y, s.X, s.Y);
                ui.GetWindowDrawList().AddRectFilledRounded(area, color, ui.WhiteTextureId, 16, area);
            }));
            var share = Glass.Dialog(GalleryText.Get("Share album"), GalleryText.Get("Share this album"), [
                new(GalleryText.Get("Not now")),
                new(GalleryText.Get("Copy link"), GlassActionStyle.Primary, Invoke: ui =>
                {
                    ui.SetClipboardText("https://example.org/album/lisbon");
                    copied = true;
                })
            ], new(Description: GalleryText.Get("Copy a sample link to the eight photos."),
                Mode: GlassDialogMode.TrapFocus, Inline: true, InlineBounds: () => bounds, InlineRadius: 28,
                ReadTrigger: () => copied ? GalleryText.Get("Copied") : GalleryText.Get("Share album"),
                Trigger: new(GlassSize.Large, Icon: GlassIcons.Link, IconPosition: GlassIconPosition.Start)));
            return Glass.Card(Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min,
                CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                Dux.Row(new(MainAxisAlignment: UiMainAxisAlignment.SpaceBetween),
                    GlassText.Subtitle(GalleryText.Get("Lisbon, May")), GlassText.Body(GalleryText.Get("8 photos"))),
                Dux.SizedBox(Dux.Stack(new(Fit: UiStackFit.Expand),
                    Dux.UniformGrid(new(4, 12, 12, MainAxisExtent: 160), Array.ConvertAll(swatches, Tile)),
                    Dux.Align(Dux.Padding(share, new(0, 0, 0, 12)), new(0, 1))), height: 332)),
                new(Width: 576, Padding: 20, BoundsChanged: area => bounds = area));
        }, GlassBackdrop.Plain, 480),
        GuardedDialog()
    ];
}
