using System.Numerics;
using Duxel.Core;
using Duxel.Game;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class WindpostPage : RenderLabPage
{
    internal const string PageTitle = "Windpost 3D";
    public override string Title => PageTitle;
    public override string Description => "Explore a 3D game scene with depth testing, lighting and GPU instancing.";
    protected override string ComparisonSteps =>
        "Drag to orbit the windmill. Pause the blades and compare shadows, lighting and 3D scales. While they turn, read the GPU time and try 30 FPS or the adaptive scale. Controls and text stay at full resolution.";
    protected override string DuxelAdvantage =>
        "The Gallery and Game Studio share the Windpost landscape. A batch draws copies of a mesh with different transforms and colors. Depth testing keeps nearer surfaces in front.";
    protected override string ApiNotes => GalleryText.Get("SubmitMeshBuffer reuses instance data. RenderScale changes only the 3D color and depth buffers. UiDynamicResolution uses GPU time when available and frame intervals otherwise.");
    internal override string SceneSource => nameof(WindpostScene);
    protected override string ApiSource => nameof(MeshBatch);
    protected override string Settings => GalleryText.Format("More islands {0} · shadows {1} · light {2} · post-processing {3} · normals {4}",
        OnOff(_more), OnOff(_effects.Shadows), OnOff(_effects.PointIntensity > 0), OnOff(_effects.PostProcessing), OnOff(_normals));

    private readonly WindpostScene _scene = new();
    private float _yaw = .33f, _elevation = .32f;
    private SceneEffects _effects = SceneEffects.Default;
    private bool _normals, _more = true, _playing = true;
    private UiVector2 _previous;
    private double? _last;
    private float _time;
    private (int Instances, int Draws, long Triangles, float Scale, long Pixels, double Gpu) _status;
    private UiDynamicResolution _adaptive = new();
    private bool _automatic, _hasTarget, _limited;
    private float _scale = 1;
    private double _gpu, _gpuTotal, _gpuSince;
    private int _gpuFrames;

    private void SetScale(float scale, bool automatic = false)
    {
        _scale = scale;
        _automatic = automatic;
        _adaptive.Reset();
    }
    internal int InstanceCount => _scene.Batch.Submitted;
    internal int Batches => _scene.Batch.DrawCalls;
    internal float Yaw => _yaw;
    internal bool ShowNormals => _normals;
    internal Lighting3D Lighting => _scene.Batch.Lighting;
    /// <summary>The Gallery limits the window to this rate while the page is open.</summary>
    internal int TargetFrameRate => _limited ? 30 : 0;

    protected override UiWidget[] Controls() =>
        [Switch(GalleryText.Get("More islands"), () => _more, v => _more = v),
         Switch(GalleryText.Get("Cast shadows"), () => _effects.Shadows, v => _effects = _effects with { Shadows = v }),
         Switch(GalleryText.Get("Point light"), () => _effects.PointIntensity > 0,
             v => _effects = _effects with { PointIntensity = v ? SceneEffects.Default.PointIntensity : 0 }),
         Switch(GalleryText.Get("Post-processing"), () => _effects.PostProcessing,
             v => _effects = _effects with { PostProcessing = v }),
         Switch(GalleryText.Get("Show normals"), () => _normals, v => { _normals = v; _adaptive.Reset(); }),
         Switch(GalleryText.Get("Turn windmill"), () => _playing, v => { _playing = v; _last = null; _adaptive.Reset(); }),
         Button(GalleryText.Get("Reset camera"), () => { _yaw = .33f; _elevation = .32f; }),
         Button("3D 100%", () => SetScale(1)), Button("3D 75%", () => SetScale(.75f)),
         Button("3D 50%", () => SetScale(.5f)),
         Switch(GalleryText.Get("Adaptive 3D"), () => _automatic, value => SetScale(1, value)),
         Switch(GalleryText.Get("Limit to 30 FPS"), () => _limited, value => { _limited = value; _adaptive = new(value ? 30 : 60); })];

    /// <summary>Average the GPU time over half a second, so that the reading below the scene stays legible.</summary>
    private void MeasureGpu(double now, double microseconds)
    {
        if (microseconds > 0)
        {
            _gpuTotal += microseconds;
            _gpuFrames++;
        }
        if (now - _gpuSince < .5) return;
        _gpu = _gpuFrames == 0 ? 0 : Math.Round(_gpuTotal / _gpuFrames / 1000, 2);
        _gpuTotal = 0;
        _gpuFrames = 0;
        _gpuSince = now;
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var drag = ui.CaptureLeftPointer("windpost/orbit", area, coalesceMoves: true);
        var pointer = ui.GetMousePos();
        if (drag.Pressed) _previous = pointer;
        if (drag.Held || drag.Released)
        {
            _yaw -= (pointer.X - _previous.X) * .011f;
            _elevation = Math.Clamp(_elevation + (pointer.Y - _previous.Y) * .01f, -.1f, 1.3f);
            _previous = pointer;
            ui.SetMouseCursor(UiMouseCursor.ResizeAll);
        }
        if (!ui.IsPresentationPass) return;
        double now = ui.GetTime();
        var metrics = ui.GetRendererFrameMetrics();
        if (_automatic && _playing && !_normals)
        {
            if (_last is not null && now - _last > .25) _adaptive.Reset();
            _scale = _adaptive.Update(metrics);
        }
        if (_playing)
        {
            _time += (float)Math.Clamp(now - (_last ?? now), 0, .05);
            MeasureGpu(now, metrics.GpuRenderMicroseconds);
            ui.RequestGpuTiming();
            ui.RequestFrameAt(now + 1d / 60);
        }
        else _gpu = 0;
        _last = now;
        float distance = 15 * Math.Max(1, area.Height / area.Width);
        var eye = Vector3.Transform(new Vector3(0, 0, distance), Matrix4x4.CreateFromYawPitchRoll(_yaw, -_elevation, 0));
        var center = new Vector3(0, .35f, 0);
        var camera = Camera3D.Perspective(area, eye + center, center, .96f);
        var lighting = WindpostScene.Lighting(camera, _time, _effects);
        lighting = lighting with { PostEffects = lighting.PostEffects with { RenderScale = _scale } };
        _scene.Begin(ui, camera, _time, lighting, normals: _normals, horizon: false);
        _scene.Draw(WindpostProp.Mill, Matrix4x4.Identity);
        _scene.Draw(WindpostProp.Balloon, Matrix4x4.CreateTranslation(-5.8f, 3.4f, 1.3f));
        if (_more)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = i * MathF.Tau / 16;
                float radius = i % 2 == 0 ? 12 : 22;
                float level = (i % 2 == 0 ? -4.7f : -3.3f) + MathF.Sin(5 * a) * 1.2f;
                var world = Matrix4x4.CreateScale(i % 2 == 0 ? .72f : 1.12f) *
                    Matrix4x4.CreateTranslation(MathF.Cos(a) * radius, level, MathF.Sin(a) * radius);
                _scene.Draw(i % 3 == 0 ? WindpostProp.Port : WindpostProp.Grove, world, i);
            }
        }
        _scene.End(ui, "render-lab/windpost");
        // Normal visualization bypasses post-processing. Never pair a new scale with the previous target size.
        var post = Lighting.PostEffects;
        var scale = post.RenderScale;
        bool changing = scale != _status.Scale || post.Enabled != _hasTarget;
        _hasTarget = post.Enabled;
        if (changing) ui.RequestFrameAt(now);
        long pixels = !post.Enabled ? 0 : changing ? -1 : metrics.MeshDrawCalls > 0 ? metrics.MeshColorPixels : _status.Pixels;
        var status = (InstanceCount, Batches, _scene.Batch.Triangles, scale, pixels, _gpu);
        if (_status == status) return;
        _status = status;
        string size = pixels switch
        {
            < 0 => $"3D {scale * 100:0.##}%",
            0 => GalleryText.Format("3D {0:0.#}% · direct rendering", scale * 100),
            _ => GalleryText.Format("3D {0:0.#}% · {1:N0} color pixels", scale * 100, pixels)
        };
        Status = size + " · " + GalleryText.Format("{0} instances · {1} batches · {2} triangles",
            InstanceCount, Batches, _scene.Batch.Triangles) + (_gpu > 0 ? FormattableString.Invariant($" · GPU {_gpu:0.00} ms") : "");
    }
}
