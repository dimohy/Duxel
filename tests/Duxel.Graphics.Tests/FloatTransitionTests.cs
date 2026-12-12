using Duxel.Core;

internal static class FloatTransitionTests
{
    internal static void Run(Action<bool, string> check)
    {
        var transition = new UiFloatTransition(0);
        var linear = new UiTransitionOptions(1, UiAnimationEasing.Linear);
        var first = transition.Update(1, 0, linear);
        check(first.Value == 0 && first.Running && first.NextFrameTimeSeconds == 1d / 60,
            "Owned transition starts at its explicit value with one finite frame deadline");
        var half = transition.Update(1, .5, linear);
        check(half.Value == .5f && half.Running, "Owned transition samples its configured linear midpoint");
        var reversed = transition.Update(0, .5, linear);
        check(reversed.Value == half.Value, "Retargeting reverses continuously from the current sampled value");
        check(transition.Update(0, 1, linear).Value == .25f, "Reversed transition follows its new timeline");
        var end = transition.Update(0, 1.5, linear);
        check(end.Value == 0 && !end.Running && end.NextFrameTimeSeconds is null,
            "A settled owned transition has no render deadline");
        check(transition.Update(0, 20, linear).NextFrameTimeSeconds is null,
            "Repeated stationary transition samples do not restart animation");
        var snap = transition.Update(1, 20, linear with
        {
            ReducedMotion = true
        });
        check(snap.Value == 1 && !snap.Running && snap.NextFrameTimeSeconds is null,
            "Reduced-motion transition resolves immediately without waking the render loop");
        transition.Reset(0);
        var restarted = transition.Update(1, 0, linear);
        check(restarted.Value == 0 && restarted.Running, "Reset releases the old clock and preserves the explicit initial state");
        var invalid = false;
        try
        {
            transition.Update(1, -.1, linear);
        }
        catch (ArgumentOutOfRangeException) { invalid = true; }
        check(invalid, "Owned transition rejects invalid clocks before scheduling");
        var wide = new UiFloatTransition(-float.MaxValue);
        wide.Update(float.MaxValue, 0, linear);
        check(wide.Update(float.MaxValue, .5, linear).Value == 0,
            "Finite transition endpoints interpolate without overflowing the float difference");
        CheckRepeat(check);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        var target = 0f;
        var owned = new UiFloatTransition(0);
        float sampled = 0;
        void Frame(float delta)
        {
            context.NewFrame(new(delta, new(100, 100), new(1, 1)),
                new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default),
                new(0, 0, 100, 100), UiTextSettings.Default);
            context.Render(new Screen(ui => sampled = ui.AnimateFloat(ref owned, target, new(.1, UiAnimationEasing.Linear))));
            using var data = context.GetDrawData();
        }
        Frame(.01f);
        check(context.State.NextScheduledFrameTimeSeconds is null && !context.State.HasActiveAnimations,
            "Common transition API leaves an unchanged frame in event wait");
        target = 1;
        Frame(.01f);
        check(sampled == 0 && context.State.NextScheduledFrameTimeSeconds is not null && !context.State.HasActiveAnimations,
            "Common transition API uses bounded scheduling instead of a continuous animation flag");
        Frame(.05f);
        check(sampled > 0 && sampled < 1, "Common transition API paints intermediate values");
        Frame(.1f);
        check(sampled == 1 && context.State.NextScheduledFrameTimeSeconds is null && !context.State.HasActiveAnimations,
            "Common transition API returns to event wait at the exact endpoint");
    }

    internal static void CheckRepeat(Action<bool, string> check)
    {
        var restart = new UiTransitionOptions(.5, UiAnimationEasing.Linear)
        {
            DelaySeconds = .125,
            Repeat = new(2, StartOffsetSeconds: -.25f)
        };
        var transition = new UiFloatTransition(0);
        var first = transition.Update(1, 0, restart);
        check(first is { Value: 0, Running: true, NextFrameTimeSeconds: .375 },
            "A delayed repeat schedules the first change directly after its one-time and per-play delays");
        check(transition.Update(1, .625, restart).Value == .5f && transition.Update(1, .875, restart).Value == 0 &&
            transition.Update(1, .9375, restart).Value == 0 && transition.Update(1, 1.25, restart).Value == .5f,
            "Restart returns to the source at a cycle boundary and repeats only the per-play delay");
        check(transition.Update(1, 1.5, restart) is { Value: 1, Running: false, NextFrameTimeSeconds: null },
            "Restart lands on its target after the specified number of plays");

        var reverse = restart with { Repeat = new(2, UiAnimationRepeatMode.Reverse, .25f) };
        transition.Reset(0);
        check(transition.Update(1, 0, reverse).Value == .25f && transition.Update(1, .375, reverse).Value == 1 &&
            transition.Update(1, .625, reverse).Value == .5f && transition.Update(1, .9375, reverse).Value == 0,
            "Fast-forward starts at the offset and reverse plays the entire delayed cycle backward");
        check(transition.Update(1, 1, reverse) is { Value: 1, Running: false, NextFrameTimeSeconds: null },
            "An even reverse count settles on the target at the timeline endpoint");

        var delayedSnap = new UiTransitionOptions(0) { DelaySeconds = .25 };
        transition.Reset(0);
        check(transition.Update(1, 0, delayedSnap) is { Value: 0, Running: true, NextFrameTimeSeconds: .25 } &&
            transition.Update(1, .25, delayedSnap) is { Value: 1, Running: false },
            "A zero-duration animation with a delay jumps when the delay expires");
        transition.Reset(0);
        check(transition.Update(1, 0, reverse with { Repeat = new(2, StartOffsetSeconds: 2) }) is { Value: 1, Running: false },
            "A fast-forward offset beyond the last play resolves immediately");
        transition.Reset(0);
        check(transition.Update(1, 0, restart with { ReducedMotion = true }) is { Value: 1, Running: false } &&
            Rejects(restart with { Repeat = new(0) }) && Rejects(restart with { Repeat = new(2, StartOffsetSeconds: float.NaN) }) &&
            Rejects(restart with { DelaySeconds = -1 }) && Rejects(restart with { DurationSeconds = double.MaxValue }),
            "Reduced motion skips all waits and invalid or overflowing schedules fail at configuration");

        static bool Rejects(UiTransitionOptions options)
        {
            try
            {
                options.Validate();
                return false;
            }
            catch (ArgumentOutOfRangeException)
            {
                return true;
            }
        }
    }
    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
