using System.Numerics;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassSweepPhase
{
    Idle, Pulling, Waiting, Capturing, Changing, Playing, Releasing
}
public enum GlassSweepLook
{
    Wave, Band
}

[UiDslOptions]
public sealed record GlassWaveStyle(float? Anticipation = null, float? Travel = null, float? Pull = null,
    float? Inhale = null, float? Amplitude = null, float? LensWidth = null, float? Aberration = null,
    float? Swell = null, float? Blur = null, float? Strength = null, float? RimStrength = null, float RimWidth = 14,
    float? RimFade = null, float? HairlineLinger = null, float HairlineFade = 3, float HairlineWidth = 1.5f,
    float HairlineOpacity = .9f, float? ParticleLife = null, float ParticleSize = 1.8f, int? ParticleCount = null,
    UiCubicBezier? Easing = null, float Linger = -.35f, float LaunchGap = 0, float? GatherGlow = null,
    float? BlurAhead = null, float? BlurBehind = null, float? Lead = null, float? Tail = null, float? RimSoftness = null,
    float RimPulse = .6f, float RimUnevenness = 1, float HairlineWhite = .95f, float? ParticleReach = null,
    float? ParticleFlight = null, float? ParticleGap = null, float? ParticleSpread = null, float? GatherDots = null)
{
    internal void Validate()
    {
        // Reject malformed overrides before a change runs or a renderer sees NaN coordinates.
        ReadOnlySpan<float?> magnitudes = [Anticipation, Travel, Pull, Inhale, Amplitude, LensWidth,
            Aberration, Swell, Blur, Strength, RimStrength, RimWidth, RimFade, HairlineLinger, HairlineFade,
            HairlineWidth, HairlineOpacity, ParticleLife, ParticleSize, LaunchGap, GatherGlow, BlurAhead,
            BlurBehind, Lead, Tail, RimSoftness, RimPulse, RimUnevenness, HairlineWhite, ParticleReach,
            ParticleFlight, ParticleGap, ParticleSpread, GatherDots];
        foreach (var magnitude in magnitudes)
            if (magnitude is { } value && (!float.IsFinite(value) || value < 0))
                throw new ArgumentOutOfRangeException(nameof(GlassWaveStyle));
        if (!float.IsFinite(Linger) || Travel == 0 || LensWidth == 0 || Lead == 0 || Tail == 0 ||
            BlurAhead == 0 || BlurBehind == 0 || ParticleCount is < 0 or > 4096)
            throw new ArgumentOutOfRangeException(nameof(GlassWaveStyle));
        Easing?.Validate();
    }
}

/// <summary>Coefficients for the default cosine palette. Custom four-stop colors take precedence.</summary>
public sealed record GlassSweepPalette(Vector3 A, Vector3 B, Vector3 C, Vector3 D)
{
    public static GlassSweepPalette Default
    {
        get;
    } = new(
        new(.3868f, .4775f, .9051f), new(.3987f, .2431f, .0931f), new(.5f), new(.4333f, .0268f, .7671f));
}

/// <summary>Durations are in milliseconds. Wave profile overrides use seconds and logical pixels.</summary>
[UiDslOptions]
public sealed record GlassSweepTuning(GlassSweepLook Look = GlassSweepLook.Wave, GlassWaveStyle? Wave = null,
    int LetGo = 240, float Edge = 0, float Tones = 1, float Soft = 0, float Dusk = 0, int Wake = 600,
    float Line = 30, float Dots = .5f, float Linger = .5f, float Drag = .2f, float DragCurve = 3, float DragHaze = 1,
    int Warm = 3000, int Gather = 1500, float Hold = 1.35f, float Strike = 1.8f, float Sink = 0, int Beat = 0,
    int Snap = 700, float Ripple = 1, int RippleRun = 900, int Release = 1200, int Run = 1700,
    int Ramp = 140, float Peek = .08f, float Tight = 15, float Curve = .4f, float Alpha = 1.1f,
    float Brightness = 1.8f, float Dim = 1.8f, float Swell = .3f,
    GlassSide From = GlassSide.Top, UiColor[]? Colors = null, [UiDslIgnore] GlassSweepPalette? Palette = null)
{
    internal void Validate()
    {
        Wave?.Validate();
        if (Look is not (GlassSweepLook.Wave or GlassSweepLook.Band) || From is <= GlassSide.Auto or > GlassSide.Center ||
            Run <= 0 || LetGo < 0 || Warm < 0 || Gather < 0 || Beat < 0 || Snap < 0 || RippleRun < 0 ||
            Wake < 0 || Release < 0 || Ramp < 0 || Colors is { Length: not 4 } ||
            Tight <= 0 || DragCurve <= 0 || Peek > 1 || Dusk > 1 || Dots > 1)
            throw new ArgumentOutOfRangeException(nameof(GlassSweepTuning));

        ReadOnlySpan<float> values = [Edge, Tones, Soft, Dusk, Line, Dots, Linger, Drag, DragCurve, DragHaze, Hold,
            Strike, Sink, Ripple, Peek, Tight, Curve, Alpha, Brightness, Dim, Swell];
        foreach (var number in values)
            if (!float.IsFinite(number) || number < 0)
                throw new ArgumentOutOfRangeException(nameof(GlassSweepTuning));

        static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        if (Palette is { } p && !(Finite(p.A) && Finite(p.B) && Finite(p.C) && Finite(p.D)))
            throw new ArgumentOutOfRangeException(nameof(Palette));
    }
}

[UiDslOptions]
public sealed record GlassSweepOptions(GlassSide From = GlassSide.Auto, UiColor[]? Colors = null, UiVector2? At = null,
    UiRect? Keep = null, UiRect? Under = null, float? Span = null, float Above = 0, GlassSweepTuning? Tune = null,
    bool CrossControl = false, Action<Exception>? OnError = null);

public sealed record GlassActionSweep(GlassSweepController Controller, Func<Task> Change, GlassSide From = GlassSide.Top,
    UiColor[]? Colors = null, GlassSweepTuning? Tune = null, float Above = 0);

/// <summary>Mount the host once, after the content it will reveal. Call SweepPage on the UI thread.</summary>
public sealed class GlassSweepController
{
    internal GlassSweepControl? Host;
    public bool IsPlaying => Phase is not (GlassSweepPhase.Idle or GlassSweepPhase.Pulling);
    public GlassSweepPhase Phase => Host?.Phase ?? GlassSweepPhase.Idle;
    public bool CanSweep => Host?.CanSweep == true && !IsPlaying;

    /// <summary>False means the caller still owns the change. A failed work task never calls change.</summary>
    public bool SweepPage(Func<Task> change, Task? work = null, GlassSweepOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        return CanSweep && Host!.Start(change, work ?? Task.CompletedTask, options ?? new());
    }
    public bool SweepPage(Action change, Task? work = null, GlassSweepOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(change);
        return SweepPage(() => { change(); return Task.CompletedTask; }, work, options);
    }
    public void Stop() => Host?.Stop();
    public IDisposable WarmSweep() => new Lease(Host?.Warm());
    public IDisposable PullPage(UiRect slider, Func<float> progress, GlassSide from = GlassSide.Center)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return new Lease(CanSweep ? Host!.Pull(slider, progress, from) : null);
    }

    private sealed class Lease(Action? stop) : IDisposable
    {
        private Action? _stop = stop;
        public void Dispose() => Interlocked.Exchange(ref _stop, null)?.Invoke();
    }
}

public static partial class Glass
{
    private static GlassSweepTuning _sweep = new();
    public static GlassSweepTuning Sweep
    {
        get => _sweep;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            value.Validate();
            _sweep = value;
        }
    }
    public static UiWidget SweepPage(GlassSweepController controller, bool reducedMotion = false) =>
        new GlassSweepControl(controller, reducedMotion);

    public static GlassSweepOptions SweepFrom(UiRect control, UiRect viewport, GlassSide from = GlassSide.Auto,
        bool slide = false, float above = 0, bool mirrored = false)
    {
        if (from == GlassSide.Auto)
            from = Sweep.From;
        var point = Mid(control);
        if (slide && from == GlassSide.Center)
            point = point with
            {
                X = mirrored ? control.X + control.Height / 2 : control.X + control.Width - control.Height / 2
            };
        float top = above < point.Y ? Math.Max(viewport.Y, above) : viewport.Y;
        float span = Math.Min(viewport.Width, viewport.Height);
        var at = from switch
        {
            GlassSide.Top => point with { Y = top },
            GlassSide.Bottom => point with { Y = viewport.Y + viewport.Height },
            GlassSide.Left => point with { X = viewport.X },
            GlassSide.Right => point with { X = viewport.X + viewport.Width },
            GlassSide.Center => point,
            _ => throw new ArgumentOutOfRangeException(nameof(from))
        };
        var under = control;
        if (from == GlassSide.Center)
        {
            span = Math.Min(span, Math.Max(1, (point.Y - top) / 1.15f));
            if (slide)
                under = new(point.X - control.Height / 2, control.Y, control.Height, control.Height);
        }
        return new(from, At: at, Keep: control, Under: under, Span: span, Above: top);
    }
}
