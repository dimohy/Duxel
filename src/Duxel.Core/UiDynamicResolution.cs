namespace Duxel.Core;

/// <summary>
/// Converts a sustained frame-time error into a scale for UiMeshPostEffects.RenderScale.
/// Keep one controller per continuous scene and call Reset after a pause or a camera cut.
/// </summary>
public sealed class UiDynamicResolution
{
    private const int Full = 16;
    private readonly double _budget;
    private readonly int _minimum;
    private int _step = Full, _over, _under;
    private ulong _lastFrame;

    public UiDynamicResolution(double targetFramesPerSecond = 60, float minimumScale = .5f)
    {
        if (!double.IsFinite(targetFramesPerSecond) || targetFramesPerSecond <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetFramesPerSecond));
        if (minimumScale is not (>= .5f and <= 1f))
            throw new ArgumentOutOfRangeException(nameof(minimumScale));
        _budget = 1 / targetFramesPerSecond;
        _minimum = (int)MathF.Ceiling(minimumScale * Full);
    }

    public float Scale => _step / (float)Full;

    public void Reset()
    {
        _step = Full;
        _over = _under = 0;
        _lastFrame = 0;
    }

    /// <summary>Prefer GPU time. Without timestamps, use presentation cadence only for continuously animated frames.</summary>
    public float Update(in UiRendererFrameMetrics frame)
    {
        if (frame.PresentationReused || frame.MeshDrawCalls == 0 || frame.PresentationSequence == _lastFrame)
            return Scale;
        _lastFrame = frame.PresentationSequence;
        if (frame.GpuRenderMicroseconds > 0)
            return Observe(frame.GpuRenderMicroseconds / 1_000_000d, cadence: false);
        return Observe(frame.PresentationIntervalSeconds, cadence: true);
    }

    /// <summary>Use an application-provided GPU duration when one is available.</summary>
    public float Update(TimeSpan gpuTime) => Observe(gpuTime.TotalSeconds, cadence: false);

    private float Observe(double seconds, bool cadence)
    {
        if (!double.IsFinite(seconds) || seconds <= 0 || seconds > Math.Max(.25, _budget * 4))
        {
            _over = _under = 0;
            return Scale;
        }
        // Quantize to sixteenths. React to sustained overload quickly, restore detail more slowly.
        // A frame paced by vsync can meet the budget without reporting any spare time.
        double load = seconds / _budget;
        _over = load > (cadence ? 1.18 : 1.04) && _step > _minimum ? _over + 1 : 0;
        _under = load < (cadence ? 1.06 : .78) && _step < Full ? _under + 1 : 0;
        if (_over >= 8)
        {
            _step = Math.Max(_minimum, _step - (load >= 1.5 ? 2 : 1));
            _over = 0;
        }
        else if (_under >= 48)
        {
            _step++;
            _under = 0;
        }
        return Scale;
    }
}
