using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    internal static GlassDemo[] Badge() =>
    [
        Demo("New", () =>
        {
            bool over = false;
            var label = Glass.Badge(GalleryText.Get("New"), new(Appearance: new(GlassMaterial.Tinted, Tint: .82f,
                Color: new(245, 73, 0), Foreground: new(255, 255, 255))), () => over);
            string month = UiLocalTime.Today.ToString("MMMM", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
            var copy = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min), GlassText.Title(month),
                new UiInlineText([new(GalleryText.Get("Try sliders, switches and checkboxes in Liquid Glass."))]));
            var tile = Dux.PaintBehind(Dux.Container(copy, new(Padding: new(24), Width: 320)), (c, r) =>
            {
                over = c.IsHovered(r);
                var border = new UiColor(c.Theme.Text.Rgba & 0x00ffffff | 0x30000000);
                c.Frame(r, default, border, 28, 1);
            });
            return Dux.Stack(new(), Dux.Padding(tile, new(0, 11, 11, 0)), Dux.Positioned(label, new(Top: 0, Right: 0)));
        }, GlassBackdrop.Plain),
        BadgeColors(), BadgePalette(), BadgeProduct(), BadgeDock(), BadgeTint(), BadgeInline()
    ];

    internal static GlassDemo[] Card() =>
    [
        Demo("Weather and calendar", () =>
        {
            var weather = Glass.Card(Dux.Column(new(Spacing: 3, MainAxisSize: UiMainAxisSize.Min),
                GlassText.Strong(GalleryText.Get("Istanbul")), GlassText.Headline("16°"),
                Dux.SizedBox(height: 8), GlassText.Strong(GalleryText.Get("Cloudy")), GlassText.Caption(GalleryText.Get("High 19°  Low 15°"))),
                new(Padding: 16, Width: 176));
            UiWidget Event(string name, string time) => Dux.Column(new(Spacing: 1, MainAxisSize: UiMainAxisSize.Min),
                GlassText.Strong(name), GlassText.Caption(time));
            var culture = System.Globalization.CultureInfo.GetCultureInfo(GalleryText.RegionalCultureName);
            var today = UiLocalTime.Today;
            var calendar = Glass.Card(Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Dux.Row(new(MainAxisAlignment: UiMainAxisAlignment.SpaceBetween, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    GlassText.Strong(today.ToString("dddd", culture)),
                    GlassText.Headline(today.ToString("dd", culture))),
                Event(GalleryText.Get("Design review"), GalleryText.Get("10:00 · Studio")), Event(GalleryText.Get("Team standup"), GalleryText.Get("14:30 · Room 4"))),
                new(Padding: 16, Width: 256));
            var cardSize = new UiBoxConstraints(0, float.PositiveInfinity, 176, float.PositiveInfinity);
            return Dux.Wrap(new(Spacing: 20, RunSpacing: 16, Alignment: UiMainAxisAlignment.Center),
                Dux.ConstrainedBox(weather, cardSize), Dux.ConstrainedBox(calendar, cardSize));
        }, GlassBackdrop.Wallpaper),
        StaticCards(),
        FrostedCards()
    ];

    internal static GlassDemo[] Accordion() =>
    [
        Demo("Pills", () => Glass.Accordion(GalleryText.Get("Glass properties"), [
            new("light", GalleryText.Get("Light"), GalleryText.Get("Move the pointer across a button and watch the rim catch the light.")),
            new("bend", GalleryText.Get("Refraction"), GalleryText.Get("Look at the grid through the rim. Increasing refraction bends the lines further.")),
            new("blur", GalleryText.Get("Blur"), GalleryText.Get("A frosted card blends nearby colors while text on its surface stays sharp.")),
            new("tint", GalleryText.Get("Tint"), GalleryText.Get("A tint of zero lets the background show through. A tint of one fully covers it.")),
            new("motion", GalleryText.Get("Motion"), GalleryText.Get("A spring carries its velocity into the next movement when you change direction."))
        ], new GlassAccordionOptions(Width: 496, PreviousLabel: GalleryText.Get("Previous"), NextLabel: GalleryText.Get("Next"), CloseLabel: GalleryText.Get("Close"))), height: 464),
        Demo("Tiles", () =>
        {
            var index = new GlassAccordionController();
            var sections = Glass.Accordion(GalleryText.Get("Common questions"), [
                new("touch", GalleryText.Get("How do I move the lens?"), GalleryText.Get("Press and drag the handle. Tap a different point on the track to jump there.")),
                new("keyboard", GalleryText.Get("Can I use a keyboard?"), GalleryText.Get("Press Tab to move focus, then use the arrow keys to change the value.")),
                new("motion", GalleryText.Get("How do I reduce motion?"), GalleryText.Get("Turn on reduced motion in your device settings.")),
                new("labels", GalleryText.Get("How do I read hidden labels?"), GalleryText.Get("Focus a toolbar icon or hold your finger on it to reveal its name."))
            ], new GlassAccordionOptions(GlassAccordionVariant.Tiles, HiddenUntilFound: true),
                defaultValue: ["touch"], controller: index);
            return Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
                sections, Dux.Wrap(new(Spacing: 8, RunSpacing: 8),
                    Glass.Button(GalleryText.Get("Find keyboard"), () => index.Find(GalleryText.Get("keyboard")), new(GlassSize.Small)),
                    Glass.Button(GalleryText.Get("Collapse all"), index.CloseAll, new(GlassSize.Small))));
        }, GlassBackdrop.Plain),
        OpenSections()
    ];
}
