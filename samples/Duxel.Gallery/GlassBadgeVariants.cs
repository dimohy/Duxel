using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    private static GlassDemo BadgeColors() => Demo("App tiles", () =>
    {
        UiWidget Tile(string title, string label, UiColor fill, UiColor badge, UiColor ink, UiColor dot)
        {
            bool over = false;
            var surface = Dux.PaintBehind(
                Dux.Container(GlassText.Strong(title, new(22, 26, 35)), new(Alignment: UiAlignment.Center, Width: 126, Height: 112)),
                (c, r) => { over = c.IsHovered(r); c.Frame(r, fill, default, 28, 0); });
            var tag = Glass.Badge(label, new(DotColor: dot, Appearance: new(Tint: .82f, Color: badge, Foreground: ink)), () => over);
            return Dux.Stack(new(), Dux.Padding(surface, new(0, 10, 12, 0)), Dux.Positioned(tag, new(Top: 0, Right: 0)));
        }
        var white = new UiColor(255, 255, 255);
        var black = new UiColor(24, 24, 26);
        var yellow = new UiColor(255, 214, 10);
        var red = new UiColor(255, 55, 95);
        return Dux.Wrap(new(Spacing: 24, RunSpacing: 24, Alignment: UiMainAxisAlignment.Center),
            Tile(GalleryText.Get("Notes"), GalleryText.Get("Beta"), yellow, black, white, yellow),
            Tile(GalleryText.Get("Radio"), GalleryText.Get("Live"), red, white, black, red),
            Tile(GalleryText.Get("Studio"), GalleryText.Get("Pro"), new(10, 132, 255), new(254, 193, 9), black, white));
    }, GlassBackdrop.Plain);

    private static GlassDemo BadgePalette() => Demo("Palette", () =>
    {
        UiWidget Sample(string label, UiColor color, UiColor dot, bool darkInk = false)
        {
            bool over = false;
            var foreground = darkInk ? new UiColor(23, 23, 23) : new UiColor(255, 255, 255);
            var badge = Glass.Badge(label, new(DotColor: dot, Appearance: new(Tint: .82f, Color: color, Foreground: foreground)), () => over);
            return Dux.PaintBehind(Dux.Padding(badge, new(20, 22)), (c, r) => over = c.IsHovered(r));
        }
        return Dux.SizedBox(Dux.Wrap(new(Spacing: 4, RunSpacing: 4, Alignment: UiMainAxisAlignment.Center),
            Sample(GalleryText.Get("Open"), new(0, 144, 106), new(167, 243, 208)),
            Sample(GalleryText.Get("Sale"), new(224, 22, 69), new(254, 205, 211)),
            Sample(GalleryText.Get("Soon"), new(254, 193, 9), new(120, 53, 15), true),
            Sample(GalleryText.Get("Beta"), new(6, 152, 219), new(224, 242, 254)),
            Sample(GalleryText.Get("Pro"), new(126, 50, 229), new(221, 214, 254)),
            Sample(GalleryText.Get("New"), new(22, 22, 22), new(249, 115, 22))), width: 324);
    }, GlassBackdrop.Plain);

    private static GlassDemo BadgeProduct() => Demo("Product", () =>
    {
        bool over = false;
        var cover = Dux.PaintBehind(Dux.SizedBox(width: 254, height: 236), (c, r) =>
        {
            over = c.IsHovered(r);
            float x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
            float radius = Math.Min(r.Width, r.Height) * .38f;
            c.Frame(r, new(255, 214, 10), default, 24, 0);
            c.Circle(new(x, y), radius, new(24, 24, 29));
            for (int i = 4; i < 15; i++)
            {
                float d = radius * (1 - i * .038f);
                c.Frame(new(x - d, y - d, d * 2, d * 2), default, new(60, 60, 65), d, 1);
            }
            c.Circle(new(x, y), radius * .34f, new(245, 49, 93));
            c.Circle(new(x, y), 4, new(255, 214, 10));
        });
        var badge = Glass.Badge(GalleryText.Get("Sale"), new(DotColor: new(255, 214, 10),
            Appearance: new(Tint: .82f, Color: new(224, 22, 69), Foreground: new(255, 255, 255))), () => over);
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            Dux.Stack(new(), Dux.Padding(cover, new(0, 11, 11, 0)), Dux.Positioned(badge, new(Top: 0, Right: 0))),
            Dux.Row(new(Spacing: 24, MainAxisSize: UiMainAxisSize.Min), GlassText.Strong("Night Drive LP"), GlassText.Body("$18")));
    }, GlassBackdrop.Plain);

    private static GlassDemo BadgeDock() => Demo("Dock", () =>
    {
        bool over = false;
        string place = GalleryText.Get("Home");
        UiWidget Item(string label, UiMenuIcon icon) => Glass.Button(label, () => place = label,
            new(GlassSize.Large, new(Tint: .24f), Icon: icon, IconOnly: true));
        var store = Dux.PaintBehind(Item(GalleryText.Get("Store"), GlassIcons.Add), (c, r) => over = c.IsHovered(r));
        var badge = Glass.Badge(GalleryText.Get("New"), new(DotColor: new(255, 247, 237),
            Appearance: new(Tint: .82f, Color: new(255, 111, 23), Foreground: new(255, 255, 255))), () => over);
        var dock = Dux.Row(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Item(GalleryText.Get("Home"), GlassIcons.Grid), Item(GalleryText.Get("Search"), GlassIcons.List),
            Item(GalleryText.Get("Library"), GlassIcons.Folder), store);
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Dux.Stack(new(), Dux.Padding(dock, new(0, 16, 28, 0)), Dux.Positioned(badge, new(Right: 0, Top: 0))),
            GlassText.Caption(() => place));
    }, GlassBackdrop.Plain);

    private static GlassDemo BadgeTint() => Demo("Tint and speed", () =>
    {
        bool over = false;
        UiColor[] bands = [new(10, 132, 255), new(255, 55, 95), new(255, 214, 10), new(48, 209, 88)];
        var badge = Glass.Badge(GalleryText.Get("Sold out"), new(Speed: .25f, DotColor: bands[2], Width: 96,
            Appearance: new(Tint: .35f, Color: new(0, 0, 0), Foreground: new(255, 255, 255))), () => over);
        var show = Dux.Column(new(Spacing: 6, MainAxisSize: UiMainAxisSize.Min), badge, Dux.SizedBox(height: 94),
            GlassText.Title("Colour Fields", new(255, 255, 255)), GlassText.Body(GalleryText.Get("Tonight, 21:00 · Hall B"), new(255, 255, 255)));
        return Dux.PaintBehind(Dux.Container(show, new(Padding: new(20), Width: 384)), (c, r) =>
        {
            over = c.IsHovered(r);
            using var clip = c.RoundedClip(r, 32);
            float part = r.Width / bands.Length;
            for (int i = 0; i < bands.Length; i++)
                c.Frame(new(r.X + i * part, r.Y, part + 1, r.Height), bands[i], default, 0, 0);
            c.LinearGradient(r, new(new(r.X, r.Y), new(r.X, r.Y + r.Height), default, default, new(0, 0, 0, 120)));
        });
    }, GlassBackdrop.Plain);

    private static GlassDemo BadgeInline() => Demo("Inline badge", () =>
    {
        bool over = false;
        var badge = Glass.Badge(GalleryText.Get("Popular"), new(Width: 72, DotColor: new(196, 181, 253),
            Appearance: new(Tint: .82f, Color: new(126, 50, 229), Foreground: new(255, 255, 255))), () => over);
        UiWidget Plan(string name, string note, string price, bool popular)
        {
            var title = popular ? Dux.Row(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min,
                CrossAxisAlignment: UiCrossAxisAlignment.Center), GlassText.Strong(name), badge) : GlassText.Strong(name);
            var text = Dux.Column(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min), title, new UiInlineText([new(note)]));
            return Dux.PaintBehind(Dux.Container(Dux.Row(new(Spacing: 6, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Dux.Expanded(text), GlassText.Strong(price)), new(Padding: new(18, 14), Width: 392)), (c, r) =>
            {
                if (popular)
                    over = c.IsHovered(r);
                c.Frame(r, new UiColor(c.Theme.Text.Rgba & 0x00ffffff | 0x0c000000), default, 16, 0);
            });
        }
        return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Plan(GalleryText.Get("Starter"), GalleryText.Get("One project, community support"), "$0", false),
            Plan(GalleryText.Get("Team"), GalleryText.Get("Unlimited projects, shared library"), "$24", true),
            Plan(GalleryText.Get("Scale"), GalleryText.Get("Audit log, SSO and priority support"), "$96", false));
    }, GlassBackdrop.Plain);
}
