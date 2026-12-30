using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    internal static GlassDemo[] Button() =>
    [
        Demo("Play", () =>
        {
            var total = new UiState<int>(0);
            return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                Glass.Text(GalleryText.Get("Preview"),emphasized: true),
                Dux.Wrap(new(Spacing: 9, RunSpacing: 10, CrossAlignment: UiWrapCrossAlignment.Center),
                    Glass.Button(GalleryText.Get("Play"), () => total.Value++,
                        new(Icon: GlassIcons.Play, IconPosition: GlassIconPosition.Start)),
                    Glass.Button(GalleryText.Get("Increment"), () => total.Value++,
                        new GlassButtonOptions { Style = GlassButtonStyle.Primary }),
                    Glass.Button(GalleryText.Get("Reset"), () => total.Value = 0),
                    Glass.Button(GalleryText.Get("Subtract"), () => total.Value--,
                        new GlassButtonOptions { Style = GlassButtonStyle.Destructive }),
                    Glass.Text(() => total.Value.ToString())));
        }, GlassBackdrop.Plain),
        Demo("Size and tint", () =>
        {
            var blue = new GlassAppearance(GlassMaterial.Tinted);
            var accent = blue with { Color = new(0, 147, 103) };
            var wrap = new UiWrapOptions(Spacing: 10, RunSpacing: 10, CrossAlignment: UiWrapCrossAlignment.Center);
            UiWidget Row(string label, params UiWidget[] items) => Dux.Wrap(
                new(Spacing: 24, RunSpacing: 12, CrossAlignment: UiWrapCrossAlignment.Center),
                Dux.SizedBox(GlassText.Caption(label), width: 80),
                Dux.SizedBox(Dux.Wrap(wrap, items), width: 472));
            UiWidget Tint(float tint) => Dux.PaintBehind(Dux.Padding(
                Glass.Button(tint.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                    () => { }, new(GlassSize.Large, new(Tint: tint), Width: 80)), new(0, 8)),
                (c, r) => c.Circle(new(r.X + r.Width / 2, r.Y + r.Height / 2), 32, new(255, 107, 53)));
            return Dux.Column(new(Spacing: 40, MainAxisSize: UiMainAxisSize.Min),
                Row("material",
                    Glass.Button(GalleryText.Get("Clear glass"), () => { }, new(GlassSize.Large)),
                    Glass.Button(GalleryText.Get("Save"), () => { }, new(GlassSize.Large, blue)),
                    Glass.Button(GalleryText.Get("Delete"), () => { }, new(GlassSize.Large, blue with { Color = new(222, 24, 68) })),
                    Glass.Button(GalleryText.Get("Share"), () => { }, new(GlassSize.Large, blue with
                        { Color = new(255, 255, 255), Border = new(0, 0, 0, 38) }))),
                Row("tint", Tint(0), Tint(.25f), Tint(.5f), Tint(.75f), Tint(1)),
                Row("size",
                    Glass.Button("sm", () => { }, new(GlassSize.Small, accent)),
                    Glass.Button("md", () => { }, new(GlassSize.Medium, accent)),
                    Glass.Button("lg", () => { }, new(GlassSize.Large, accent)),
                    Glass.Button("xl", () => { }, new(GlassSize.ExtraLarge, accent))),
                Row("icon",
                    Glass.Button(GalleryText.Get("Back"), () => { }, new(GlassSize.Large, Icon: GlassIcons.Left, IconPosition: GlassIconPosition.Start)),
                    Glass.Button(GalleryText.Get("Next"), () => { }, new(GlassSize.Large, blue with { Color = new(126, 52, 227) }, GlassIcons.Right)),
                    Glass.Button(GalleryText.Get("Add"), () => { }, new(GlassSize.Large, blue with { Color = new(255, 148, 0) }, GlassIcons.Add, IconOnly: true))),
                Row("pull",
                    Glass.Button(GalleryText.Get("Hold and drag"), () => { }, new(GlassSize.Large, blue with { Color = new(25, 25, 25) })),
                    Glass.Button(GalleryText.Get("Stays put"), () => { }, new(GlassSize.Large, Pull: false))));
        }, GlassBackdrop.Plain),
        TintedButtons(), LinkButton(), ScrimButtons(), CornerButtons(), PullButtons(),
        ContentButton()
    ];

    internal static GlassDemo[] ActionButton() =>
    [
        Demo("Deploy", () =>
        {
            var sweep = new GlassSweepController();
            int run = 0;
            var deploy = Glass.ActionButton(GalleryText.Get("Deploy to production"), () => Task.Delay(1400),
                new(PendingLabel: GalleryText.Get("Deploying"), SuccessLabel: GalleryText.Get("Deployed"),
                    Size: GlassSize.Large, Appearance: new(GlassMaterial.Tinted, Color: new(10, 108, 255)),
                    Sweep: new(sweep, () => Task.CompletedTask, GlassSide.Center,
                        [new(11, 63, 184), new(10, 108, 255), new(90, 169, 255), new(214, 233, 255)])),
                resetKey: () => run);
            return Dux.Column(new(Spacing: 24, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                deploy, GlassText.TextButton(GalleryText.Get("Start over"), () => run++, GlassIcons.Refresh, underline: false),
                Glass.SweepPage(sweep));
        }, GlassBackdrop.Plain),
        ResetButtons()
    ];

    internal static GlassDemo[] SlideToConfirm() =>
    [
        Demo("Alarm", () =>
        {
            var icon = Dux.PaintBehind(Dux.SizedBox(width: 20, height: 20), (c, bounds) =>
                GlassIcons.Clock.Paint(c, bounds, c.Theme.Text, default));
            var heading = Dux.Row(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                icon, GlassText.Subtitle(GalleryText.Get("Time to wake up")));
            var time = Dux.PaintBehind(GlassText.Display(() => UiLocalTime.Now.ToString("HH:mm")), (c, bounds) =>
            {
                var now = UiLocalTime.Now;
                c.RequestFrameAt(c.TimeSeconds + 60 - now.Second - now.Millisecond / 1000d);
            });
            // Keep the controls in place as the clock digits change.
            const float columnWidth = 288;
            var clock = Dux.Column(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min,
                CrossAxisAlignment: UiCrossAxisAlignment.Center), heading, time);
            var clockColumn = Dux.ConstrainedBox(clock, new() { MinWidth = columnWidth });
            var controls = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                GlassText.SolidButton(GalleryText.Get("Snooze"), () => { }, new(columnWidth, 96),
                    new(255, 105, 0), new(255, 255, 255)),
                Glass.SlideToConfirm(GalleryText.Get("Slide to stop"), () => Task.CompletedTask,
                    new(SuccessLabel: GalleryText.Get("Stopped"), ResetAfter: 2600, Fill: false, Mirror: true,
                        Icon: GlassIcons.Stop, Size: GlassSize.ExtraLarge, Width: columnWidth, Color: new(23, 23, 23),
                        DarkColor: new(255, 255, 255), DarkForeground: new(23, 23, 23))));
            return Dux.SizedBox(Dux.Wrap(new(Spacing: 32, RunSpacing: 32, Alignment: UiMainAxisAlignment.SpaceAround,
                CrossAlignment: UiWrapCrossAlignment.Center), clockColumn, controls), width: 672);
        }, GlassBackdrop.Plain, 260),
        Demo("Compact", () => Glass.SlideToConfirm(GalleryText.Get("Send"), () => Task.Delay(1400),
            new(PendingLabel: GalleryText.Get("Sending"), SuccessLabel: GalleryText.Get("Sent"), ResetAfter: 2600,
                Width: 256, Size: GlassSize.ExtraLarge)), GlassBackdrop.Plain, 256),
        PullToSend()
    ];

    internal static GlassDemo[] ButtonGroup() => [MessageTools(), SplitButtons(), VerticalButtons(), KeyToolbar()];

    private static GlassDemo MessageTools() => Demo("Toolbar", () =>
    {
        var status = new UiState<string>("");
        void Choose(string command) => status.Value = command;
        var back = Glass.ButtonGroup(GalleryText.Get("Back"), [new(GalleryText.Get("Back"), GalleryText.Get("Back"), GlassIcons.Left, Reveal: true)], Choose,
            new(Appearance: new(GlassMaterial.Tinted, Color: new(24, 24, 27))));
        var archive = Glass.ButtonGroup(GalleryText.Get("Message actions"), [
            new(GalleryText.Get("Archive"), GalleryText.Get("Archive"), GlassIcons.Archive, Reveal: true, ShowFromWidth: 440),
            new(GalleryText.Get("Report"), GalleryText.Get("Report"), GlassIcons.Flag, Reveal: true, ShowFromWidth: 440)], Choose);
        var snooze = Glass.ButtonGroup(GalleryText.Get("Snooze"), [new(GalleryText.Get("Snooze"), GalleryText.Get("Snooze"), GlassIcons.Clock, Reveal: true)], Choose,
            new(Appearance: new(Tint: 0)));
        var more = Glass.Menu(GalleryText.Get("More"), [
            new(GalleryText.Get("Mark as read"), GalleryText.Get("Mark as read"), Icon: GlassIcons.Mail), new(GalleryText.Get("Add label"), GalleryText.Get("Add label"), Icon: GlassIcons.Folder), new(GalleryText.Get("Mute thread"), GalleryText.Get("Mute thread"), Icon: GlassIcons.Bell),
            GlassMenuItem.Separator("divider"), new(GalleryText.Get("Delete"), GalleryText.Get("Delete"), Destructive: true, Icon: GlassIcons.Trash)], Choose,
            new(Placement: new(Align: GlassAlignment.End), Trigger: new(Icon: GlassIcons.More, IconOnly: true)));
        var group = Glass.ButtonGroup(GalleryText.Get("Message"), [
            GlassGroupItem.Content("back", back), GlassGroupItem.Content("actions", archive),
            GlassGroupItem.Content("snooze", snooze), GlassGroupItem.Content("menu", more)], options: new(Separate: true));
        return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            group, GlassText.Caption(() => status.Value));
    });

    internal static GlassDemo[] Tabs() =>
    [
        Demo("Distance", () =>
        {
            var range = new UiState<string?>("week");
            double Km() => range.Value switch { "day" => 8.4, "week" => 52.1, "month" => 214, _ => 2480 };
            string Period() => range.Value switch
            {
                "day" => GalleryText.Get("Distance today"), "week" => GalleryText.Get("Distance this week"),
                "month" => GalleryText.Get("Distance this month"), _ => GalleryText.Get("Distance this year")
            };
            var distance = Dux.Row(new(Spacing: 6, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                new GlassCounter(Km, "#,##0.#", 60), GlassText.Title("km"));
            return Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                distance, Dux.Padding(GlassText.Body(Period), new(0, 0, 0, 22)),
                Glass.Tabs(GalleryText.Get("Range"), range.Binding, [
                    new("day", GalleryText.Get("Day")), new("week", GalleryText.Get("Week")), new("month", GalleryText.Get("Month")), new("year", GalleryText.Get("Year"))],
                    new GlassTabsOptions(GlassSize.Large, CompactBelow: 360)));
        }, GlassBackdrop.Plain),
        Demo("Tools", () =>
        {
            var selection = new UiState<string?>("select");
            GlassOption[] tools = [
                new("select", GalleryText.Get("Select"), Icon: GlassIcons.Pointer), new("crop", GalleryText.Get("Crop"), Icon: GlassIcons.Crop),
                new("type", GalleryText.Get("Type"), Icon: GlassIcons.Type), new("layers", GalleryText.Get("Layers"), Icon: GlassIcons.Layers)];
            var tabs = Glass.Tabs(GalleryText.Get("Tools"), selection.Binding, tools, new GlassTabsOptions(GlassSize.Large, Vertical: true));
            var info = Dux.Column(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min),
                GlassText.Strong(() => Array.Find(tools, item => item.Value == selection.Value)!.Label),
                Glass.Text(() => selection.Value switch
                {
                    "select" => GalleryText.Get("Move, align and resize layers"), "crop" => GalleryText.Get("Trim frame to 16:9 or 4:5"),
                    "type" => GalleryText.Get("Add heading or caption text"), _ => GalleryText.Get("Group, mask and reorder")
                }));
            var detail = Dux.PaintBehind(Dux.Container(info, new(Padding: new(16), Width: 176)), (c, r) =>
            {
                bool dark = (c.Theme.WindowBg.Rgba & 255) < 128;
                c.Frame(r, dark ? new(255, 255, 255, 15) : new(0, 0, 0, 10), default, 16, 0);
            });
            return Dux.Wrap(new(Spacing: 32, RunSpacing: 16, CrossAlignment: UiWrapCrossAlignment.Center,
                Alignment: UiMainAxisAlignment.Center), tabs, detail);
        }, GlassBackdrop.Plain),
        IconTabs(),
        FixedTabs()
    ];
}
