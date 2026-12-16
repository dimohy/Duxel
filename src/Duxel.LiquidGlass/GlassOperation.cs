using Duxel.Core;

namespace Duxel.LiquidGlass;

internal enum OperationPhase
{
    Idle, Pending, Succeeded, Failed
}

/// <summary>Poll completions on the rendering thread. A reset detaches the old result, including errors.</summary>
internal sealed class GlassOperation
{
    private Task? _task;
    private Func<Task>? _fallback;
    private Action? _wake;
    private GlassSweepControl? _host;
    private uint _lease;
    private GlassSweepControl? Sweep => _host is { } host && host.Lease == _lease ? host : null;
    private int? _generation;
    private bool _announce;
    internal OperationPhase Phase
    {
        get; private set;
    }
    internal bool Pending => Phase == OperationPhase.Pending;
    internal bool Completed => Phase == OperationPhase.Succeeded;
    internal bool Locked => Pending || Completed;
    internal double Since
    {
        get; private set;
    }

    internal string Label(string label, string? pending, string? success, string? error) => Phase switch
    {
        OperationPhase.Pending => pending ?? label,
        OperationPhase.Succeeded => success ?? label,
        OperationPhase.Failed => error ?? label,
        _ => label
    };

    internal void Start(Func<Task> work, Action wake, double now)
    {
        if (Locked)
            return;
        Since = now;
        Phase = OperationPhase.Pending;
        _announce = true;
        _wake = wake;
        Watch(Execute(work), wake);
    }

    private void Watch(Task current, Action wake)
    {
        _task = current;
        // Always observe an error, even when reset or disposal discards the result.
        current.ConfigureAwait(false).GetAwaiter().OnCompleted(() =>
        {
            if (current.IsFaulted)
                _ = current.Exception;
            wake();
        });
    }

    internal void AttachSweep(UiControlContext c, UiRect bounds, GlassActionSweep? turn, bool cross,
        bool slide = false)
    {
        if (turn == null || _task == null)
            return;
        _host = null;
        var control = c.Immediate.WidgetScreenBounds(bounds);
        var options = Glass.SweepFrom(control, c.Immediate.GetOverlayViewport(), turn.From, slide, turn.Above)
            with
        {
            Colors = turn.Colors,
            Tune = turn.Tune,
            CrossControl = cross
        };
        if (!turn.Controller.SweepPage(turn.Change, _task, options))
            _fallback = turn.Change;
        else
        {
            _host = turn.Controller.Host!;
            _lease = _host.Lease;
        }
    }

    // Keep the launching control out of both page captures. Its own animation keeps
    // advancing while the previous page gives way to the new one behind it.
    internal UiImmediateContext.OverlayPaintScope KeepAboveWave(UiImmediateContext ui, scoped ref UiRect bounds)
    {
        if (Sweep?.KeepsControl != true)
            return default;
        bounds = ui.WidgetScreenBounds(bounds);
        return ui.BeginOverlayPaint(aboveOverlay: true);
    }

    private static async Task Execute(Func<Task> action) => await action().ConfigureAwait(false);

    internal void Reset()
    {
        // A retired launcher can cancel only its own pending change. The host
        // can already be displaying the new page or running a different action.
        if (Sweep is { Phase: GlassSweepPhase.Waiting or GlassSweepPhase.Capturing } waiting)
            waiting.Stop();
        _task = null;
        _fallback = null;
        _wake = null;
        _host = null;
        Phase = OperationPhase.Idle;
        _announce = false;
    }

    internal void Step(UiControlContext c, int resetKey, int resetAfter, Action<Exception>? onError)
    {
        if (_generation != null && _generation != resetKey
            || Completed && resetAfter > 0 && c.TimeSeconds - Since >= resetAfter * .001)
        {
            Reset();
        }
        _generation = resetKey;
        if (_task is { IsCompleted: true } task)
        {
            _task = null;
            // A successful control belongs to the new page. Keep the pending appearance
            // in the old page's snapshot until the host invokes the change.
            if (task.IsCompletedSuccessfully && Sweep?.Phase is GlassSweepPhase.Waiting or GlassSweepPhase.Capturing)
            {
                _task = task;
                return;
            }
            if (_fallback is { } change && task.IsCompletedSuccessfully)
            {
                _fallback = null;
                Watch(Execute(change), _wake!);
                c.RequestFrameAt(c.TimeSeconds);
                return;
            }
            _fallback = null;
            _wake = null;
            _announce = true;
            Since = c.TimeSeconds;
            Phase = task.IsCompletedSuccessfully ? OperationPhase.Succeeded : OperationPhase.Failed;
            if (!Completed)
            {
                var exception = task.Exception?.GetBaseException() ?? new TaskCanceledException(task);
                if (onError is not null)
                    onError(exception);
                else if (exception is not OperationCanceledException)
                    task.GetAwaiter().GetResult();
            }
        }
        if (Completed && resetAfter > 0)
            c.RequestFrameAt(Since + resetAfter * .001);
    }

    internal void Announce(UiControlContext c, string id, string message)
    {
        if (!_announce)
            return;
        _announce = false;
        if (!string.IsNullOrWhiteSpace(message))
            c.Announce(message, c.Immediate.GetID(id));
    }

    internal static void Spinner(UiControlContext c, UiRect r, in GlassMotion motion, UiColor ink)
    {
        float angle = motion.Reduced ? 0 : (float)(motion.Now * Math.Tau % Math.Tau);
        if (!motion.Reduced)
            motion.Again();
        float radius = MathF.Min(r.Width, r.Height) * .38f;
        var center = GlassLens.Mid(r);
        for (int i = 0; i < 10; ++i)
        {
            var (s, x) = MathF.SinCos(angle + i * MathF.Tau / 10);
            c.Circle(new(center.X + x * radius, center.Y + s * radius), MathF.Max(.85f, radius * .15f),
                GlassLens.Opacity(ink, .18f + .082f * i));
        }
    }
}
