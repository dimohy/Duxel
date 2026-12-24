// node --test tests/Duxel.Browser.Tests/FrameRate.Tests.mjs
import assert from "node:assert/strict";
import { test } from "node:test";
import { createFrameRate } from "../../src/Duxel.Browser.App/wwwroot/frame-rate.js";

/** Runs animation frames and returns the times of the drawn ones. */
function display(rate) {
    let now = 5000;
    return (hertz, seconds) => {
        const times = [];
        for (let i = 0; i < hertz * seconds; i++) {
            now += 1000 / hertz;
            // Browsers round the times, and the last digits differ.
            const time = Math.round((now + (i % 3) * .1) * 10) / 10;
            if (rate.due(time, true)) times.push(time);
        }
        return times;
    };
}

for (const [hertz, target, expected] of [
    [60, 0, 60], [60, 60, 60], [59.94, 60, 59.94], [60, 30, 30], [75, 60, 75], [120, 60, 60],
    [144, 60, 72], [144, 30, 36], [165, 60, 82.5], [60, 240, 60]
])
    test(`${hertz} Hz with a target of ${target} draws ${expected} frames per second`, () => {
        const rate = createFrameRate();
        const run = display(rate);
        rate.target = target;
        run(hertz, 2);
        const times = run(hertz, 4);
        assert.ok(Math.abs(times.length / 4 - expected) <= .5, `${times.length / 4} frames per second`);
        const gaps = times.slice(1).map((time, i) => time - times[i]);
        assert.ok(Math.max(...gaps) - Math.min(...gaps) < 1, "even gaps");
    });

test("the first frame after a pause is drawn at once", () => {
    const rate = createFrameRate();
    rate.target = 30;
    display(rate)(144, 1);
    assert.ok(rate.due(60000, false));
});

test("the interval follows a window to another display", () => {
    const rate = createFrameRate();
    const run = display(rate);
    rate.target = 60;
    run(144, 2);
    run(60, 2);
    assert.ok(Math.abs(run(60, 2).length / 2 - 60) <= .5);
    // Every second refresh would be too slow.
    rate.target = 40;
    assert.ok(Math.abs(run(60, 2).length / 2 - 60) <= .5);
    rate.target = 60;
    run(144, 1);
    assert.ok(Math.abs(run(144, 2).length / 2 - 72) <= .5);
});

test("missed refreshes and pauses do not change the rate for long", () => {
    const rate = createFrameRate();
    const run = display(rate);
    rate.target = 60;
    run(144, 1);
    for (let i = 0; i < 100; i++) run(1, 1);
    for (let i = 0; i < 20; i++) run(48, .1);
    run(144, 1);
    assert.ok(Math.abs(run(144, 2).length / 2 - 72) <= .5);
});

/** Runs an app that sleeps between its frames. It gets its time and returns how long it wants to wait, both in milliseconds.
 * Returns the times of the frames. After a pause, some browsers answer at once, with the time of the last refresh. */
function sleeper(rate, atOnce) {
    let now = 5000, last = now, clock = now, waited = false;
    return (hertz, app, seconds) => {
        const refresh = 1000 / hertz, start = now, times = [];
        let follows = false;
        for (let index = 0; index < hertz * seconds;) {
            const time = Math.round((start + index * refresh) * 10) / 10;
            now = time;
            let sleep = 0;
            if (rate.due(time, follows, waited)) {
                times.push(time);
                // The app adds up single precision steps in seconds.
                const shown = rate.time(time);
                clock += Math.fround((shown - last) * .001) * 1000;
                last = shown;
                sleep = rate.sleep(app(clock));
                waited = true;
            }
            follows = sleep === 0;
            // A frame takes 3 ms, and timers are late by up to a millisecond.
            const woken = (time + Math.max(sleep, 3) + index % 2 - start) / refresh;
            index = follows ? index + 1 : Math.floor(woken) + (atOnce ? 0 : 1);
        }
        now += refresh;
        return times;
    };
}

const browsers = [["the next refresh", false], ["the last refresh", true]];

for (const [hertz, wait, target, expected] of [
    [60, 1000 / 60, 0, 60], [120, 1000 / 60, 0, 60], [144, 1000 / 60, 0, 48], [240, 1000 / 60, 0, 60], [90, 1000 / 60, 0, 45],
    [60, 1000 / 30, 0, 30], [120, 1000 / 30, 0, 30], [144, 1000 / 30, 0, 28.8], [60, 200, 0, 5],
    [60, 1000 / 60, 30, 30], [120, 1000 / 60, 30, 30], [144, 1000 / 60, 30, 36], [144, 1000 / 30, 60, 28.8]
])
    for (const [answer, atOnce] of browsers) test(`${hertz} Hz with ${Math.round(wait)} ms between frames and a target of ${target} draws ${expected} frames per second after ${answer}`, () => {
        const rate = createFrameRate();
        const run = sleeper(rate, atOnce);
        rate.target = target;
        run(hertz, () => wait, 3);
        const times = run(hertz, () => wait, 5);
        assert.ok(Math.abs(times.length / 5 - expected) <= .5, `${times.length / 5} frames per second`);
    });

for (const [hertz, wait, steady, expected, still = 0] of [
    // On a display that is a little faster than the changes, one refresh stays without a change now and then.
    [60, 1000 / 60, false, 60], [60.05, 1000 / 60, false, 59.5, 6], [59.94, 1000 / 60, false, 59.94], [60, 1000 / 30, false, 30],
    [120, 1000 / 60, false, 60], [60, 20, false, 30], [60, 500, false, 2], [120, 100, false, 10], [144, 100, false, 9.6], [144, 350, false, 2.82],
    [144, 1000 / 60, true, 60], [144, 1000 / 30, true, 30], [120, 40, true, 25], [59.94, 40, true, 25], [75, 100, true, 10], [240, 40, true, 25]
])
    for (const [answer, atOnce] of browsers) test(`${hertz} Hz changes a picture ${steady ? "at a steady beat of" : "after"} ${Math.round(wait)} ms in ${expected} frames per second after ${answer}`, () => {
        const rate = createFrameRate();
        const run = sleeper(rate, atOnce);
        let next = 0, changes = 0;
        // The app changes only when its time has come, and otherwise asks for the same time again.
        const app = now => {
            if (now >= next) {
                changes++;
                next = (steady && next > now - wait ? next : now) + wait;
            }
            return next - now;
        };
        run(hertz, app, 3);
        changes = 0;
        const frames = run(hertz, app, 10).length;
        assert.ok(Math.abs(changes / 10 - expected) <= .3, `${changes / 10} changes per second`);
        assert.ok(frames - changes <= still, `${frames - changes} frames without a change`);
    });

test("the time of the app does not run away from the display", () => {
    const rate = createFrameRate();
    let last = 0;
    const times = sleeper(rate, true)(60.05, now => {
        assert.ok(now > last);
        last = now;
        return 1000 / 60;
    }, 20);
    assert.ok(Math.abs(last - times.at(-1)) <= 1.5);
    assert.ok(times.length > 1195, "no refresh is left out");
});

test("an animation keeps its rate on another display", () => {
    const rate = createFrameRate();
    const run = sleeper(rate, true), wait = () => 1000 / 60;
    run(144, wait, 3);
    run(60, wait, 3);
    assert.ok(Math.abs(run(60, wait, 2).length / 2 - 60) <= .5);
    run(120, wait, 3);
    assert.ok(Math.abs(run(120, wait, 2).length / 2 - 60) <= .5);
});

test("an app sleeps through most of a long wait and wakes up in time", () => {
    for (const hertz of [60, 144]) {
        const rate = createFrameRate();
        display(rate)(hertz, 2);
        rate.time(20000);
        const refreshes = (350 - rate.sleep(350)) * hertz / 1000;
        assert.ok(refreshes > 1.5 && refreshes < 2, `asks ${refreshes} refreshes before the time`);
    }
});

test("an event gets its frame while the app waits for a later one", () => {
    const rate = createFrameRate();
    display(rate)(144, 1);
    rate.time(20000);
    rate.sleep(100);
    assert.equal(rate.due(20050, false, true), false);
    assert.equal(rate.due(20050, false, false), true);
    assert.equal(rate.due(20099, false, true), true);
});

test("a change of the target applies to the next frame", () => {
    const rate = createFrameRate();
    const run = display(rate);
    rate.target = 30;
    run(120, 1);
    rate.target = 0;
    assert.equal(run(120, 1).length, 120);
});
