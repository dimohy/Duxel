using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    internal static GlassDemo[] RangeSlider() =>
    [
        Demo("Brightness", () =>
        {
            var brightness = new UiState<float>(40);
            return Glass.RangeSlider(GalleryText.Get("Brightness"), brightness.Binding,
                new(StartIcon: GlassIcons.Moon, EndIcon: GlassIcons.Sun));
        }, GlassBackdrop.Plain, 336),
        Demo("Colors", () =>
        {
            UiWidget RangeSlider(string label, float start, UiColor? color = null) =>
                Glass.RangeSlider(label, new UiState<float>(start).Binding, new(Color: color));
            return Dux.Column(new(Spacing: 22, MainAxisSize: UiMainAxisSize.Min),
                RangeSlider(GalleryText.Get("Blue"), 30),
                RangeSlider(GalleryText.Get("Green"), 45, new(52, 199, 89)),
                RangeSlider(GalleryText.Get("Orange"), 60, new(255, 149, 0)),
                RangeSlider(GalleryText.Get("Pink"), 75, new(255, 45, 85)));
        }, GlassBackdrop.Plain, 400),
        LensComparison()
    ];

    internal static GlassDemo[] Switch() =>
    [
        Demo("Notifications", () =>
        {
            var enabled = new UiState<bool>(true);
            var sounds = new UiState<bool>(false);
            return Glass.Group(Dux.SizedBox(Dux.Column(new(Spacing:12,MainAxisSize:UiMainAxisSize.Min,
                CrossAxisAlignment:UiCrossAxisAlignment.Stretch),
                Glass.Switch(GalleryText.Get("Notifications"),enabled.Binding,new(LabelFirst:true)),
                Glass.Switch(GalleryText.Get("Allow notifications"),sounds.Binding,
                    new(Description:GalleryText.Get("Banners and sounds"),LabelFirst:true))),width:312));
        }, GlassBackdrop.Plain, 320),
        Demo("Colors", () =>
        {
            UiWidget Switch(string label, UiColor? color = null) =>
                Glass.Switch(label, new UiState<bool>(true).Binding, new(Color: color));
            return Dux.Column(new(Spacing: 18, MainAxisSize: UiMainAxisSize.Min),
                Switch(GalleryText.Get("Blue")),
                Switch(GalleryText.Get("Green"), new(52, 199, 89)),
                Switch(GalleryText.Get("Orange"), new(255, 149, 0)),
                Switch(GalleryText.Get("Pink"), new(255, 45, 85)));
        }, GlassBackdrop.Plain, 320),
        SwitchSizes()
    ];

    internal static GlassDemo[] Checkbox() =>
    [
        Demo("Remember this device", () =>
        {
            var remember = new UiState<bool>(true);
            var circular = new UiState<bool>(false);
            var files = new UiState<bool>(true);
            return Dux.Column(new(Spacing: 18, MainAxisSize: UiMainAxisSize.Min),
                Glass.Checkbox(GalleryText.Get("Remember this device"), remember.Binding),
                Glass.Checkbox(GalleryText.Get("Show file extensions"),files.Binding),
                Glass.Checkbox(GalleryText.Get("Circle"), circular.Binding, new(Shape: GlassCheckboxShape.Circle)));
        }, GlassBackdrop.Plain, 320),
        Demo("Colors", () =>
        {
            UiWidget Checkbox(string label, UiColor? color = null) =>
                Glass.Checkbox(label, new UiState<bool>(false).Binding, new(Color: color));
            return Dux.Column(new(Spacing: 18, MainAxisSize: UiMainAxisSize.Min),
                Checkbox(GalleryText.Get("Blue")),
                Checkbox(GalleryText.Get("Green"), new(52, 199, 89)),
                Checkbox(GalleryText.Get("Orange"), new(255, 149, 0)),
                Checkbox(GalleryText.Get("Pink"), new(255, 45, 85)));
        }, GlassBackdrop.Plain, 320),
        CheckboxSizes()
    ];

    internal static GlassDemo[] Select() =>
    [
        Demo("Delivery", () =>
        {
            var speed = new UiState<string?>(null);
            var select = Glass.Select(GalleryText.Get("Delivery"), speed.Binding, [
                new("standard", GalleryText.Get("Standard")), new("express", GalleryText.Get("Express")), new("same-day", GalleryText.Get("Same day")),
                new("pickup", GalleryText.Get("Pickup (closed today)"), Disabled: true)
            ], new(Placeholder: GalleryText.Get("Choose a speed"), Name: "delivery"));
            var label = new UiLabel(GalleryText.Get("Delivery"), select, new(Semibold: true));
            return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min), Dux.Padding(label, new(16, 0)), select);
        }),
        ControlledSelect()
    ];

    internal static GlassDemo[] Input() =>
    [
        Demo("Email", () =>
        {
            var field = new GlassInputController();
            bool subscribed = false;
            var email = Glass.Input(GalleryText.Get("Email"), options: new(GlassSize.Large, Width: 448,
                StartIcon: GlassIcons.Mail, Type: GlassInputKind.Email,
                Required: true, Name: "email", AutoComplete: "email", Placeholder: "you@example.com",
                Clearable: false, MissingMessage: GalleryText.Get("Enter your email address."),
                MismatchMessage: GalleryText.Get("Enter a valid email address."), OnValueChange: _ => subscribed = false,
                OnSubmit: _ => subscribed = true), controller: field);
            var subscribe = Glass.Button(() => subscribed ? GalleryText.Get("Subscribed") : GalleryText.Get("Subscribe"),
                () => subscribed = field.Validate(), new(GlassSize.Large, new(GlassMaterial.Tinted)));
            return Glass.InputWithAction(email, subscribe);
        }),
        Demo("Clear", () => Glass.Input(GalleryText.Get("Project name"), "Duxel",
            new(Placeholder: GalleryText.Get("Project name"), StartIcon: GlassIcons.Folder, ClearLabel: GalleryText.Get("Clear"))), GlassBackdrop.Plain, 278),
        NumberInput()
    ];

    internal static GlassDemo[] Search() =>
    [
        Demo("Search", () =>
        {
            string? opened = null;
            GlassSearchItem[] files = [
                new("notes", GalleryText.Get("Meeting notes")), new("budget", GalleryText.Get("Annual budget")), new("plan", GalleryText.Get("New project plan"))];
            async Task<GlassSearchItem[]> Files(string term, CancellationToken token)
            {
                await Task.Delay(500, token);
                return Array.FindAll(files, item => item.Label.Contains(term, StringComparison.OrdinalIgnoreCase));
            }
            GlassSearchLayer[] layers = [
                new("apps", GalleryText.Get("Apps"), [
                    new("calendar", GalleryText.Get("Calendar"), Keywords: ["calendar"]), new("maps", GalleryText.Get("Maps")),
                    new("notes", GalleryText.Get("Notes"), Keywords: ["notes"]), new("clock", GalleryText.Get("Clock")), new("compass", GalleryText.Get("Compass")),
                    new("books", GalleryText.Get("Books"))], GlassIcons.Layers),
                new("files", GalleryText.Get("Files"), Icon: GlassIcons.Folder, Search: Files),
                new("people", GalleryText.Get("People"), [
                    new("nora", "Nora", GalleryText.Get("Design")), new("min", "Min", GalleryText.Get("Engineering")),
                    new("hanna", "Hanna", GalleryText.Get("Product")), new("alex", "Alex", GalleryText.Get("Support"))], GlassIcons.People),
                new("actions", GalleryText.Get("Actions"), [
                    new("new", GalleryText.Get("New note"), Keywords: ["create", "write", "new"]),
                    new("share", GalleryText.Get("Share")), new("mute", GalleryText.Get("Mute"), Keywords: ["quiet"]),
                    new("night", GalleryText.Get("Night mode"), Keywords: ["dark"])], GlassIcons.Moon)
            ];
            return Glass.Search(GalleryText.Get("Search"), layers, (item, layer) => opened = item.Label,
                new(Placeholder: GalleryText.Get("Search"), Empty: GalleryText.Get("No results"), Limit: 3, Width: 448,
                    ResultCount: count => GalleryText.Format("{0} results", count),
                    ReadPlaceholder: () => opened == null ? GalleryText.Get("Search") : GalleryText.Format("Opened {0}. Search again", opened)));
        }, height: 480),
        SearchWithSuggestions()
    ];

    internal static GlassDemo[] DateReel() =>
    [
        Demo("Send at", () =>
        {
            var send = new GlassDateReelController();
            var locale = GalleryText.RegionalCultureName;
            string result = "";
            const int step = 5;
            static DateTime Tomorrow() => UiLocalTime.Today.AddDays(1).AddHours(9);
            static DateTime NextMonday()
            {
                var today = UiLocalTime.Today;
                return today.AddDays(7 - ((int)today.DayOfWeek + 6) % 7).AddHours(9);
            }
            static DateTime InAnHour()
            {
                var next = UiLocalTime.At(DateTimeOffset.UtcNow.AddHours(1).AddMinutes(step / 2d));
                return next.Date.AddHours(next.Hour).AddMinutes(next.Minute / step * step);
            }
            var reel = Glass.DateReel(GalleryText.Get("Send at"), options: new(MinuteStep: step, Locale: locale),
                defaultValue: Tomorrow(), controller: send,
                onValueChange: date => result = date?.ToString("f", System.Globalization.CultureInfo.GetCultureInfo(locale)) ?? "");
            var shortcuts = Dux.Wrap(new(Spacing: 8, RunSpacing: 8, Alignment: UiMainAxisAlignment.Center),
                Glass.Button(GalleryText.Get("In an hour"), () => send.Value = InAnHour(),
                    new(GlassSize.Small, new(GlassMaterial.Tinted, Color: new(248, 111, 22), Foreground: new(255, 255, 255)))),
                Glass.Button(GalleryText.Get("Tomorrow, 9:00"), () => send.Value = Tomorrow(), new(GlassSize.Small)),
                Glass.Button(GalleryText.Get("Monday, 9:00"), () => send.Value = NextMonday(),
                    new(GlassSize.Small, new(GlassMaterial.Tinted, Color: new(142, 55, 226)))));
            return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                reel, shortcuts, GlassText.Caption(() => result));
        }, GlassBackdrop.Plain, 440),
        WeekdayReel(), ClockReel()
    ];
}
