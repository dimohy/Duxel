using System;
using Duxel.Core;
using Duxel.Gallery;
using static ImmediateSampleSection;

public sealed partial class SampleScreen
{
    private UiTextureId _texture;

    internal void ReleaseImage(UiImmediateContext ui)
    {
        if (_texture == default) return;
        ui.QueueTextureUpdate(new(UiTextureUpdateKind.Destroy, _texture, UiTextureFormat.Rgba8Unorm, 0, 0, default));
        _texture = default;
    }

    private void AddBasics()
    {
        const string actions = "Buttons and switches", content = "Text and images", status = "Status and plots";
        {
            int count = 0;
            Add(actions, "Button SmallButton ArrowButton", Define("Button sizes", ui =>
            {
                if (ui.Button(GalleryText.Get("Add"))) count++;
                ui.SameLine();
                if (ui.SmallButton(GalleryText.Get("Reset"))) count = 0;
                if (ui.ArrowButton("Subtract", UiDir.Left)) count--;
                ui.SameLine();
                if (ui.ArrowButton("Increment", UiDir.Right)) count++;
                ui.Value("Count", count);
            }, () => count, () => $"int count = {count};"));
        }
        {
            int hits = 0;
            Add(actions, "InvisibleButton ButtonAt", Define("Custom hit areas", ui =>
            {
                float width = Math.Min(240, ui.GetContentRegionAvail().X);
                var pos = ui.GetCursorScreenPos();
                var hit = new UiRect(pos.X, pos.Y, width, 46);
                if (ui.InvisibleButton("InvisibleButton", new(width, 46))) hits++;
                ui.GetWindowDrawList().AddRectFilled(hit, ui.IsItemHovered() ? ui.GetStyle().ButtonHovered
                    : ui.GetStyle().Button, ui.WhiteTextureId);
                ui.DrawTextAligned(hit, "InvisibleButton", ui.GetStyle().ButtonText,
                    UiItemHorizontalAlign.Center, UiItemVerticalAlign.InkCenter);
                pos = ui.GetCursorScreenPos();
                var rect = new UiRect(pos.X, pos.Y, width, 46);
                var tap = ui.ButtonAt("custom", rect, "ButtonAt");
                if (tap.Activated) hits++;
                ui.GetWindowDrawList().AddRectFilled(rect, tap.Held ? ui.GetStyle().HeaderActive
                    : tap.Hovered ? ui.GetStyle().HeaderHovered : ui.GetStyle().Header, ui.WhiteTextureId);
                ui.DrawTextAligned(rect, "ButtonAt", ui.GetStyle().Text,
                    UiItemHorizontalAlign.Center, UiItemVerticalAlign.InkCenter);
                ui.Dummy(new(width, 46));
                ui.Value("Hits", hits);
            }, () => hits, () => $"int hits = {hits};"));
        }
        {
            bool visible = true, locked = false;
            int flags = 5;
            Add(actions, "Checkbox CheckboxFlags Toggle ToggleButton BeginDisabled", Define("Checks and toggles", ui =>
            {
                ui.Toggle("Lock", ref locked);
                ui.BeginDisabled(locked);
                ui.Checkbox("Visible", ref visible);
                ui.ToggleButton("Show", ref visible);
                ui.SeparatorText("RGB");
                ui.CheckboxFlags("Red", ref flags, 1);
                ui.CheckboxFlags("Green", ref flags, 2);
                ui.CheckboxFlags("Blue", ref flags, 4);
                ui.EndDisabled();
                ui.Value("Visible", visible);
                ui.Value("Flags", flags);
            }, () => (visible, locked, flags), () =>
                $"bool visible = {Boolean(visible)}, locked = {Boolean(locked)};\nint flags = {flags};"));
        }
        {
            string message = "Duxel";
            bool overlay = false;
            Add(content, "Text TextColored TextDisabled TextWrapped TextUnformatted TextWithShortCache DrawOverlayText", Define("Text styles", ui =>
            {
                ui.SetNextItemWidth(Math.Min(280, ui.GetContentRegionAvail().X - 65));
                ui.InputText("Text", ref message, 32);
                ui.Text(message);
                ui.TextColored(ui.GetStyle().Button, message);
                ui.TextDisabled(message);
                ui.TextUnformatted(message);
                ui.TextWithShortCache(message);
                ui.TextWrapped($"{message} / {message} / {message} / {message} / {message}");
                ui.Toggle("DrawOverlayText", ref overlay);
                if (overlay) ui.DrawOverlayText(message, ui.GetStyle().ButtonText,
                    verticalAlign: UiItemVerticalAlign.Bottom, background: ui.GetStyle().Button, margin: new(28, 28));
            }, () => (message, overlay), () =>
                $"string message = {ImmediateSampleSection.Text(message)};\nbool overlay = {Boolean(overlay)};"));
        }
        {
            int score = 42;
            Add(content, "TextV TextColoredV TextDisabledV TextWrappedV LabelText LabelTextV Value", Define("Formatted values", ui =>
            {
                ui.SetNextItemWidth(Math.Min(250, ui.GetContentRegionAvail().X - 70));
                ui.SliderInt("Score", ref score, 0, 100);
                ui.TextV("Score {0}", score);
                ui.TextColoredV(ui.GetStyle().Button, "+{0}", score);
                ui.TextDisabledV("{0} / {1}", score, 100);
                ui.TextWrappedV("{0} + {1} = 100", score, 100 - score);
                ui.LabelText("Score", score.ToString());
                ui.LabelTextV("Total", "{0}%", score);
                ui.Value("Ratio", score / 100f, "0.00");
            }, () => score, () => $"int score = {score};"));
        }
        Add(content, "Bullet BulletText BulletTextV Separator SeparatorText Divider", Define("Bullets and dividers", ui =>
        {
            ui.SeparatorText("Duxel");
            ui.Bullet();
            ui.SameLine();
            ui.Text("Windows");
            ui.BulletText("Linux");
            ui.BulletTextV("WebGL {0}", 2);
            ui.Separator();
            ui.Divider("WebGPU");
        }, static () => 0, static () => ""));
        {
            var link = Own(new UiLinkContent<UiFluentLinkPresentation<UiFluentDefaultLinkAppearance, UiStandaloneLinkUnderline>>());
            string destination = "";
            Add(content, "TextLink TextLinkOpenURL Link", Define("Text links", ui =>
            {
                if (ui.TextLink("Duxel")) destination = "Duxel";
                ui.Link<UiLinkNavigationBehavior, UiFluentLinkPresentation<UiFluentDefaultLinkAppearance, UiStandaloneLinkUnderline>>(
                    "GitHub", new Uri("https://github.com/dimohy/Duxel"), uri => destination = uri.Host, link);
                ui.TextLinkOpenURL(GalleryText.Get("Open Duxel website"), "https://duxel.slogs.dev/");
                ui.Text(destination);
            }, () => destination, () =>
                "using var link = new UiLinkContent<UiFluentLinkPresentation<UiFluentDefaultLinkAppearance, UiStandaloneLinkUnderline>>();\n" +
                $"string destination = {ImmediateSampleSection.Text(destination)};"));
        }
        {
            int clicks = 0;
            Add(content, "Image ImageWithBg ImageButton", Define("Images and image buttons", ui =>
            {
                if (_texture == default)
                {
                    _texture = ui.AllocateOwnedTextureId();
                    var pixels = new byte[32 * 32 * 4];
                    for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        if (Math.Abs(x - 16) + Math.Abs(y - 16) > 14) continue;
                        int i = (y * 32 + x) * 4;
                        pixels[i] = (byte)(x < 16 ? 38 : 96);
                        pixels[i + 1] = (byte)(220 - 3 * y);
                        pixels[i + 2] = 226;
                        pixels[i + 3] = 255;
                    }
                    ui.QueueTextureUpdate(new(UiTextureUpdateKind.Create, _texture, UiTextureFormat.Rgba8Unorm, 32, 32, pixels));
                }
                float side = Math.Clamp((ui.GetContentRegionAvail().X - 2 * ui.GetItemSpacing().X) / 3, 32, 76);
                var size = new UiVector2(side, side);
                ui.Image(_texture, size);
                ui.SameLine();
                ui.ImageWithBg(_texture, size, new UiColor(0xff172b45));
                ui.SameLine();
                if (ui.ImageButton("ImageButton", _texture, size)) clicks++;
                ui.Value("ImageButton", clicks);
            }, () => clicks, () => $"UiTextureId _texture = default;\nint clicks = {clicks};"));
        }
        {
            int count = 7;
            UiBadgeTextCache cache = default;
            Add(status, "Badge CounterBadge", Define("Badge counts", ui =>
            {
                ui.Badge("Duxel");
                ui.SameLine();
                ui.CounterBadge(new(count, OverflowCount: 9, ShowZero: true), ref cache);
                if (ui.Button("+1")) count++;
                ui.SameLine();
                if (ui.Button(GalleryText.Get("Reset"))) count = 0;
                ui.Value("Count", count);
            }, () => count, () => $"int count = {count};\nUiBadgeTextCache cache = default;"));
        }
        {
            float progress = .65f;
            bool running = false;
            UiFluentSpinnerBehavior spinner = default;
            Add(status, "Slider ProgressBar Spinner", Define("Progress and activity", ui =>
            {
                float width = Math.Min(360, ui.GetContentRegionAvail().X);
                ui.Slider<UiFluentSliderBehavior, UiFluentSliderPresentation>("Progress", ref progress,
                    new(0, 1, .01f), new(width, 0));
                ui.ProgressBar(progress, new(width, 0), $"{progress:P0}");
                ui.Toggle("Spinner", ref running);
                if (running)
                    ui.Spinner<UiFluentSpinnerBehavior, UiFluentSpinnerPresentation>("working", ref spinner, "Duxel", new());
            }, () => (progress, running), () =>
                $"float progress = {Number(progress)};\nbool running = {Boolean(running)};\nUiFluentSpinnerBehavior spinner = default;"));
        }
        {
            float[] values = [.25f, .4f, .7f, .5f, .85f, .3f];
            Add(status, "PlotLines PlotHistogram", Define("Lines and histograms", ui =>
            {
                float width = Math.Min(460, ui.GetContentRegionAvail().X);
                ui.SetNextItemWidth(width - 60);
                ui.SliderFloat("Y [2]", ref values[2], 0, 1);
                ui.PlotLines("PlotLines", values, scaleMin: 0, scaleMax: 1, size: new(width, 86));
                ui.PlotHistogram("PlotHistogram", values, scaleMin: 0, scaleMax: 1, size: new(width, 86));
            }, () => values[2], () => $"float[] values = {ImmediateSampleSection.Array(values, Number)};"));
        }
    }
}
