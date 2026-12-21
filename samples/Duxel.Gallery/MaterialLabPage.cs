using System.Numerics;
using Duxel.Core;
using Duxel.Samples;

namespace Duxel.Gallery;

internal sealed class MaterialLabPage : RenderLabPage
{
    internal const string PageTitle = "Texture compression";
    public override string Title => PageTitle;
    public override string Description => "Compare the same celadon glaze using different texture formats.";
    protected override string ComparisonSteps =>
        "Drag the sphere to turn it. Switch formats without moving the camera. Set a baseline before measuring another format.";
    protected override string DuxelAdvantage =>
        "Compare BC1, BC7 and TSNC. Device format uses ASTC for three maps, or EAC or BC5 for four pairs of channels. The bars show texture data only. Check the actual format below.";
    protected override string ApiNotes => GalleryText.Get(
        "Prepare selects a compatible path. SubmitMaterialMesh draws the sphere. GPU time is the median of 31 rotating frames after warmup and includes the entire Gallery.");
    internal override string SceneSource => nameof(MaterialSphere);
    protected override string Settings => GalleryText.Format("Color only {0} · normals {1}", OnOff(_unlit), OnOff(_normals));

    private const string Astc = "ASTC 4×4", Eac = "EAC RG11", Bc5 = "BC5 × 4";
    private enum Mode { Rgba, Bc1, Bc7, Tsnc, Device }
    private readonly string[] _labels = ["RGBA8", "BC1", "BC7", "TSNC", ""];
    private Mode _mode = Mode.Tsnc;
    private Mode _active;
    private UiMeshMaterial? _material;
    private UiTsncTextureSet? _source;
    private UiDecodedMaterial? _decoded;
    private UiBlockMaterial? _blocks, _device;
    private UiBlockTexture? _bc7;
    private MaterialSphere? _sphere;
    private readonly int[] _sizes = new int[5];
    private bool _failed;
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
         Button(GalleryText.Get("Reset view"), () => { Yaw = 0; _normals = _unlit = false; Reset(); }),
         Button(GalleryText.Get("Device format"), () => Select(Mode.Device))];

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
        if (_material == null && !_measuring) return;
        _material?.Release(ui);
        _decoded = null;
        _blocks = _device = null;
        _bc7 = null;
        _material = null;
        Reset();
    }

    private static byte[] Read(string asset)
    {
        using var stream = GalleryResource.Open(asset) ?? throw new FileNotFoundException(asset);
        var data = GC.AllocateUninitializedArray<byte>(checked((int)stream.Length));
        stream.ReadExactly(data);
        return data;
    }

    private static readonly string[] AstcParts = ["color-astc", "normal-astc", "arm-astc"];
    private static readonly string[] EacParts = ["rg-eac-rg11", "xy-eac-rg11", "or-eac-rg11", "bm-eac-rg11"];

    private static UiBlockMaterial? LoadDeviceMaps(string format, UiTsncTextureSet source)
    {
        if (format == Bc5) return source.TranscodePairsAtLoad();
        var parts = format == Astc ? AstcParts : EacParts;
        string FileName(int index) => "Materials.Celadon-" + parts[index] + ".ktx2";
        bool ready = true;
        // Start all downloads on the same frame. No GPU resources are created until the full set is ready.
        for (int i = 0; i < parts.Length; i++) ready &= GalleryResource.Ready(FileName(i));
        if (!ready) return null;
        UiBlockTexture ReadPart(int index)
        {
            var part = UiBlockTexture.ReadKtx2(Read(FileName(index)));
            if (part.Format != (format == Astc ? UiTextureFormat.Astc4x4Unorm : UiTextureFormat.EacRg11Unorm) ||
                part.Width != source.Planes[0].Width || part.Height != source.Planes[0].Height)
                throw new InvalidDataException($"Unexpected device texture in {FileName(index)}.");
            return part;
        }
        return new(ReadPart(0), ReadPart(1), ReadPart(2)) { BlueMetallic = format == Eac ? ReadPart(3) : null };
    }

    private bool Upload(UiImmediateContext ui)
    {
        var source = _source ??= UiTsncTextureSet.Read(Read("Materials.Celadon.tsnc"));
        var features = ui.TextureFeatures;
        var format = !features.MaterialMaps ? "" : features.AstcLdr ? Astc :
            features.Etc2 ? Eac : features.BlockCompression ? Bc5 : "";
        var mode = _mode;
        if (_mode != Mode.Rgba && !features.Tsnc) mode = Mode.Device;
        if (mode == Mode.Device && (format.Length == 0 || _failed)) mode = Mode.Rgba;
        if (_material != null && mode == _active) return true;
        if (mode == Mode.Device && _device == null)
        {
            try
            {
                _device = LoadDeviceMaps(format, source);
                if (_device == null)
                {
                    Status = GalleryText.Get("Loading texture data…");
                    return false;
                }
            }
            catch (Exception error) when (format != Bc5 && GalleryResource.OptionalTextureUnavailable(error))
            {
                _failed = true;
                mode = Mode.Rgba;
            }
        }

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
        _sizes[4] = format == Astc ? 3 * bc5 : 4 * bc5;
        _labels[4] = format;
        TextureBytes = features.MaterialMaps ? _sizes[(int)mode] : rgba;
        if (mode == Mode.Rgba)
            _material = UiMeshMaterial.UploadDecoded(ui, _decoded ??= source.DecodeAtLoad(!features.MaterialMaps));
        else if (mode == Mode.Tsnc)
            _material = source.Prepare(features, UiTsncMode.Inline).Upload(ui);
        else if (mode == Mode.Device)
            _material = UiMeshMaterial.UploadBlocks(ui, _device!);
        else
        {
            var maps = _blocks ??= source.TranscodeAtLoad();
            if (mode == Mode.Bc7) maps = maps with { BaseColor = _bc7 ??= UiBlockTexture.ReadDds(Read("Materials.Celadon.dds")) };
            _material = UiMeshMaterial.UploadBlocks(ui, maps);
        }
        _dirty = true;
        return true;
    }

    private void Measure(UiImmediateContext ui)
    {
        ui.RequestGpuTiming();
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
        if (!Upload(ui)) return;
        if (_measuring) Measure(ui);
        var shader = _normals ? UiMeshShader.Normals : _unlit ? UiMeshShader.Unlit : UiMeshShader.Lit;
        (_sphere ??= new()).Draw(ui, viewport, new(-.5f, .75f, 1), shader, _material!,
            Yaw + (_measuring ? _frames * .046f : 0));
        float width = MathF.Min(360, area.Width - split - 20);
        int rows = _labels[4].Length == 0 ? 4 : 5;
        float spacing = MathF.Min(35, (area.Height - 32) / rows);
        float top = area.Y + (area.Height - 24 - spacing * rows) / 2;
        float left = area.X + split + (area.Width - split - width) / 2;
        ui.DrawTextAligned(new(left, top, width, 22), GalleryText.Get("Texture data"), new(231, 242, 255));
        for (int i = 0; i < rows; i++)
            DrawBar(ui, new(left, top + 24 + i * spacing, width, spacing - 2),
                _labels[i], _sizes[i], _sizes[0], i == (int)_active);
        if (!_dirty) return;
        _dirty = false;
        string actual = ui.TextureFeatures.MaterialMaps ? _labels[(int)_active] : GalleryText.Get("RGBA8 base color");
        string requested = _mode == Mode.Device ? GalleryText.Get("Device format") : _labels[(int)_mode];
        var route = _active != _mode || !ui.TextureFeatures.MaterialMaps
            ? GalleryText.Format("{0} selected · rendered as {1} · {2} KiB", requested, actual, TextureBytes / 1024)
            : _active == Mode.Rgba ? $"RGBA8 · {TextureBytes / 1024} KiB"
            : GalleryText.Format("{0} · {1} KiB · {2:F1}% less than RGBA8", actual, TextureBytes / 1024,
                100d * (1 - TextureBytes / (double)_sizes[0]));
        if (_failed && _active == Mode.Rgba && _mode != Mode.Rgba) route += " · " + GalleryText.Get("Could not load the device format");
        if (_material!.IsNeural)
            route += " · " + GalleryText.Format("Decoder {0} B", _source!.Decoder.ModelBytes);
        var reading = _timing.Length == 0 ? route : route + " · " + _timing;
        if (Status.Length != 0 && Status != reading) ui.RequestFrameAt(ui.GetTime());
        Status = reading;
    }
}
