using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed class GlassSweepControl : UiControlWidget
{
    private readonly GlassSweepController _controller;
    private readonly GlassAppearance _style;
    private UiRect _viewport;
    private UiBackdropSnapshot? _snapshot;
    private Task? _task;
    private Func<Task>? _change;
    private Func<float>? _progress;
    private GlassSweepOptions _options = new();
    private GlassSweepTuning _tune = Glass.Sweep;
    private GlassWave? _wave;
    private bool _warm, _pulled, _prepared;
    private double _time = double.NaN, _last = double.NaN;
    private float _pull, _startPull, _snapFrom;
    private int _frame = -1;
    private uint _lease;
    internal uint Lease => _lease;
    internal bool KeepsControl => _controller.IsPlaying && _options.From == GlassSide.Center && !_options.CrossControl;
    internal bool CanSweep
    {
        get; private set;
    }
    internal GlassSweepPhase Phase
    {
        get; private set;
    }

    internal GlassSweepControl(GlassSweepController controller, bool reduced)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        if (controller.Host != null)
            throw new InvalidOperationException("The sweep controller already has a host.");
        controller.Host = this;
        _style = new(ReducedMotion: reduced);
    }

    protected override UiVector2 MeasureContent(UiControlContext context) => default;
    internal Action? Warm()
    {
        if (!CanSweep || Phase != GlassSweepPhase.Idle)
            return null;
        _warm = true;
        RequestFrame();
        var lease = ++_lease;
        return () => { if (_lease == lease) _warm = false; };
    }
    internal Action? Pull(UiRect slider, Func<float> progress, GlassSide from)
    {
        if (!CanSweep || Phase != GlassSweepPhase.Idle)
            return null;
        _options = Glass.SweepFrom(slider, _viewport, from, true);
        _tune = Glass.Sweep;
        _progress = progress;
        _last = double.NaN;
        Transition(GlassSweepPhase.Pulling);
        var lease = ++_lease;
        return () =>
        {
            if (lease == _lease && Phase == GlassSweepPhase.Pulling)
                Transition(GlassSweepPhase.Releasing);
        };
    }
    internal bool Start(Func<Task> change, Task work, GlassSweepOptions options)
    {
        if (!CanSweep || _controller.IsPlaying)
            return false;
        var profile = options.Tune ?? Glass.Sweep;
        profile.Validate();
        var from = options.From == GlassSide.Auto ? profile.From : options.From;
        static bool Valid(UiRect r) => float.IsFinite(r.X) && float.IsFinite(r.Y) &&
            float.IsFinite(r.Width) && r.Width >= 0 && float.IsFinite(r.Height) && r.Height >= 0;
        if (from is <= GlassSide.Auto or > GlassSide.Center || options.Colors is { Length: not 4 } ||
            options.At is { } at && (!float.IsFinite(at.X) || !float.IsFinite(at.Y)) ||
            options.Span is { } span && (!float.IsFinite(span) || span <= 0) ||
            options.Above < 0 || !float.IsFinite(options.Above) ||
            options.Keep is { } keep && !Valid(keep) || options.Under is { } under && !Valid(under))
            throw new ArgumentOutOfRangeException(nameof(options));
        var mid = Mid(_viewport);
        var basis = Glass.SweepFrom(options.Keep ?? new UiRect(mid.X, mid.Y, 0, 0), _viewport, from, above: options.Above);
        var resolved = options with
        {
            From = from,
            Colors = options.Colors ?? profile.Colors,
            At = options.At ?? basis.At,
            Above = basis.Above,
            Span = options.Span ?? basis.Span,
            Under = options.CrossControl ? null : options.Under ?? options.Keep,
            Tune = profile
        };
        bool pulling = Phase == GlassSweepPhase.Pulling;
        _wave = new GlassWave(_viewport, resolved, pulling);
        _pulled = pulling;
        _startPull = _pull;
        _last = double.NaN;
        _options = resolved;
        _tune = profile;
        _change = change;
        _progress = null;
        _lease++;
        _warm = false;
        Transition(GlassSweepPhase.Waiting);
        Watch(work);
        return true;
    }
    private void Watch(Task task)
    {
        _task = task;
        if (task.IsCompleted)
        {
            if (task.IsFaulted)
                _ = task.Exception;
            return;
        }
        task.ConfigureAwait(false).GetAwaiter().OnCompleted(() =>
        {
            if (task.IsFaulted)
                _ = task.Exception;
            RequestFrame();
        });
    }
    private void Transition(GlassSweepPhase phase)
    {
        Phase = phase;
        _time = double.NaN;
        RequestFrame();
    }
    internal void Stop()
    {
        _task = null;
        _change = null;
        _progress = null;
        _snapshot = null;
        _wave = null;
        _pull = _startPull = 0;
        _warm = _pulled = false;
        _lease++;
        _options = new();
        Transition(GlassSweepPhase.Idle);
    }

    protected override void RenderControl(UiImmediateContext ui)
    {
        var c = new UiControlContext(ui);
        var r = ui.GetOverlayViewport();
        var motion = new GlassMotion(c, _style, r);
        CanSweep = !motion.Reduced && ui.SupportsBackdropFilters && ui.IsHostWindowActive && r.Width > 0 && r.Height > 0;
        // Give the browser time to compile the wave while the host is idle.
        if (CanSweep && !_prepared)
            _prepared = ui.TryPrepareBackdropFilter(GlassPageEffect.WaveShader);
        bool resized = _viewport != r;
        _viewport = r;
        if (Phase == GlassSweepPhase.Idle && !_warm)
            return;
        if (!CanSweep || resized)
        {
            if (Phase is (GlassSweepPhase.Waiting or GlassSweepPhase.Capturing) && _task is { } work)
            {
                if (!work.IsCompleted)
                    return;
                if (work.IsCompletedSuccessfully)
                    Change();
                else
                    Fail(work);
            }
            if (Phase == GlassSweepPhase.Changing && _task is { } changing && !changing.IsCompleted)
                return;
            if (Phase == GlassSweepPhase.Changing && _task is { IsCompletedSuccessfully: false } missed)
                Fail(missed);
            Stop();
            return;
        }
        using var portal = ui.BeginOverlayPaint();
        if (_warm && c.IsPresentationPass)
        {
            if (!_prepared)
                GlassPageEffect.Warm(c);
            _warm = false;
        }
        if (Phase == GlassSweepPhase.Idle)
            return;
        if (double.IsNaN(_time))
            _time = motion.Now;
        var elapsed = (float)(motion.Now - _time);
        switch (Phase)
        {
            case GlassSweepPhase.Pulling:
                float value = _progress!();
                if (!float.IsFinite(value))
                {
                    Stop();
                    throw new InvalidOperationException("Sweep progress must be finite.");
                }
                _pull = _tune.Drag * MathF.Pow(Math.Clamp(value, 0, 1), _tune.DragCurve);
                if (_tune.Warm > 0 && elapsed * 1000 >= _tune.Warm && _pull == 0 && c.IsPresentationPass && double.IsNaN(_last))
                {
                    if (!_prepared)
                        GlassPageEffect.Warm(c);
                    _last = motion.Now;
                }
                Lean(c, _pull);
                motion.Again();
                break;
            case GlassSweepPhase.Releasing:
                float remaining = _tune.LetGo == 0 ? 0 : 1 - Math.Clamp(elapsed * 1000 / _tune.LetGo, 0, 1);
                if (remaining <= 0)
                {
                    Stop();
                    return;
                }
                Lean(c, _pull * remaining * remaining);
                motion.Again();
                break;
            case GlassSweepPhase.Waiting:
                if (_task is { IsCompleted: true, IsCompletedSuccessfully: false } failed)
                {
                    Fail(failed);
                    return;
                }
                bool gather = _pulled || _tune.Look == GlassSweepLook.Band;
                if (double.IsNaN(_last))
                {
                    if (gather)
                    {
                        float duration = (float)_tune.Gather + _tune.Beat;
                        float f = duration == 0 ? 1 : Math.Min(1, elapsed * 1000 / duration);
                        _pull = _startPull + Math.Max(0, _tune.Hold - _startPull) * GlassMotion.Smooth(f) * f;
                        if (f < 1 || _task is not { IsCompletedSuccessfully: true })
                        {
                            Lean(c, _pull);
                            if (f < 1)
                                motion.Again();
                            return;
                        }
                    }
                    if (_task is not { IsCompletedSuccessfully: true })
                        return;
                    _last = motion.Now;
                    _snapFrom = _pull;
                }
                if (gather)
                {
                    float top = Math.Max(_tune.Strike, _snapFrom);
                    float snap = top <= 0 ? 0 : _tune.Snap * (1 - _snapFrom / top);
                    float t = snap <= 0 ? 1 : Math.Min(1, (float)(motion.Now - _last) * 1000 / snap);
                    _pull = top - (top - _snapFrom) * MathF.Pow(1 - t, 3);
                    if (t < 1)
                    {
                        Lean(c, _pull);
                        motion.Again();
                        return;
                    }
                }
                else if (motion.Now - _last < _tune.Beat * .001)
                {
                    c.RequestFrameAt(_last + _tune.Beat * .001);
                    return;
                }
                if (!c.IsPresentationPass)
                {
                    motion.Again();
                    return;
                }
                _snapshot = new();
                _frame = ui.GetFrameCount();
                Transition(GlassSweepPhase.Capturing);
                _wave!.Freeze(c, _snapshot);
                break;
            case GlassSweepPhase.Capturing:
                if (ui.GetFrameCount() == _frame)
                {
                    _wave!.Freeze(c, _snapshot!);
                    return;
                }
                Change();
                if (Phase != GlassSweepPhase.Changing)
                    return;
                _time = motion.Now;
                elapsed = 0;
                goto case GlassSweepPhase.Changing;
            case GlassSweepPhase.Changing:
                if (elapsed >= .2f)
                    _snapshot = null;
                if (_task is not { IsCompleted: true } turn)
                {
                    if (_snapshot != null)
                    {
                        _wave!.Freeze(c, _snapshot);
                        motion.Again();
                    }
                    return;
                }
                if (!turn.IsCompletedSuccessfully)
                {
                    Fail(turn);
                    return;
                }
                Transition(GlassSweepPhase.Playing);
                _time = motion.Now;
                _frame = ui.GetFrameCount();
                elapsed = 0;
                goto case GlassSweepPhase.Playing;
            case GlassSweepPhase.Playing:
                if (elapsed >= _wave!.Duration || ui.GetFrameCount() != _frame &&
                    (ui.IsMouseClicked(0) || ui.GetMouseWheel() != 0 || ui.HasNewKeyPress))
                {
                    Stop();
                    return;
                }
                _wave.Render(c, _snapshot, elapsed);
                motion.Again();
                break;
        }
    }

    private void Lean(UiControlContext c, float amount)
    {
        if (amount <= 0)
            return;
        GlassPageEffect.Lean(c, _viewport, _options, amount, amount * _tune.DragHaze,
            _tune.Sink * Math.Max(0, amount - _startPull), _tune.Dusk * Math.Min(1, amount));
    }
    private void Change()
    {
        var change = _change!;
        _change = null;
        Transition(GlassSweepPhase.Changing);
        Watch(Invoke(change));
        static async Task Invoke(Func<Task> action) => await action().ConfigureAwait(false);
    }
    private void Fail(Task task)
    {
        var failure = task.Exception?.GetBaseException() ?? new TaskCanceledException(task);
        var report = _options.OnError;
        bool work = Phase == GlassSweepPhase.Waiting;
        if (_pull > 0)
            Transition(GlassSweepPhase.Releasing);
        else
            Stop();
        if (report != null)
            report(failure);
        else if (!work && failure is not OperationCanceledException)
            task.GetAwaiter().GetResult();
    }

    private protected override void ReleaseOwnedResources()
    {
        Stop();
        _controller.Host = null;
        base.ReleaseOwnedResources();
    }
}
