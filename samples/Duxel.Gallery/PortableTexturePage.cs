using Duxel.Core;
using Duxel.Samples;

namespace Duxel.Gallery;

internal sealed class PortableTexturePage : RenderLabPage
{
    internal const string PageTitle = "Texture formats and mip levels";
    public override string Title => PageTitle;
    public override string Description => "See how much texture data the GPU needs to display an alpine lake.";
    protected override string ComparisonSteps =>
        "Choose a size and move the pointer over the lake to inspect the detail. Toggle compression and size matching while keeping the image at the same size.";
    protected override string DuxelAdvantage =>
        "One Basis Universal source supplies ASTC, BC7 and ETC2 files. Duxel opens one compatible file and reads a single level. If none is supported it uses the original image.";
    protected override string ApiNotes => GalleryText.Get(
        "PreferredColorFormat selects a GPU format. ReadKtx2 uses the physical display size to choose a mip level. The bars count texture pixels and blocks, excluding headers and GPU allocation overhead.");
    internal override string SceneSource => nameof(PortableTexture);
    protected override string Settings => GalleryText.Format("Compression {0} · size matching {1}", OnOff(_compressed), OnOff(_match));
    private bool _compressed = true, _match = true;
    private int _divisor = 2;
    private float _u = .81f, _v = .39f;
    private (UiTextureId Id, int Width, int Height) _reading;
    internal PortableTexture Image { get; } = new();
    internal void Release(UiImmediateContext ui) => Image.Release(ui);

    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("Full size"), () => _divisor = 1),
         Button(GalleryText.Get("Half size"), () => _divisor = 2),
         Button(GalleryText.Get("Quarter size"), () => _divisor = 4),
         Switch(GalleryText.Get("GPU compression"), () => _compressed, value => _compressed = value),
         Switch(GalleryText.Get("Match display size"), () => _match, value => _match = value)];

    private bool _failed;
    private static Stream? Open(string name)
    {
        if (name.EndsWith(".ppm", StringComparison.Ordinal))
            return File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Assets", "Image", name));
        string path = "Materials." + name;
        if (!GalleryResource.Ready(path)) return null;
        return GalleryResource.Open(path) ?? throw new FileNotFoundException(name);
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        const int original = 192 * 128 * 4;
        bool detail = area.Width >= 640, bars = area.Width >= 426;
        float plot = bars ? Math.Min(360, area.Width * .42f) : 0;
        float slot = (area.Width - plot) / (detail ? 2 : 1);
        float width = Math.Min(192 / _divisor, MathF.Floor(slot - 12));
        if (width < 3) return;
        float height = width * (2f / 3);
        float center = area.Y + (area.Height - 24) / 2;
        var picture = new UiRect(MathF.Round(area.X + (slot - width) / 2), MathF.Round(center - height / 2), width, height);
        if (OverScene(ui, picture))
        {
            var p = ui.GetMousePos();
            _u = Math.Clamp((p.X - picture.X) / width, .125f, .875f);
            _v = Math.Clamp((p.Y - picture.Y) / height, .125f, .875f);
        }
        if (!ui.IsPresentationPass) return;
        try
        {
            if (!Image.TryUpdate(ui, Open, "alpine-lake", new(width, height), _compressed && !_failed, _match))
            {
                _reading = default;
                Status = GalleryText.Get("Loading texture data…");
                return;
            }
        }
        catch (Exception error) when (_compressed && !_failed && ui.TextureFeatures.PreferredColorFormat(true).IsBlockCompressed()
            && GalleryResource.OptionalTextureUnavailable(error))
        {
            _failed = true;
            _reading = default;
            Image.TryUpdate(ui, Open, "alpine-lake", new(width, height), false, _match);
        }
        var draw = ui.GetWindowDrawList();
        var label = new UiColor(218, 232, 249);
        draw.AddImage(Image.Id, new(picture.X, picture.Y), new(picture.X + width, picture.Y + height),
            new(0, 0), new(1, 1), new(255, 255, 255));
        int px = (int)MathF.Ceiling(width * ui.DisplayFramebufferScale.X);
        int py = (int)MathF.Ceiling(height * ui.DisplayFramebufferScale.Y);
        ui.DrawTextAligned(new(area.X, center + 66, slot, 23), $"{px} × {py} px", label, UiItemHorizontalAlign.Center);
        if (detail)
        {
            draw.AddRect(new(picture.X + (_u - .125f) * width, picture.Y + (_v - .125f) * height,
                width * .25f, height * .25f), new(124, 246, 218), thickness: 1.5f);
            float x = MathF.Round(area.X + slot * 1.5f - 96);
            draw.AddImage(Image.Id, new(x, center - 64), new(x + 192, center + 64),
                new(_u - .125f, _v - .125f), new(_u + .125f, _v + .125f), new(255, 255, 255));
            ui.DrawTextAligned(new(area.X + slot, center + 66, slot, 23),
                GalleryText.Get("Magnified detail"), label, UiItemHorizontalAlign.Center);
        }
        string format = Image.Format switch
        {
            UiTextureFormat.Bc7Unorm => "BC7",
            UiTextureFormat.Etc2RgbUnorm => "ETC2",
            UiTextureFormat.Astc4x4Unorm => "ASTC 4×4",
            _ => "RGBA8"
        };
        if (bars)
        {
            float left = area.X + area.Width - plot + 8;
            DrawBar(ui, new(left, center - 34, plot - 28, 32), GalleryText.Get("RGBA8 reference"), original, original, false);
            DrawBar(ui, new(left, center + 6, plot - 28, 32), format, Image.Bytes, original, true);
        }
        if (_reading == (Image.Id, px, py)) return;
        _reading = (Image.Id, px, py);
        if (Status.Length != 0) ui.RequestFrameAt(ui.GetTime());
        Status = GalleryText.Format("{0} · mip {1} · {2} × {3} px uploaded · {4:N0} B · {5:F1}% less than RGBA8",
            format, Image.Mip, Image.Width, Image.Height, Image.Bytes, 100f * (1 - Image.Bytes / (float)original));
        if (_failed)
            Status += " · " + GalleryText.Get("Could not load the device format");
        else if (!ui.TextureFeatures.PreferredColorFormat(true).IsBlockCompressed())
            Status += " · " + GalleryText.Get("No compatible GPU format");
    }
}
