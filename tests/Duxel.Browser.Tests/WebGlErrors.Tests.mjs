// node --test tests/Duxel.Browser.Tests/WebGlErrors.Tests.mjs
import assert from "node:assert/strict";
import { test } from "node:test";
import { webGlScreen } from "./SimulatedWebGl.mjs";

// The error checks read performance.now(). The simulated clock drives both that and the timers.
function clock(t) {
    let now = 1000;
    t.mock.timers.enable({apis:["setTimeout"]});
    t.mock.method(performance,"now",() => now);
    return ms => {
        now += ms;
        t.mock.timers.tick(ms);
    };
}

function errorScreen() {
    const errors = [], s = webGlScreen(error => errors.push(error.message));
    const queries = () => {
        const count = s.device.calls.getError ?? 0;
        s.device.calls.getError = 0;
        return count;
    };
    queries();
    return {...s,errors,queries};
}

test("drawn frames do not wait for the GPU process", t => {
    const pass = clock(t), s = errorScreen();
    for (let i=0;i<120;i++) {
        s.frame();
        assert.equal(s.queries(),0,"A frame checks for errors itself");
        pass(5);
        assert(s.queries()<=1);
    }
    pass(1000);
    s.queries();
    pass(10000);
    assert.equal(s.queries(),0,"An idle page has nothing to check");
});

test("an error in the last frame before the page is idle is reported once", t => {
    const pass = clock(t), s = errorScreen();
    s.frame();
    s.device.error = 0x500;
    pass(1000);
    assert.deepEqual(s.errors,["WebGL error 0x500"]);
    pass(20000);
    assert.equal(s.errors.length,1);
});

test("an error makes the following frames check at once, for a limited time", t => {
    const pass = clock(t), s = errorScreen();
    s.frame();
    s.device.error = 0x500;
    pass(1000);
    for (let i=0;i<5;i++) {
        s.device.error = 0x502;
        s.frame();
        assert.equal(s.errors.length,2+i,"The frame reports its own error");
        pass(300);
    }
    pass(10000);
    s.queries();
    s.frame();
    assert.equal(s.queries(),0);
});

test("a lost context is not an error, and a closed page checks nothing", t => {
    const pass = clock(t), s = errorScreen();
    s.frame();
    s.device.error = 0x9242;
    pass(1000);
    assert.deepEqual(s.errors,[]);
    s.frame();
    s.renderer.dispose();
    s.queries();
    pass(1000);
    assert.equal(s.queries(),0);
});

test("an explicit check covers a drawn frame once", t => {
    clock(t);
    const s = errorScreen();
    s.renderer.checkErrors();
    assert.equal(s.queries(),0,"Nothing was drawn");
    s.frame();
    s.renderer.checkErrors();
    s.renderer.checkErrors();
    assert.equal(s.queries(),1);
});

test("a paint group asks for the framebuffer status only when it grows", t => {
    clock(t);
    const s = errorScreen();
    const status = (width,height) => {
        s.device.calls.checkFramebufferStatus = 0;
        s.frame(() => s.group(9,width,height));
        return s.device.calls.checkFramebufferStatus;
    };
    assert.deepEqual([status(200,100),status(200,100),status(150,90),status(150,120),status(200,120)],[1,0,0,1,0]);
    const {context} = s.device;
    context.checkFramebufferStatus = () => "FRAMEBUFFER_UNSUPPORTED";
    assert.throws(() => status(400,100),/Incomplete/);
    assert.throws(() => status(0,100),/Incomplete/);
});
