using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    private static GlassDemo PersistentDropdown() => Demo("Keep open", () =>
    {
        var open = new UiState<bool>(false);
        var count = new UiState<int>(0);
        var options = new GlassMenuOptions(Open: open.Binding,
            Placement: new(Align: GlassAlignment.End, Offset: 8, From: GlassSide.Right),
            Trigger: new(Appearance: new(Tempo: GlassTempo.Quick), Icon: GlassIcons.ChevronDown));
        var commands = Glass.DropdownMenu(GalleryText.Get("Edit quantity"), [
            new("more", GalleryText.Get("Add item"), Icon: GlassIcons.Add,
                CloseOnSelect: false, OnSelect: () => count.Value++),
            new("bulk", GalleryText.Get("Add all"), Disabled: true),
            GlassMenuItem.Separator("end"), new("done", GalleryText.Get("Done"))
        ], options: options);
        return Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            GlassText.Subtitle(() => GalleryText.Format("Items · {0}", count.Value)),
            commands, Glass.Button(GalleryText.Get("Open menu"), () => open.Value = true, new(GlassSize.Small)));
    });

    private static GlassDemo FolderMenu() => Demo("Nested", () =>
    {
        var target = new UiState<string>(GalleryText.Get("Choose a folder"));
        var folder = Glass.Menu(GalleryText.Get("File"), [
            GlassMenuItem.Submenu("move", GalleryText.Get("Move to"),
                new("inbox", GalleryText.Get("Inbox"), OnSelect: () => target.Value = GalleryText.Get("Inbox")),
                GlassMenuItem.Submenu("folders", GalleryText.Get("Folders"),
                    new("drafts", GalleryText.Get("Drafts"), OnSelect: () => target.Value = GalleryText.Get("Drafts")),
                    new("archive", GalleryText.Get("Archive"), OnSelect: () => target.Value = GalleryText.Get("Archive")))),
            GlassMenuItem.Separator("line"), new("import", GalleryText.Get("Import"), Disabled: true)
        ], options: new(Width: 158, Trigger: new(Icon: GlassIcons.Folder)));
        return Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            folder, GlassText.Subtitle(() => target.Value));
    });

    private static GlassDemo ModalPopover() => Demo("Modal", () =>
    {
        var selected = new UiState<bool>(true);
        var trigger = Glass.Popover(GalleryText.Get("Preferences"), GalleryText.Get("Notifications"), [
            new(GalleryText.Get("Done"), GlassActionStyle.Primary)
        ], new(Modal: true, Width: 264, Placement: new(GlassSide.Top, Offset: 10, Over: GlassOver.Edge,
            From: GlassSide.Bottom), Trigger: new(Icon: GlassIcons.Adjust)),
            Glass.Switch(GalleryText.Get("Sound"), selected.Binding, new(Size: GlassSize.Small)));
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            trigger, GlassText.Body(() => selected.Value ? GalleryText.Get("Sound on") : GalleryText.Get("Sound off")));
    });

    private static GlassDemo GuardedDialog() => Demo("Confirm", () =>
    {
        var agreed = new UiState<bool>(false);
        var prompt = new UiState<string>(GalleryText.Get("Confirm your choice."));
        var controller = new GlassDialogController();
        string title = GalleryText.Get("Publish");
        controller.Changed += (opened, result) =>
        {
            if (opened)
            {
                prompt.Value = GalleryText.Get("Confirm your choice.");
                agreed.Value = false;
            }
            else if (result.ReturnValue == "publish")
                title = GalleryText.Get("Published");
        };
        var content = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            GlassText.Body(() => prompt.Value),
            Glass.Checkbox(GalleryText.Get("I agree"), agreed.Binding, new(Size: GlassSize.Small)));
        return Glass.Dialog(title, GalleryText.Get("Publish changes?"), [
            new(GalleryText.Get("Cancel"), Value: "cancel"),
            new(GalleryText.Get("Publish"), GlassActionStyle.Primary, Value: "publish", Run: () => Task.Delay(800), Submit: true)
        ], new(Dismissible: false, Shortcut: UiKey.F8, Modifiers: KeyModifiers.None,
            CanSubmit: () => agreed.Value, ReadTrigger: () => title, Description: GalleryText.Get("Open with F8."),
            OnDismissAttempt: _ => prompt.Value = GalleryText.Get("Choose Publish or Cancel.")), content, controller);
    });

    private static GlassDemo UpdateToast() => Demo("Update", () =>
    {
        var queue = new GlassToaster();
        int count = 0;
        var status = new UiState<string>("");
        void Add()
        {
            count++;
            queue.Show(new GlassToast(GalleryText.Format("Items · {0}", count), Id: "cart",
                Duration: System.Threading.Timeout.Infinite, Priority: UiAnnouncementPriority.Polite,
                Action: new(GalleryText.Get("Done")), Cancel: new(GalleryText.Get("Undo")),
                OnDismiss: close =>
                {
                    if (close.Reason == GlassToastReason.Cancel)
                        count = 0;
                    status.Value = close.Reason == GlassToastReason.Cancel ? GalleryText.Get("Undone") : GalleryText.Get("Done");
                }));
        }
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Glass.Button(GalleryText.Get("Add item"), Add), GlassText.Caption(() => status.Value),
            Glass.Toaster(queue, new(GlassSide.Bottom, GlassAlignment.Center, Gather: false, MaxVisible: 1,
                Close: GalleryText.Get("Close"), AccessibleName: GalleryText.Get("Notifications"))));
    });

    private static GlassDemo ColorBand() => Demo("Band", () =>
    {
        var sweep = new GlassSweepController();
        IDisposable? warm = null;
        int step = 1;
        void Play(UiRect button, UiRect viewport)
        {
            if (sweep.IsPlaying)
                return;
            warm?.Dispose();
            warm = null;
            var options = Glass.SweepFrom(button, viewport, GlassSide.Left) with
            {
                Tune = new(GlassSweepLook.Band, Dots: .7f, Ripple: 1.2f, Run: 1350),
                Colors = [new(41, 18, 88), new(141, 67, 231), new(255, 119, 88), new(255, 220, 130)]
            };
            void Advance() => step = step == 1 ? 2 : 1;
            if (!sweep.SweepPage(Advance, options: options))
                Advance();
        }
        return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            GlassText.Subtitle(() => step == 1 ? GalleryText.Get("Page one") : GalleryText.Get("Page two")),
            Glass.Button(() => GalleryText.Get("Play"), Play, new(GlassSize.Large)),
            Glass.Button(() => warm == null ? GalleryText.Get("Prepare effect") : GalleryText.Get("Ready"), () =>
            {
                if (!sweep.IsPlaying)
                    warm ??= sweep.WarmSweep();
            }, new(GlassSize.Small)), Glass.SweepPage(sweep));
    }, GlassBackdrop.Plain);
}
