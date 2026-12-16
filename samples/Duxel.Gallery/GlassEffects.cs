using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    internal static GlassDemo[] Toaster() =>
    [
        Demo("Notify", () =>
        {
            var queue = new GlassToaster();
            GlassToast[] messages = [
                new(GalleryText.Get("Event created"), GalleryText.Get("Friday at 10:00"), Action: new(GalleryText.Get("Undo"))),
                new(GalleryText.Get("Message sent"), GalleryText.Get("Design team"), Action: new(GalleryText.Get("Undo"))),
                new(GalleryText.Get("Nora joined the board"), GalleryText.Get("Launch plan"), Action: new(GalleryText.Get("Open"))),
                new(GalleryText.Get("Invoice sent"), "Min · $240.00", Action: new(GalleryText.Get("View")))];
            int index = 0;
            return Dux.Column(new(MainAxisSize: UiMainAxisSize.Min),
                Glass.Button(GalleryText.Get("Notify"), () => queue.Show(messages[index++ % messages.Length]),
                    new(GlassSize.Large, Icon: GlassIcons.Bell, IconPosition: GlassIconPosition.Start)),
                Glass.Toaster(queue, new(Title: GalleryText.Get("Notifications"), Less: GalleryText.Get("Show less"), Clear: GalleryText.Get("Clear"),
                    Close: GalleryText.Get("Close"), AccessibleName: GalleryText.Get("Notifications"))));
        }),
        Demo("Types", () =>
        {
            var queue = new GlassToaster();
            int uploads = 0;
            static async Task Upload(int attempt)
            {
                await Task.Delay(2000);
                if (attempt % 2 == 0) throw new InvalidOperationException("Simulated network error.");
            }
            Task Retry()
            {
                Send();
                return Task.CompletedTask;
            }
            void Send() => queue.Promise(Upload(++uploads),
                new(GalleryText.Get("Uploading photos…"), Type: GlassToastType.Loading),
                new(GalleryText.Get("Photos uploaded"), GalleryText.Get("Added 12 photos to Summer trip."), GlassToastType.Success),
                _ => new(GalleryText.Get("Upload failed"), GalleryText.Get("Check your connection and try again."),
                    GlassToastType.Error, Action: new(GalleryText.Get("Retry"), Retry)));
            return Dux.Column(new(Spacing: 18, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Dux.ConstrainedBox(Dux.Wrap(new(Spacing: 12, RunSpacing: 12, Alignment: UiMainAxisAlignment.Center),
                    Glass.Button(GalleryText.Get("Success"), () => queue.Success(GalleryText.Get("Changes saved"))),
                    Glass.Button(GalleryText.Get("Info"), () => queue.Info(GalleryText.Get("Update available"),
                        GalleryText.Get("Reload the page to use it."))),
                    Glass.Button(GalleryText.Get("Warning"), () => queue.Warning(GalleryText.Get("Low storage"))),
                    Glass.Button(GalleryText.Get("Error"), () => queue.Error(GalleryText.Get("Connection lost"),
                        GalleryText.Get("Reconnect and try again."))),
                    Glass.Button(GalleryText.Get("Promise"), Send)), new(0, 384, 0, float.PositiveInfinity)),
                Glass.Toaster(queue, new(Side: GlassSide.Bottom, Title: GalleryText.Get("Notifications"),
                    Less: GalleryText.Get("Show less"), Clear: GalleryText.Get("Clear"),
                    Close: GalleryText.Get("Close"), AccessibleName: GalleryText.Get("Notifications"))));
        }),
        Demo("Message", () =>
        {
            var queue = new GlassToaster(duration: 8000);
            var reply = new UiState<string>("");
            (string Name, string Text, string Initials, UiColor Color)[] people = [
                ("Hollis Grant", GalleryText.Get("Review the draft?"), "HG", new(37, 99, 235)),
                ("Inès Moreau", GalleryText.Get("Invoice sent"), "IM", new(219, 39, 119)),
                ("Tomás Rey", GalleryText.Get("Lunch at one?"), "TR", new(5, 150, 105))];
            int index = 0;
            void Message()
            {
                var person = people[index++ % people.Length];
                Task Reply()
                {
                    reply.Value = GalleryText.Format("Replying to {0}", person.Name);
                    return Task.CompletedTask;
                }
                queue.Show(new GlassToast(person.Name, person.Text, Action: new(GalleryText.Get("Reply"), Reply),
                    Data: (person.Initials, person.Color)));
            }
            static void Paint(UiControlContext c, UiRect r, GlassToast toast)
            {
                var (initials, color) = ((string, UiColor))toast.Data!;
                float y = r.Y + r.Height / 2;
                var size = c.MeasureText(initials);
                c.Circle(new(r.X + 18, y), 18, color);
                c.Text(initials, new(r.X + 18 - size.X / 2, y - size.Y / 2), new(255, 255, 255));
                c.Text(toast.Title, new(r.X + 46, y - 20), c.Theme.Text);
                c.Text(toast.Description!, new(r.X + 46, y + 2), c.Theme.Text);
            }
            return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Glass.Button(GalleryText.Get("New message"), Message, new(GlassSize.Large, Icon: GlassIcons.Mail, IconPosition: GlassIconPosition.Start)),
                GlassText.Body(() => reply.Value),
                Glass.Toaster(queue, new(Side: GlassSide.Bottom, Align: GlassAlignment.Center, Content: Paint, Width: 396,
                    Title: GalleryText.Get("Messages"), Less: GalleryText.Get("Show less"),
                    Clear: GalleryText.Get("Clear"), Close: GalleryText.Get("Close"), AccessibleName: GalleryText.Get("Messages"))));
        }),
        UpdateToast()
    ];

    internal static GlassDemo[] SweepPage() =>
    [
        Demo("Payment", () =>
        {
            var sweep = new GlassSweepController();
            var payment = new UiState<int>(0);
            int reset = 0;
            var confirm = Glass.ActionButton(GalleryText.Get("Pay now"), () => Task.Delay(600),
                new(PendingLabel: GalleryText.Get("Paying"), SuccessLabel: GalleryText.Get("Paid"), Size: GlassSize.Large,
                    Appearance: new(GlassMaterial.Tinted, Color: new(23, 23, 23), DarkColor: new(255, 255, 255)), Icon: GlassIcons.Up,
                    SuccessColor: new(48, 209, 88), SuccessForeground: new(10, 10, 10),
                    Sweep: new(sweep, () => { payment.Value = 1; return Task.CompletedTask; }, GlassSide.Center,
                        [new(0, 150, 70), new(53, 186, 0), new(140, 235, 90), new(196, 255, 120)])),
                resetKey: () => reset);
            return Dux.Column(new(Spacing: 24, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Dux.SizedBox(Dux.Align(GlassText.Headline(() => payment.Value == 1 ? GalleryText.Get("Paid") : "$48.00"),
                    new(0, 1), widthFactor: 1), height: 40),
                confirm,
                Dux.SizedBox(Dux.Align(Dux.PageSwitch(payment,
                    () => GlassText.Body(GalleryText.Get("Two tickets · Friday 20:00")),
                    () => GlassText.TextButton(GalleryText.Get("Back to the order"), () => { payment.Value = 0; reset++; })),
                    new(0, -1), widthFactor: 1), height: 40),
                Glass.SweepPage(sweep));
        }),
        Demo("Direction and color", () =>
        {
            var sweep = new GlassSweepController();
            string? selected = "ocean";
            bool second = false;
            static UiColor[] Preset(string? name) => name switch
            {
                "green" => [new(13, 77, 30), new(63, 174, 42), new(134, 212, 74), new(228, 245, 220)],
                "ocean" => [new(24, 200, 255), new(47, 107, 255), new(91, 61, 255), new(25, 224, 196)],
                "sunset" => [new(255, 194, 51), new(255, 122, 47), new(255, 61, 110), new(180, 92, 255)],
                "candy" => [new(255, 90, 200), new(255, 194, 51), new(48, 213, 255), new(138, 92, 255)],
                "mono" => [new(240, 240, 245), new(185, 188, 200), new(240, 240, 245), new(143, 147, 163)],
                _ => [new(53, 214, 242), new(47, 125, 255), new(90, 75, 255), new(154, 77, 255)]
            };
            var colors = Preset(selected);
            var choice = new UiBinding<string?>(() => selected, key => colors = Preset(selected = key));
            GlassSide side = GlassSide.Top;
            var direction = new UiBinding<string?>(() => side.ToString().ToLowerInvariant(),
                key => side = key switch
                {
                    "top" => GlassSide.Top, "bottom" => GlassSide.Bottom, "left" => GlassSide.Left,
                    "right" => GlassSide.Right, _ => GlassSide.Center
                });
            UiWidget Swatch(int index)
            {
                UiBinding<float> Channel(int offset) => new(() => (colors[index].Rgba >> offset) & 255, value =>
                {
                    uint mask = 255u << offset;
                    colors[index] = new((colors[index].Rgba & ~mask) | ((uint)value << offset));
                    selected = null;
                });
                var channels = Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
                    Glass.RangeSlider(GalleryText.Get("Red"), Channel(0), new(Maximum: 255, Color: new(241, 76, 72))),
                    Glass.RangeSlider(GalleryText.Get("Green"), Channel(8), new(Maximum: 255, Color: new(19, 177, 101))),
                    Glass.RangeSlider(GalleryText.Get("Blue"), Channel(16), new(Maximum: 255)));
                var dot = GlassIcons.Swatch(() => colors[index]);
                var name = GalleryText.Format("Wave color {0}", index + 1);
                return Glass.Popover(name, name, [new(GalleryText.Get("Done"), GlassActionStyle.Primary)],
                    new(Trigger: new(GlassSize.Medium, Icon: dot, IconOnly: true)), channels);
            }
            static string Code(UiColor c) => $"new(0x{c.Rgba:X8})";
            string First() => $"var settings = Glass.SweepFrom(button, viewport, GlassSide.{side})";
            string Pair(int index) => Code(colors[index]) + ", " + Code(colors[index + 1]);
            string Call() => First() + (selected == "kit" ? ";" :
                " with\n{\n    Colors = [" + Pair(0) + ",\n              " + Pair(2) + "]\n};") +
                "\nsweep.SweepPage(change, work, settings);";
            void Play(UiRect button, UiRect viewport)
            {
                if (sweep.IsPlaying) return;
                var settings = Glass.SweepFrom(button, viewport, side) with { Colors = selected == "kit" ? null : [.. colors] };
                void Change() => second = !second;
                if (!sweep.SweepPage(Change, Task.Delay(300), settings)) Change();
            }
            return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Glass.Tabs(GalleryText.Get("Direction"), direction, [
                    new("top", GalleryText.Get("Top")), new("bottom", GalleryText.Get("Bottom")), new("left", GalleryText.Get("Left")),
                    new("right", GalleryText.Get("Right")), new("center", GalleryText.Get("Button"))], new GlassTabsOptions(GlassSize.Small)),
                Glass.Tabs(GalleryText.Get("Palette"), choice, [
                    new("kit", GalleryText.Get("Kit")), new("green", GalleryText.Get("Green")), new("ocean", GalleryText.Get("Ocean")), new("sunset", GalleryText.Get("Sunset")),
                    new("candy", GalleryText.Get("Candy")), new("mono", GalleryText.Get("Mono"))], new GlassTabsOptions(GlassSize.Small)),
                Dux.Row(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min), Swatch(0), Swatch(1), Swatch(2), Swatch(3)),
                Glass.Button(() => second ? GalleryText.Get("Play it back") : GalleryText.Get("Play"), Play, new(GlassSize.Large)),
                GlassText.Subtitle(() => second ? GalleryText.Get("Page two") : GalleryText.Get("Page one")),
                Dux.Row(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    GlassText.Caption(() => "Glass.SweepFrom(…, GlassSide." + side + ")"),
                    new UiCopyButton(Call, GalleryText.Get("Copy transition code"), GalleryText.Get("Copied"))),
                Dux.Wrap(new(Spacing: 8, RunSpacing: 4, Alignment: UiMainAxisAlignment.Center),
                    GlassText.Caption(() => selected == "kit" ? "Colors = null" : Pair(0)),
                    GlassText.Caption(() => selected == "kit" ? "" : Pair(2))),
                Glass.SweepPage(sweep));
        }, height: 512),
        ColorBand()
    ];
}
