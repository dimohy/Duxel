using System.Numerics;
using Duxel.Core;
using Duxel.Samples;

namespace Duxel.Gallery;

internal sealed class MaterialLabPage : RenderLabPage
{
    internal const string PageTitle = "Texture compression";
    public override string Title => PageTitle;
    public override string Description => "Compare the same celadon glaze in four texture formats.";
    protected override string ComparisonSteps =>
        "Drag the sphere to turn it. Switch formats without moving the camera. Set a baseline before measuring another format.";
    protected override string DuxelAdvantage =>
        "BC1 and BC7 use hardware sampling with a BC5 normal map and a BC1 surface map. TSNC decodes four small textures while shading. The bars count texture data only.";
    protected override string ApiNotes => GalleryText.Get(
        "Prepare selects a compatible path. SubmitMaterialMesh draws the sphere. GPU time is the median of 31 rotating frames after warmup and includes the entire Gallery.");
    internal override string SceneSource => nameof(MaterialSphere);
    protected override string Settings => GalleryText.Format("Color only {0} · normals {1}", OnOff(_unlit), OnOff(_normals));

    private enum Mode { Rgba, Bc1, Bc7, Tsnc }
    private static readonly string[] Labels = ["RGBA8", "BC1", "BC7", "TSNC"];
    private Mode _mode = Mode.Tsnc;
    private Mode _active;
    private UiMeshMaterial? _material;
    private UiTsncTextureSet? _source;
    private UiDecodedMaterial? _decoded;
    private UiBlockMaterial? _blocks;
    private UiBlockTexture? _bc7;
    private MaterialSphere? _sphere;
    private readonly int[] _sizes = new int[4];
    private float _previousX;
    private bool _unlit, _normals;
    private readonly double[] _samples = new double[31];
    private int _count, _frames;
    private bool _measuring;
    private ulong _sequence;
    private UiVector2 _size;
    private string _timing = "";
    private bool _dirty = true;
    internal float Yaw { get; private set; }
    internal bool Uploaded => _material != null;
    internal bool Inline => _material?.IsNeural == true;
    internal int TextureBytes { get; private set; }
    internal bool Measuring => _measuring;

    protected override UiWidget[] Controls() =>
        [Button("RGBA8", () => Select(Mode.Rgba)), Button("BC1", () => Select(Mode.Bc1)),
         Button("BC7", () => Select(Mode.Bc7)), Button("TSNC", () => Select(Mode.Tsnc)),
         Switch(GalleryText.Get("Color only"), () => _unlit, v => { _unlit = v; _normals = false; Reset(); }),
         Switch(GalleryText.Get("Show normals"), () => _normals, v => { _normals = v; _unlit = false; Reset(); }),
         Button(GalleryText.Get("Measure GPU"), () => { Reset(); _measuring = true; }),
         Button(GalleryText.Get("Reset view"), () => { Yaw = 0; _normals = _unlit = false; Reset(); })];

    private void Select(Mode mode)
    {
        _mode = mode;
        Reset();
    }

    private void Reset()
    {
        _dirty = true;
        _measuring = false;
        _count = _frames = 0;
        _timing = "";
    }

    internal void Release(UiImmediateContext ui)
    {
        if (_material == null) return;
        _material.Release(ui);
        _material = null;
        Reset();
    }

    private static byte[] Read(string asset)
    {
        using var stream = GalleryResource.Open("Materials.Celadon." + asset) ?? throw new FileNotFoundException(asset);
        using var data = new MemoryStream();
        stream.CopyTo(data);
        return data.ToArray();
    }

    private void Upload(UiImmediateContext ui)
    {
        var source = _source ??= UiTsncTextureSet.Read(Read("tsnc"));
        var features = ui.TextureFeatures;
        var mode = features.Tsnc ? _mode : Mode.Rgba;
        if (_material != null && mode == _active) return;
        _material?.Release(ui);
        _active = mode;
        int w = source.Planes[0].Width, h = source.Planes[0].Height;
        int bc1 = UiTextureFormat.Bc1RgbUnorm.ByteCount(w, h);
        int bc5 = UiTextureFormat.Bc5Unorm.ByteCount(w, h);
        int rgba = UiTextureFormat.Rgba8Unorm.ByteCount(w, h);
        _sizes[0] = rgba * 3;
        _sizes[1] = bc1 + bc5 + bc1;
        _sizes[2] = UiTextureFormat.Bc7Unorm.ByteCount(w, h) + bc5 + bc1;
        _sizes[3] = source.UploadBytes;
        TextureBytes = features.MaterialMaps ? _sizes[(int)mode] : rgba;
        if (mode == Mode.Rgba)
            _material = UiMeshMaterial.UploadDecoded(ui, _decoded ??= source.DecodeAtLoad(!features.MaterialMaps));
        else if (mode == Mode.Tsnc)
            _material = source.Prepare(features, UiTsncMode.Inline).Upload(ui);
        else
        {
            var maps = _blocks ??= source.TranscodeAtLoad();
            if (mode == Mode.Bc7) maps = maps with { BaseColor = _bc7 ??= UiBlockTexture.ReadDds(Read("dds")) };
            _material = UiMeshMaterial.UploadBlocks(ui, maps);
        }
        _dirty = true;
    }

    private void Measure(UiImmediateContext ui)
    {
        var frame = ui.GetRendererFrameMetrics();
        if (_frames == 0) _timing = GalleryText.Get("Measuring GPU…");
        if (_frames++ >= 10 && frame.PresentationSequence != _sequence && !frame.PresentationReused &&
            frame.MeshDrawCalls > 0 && frame.GpuRenderMicroseconds > 0 && double.IsFinite(frame.GpuRenderMicroseconds))
            _samples[_count++] = frame.GpuRenderMicroseconds;
        _sequence = frame.PresentationSequence;
        if (_count == _samples.Length)
        {
            Array.Sort(_samples);
            _timing = GalleryText.Format("Whole frame · GPU median {0:F1} µs", _samples[_count / 2]);
        }
        else if (_frames > 96 || !frame.ProfilingEnabled)
            _timing = GalleryText.Get("GPU timing unavailable");
        else
        {
            ui.RequestFrameAt(ui.GetTime() + 1d / 60);
            return;
        }
        _measuring = false;
        _dirty = true;
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        float side = MathF.Min(area.Height - 6, area.Width * .46f);
        float split = area.Width * .46f;
        var viewport = new UiRect(area.X + (split - side) / 2, area.Y + (area.Height - side) / 2, side, side);
        var drag = ui.CaptureLeftPointer("celadon/turn", viewport, coalesceMoves: true);
        float x = ui.GetMousePos().X;
        if (drag.Pressed) _previousX = x;
        if (drag.Held || drag.Released)
        {
            if (x != _previousX) Reset();
            Yaw += (x - _previousX) * .018f;
            _previousX = x;
            ui.SetMouseCursor(UiMouseCursor.ResizeAll);
        }
        if (!ui.IsPresentationPass || side < 1) return;
        if (_size != new UiVector2(area.Width, area.Height)) { _size = new(area.Width, area.Height); Reset(); }
        Upload(ui);
        if (_measuring) Measure(ui);
        var shader = _normals ? UiMeshShader.Normals : _unlit ? UiMeshShader.Unlit : UiMeshShader.Lit;
        (_sphere ??= new()).Draw(ui, viewport, new(-.5f, .75f, 1), shader, _material!,
            Yaw + (_measuring ? _frames * .046f : 0));
        float width = MathF.Min(360, area.Width - split - 20);
        float top = area.Y + (area.Height - 164) / 2;
        float left = area.X + split + (area.Width - split - width) / 2;
        ui.DrawTextAligned(new(left, top, width, 22), GalleryText.Get("Texture data"), new(231, 242, 255));
        for (int i = 0; i < _sizes.Length; i++)
            DrawBar(ui, new(left, top + 26 + i * 35, width, 31), Labels[i], _sizes[i], _sizes[0], i == (int)_mode);
        if (!_dirty) return;
        _dirty = false;
        var route = ui.TextureFeatures.Tsnc && _active == Mode.Rgba
            ? $"RGBA8 · {TextureBytes / 1024} KiB"
            : ui.TextureFeatures.Tsnc ? GalleryText.Format("{0} · {1} KiB · {2:F1}% less than RGBA8", Labels[(int)_active], TextureBytes / 1024,
                100d * (1 - TextureBytes / (double)_sizes[0]))
            : GalleryText.Format("{0} selected · rendered as {1} · {2} KiB", Labels[(int)_mode],
                ui.TextureFeatures.MaterialMaps ? "RGBA8" : GalleryText.Get("RGBA8 base color"), TextureBytes / 1024);
        if (_material!.IsNeural)
            route += " · " + GalleryText.Format("Decoder {0} B", _source!.Decoder.ModelBytes);
        Status = _timing.Length == 0 ? route : route + " · " + _timing;
    }
}
