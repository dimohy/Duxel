using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal static partial class GlassExamples
{
    private static GlassDemo SplitButtons() => Demo("Split button", () =>
    {
        var selection = new UiState<string>("");
        bool following = false;
        string Follow() => following ? GalleryText.Get("Following") : GalleryText.Get("Follow");
        var notifications = Glass.DropdownMenu(GalleryText.Get("Follow options"), [
            new("all", GalleryText.Get("All updates")), new("important", GalleryText.Get("Highlights")),
            new("mute", GalleryText.Get("Mute"))
        ], value =>
        {
            following = true;
            selection.Value = value switch
            {
                "all" => GalleryText.Get("All updates"),
                "important" => GalleryText.Get("Highlights"),
                _ => GalleryText.Get("Mute")
            };
        }, new(Trigger: new(GlassSize.Large, new(GlassMaterial.Tinted), Icon: GlassIcons.ChevronDown, IconOnly: true)));
        var primary = Glass.ButtonGroup(GalleryText.Get("Follow"), [
            new("follow", Follow(), Text: Follow, OnClick: () =>
            {
                following = !following;
                selection.Value = "";
            }),
            GlassGroupItem.Separator("split"), GlassGroupItem.Content("options", notifications)
        ], options: new(Size: GlassSize.Large, Appearance: new(GlassMaterial.Tinted)));
        var branch = Glass.ButtonGroup(GalleryText.Get("Branch"), [
            GlassGroupItem.Caption("branch", "main"), GlassGroupItem.Separator("split"),
            new("copy", GalleryText.Get("Copy"), GlassIcons.Copy, Invoke: ui =>
            {
                ui.SetClipboardText("main");
                selection.Value = GalleryText.Get("Copied") + " · main";
            })
        ], options: new(Size: GlassSize.Large, Appearance: new(GlassMaterial.Tinted, Color: new(23, 23, 25))));
        UiWidget Commands(GlassSize size) => Glass.ButtonGroup(GalleryText.Get("Edit"), [
            new("cut", GalleryText.Get("Cut")), new("copy", GalleryText.Get("Copy")), new("paste", GalleryText.Get("Paste"))
        ], key => selection.Value = key switch
        {
            "cut" => GalleryText.Get("Cut"),
            "copy" => GalleryText.Get("Copy"),
            _ => GalleryText.Get("Paste")
        }, new(Size: size, Appearance: new(GlassMaterial.Tinted, Color: new(0, 147, 103))));
        var row = new UiWrapOptions(Spacing: 16, RunSpacing: 16, CrossAlignment: UiWrapCrossAlignment.Center,
            Alignment: UiMainAxisAlignment.Center);
        return Dux.Column(new(Spacing: 26, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            Dux.Wrap(row, primary, branch), Dux.Wrap(row, Commands(GlassSize.Small), Commands(GlassSize.Medium),
                Commands(GlassSize.Large)), GlassText.Body(() => selection.Value));
    }, GlassBackdrop.Plain);

    private static GlassDemo VerticalButtons() => Demo("Vertical", () =>
    {
        var zoom = new UiState<int>(3);
        var tools = Glass.ButtonGroup(GalleryText.Get("Map"), [
            new("in", GalleryText.Get("Zoom in"), GlassIcons.Add, IconOnly: true, DisabledWhen: () => zoom.Value == 5),
            new("out", GalleryText.Get("Zoom out"), GlassIcons.Minus, IconOnly: true, DisabledWhen: () => zoom.Value == 1),
            GlassGroupItem.Separator("separator"),
            new("home", GalleryText.Get("My location"), GlassIcons.Locate, IconOnly: true)
        ], key => zoom.Value = key switch { "in" => zoom.Value + 1, "out" => zoom.Value - 1, _ => 3 },
            new(Vertical: true, Size: GlassSize.Large, Appearance: new(Tint: .55f, Foreground: new(27, 32, 39))));
        var map = Dux.Container(tools, new(Padding: new(20), Alignment: new UiAlignment(1, 0), Width: 512, Height: 286));
        return Dux.PaintBehind(map, (c, r) =>
        {
            float x = r.X + r.Width * .44f, y = r.Y + r.Height / 2;
            float unit = 10 + zoom.Value * 10;
            c.Frame(r, new(250, 247, 237), default, 0, 0);
            int cols = (int)MathF.Ceiling(r.Width * .6f / unit) + 1;
            int rows = (int)MathF.Ceiling(r.Height * .5f / unit) + 1;
            for (int i = -cols; i < cols; i++)
                for (int j = -rows; j < rows; j++)
                {
                    var color = (i, j) is (-2 or -3, 0 or 1) ? new UiColor(181, 218, 154) : new UiColor(224, 218, 209);
                    c.Frame(new(x + unit * i + 3, y + unit * j + 3, unit - 6, unit - 6), color, default, 3, 0);
                }
            c.Line(new(x - unit * 4, y - 220), new(x + unit, y + 220), new(140, 202, 249), unit * .82f);
            c.Line(new(r.X, y + unit), new(r.X + r.Width, y - unit * 1.2f), new(255, 255, 255), 12);
            c.Line(new(x + unit * .4f, r.Y), new(x + unit * 1.5f, r.Y + r.Height), new(255, 213, 119), 9);
            c.Circle(new(x, y), 24, new(26, 120, 255, 54));
            c.Circle(new(x, y), 11, new(255, 255, 255));
            c.Circle(new(x, y), 8, new(26, 120, 255));
        });
    }, GlassBackdrop.Plain);

    private static GlassDemo IconTabs() => Demo("Icons", () =>
    {
        var view = new UiState<string?>("grid");
        var tabs = Glass.Tabs(GalleryText.Get("Layout"), view.Binding, [
            new("list", GalleryText.Get("List"), Icon: GlassIcons.List),
            new("grid", GalleryText.Get("Grid"), Icon: GlassIcons.Grid),
            new("rows", GalleryText.Get("Rows"), Icon: GlassIcons.Rows)
        ], new GlassTabsOptions(GlassSize.Large));
        var preview = Dux.PaintBehind(Dux.SizedBox(width: 352, height: 120), (c, r) =>
        {
            int columns = view.Value == "grid" ? 3 : 1;
            int rows = view.Value == "list" ? 4 : 2;
            float width = (r.Width + 8) / columns, height = (r.Height + 8) / rows;
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < columns; col++)
                    c.Frame(new(r.X + col * width, r.Y + row * height, width - 8, height - 8),
                        new UiColor(c.Theme.Text.Rgba & 0x00ffffff | 0x20000000), default, 8, 0);
        });
        return Dux.Column(new(Spacing: 24, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
            preview, tabs);
    }, GlassBackdrop.Plain);
}
