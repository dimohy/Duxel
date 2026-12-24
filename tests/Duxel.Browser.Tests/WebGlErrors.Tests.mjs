// node --test tests/Duxel.Browser.Tests/WebGlErrors.Tests.mjs
import assert from "node:assert/strict";
import { test } from "node:test";
import { webGlScreen } from "./SimulatedWebGl.mjs";

// The error checks read performance.now(). The simulated clock drives both that and the timers.
// Its steps are short, because a timer that another one starts never runs in the same step.
function clock(t) {
    let now = 1000;
    t.mock.timers.enable({apis:["setTimeout"]});
    t.mock.method(performance,"now",() => now);
    return ms => {
        for (const end = now+ms; now<end;) {
            const step = Math.min(250,end-now);
            now += step;
            t.mock.timers.tick(step);
        }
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

// As duxel.js does for each displayed frame. The GPU finishes the frame before the next one, unless it is late.
// Returns how often the start of a frame checked for errors.
function animate(s,pass,frames,late = false) {
    let checks = 0;
    for (let i=0;i<frames;i++) {
        s.renderer.pollErrors();
        checks += s.queries();
        if (s.errors.length) break;
        s.frame();
        assert.equal(s.queries(),0,"A drawn frame never waits for the GPU process");
        if (!late) for (const fence of s.device.fences) fence.signaled = true;
        pass(10);
        assert.equal(s.queries(),0,"No timer waits for it while frames follow each other");
        assert(s.device.fences.size<=1);
    }
    return checks;
}

test("an animation checks only after the GPU has finished a frame", t => {
    const pass = clock(t), s = errorScreen();
    assert.equal(animate(s,pass,1000),38,"About four times in a second");
    s.device.error = 0x500;
    assert.equal(animate(s,pass,30),1);
    assert.deepEqual(s.errors,["WebGL error 0x500"]);
});

test("a GPU that is always late is checked only after an allocation", t => {
    const pass = clock(t), s = errorScreen(), pixels = s.heap.put(new Uint8Array(400));
    const texture = (kind,size) => s.renderer.texture(20,kind,0,size,size,0,0,size,size,pixels,size*size*4,false,false,false);
    assert.equal(animate(s,pass,1000,true),1,"The first frames allocate");
    // Same storage, so nothing new can fail.
    texture(0,8);
    assert.equal(animate(s,pass,1000,true),1);
    texture(1,8);
    texture(0,8);
    assert.equal(animate(s,pass,1000,true),0);
    const stream = size => s.renderer.upload(2,pixels,size);
    stream(320);
    assert.equal(animate(s,pass,1000,true),1);
    stream(160);
    stream(320);
    assert.equal(animate(s,pass,1000,true),0);
    texture(0,10);
    s.device.error = 0x505;
    assert.equal(animate(s,pass,1000,true),1);
    assert.deepEqual(s.errors,["WebGL error 0x505"]);
});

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
