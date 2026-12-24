/** Chooses the animation frames in which the app draws. */
export function createFrameRate() {
    // A frame may come this many milliseconds before the time that the app asked for. Browsers round the times, and a
    // display can be a little faster than its nominal rate.
    const early = 1.5;
    // The time between two refreshes of the display in milliseconds
    let interval = 1000 / 60;
    let target = 0, refreshed = 0, drawn = 0, shown = 0, clock = 0, wanted = 0, next = 0;

    /** Take in the time between two animation frames that follow each other. */
    function measure(gap) {
        // Some browsers round the times to whole milliseconds, so a small difference counts little.
        if (gap < interval * 1.5) interval += (Math.max(gap, 2) - interval) * (Math.abs(gap - interval) > interval * .2 ? .1 : .03);
        // A busy page misses refreshes, and that makes the gap longer. After a move to a slower display, all gaps are longer.
        else if (gap < interval * 8) interval *= 1.02;
    }

    return {
        /** Frames per second that are enough, or 0 to draw at every refresh. */
        get target() { return target; },
        set target(value) { target = value; },
        /** Call this for every animation frame. False leaves it out. Set follows if the last animation frame asked for this one, and
         * waited if the app asked for it with sleep() and no event wants it sooner. */
        due(time, follows, waited = false) {
            if (follows) measure(time - refreshed);
            refreshed = time;
            // After a pause, Chromium answers a request between two refreshes at once, with the time of the last one.
            if (waited && time < next) return false;
            // Leave this one out if the next one still comes in time for the target. The times are a little early or late.
            if (target > 0 && time - drawn + interval * .9 < 1000 / target) return false;
            drawn = time;
            return true;
        },
        /** The time for the app in this frame. A frame that comes a little early shows the time for which the app asked, so that
         * the app does not have to wait for another one. */
        time(now) {
            shown = now;
            return clock = wanted > now && wanted - now <= early ? wanted : now;
        },
        /** The app wants its next frame some milliseconds after this one. Return how long to sleep after this one before asking for an
         * animation frame, or 0 to ask at once. A timer for the full wait would end just after the right refresh and miss it. */
        sleep(wait) {
            // The app adds up single precision steps. A microsecond more makes sure that its clock arrives.
            wanted = clock + wait + .001;
            // Count from the refresh and not from the clock, which can be ahead. On a display that is a little faster than an
            // animation, the clock falls back now and then, and no refresh is left out.
            next = shown + wait - early;
            // After a long pause, a browser can need more than a refresh before it answers. due() leaves out what comes too early.
            const pause = wait - early - interval * 1.5;
            return pause > interval ? pause : 0;
        }
    };
}
