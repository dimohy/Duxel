using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    private static GlassDemo TintedButtons() => Demo("Tinted", () =>
    {
        var row = new UiWrapOptions(Spacing: 10, RunSpacing: 12, CrossAlignment: UiWrapCrossAlignment.Center,
            Alignment: UiMainAxisAlignment.Center);
        var green = new UiColor(0, 149, 105);
        string? selected = null;
        UiWidget Button(string label, UiColor color, GlassSize size = GlassSize.Large) =>
            Glass.Button(label, () => selected = label, new(size, new(GlassMaterial.Tinted, Color: color,
                Border: color == new UiColor(255, 255, 255) ? new UiColor(0, 0, 0, 44) : null)));
        return Dux.Column(new(Spacing: 24, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Dux.Wrap(row,
                Button(GalleryText.Get("Continue"), new(23, 95, 245)), Button(GalleryText.Get("Publish"), new(21, 21, 22)),
                Button(GalleryText.Get("Delete"), new(224, 22, 69)), Button(GalleryText.Get("Cancel"), new(255, 255, 255))),
            Dux.Wrap(row,
                Button(GalleryText.Get("Small"), green, GlassSize.Small), Button(GalleryText.Get("Medium"), green, GlassSize.Medium),
                Button(GalleryText.Get("Large"), green), Button(GalleryText.Get("Extra large"), green, GlassSize.ExtraLarge)),
            GlassText.Caption(() => selected ?? ""));
    }, GlassBackdrop.Plain);

    private static GlassDemo LinkButton() => Demo("Link", () =>
    {
        var docs = new UiState<bool>(false);
        var next = Glass.Button(() => docs.Value ? GalleryText.Get("Back") : GalleryText.Get("Read the docs"),
            () => docs.Value = !docs.Value, new(GlassSize.Large, new(GlassMaterial.Tinted, Color: new(126, 50, 229)),
                GlassIcons.Right, AsLink: true));
        return Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            GlassText.Subtitle(() => docs.Value ? "Glass.Button" : ""),
            GlassText.Body(() => docs.Value ? GalleryText.Get("A link uses the app’s navigation callback.") : ""), next);
    }, GlassBackdrop.Plain);

    private static GlassDemo ScrimButtons() => Demo("Scrim", () =>
    {
        var ink = new UiColor(255, 255, 255);
        bool watching = false;
        double? started = null;
        var caption = new UiState<string>(GalleryText.Get("Northern lights"));
        var scene = Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min),
            Dux.SizedBox(height: 92), GlassText.Strong(GalleryText.Get("Iceland"), ink),
            GlassText.Headline(() => caption.Value, ink),
            Dux.Wrap(new(Spacing: 12, RunSpacing: 12),
                Glass.Button(GalleryText.Get("Plan a trip"), () =>
                {
                    watching = false;
                    caption.Value = GalleryText.Get("Reykjavík in winter");
                },
                    new(GlassSize.Large, new(Tint: .35f, Color: new(35, 39, 55), Foreground: ink), GlassIcons.Right)),
                Glass.Button(() => watching ? GalleryText.Get("Stop") : GalleryText.Get("Watch the film"), () =>
                {
                    watching = !watching;
                    started = null;
                    caption.Value = GalleryText.Get("Northern lights");
                },
                    new(GlassSize.Large, new(Tint: .15f, Color: new(35, 39, 55), Foreground: ink), GlassIcons.Play, GlassIconPosition.Start))));
        return Dux.PaintBehind(Dux.Container(scene, new(Padding: new(24), Width: 640)), (c, r) =>
        {
            c.Frame(r, new(11, 16, 48), default, 24, 0);
            using var clip = c.RoundedClip(r, 24);
            float unit = Math.Min(r.Height, r.Width);
            c.Circle(new(r.X + r.Width * .18f, r.Y + r.Height * .25f), unit * .47f, new(34, 211, 238));
            c.Circle(new(r.X + r.Width * .7f, r.Y + 6), unit * .48f, new(168, 85, 247));
            c.Circle(new(r.X + r.Width * .87f, r.Y + r.Height * .77f), unit * .46f, new(236, 72, 153));
            c.Circle(new(r.X + r.Width * .45f, r.Y + r.Height), unit * .42f, new(29, 78, 216));
            if (watching)
            {
                started ??= c.TimeSeconds;
                bool still = c.HostPrefersReducedMotion || c.Theme.ForcedColors.HasValue;
                float t = still ? 0 : (float)(c.TimeSeconds - started.Value);
                // The lights move behind the text and both lenses.
                for (int k = 0; k < 2; k++)
                {
                    var color = k == 0 ? new UiColor(70, 255, 218, 166) : new UiColor(202, 163, 255, 155);
                    for (int i = 0; i <= 96; i++)
                    {
                        float u = i / 96f;
                        float x = r.X + u * r.Width;
                        float phase = u * 10 + t * .63f + k * 2.7f;
                        float y = r.Y + r.Height * (.34f + .11f * MathF.Sin(phase) + .08f * MathF.Sin(u * 21 + t * .9f));
                        float reach = unit * (.33f + .19f * MathF.Sin(u * 12 - t + k));
                        c.Line(new(x, y - reach), new(x, y), color, r.Width / 122);
                    }
                }
                if (!still)
                    c.RequestAnimation(r);
            }
            c.LinearGradient(r, new(new(r.X, r.Y), new(r.X, r.Y + r.Height),
                new(5, 7, 28, 36), new(5, 7, 28, 115), new(5, 7, 28, 190)), 24);
        });
    }, GlassBackdrop.Plain, 408);

    private static GlassDemo CornerButtons() => Demo("Corners", () =>
    {
        var buttons = Dux.Wrap(new(Spacing: 14, RunSpacing: 16, Alignment: UiMainAxisAlignment.Center),
            Glass.Button(GalleryText.Get("New project"), () => { },
                new(GlassSize.ExtraLarge, new(Tint: .3f, Radius: 16), GlassIcons.Add, GlassIconPosition.Start)),
            Glass.Button(GalleryText.Get("Open"), () => { },
                new(GlassSize.ExtraLarge, new(GlassMaterial.Tinted, Color: new(24, 24, 24), Radius: 16))));
        return Dux.PaintBehind(Dux.Padding(buttons, new(16, 40)), (c, r) =>
        {
            for (int i = -16; i <= 16; i++)
            {
                float y = r.Y + r.Height / 2 + i * 4;
                c.Line(new(r.X, y), new(r.X + r.Width, y), new UiColor(c.Theme.Text.Rgba & 0x00ffffff | 0x1c000000), 1);
            }
        });
    }, GlassBackdrop.Plain);

    private static GlassDemo PullButtons() => Demo("Pull", () =>
    {
        var row = Dux.Wrap(new(Spacing: 16, RunSpacing: 14, Alignment: UiMainAxisAlignment.Center),
            Glass.Button(GalleryText.Get("Add"), () => { },
                new(GlassSize.Large, new(Tint: .2f), GlassIcons.Add, IconOnly: true)),
            Glass.Button(GalleryText.Get("Hold and drag"), () => { }, new(GlassSize.Large, new(Tint: .2f))),
            Glass.Button(GalleryText.Get("Record"), () => { },
                new(GlassSize.Large, new(GlassMaterial.Tinted, Color: new(25, 25, 25)), GlassIcons.Microphone, IconOnly: true)));
        return Dux.PaintBehind(Dux.Container(row, new(Padding: new(0, 56), Width: 504, Alignment: UiAlignment.Center)), (c, r) =>
        {
            for (int i = -30; i <= 30; i++)
            {
                float x = r.X + r.Width / 2 + i * 8;
                float y = r.Y + r.Height / 2;
                int tick = i % 10 == 0 ? 56 : i % 5 == 0 ? 40 : 20;
                var alpha = (uint)(38 * Math.Min(1, (30 - Math.Abs(i)) / 12f));
                c.Line(new(x, y - tick), new(x, y + tick), new UiColor(c.Theme.Text.Rgba & 0x00ffffff | alpha << 24), 1);
            }
        });
    }, GlassBackdrop.Plain);

    private static GlassDemo ResetButtons() => Demo("Reset and retry", () =>
    {
        static async Task Offline()
        {
            await Task.Delay(900);
            throw new InvalidOperationException("Offline");
        }
        var add = Glass.ActionButton(GalleryText.Get("Add to cart"), () => Task.Delay(900),
            new(PendingLabel: GalleryText.Get("Adding"), SuccessLabel: GalleryText.Get("Added"), ResetAfter: 2400,
                Size: GlassSize.Large, Appearance: new(GlassMaterial.Tinted), Icon: GlassIcons.Add));
        var send = Glass.ActionButton(GalleryText.Get("Send (fails)"), Offline,
            new(PendingLabel: GalleryText.Get("Sending"), ErrorLabel: GalleryText.Get("Not sent, retry"),
                Size: GlassSize.Large, Appearance: new(GlassMaterial.Tinted, Color: new(224, 22, 69))),
            onActionError: error => System.Diagnostics.Debug.WriteLine(error.Message));
        return Dux.Wrap(new(Spacing: 32, RunSpacing: 18, Alignment: UiMainAxisAlignment.Center), add, send);
    }, GlassBackdrop.Plain);
}
