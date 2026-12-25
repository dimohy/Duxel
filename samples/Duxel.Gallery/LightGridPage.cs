using Duxel.Core;
using Duxel.Samples;

namespace Duxel.Gallery;

internal sealed class LightGridPage : RenderLabPage
{
    internal const string PageTitle = "Light grid";
    public override string Title => PageTitle;
    public override string Description => "Light a yard with lanterns while the evening comes.";
    protected override string ComparisonSteps =>
        "Click the ground to place a lantern and read how many bytes of light it sends to the GPU. Click a lantern to take it away. Drag to look around. Change the time of day, which sends no light at all. Then switch the grid off to compare.";
    protected override string DuxelAdvantage =>
        "The grid keeps the light of the lanterns and the view of the sky in cells of half a block. A new lantern sends only the cells around it. Dusk changes a few values of the frame and sends no cell. The blocks keep their plain colors.";
    protected override string ApiNotes => GalleryText.Get(
        "Your app spreads the light through the cells and stores it with UiLightGrid.Write. UiLayer3D.LightGrid applies it with the strengths and colors of the frame.");
    internal override string SceneSource => nameof(LanternYard);
    protected override string Settings => GalleryText.Format("Light grid {0} · shadows {1} · roof {2}",
        OnOff(_grid), OnOff(_shadows), OnOff(_roof));

    protected override float SceneShare => .62f;
    private const float FirstYaw = .6f, FirstElevation = .5f;
    private LanternYard? _yard;
    private float _yaw = FirstYaw, _elevation = FirstElevation, _hour = 17.7f;
    private bool _grid = true, _shadows = true, _roof = true, _passing, _dragged;
    private UiVector2 _press, _previous;
    private double _last;
    private long _sent;
    private (int Minutes, int Lanterns, long Sent, long Now, double Gpu) _status;
    internal float Hour => _hour;
    internal float Yaw => _yaw;
    internal float Elevation => _elevation;
    internal int Lanterns => _yard?.Lanterns ?? 0;
    internal long SentBytes => _sent;

    protected override UiWidget[] Controls()
    {
        var time = Fluent.Slider(GalleryText.Get("Time of day"), new UiBinding<float>(() => _hour, value => _hour = value), 0, 24, .1f);
        time.Options = time.Options with { ShowStepMarkers = false, CoalescePointerMoves = true };
        time.Size = new(190, 32);
        return [Dux.Row(new(Spacing: 4, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Fluent.Body1(GalleryText.Get("Time of day")), time),
            Switch(GalleryText.Get("Let time pass"), () => _passing, value => _passing = value),
            Switch(GalleryText.Get("Light grid"), () => _grid, value => _grid = value),
            Switch(GalleryText.Get("Cast shadows"), () => _shadows, value => _shadows = value),
            Switch(GalleryText.Get("Roof"), () => _roof, value => _roof = value),
            Button(GalleryText.Get("Add lantern"), () => _yard?.AddLantern()),
            Button(GalleryText.Get("Remove lanterns"), () => _yard?.RemoveLanterns()),
            Button(GalleryText.Get("Reset camera"), () => (_yaw, _elevation) = (FirstYaw, FirstElevation))];
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var yard = _yard ??= new();
        var drag = ui.CaptureLeftPointer("light-grid/orbit", area, coalesceMoves: _dragged);
        var pointer = ui.GetMousePos();
        if (drag.Pressed) (_press, _previous, _dragged) = (pointer, pointer, false);
        if (drag.Held || drag.Released)
        {
            // A hand that clicks may shake a little.
            _dragged |= MathF.Abs(pointer.X - _press.X) >= 4 || MathF.Abs(pointer.Y - _press.Y) >= 4;
            if (_dragged)
            {
                _yaw -= (pointer.X - _previous.X) * .011f;
                _elevation = Math.Clamp(_elevation + (pointer.Y - _previous.Y) * .01f, .08f, 1.3f);
                _previous = pointer;
                ui.SetMouseCursor(UiMouseCursor.ResizeAll);
            }
            else if (drag.Released) yard.Click(area, _yaw, _elevation, pointer);
        }
        if (!drag.Held) _dragged = false;
        if (!ui.IsPresentationPass) return;

        double now = ui.GetTime();
        if (_passing)
        {
            // An hour passes in a second.
            _hour = (_hour + (float)Math.Clamp(now - _last, 0, .05)) % 24;
            ui.RequestFrameAt(now + 1d / 60);
        }
        _last = now;
        MeasureGpu(ui, _passing);
        yard.Draw(ui, area, _yaw, _elevation, _hour, _grid, _shadows, _roof);

        // The renderer reports what the frame before this one sent.
        long bytes = (long)ui.GetRendererFrameMetrics().MeshLightUploadBytes;
        if (bytes > 0) _sent = bytes;
        var status = ((int)(_hour * 6) * 10, yard.Lanterns, _sent, bytes, GpuMilliseconds);
        if (_status == status) return;
        // The next frame reports the upload of this one and gives the new line its size.
        ui.RequestFrameAt(now);
        _status = status;
        Status = FormattableString.Invariant($"{status.Item1 / 60 % 24:00}:{status.Item1 % 60:00} · ") +
            GalleryText.Format("{0} lanterns · last upload {1:N0} bytes · this frame {2:N0} bytes", yard.Lanterns, _sent, bytes) +
            (GpuMilliseconds > 0 ? FormattableString.Invariant($" · GPU {GpuMilliseconds:0.00} ms") : "");
    }

    public override void Dispose()
    {
        _yard?.Dispose();
        base.Dispose();
    }
}
