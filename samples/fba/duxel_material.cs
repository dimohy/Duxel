#!/usr/bin/env dotnet
#:property TargetFramework=net11.0
#:property DuxelHost=$([System.String]::Copy('$(OS)').Replace('Windows_NT','Windows').Replace('Unix','Linux'))
#:include Host/$(DuxelHost).cs
#:include ../Shared/MaterialSphere.cs
#:project ../../src/Duxel.Core/Duxel.Core.csproj
#:project ../../src/Duxel.App/Duxel.App.csproj
#:project ../../src/Duxel.$(DuxelHost).App/Duxel.$(DuxelHost).App.csproj

using System.Numerics;
using Duxel.App;
using Duxel.Core;
using Duxel.Samples;

string? input = null, capturePath = null;
var mode = UiTsncMode.Blocks;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--inline": mode = UiTsncMode.Inline; break;
        case "--decoded": mode = UiTsncMode.Decoded; break;
        case "--capture" when i + 1 < args.Length: capturePath = args[++i]; break;
        default:
            if (input != null || !File.Exists(args[i]))
                throw new ArgumentException("Expected [material.tsnc] [--inline | --decoded] [--capture new.png]");
            input = args[i];
            break;
    }
}
if (input == null && mode != UiTsncMode.Blocks) throw new ArgumentException("Provide a TSNC file for this mode.");
if (capturePath != null && File.Exists(capturePath)) throw new IOException("Choose a new PNG file.");

using var lifetime = new CancellationTokenSource();
var capture = new DuxelFrameCapture();
var screen = new MaterialPreview(input, mode, capture, capturePath, lifetime.Token);
try
{
    DesktopSampleHost.Run(DuxelApp.Options(screen, "Duxel   /   Material preview", 880, 760)
        with { Frame = new() { Capture = capture } });
}
finally { lifetime.Cancel(); }

sealed class MaterialPreview(string? input, UiTsncMode mode, DuxelFrameCapture capture, string? capturePath,
    CancellationToken token) : UiScreen
{
    private readonly MaterialSphere _sphere = new();
    private Task<UiPreparedMaterial>? _loading;
    private UiMeshMaterial? _material;
    private UiMeshShader _shader;
    private string _status = "Preparing material...";
    private bool _requested;

    public override void Render(UiImmediateContext ui)
    {
        if (!ui.IsPresentationPass) return;
        var size = ui.GetMainViewport().Size;
        float w = size.X, h = size.Y;
        var draw = ui.GetWindowDrawList();
        draw.AddRectFilled(new(0, 0, w, h), new(16, 23, 34), ui.WhiteTextureId);
        if (_material == null)
        {
            var features = ui.TextureFeatures;
            _loading ??= Task.Run(() => input == null
                ? Glaze(features, token)
                : UiTsncTextureSet.Read(File.ReadAllBytes(input)).Prepare(features, mode, useDiskCache: true, token), token);
            if (_loading.IsCompleted)
            {
                var ready = _loading.GetAwaiter().GetResult();
                _material = ready.Upload(ui);
                _status = ready.Mode switch
                {
                    UiTsncMode.Blocks => "BC1  /  BC5  /  BC1" + (ready.CacheHit ? "    (cached)" : ""),
                    UiTsncMode.Inline => "TSNC    /    Inline",
                    _ => features.MaterialMaps ? "RGBA8" : "RGBA8    /    Base color"
                };
                Console.WriteLine(_status);
                _loading = null; // the draw binding does not keep the source pixels alive
            }
            else ui.RequestFrameAt(ui.GetTime() + 1d / 60);
        }

        var mint = new UiColor(110, 228, 198);
        var white = new UiColor(230, 239, 246);
        ui.DrawTextAligned(new(24, 17, w - 48, 34), input == null ? "Celadon" : Path.GetFileNameWithoutExtension(input),
            white, fontSize: 23);
        ui.DrawTextAligned(new(24, 52, w - 48, 24), _status, mint, fontSize: 15);
        if (_material == null || w <= 48 || h <= 150) return;

        if (ui.IsKeyPressed(UiKey.Space, false) || ui.IsMouseClicked(0))
            _shader = _shader switch { UiMeshShader.Lit => UiMeshShader.Unlit, UiMeshShader.Unlit => UiMeshShader.Normals, _ => UiMeshShader.Lit };

        var mouse = ui.GetMousePos();
        var light = capturePath == null && mouse.X >= 0 && mouse.Y >= 0 && mouse.X < w && mouse.Y < h
            ? new Vector3(3 * (mouse.X / w - .5f), 3 * (.5f - mouse.Y / h), .75f)
            : new Vector3(-.65f, .7f, 1);
        float side = Math.Min(w - 32, h - 139);
        var viewport = new UiRect((w - side) / 2, 77 + (h - 139 - side) / 2, side, side);
        _sphere.Draw(ui, viewport, light, _shader, _material);
        ui.DrawTextAligned(new(24, h - 54, w - 48, 25), _shader.ToString(), mint, UiItemHorizontalAlign.Center, fontSize: 16);
        ui.DrawTextAligned(new(24, h - 30, w - 48, 24), "Move to relight     /     Click or press Space to change view",
            white, UiItemHorizontalAlign.Center, fontSize: 14);
        if (capturePath != null && !_requested)
            _requested = capture.Request(frame => { DuxelFrameCapture.SavePng(capturePath, frame); DuxelApp.Exit(); });
    }

    // A procedural test material, so no downloads or SDK are required.
    private static UiPreparedMaterial Glaze(UiTextureFeatures features, CancellationToken token)
    {
        const int w = 2048, h = 1024;
        var color = new byte[w * h * 4];
        var normal = new byte[color.Length];
        var arm = new byte[color.Length];
        for (int y = 0; y < h; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x = 0; x < w; x++)
            {
                float u = MathF.Tau * x / w, v = MathF.PI * y / h;
                float phase = 28 * v + 3.5f * MathF.Sin(5 * u + 3 * v) * MathF.Sin(v);
                float ridge = .5f + .5f * MathF.Cos(phase);
                float gold = Math.Clamp((ridge - .928f) * 19, 0, 1);
                int i = (y * w + x) * 4;
                var glaze = Vector3.Lerp(new(22, 89, 99), new(57, 183, 168), ridge);
                var rgb = Vector3.Lerp(glaze, new(245, 181, 84), gold);
                color[i] = (byte)rgb.X;
                color[i + 1] = (byte)rgb.Y;
                color[i + 2] = (byte)rgb.Z;
                normal[i] = (byte)(128 + 28 * MathF.Sin(phase) * MathF.Cos(5 * u + 3 * v));
                normal[i + 1] = (byte)(128 + 48 * MathF.Sin(phase));
                normal[i + 2] = 255;
                arm[i] = (byte)(165 + 90 * ridge);
                arm[i + 1] = (byte)(86 - 38 * gold);
                arm[i + 2] = (byte)(128 * gold);
                color[i + 3] = normal[i + 3] = arm[i + 3] = 255;
            }
        }
        return UiPreparedMaterial.FromMaps(features, new(w, h, color), new(w, h, normal), new(w, h, arm), token);
    }
}
