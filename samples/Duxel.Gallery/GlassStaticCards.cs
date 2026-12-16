using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    private static GlassDemo StaticCards() => Demo("Home screen", () =>
    {
        var ring = Dux.PaintBehind(Dux.SizedBox(width: 82, height: 82), (c, r) =>
        {
            float radius = Math.Min(r.Width, r.Height) / 2 - 6;
            if (radius <= 0)
                return;
            float x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
            var color = new UiColor(245, 42, 91);
            c.Frame(new(x - radius, y - radius, radius * 2, radius * 2), default, new(245, 42, 91, 55), radius, 10);
            Span<UiVector2> points = stackalloc UiVector2[45];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = MathF.Tau * (420f / 600) * i / (points.Length - 1);
                points[i] = new(x + (radius - 5) * MathF.Sin(angle), y - (radius - 5) * MathF.Cos(angle));
            }
            c.Polyline(points, color, 10);
            c.Circle(points[0], 5, color);
            c.Circle(points[^1], 5, color);
        });
        var activity = Glass.Card(Dux.Column(new(Spacing: 5, MainAxisSize: UiMainAxisSize.Min),
            ring, GlassText.Strong("420 / 600"), GlassText.Caption(GalleryText.Get("Move · kcal"))),
            new(Padding: 16, Width: 178));
        UiWidget Bar(float value, UiColor color) => Dux.PaintBehind(Dux.SizedBox(width: 160, height: 6), (c, r) =>
        {
            c.Frame(r, new(30, 30, 30, 28), default, 3, 0);
            c.Frame(r with
            {
                Width = r.Width * value
            }, color, default, 3, 0);
        });
        UiWidget Battery(string name, int level) => Dux.Column(new(Spacing: 5, MainAxisSize: UiMainAxisSize.Min),
            Dux.Row(new(MainAxisAlignment: UiMainAxisAlignment.SpaceBetween),
                GlassText.Body(name), GlassText.Caption(level + "%")),
            Bar(level / 100f, level > 20 ? new(48, 209, 88) : new(255, 55, 95)));
        var battery = Glass.Card(Dux.Column(new(Spacing: 18, MainAxisSize: UiMainAxisSize.Min),
            Battery(GalleryText.Get("Phone"), 82), Battery(GalleryText.Get("Earbuds"), 64),
            Battery(GalleryText.Get("Watch"), 18)), new(Padding: 16, Width: 178));
        var art = Dux.PaintBehind(Dux.SizedBox(width: 82, height: 82), (c, r) =>
        {
            c.LinearGradient(r, new(new(r.X, r.Y), new(r.X + r.Width, r.Y + r.Height),
                new(18, 25, 62), new(143, 94, 237), new(251, 189, 169)), 12);
            c.Circle(new(r.X + r.Width * .58f, r.Y + r.Height * .4f), 19, new(255, 221, 173));
        });
        var playback = Dux.Column(new(Spacing: 3, MainAxisSize: UiMainAxisSize.Min),
            GlassText.Caption(GalleryText.Get("Now playing")), GlassText.Subtitle("Slow Liquid"),
            GlassText.Body("Glasswork"), Bar(.38f, new(0, 128, 255)),
            Dux.Row(new(MainAxisAlignment: UiMainAxisAlignment.SpaceBetween), GlassText.Caption("1:12"), GlassText.Caption("−2:04")));
        var music = Glass.Card(Dux.Row(new(Spacing: 16, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            art, Dux.Expanded(playback)), new(Padding: 16, Width: 372));
        var panel = Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Dux.Wrap(new(Spacing: 16, RunSpacing: 16, Alignment: UiMainAxisAlignment.Center), activity, battery), music);
        UiColor[] wallpaper = [new(10, 132, 255), new(94, 92, 230), new(191, 90, 242), new(255, 55, 95), new(255, 159, 10)];
        return Dux.PaintBehind(Dux.Padding(panel, new(24)), (c, r) =>
        {
            using var clip = c.RoundedClip(r, 36);
            c.Frame(r, wallpaper[0], default, 36, 0);
            float step = (r.Height + r.Width * .45f) / wallpaper.Length;
            for (int i = 1; i < wallpaper.Length; i++)
            {
                float y = r.Y + step * (i + .5f);
                c.Line(new(r.X - r.Width, y + r.Width * .45f), new(r.X + r.Width * 2, y - r.Width * .9f), wallpaper[i], step + 1);
            }
            c.Circle(new(r.X + r.Width * .24f, r.Y + 80), 65, new(83, 222, 255));
            c.Circle(new(r.X + r.Width, r.Y + r.Height * .6f), 116, new(255, 184, 42));
            c.Circle(new(r.X + r.Width * .15f, r.Y + r.Height), 130, new(120, 73, 242));
        });
    }, GlassBackdrop.Plain, 436);
}
