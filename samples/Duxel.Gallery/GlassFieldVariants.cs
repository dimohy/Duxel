using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    private static GlassDemo LensComparison() => Demo("Lens comparison", () =>
    {
        var exposure = new UiState<float>(0);
        var baseStyle = new GlassRangeOptions(-10, 10, 2, Width: 320, Size: GlassSize.Small);
        return Dux.Column(new(Spacing: 22, MainAxisSize: UiMainAxisSize.Min),
            Glass.RangeSlider(GalleryText.Get("Exposure"), exposure.Binding, baseStyle),
            Glass.RangeSlider(GalleryText.Get("Magnified"), exposure.Binding, baseStyle with
            {
                Size = GlassSize.Large,
                StartIcon = GlassIcons.Moon,
                EndIcon = GlassIcons.Sun,
                RestFrost = .3f,
                Magnification = .35f,
                Dispersion = .26f,
                LensScale = .92f,
                MotionStretch = 4,
                MotionSmoothing = 22,
                PressSpeed = 18,
                PressBounce = .55f
            }),
            Glass.RangeSlider(GalleryText.Get("Locked"), exposure.Binding, baseStyle with
            {
                Disabled = true
            }));
    });

    private static GlassDemo SwitchSizes() => Demo("Sizes", () =>
    {
        var sync = new UiState<bool>(true);
        return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
            Glass.Switch(GalleryText.Get("Sync"), sync.Binding,
                new(Size: GlassSize.Small, LabelFirst: true, KnobBounce: .1f)),
            Glass.Switch(GalleryText.Get("Sync on this device"), sync.Binding,
                new(Size: GlassSize.Large, LensScale: 1.3f, Refraction: 36, KnobBounce: .5f)),
            Glass.Switch(GalleryText.Get("Shared setting"), sync.Binding,
                new(Description: GalleryText.Get("Read only"), Disabled: true)));
    });

    private static GlassDemo CheckboxSizes() => Demo("Sizes", () =>
    {
        var selected = new UiState<bool>(false);
        return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
            Glass.Checkbox(GalleryText.Get("Select"), selected.Binding,
                new(Size: GlassSize.Small, LabelFirst: true, Swell: 1)),
            Glass.Checkbox(GalleryText.Get("Selected items"), selected.Binding,
                new(Size: GlassSize.Large, Shape: GlassCheckboxShape.Circle, Swell: 1.3f)),
            Glass.Checkbox(GalleryText.Get("Shared setting"), selected.Binding,
                new(Description: GalleryText.Get("Read only"), Disabled: true)));
    });

    private static GlassDemo ControlledSelect() => Demo("Controlled", () =>
    {
        var open = new UiState<bool>(false);
        var city = new UiState<string?>("seoul");
        var cities = new GlassOption[]
        {
            new("seoul", GalleryText.Get("Seoul")), new("busan", GalleryText.Get("Busan")),
            new("jeju", GalleryText.Get("Jeju")), new("daegu", GalleryText.Get("Daegu"), Disabled: true)
        };
        return Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min),
            Glass.Select(GalleryText.Get("Destination"), city.Binding, cities,
                new(Width: 232, Open: open.Binding, MatchWidth: false, MaximumHeight: 140,
                    Appearance: new(Tempo: GlassTempo.Quick))),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                Glass.Button(GalleryText.Get("Choose a city"), () => open.Value = true, new(GlassSize.Small)),
                Glass.Button(GalleryText.Get("Reset"), () => city.Value = "seoul", new(GlassSize.Small))),
            Glass.Select(GalleryText.Get("Read only"), city.Binding, cities, new(Width: 232, Disabled: true)));
    });

    private static GlassDemo NumberInput() => Demo("Number", () =>
    {
        var amount = new GlassInputController();
        string receipt = "";
        void Save()
        {
            if (amount.Validate())
                receipt = "$ " + amount.Value;
        }
        var field = Glass.Input(GalleryText.Get("Amount"), "25", new(Width: 240, Start: "$", End: "USD",
            Type: GlassInputKind.Number, Required: true, MaxLength: 4, ClearLabel: GalleryText.Get("Clear"),
            MissingMessage: GalleryText.Get("Enter an amount."),
            Validator: text => text.Length > 0 && text.All(c => c == '0') ? GalleryText.Get("Enter a positive amount.") : null,
            OnValueChange: change =>
            {
                if (change.Value.Any(c => !char.IsAsciiDigit(c)))
                    change.Cancel();
                else
                    receipt = "";
            }, OnSubmit: _ => Save()), amount);
        return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
            field, Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                Glass.Button(GalleryText.Get("Save"), Save, new(GlassSize.Small)),
                Glass.Button(GalleryText.Get("Reset"), amount.Reset, new(GlassSize.Small))),
            GlassText.Subtitle(() => receipt));
    });

    private static GlassDemo SearchWithSuggestions() => Demo("Suggestions", () =>
    {
        string chosen = "";
        var places = new GlassSearchItem[] {
            new("seoul", GalleryText.Get("Seoul")), new("busan", GalleryText.Get("Busan")),
            new("jeju", GalleryText.Get("Jeju")), new("daegu", GalleryText.Get("Daegu"), Disabled: true)
        };
        var cities = new GlassSearchLayer("cities", GalleryText.Get("Cities"), Icon: GlassIcons.Locate,
            Search: async (query, token) =>
            {
                await Task.Delay(250, token);
                return places.Where(place => place.Label.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            });
        var search = Glass.Search(GalleryText.Get("Find a city"), [cities], (place, _) => chosen = place.Label,
            new(Placeholder: GalleryText.Get("Find a city"), DefaultLayer: "cities", LayersAfter: 0, Arrive: true,
                Empty: GalleryText.Get("No results"), ResultCount: count => GalleryText.Format("{0} results", count)));
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            GlassText.Subtitle(() => chosen), search);
    }, height: 436);

    private static GlassDemo WeekdayReel() => Demo("Weekdays", () =>
    {
        var day = new GlassDateReelController();
        var today = UiLocalTime.Today;
        DateTime monday = today.AddDays((8 - (int)today.DayOfWeek) % 7);
        var date = Glass.DateReel(GalleryText.Get("Weekdays"), options: new(Mode: GlassDateMode.Date,
            Min: monday, Max: monday.AddDays(11), Locale: GalleryText.RegionalCultureName,
            Unavailable: value => value.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
            Intro: false, Name: "visit", Required: true, Form: "booking"),
            defaultValue: monday.AddDays(4), controller: day);
        return Dux.Column(new(Spacing: 9, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            date, GlassText.Caption(() => day.FormValue ?? GalleryText.Get("Choose a weekday")),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                Glass.Button(GalleryText.Get("Clear"), day.Clear, new(GlassSize.Small)),
                Glass.Button(GalleryText.Get("Reset"), () => day.Value = monday.AddDays(4), new(GlassSize.Small))));
    });

    private static GlassDemo ClockReel() => Demo("24-hour clock", () =>
    {
        var time = new UiState<DateTime?>(UiLocalTime.Today.AddHours(16).AddMinutes(45));
        var hours = new GlassDateReelOptions(Mode: GlassDateMode.Time,
            MinuteStep: 15, HourCycle: GlassHourCycle.TwentyFour, Locale: GalleryText.RegionalCultureName);
        return Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Glass.DateReel(GalleryText.Get("Departure"), time.Binding, hours),
            GlassText.Subtitle(() => time.Value?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? ""));
    });
}
