// node --test tests/Duxel.Browser.Tests/WebGlStreams.Tests.mjs
import assert from "node:assert/strict";
import { test } from "node:test";
import { webGlScreen } from "./SimulatedWebGl.mjs";

const content = (seed,length) => Uint8Array.from({length},(_,i)=>(seed*31+i*7)&255);

// Draw lists as BrowserRenderer does, and compare what each draw reads with the list that requested it.
function listScreen() {
    const s = webGlScreen(), {device,heap,renderer} = s;
    let expected = [];
    const addresses = new Map();
    const upload = (target,bytes,...key) => {
        if (!addresses.has(bytes)) addresses.set(bytes,heap.put(bytes));
        renderer.upload(target,addresses.get(bytes),bytes.length,...key);
    };
    const state = clip => renderer.state(0,0,800,600,0,0,1,0,0,false,clip,false);
    return {
        ...s,
        triangles(vertices,indices,...key) {
            upload(0,vertices,...key);
            upload(1,indices,...key);
            s.layer();
            state(0);
            renderer.draw(0,0,0,3,0);
            expected.push({vertices:Buffer.from(vertices),indices:Buffer.from(indices)});
        },
        rectangles(bytes,...key) {
            upload(2,bytes,...key);
            s.layer();
            state(0);
            renderer.draw(1,0,0,1,1);
            expected.push({shapes:Buffer.from(bytes)});
        },
        circles(bytes,...key) {
            upload(3,bytes,...key);
            s.layer();
            state(0);
            renderer.draw(2,0,0,1,1);
            expected.push({shapes:Buffer.from(bytes)});
        },
        fields(bytes,...key) { upload(4,bytes,...key); },
        draw(content,screen) {
            device.uploaded = device.draws.length = expected.length = 0;
            s.frame(content,screen);
            assert.deepEqual(device.draws,expected,"Every draw reads its own geometry");
            return device.uploaded;
        }
    };
}

test("retained layers upload once, and dynamic lists in every frame", t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = listScreen();
    const a = [content(1,60),content(2,12)], b = [content(3,80),content(4,12)], shapes = content(5,640), circles = content(6,40);
    const list = [content(7,60),content(8,12)];
    const frame = () => s.draw(() => {
        s.triangles(...a,1,7);
        s.rectangles(shapes,1,7);
        s.triangles(...list);
        s.circles(circles,1,7);
        s.triangles(...b,2,7);
        s.triangles(...a,1,7);
    });
    assert.equal(frame(),72+640+72+40+92);
    assert.equal(frame(),72);
    assert.equal(s.renderer.statistics.streamHits,8);
    // A new revision uploads itself only. Both halves of the stamp count.
    a[0] = content(9,60);
    assert.equal(s.draw(() => { s.triangles(...a,1,8); s.triangles(...b,2,7); }),72);
    assert.equal(s.draw(() => { s.triangles(...a,1,8,1); s.triangles(...b,2,7); }),72);
});

test("rectangles take turns with the order of their triangles", t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = webGlScreen(), {device,renderer} = s, bytes = content(9,160);
    s.frame(() => {
        renderer.target(0,0,0,800,600,0,0,s.heap.put(new Float32Array([0,0,9,9,20,0,9,9,40,0,9,9])),3);
        renderer.upload(2,s.heap.put(bytes),bytes.length);
        s.layer();
        renderer.state(0,0,800,600,0,0,1,0,0,false,0,false);
        for (const n of [1,1,2,1,3,1]) renderer.draw(1,0,0,n,n);
        // A partial repaint draws each of two rectangles in the areas that it touches.
        for (const area of [1,2,1,2,2,3,1,3]) {
            renderer.state(0,0,800,600,0,0,1,0,0,false,0,false,area);
            renderer.draw(1,0,0,1,1);
        }
    });
    // The shader takes turns inside a draw. The next draw goes on after its last rectangle.
    assert.deepEqual(device.turns.slice(-14),[0,1,0,0,1,0,1,1,0,0,1,1,0,0].map(x => x ^ device.turns.at(-14)));
});

test("clip records upload again only after another list or a change", t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = listScreen(), a = content(1,64), b = content(2,64);
    const uploads = (...lists) => {
        s.device.calls.texImage2D = 0;
        s.draw(() => { for (const list of lists) s.fields(...list); });
        return s.device.calls.texImage2D;
    };
    assert.equal(uploads([a,1,1]),1);
    assert.equal(uploads([a,1,1]),0);
    assert.equal(uploads([a,1,2]),1);
    assert.equal(uploads([a,1,2],[b,2,2]),1);
    assert.equal(uploads([a,1,2]),1);
    assert.equal(uploads([b],[b]),2,"Dynamic records always upload");
    assert.equal(uploads([a,1,2]),1);
});

test("an error uploads retained geometry and clip records again", t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const errors = [], s = webGlScreen(error => errors.push(error.message)), address = s.heap.put(content(1,640));
    const frame = () => {
        s.device.uploaded = s.device.calls.texImage2D = 0;
        s.frame(() => {
            for (const target of [0,1,2,4]) s.renderer.upload(target,address,640,1,1,0);
        });
        return [s.device.uploaded,s.device.calls.texImage2D];
    };
    assert.deepEqual(frame(),[1920,1]);
    const live = s.device.live.size;
    assert.deepEqual(frame(),[0,0]);
    s.device.error = 0x505;
    for (let i=0;i<4;i++) t.mock.timers.tick(250);
    assert.deepEqual(errors,["WebGL error 0x505"]);
    assert.deepEqual(frame(),[1920,1]);
    assert.deepEqual(frame(),[0,0]);
    assert.equal(s.device.live.size,live);
});

test("buffers of hidden layers are deleted, and paint-group frames do not age layers", t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = listScreen(), page = content(1,500), popup = content(2,300);
    s.draw(() => s.rectangles(page,1,1));
    const before = s.device.live.size;
    s.draw(() => { s.rectangles(page,1,1); s.rectangles(popup,2,1); });
    assert.equal(s.device.live.size,before+1);
    for (let i=0;i<100;i++) s.draw(() => {},false);
    assert.equal(s.device.live.size,before+1);
    for (let i=0;i<20;i++) assert.equal(s.draw(() => s.rectangles(page,1,1)),0);
    assert.equal(s.device.live.size,before);
    s.renderer.dispose();
    assert.equal(s.device.live.size,0);
});

test("layers above the memory limit are streamed", t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = listScreen(), megabyte = 1024*1024, large = content(1,megabyte);
    const frame = () => {
        s.device.uploaded = 0;
        // Draws are not recorded here, because copying them would dominate the test.
        s.frame(() => { for (let id=1;id<=70;id++) s.renderer.upload(2,s.address,megabyte,id,1,0); });
        return s.device.uploaded/megabyte;
    };
    s.address = s.heap.put(large);
    assert.equal(frame(),70);
    assert.equal(frame(),6);
    let held = 0;
    for (const {data} of s.device.live) held += data.length;
    assert(held <= 66*megabyte,"Held bytes: "+held);
});

test("random frames always draw the requested geometry", t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    for (let seed=1;seed<=10;seed++) {
        let state = seed*7919;
        const next = n => (state = (state*1103515245+12345)&0x7fffffff)%65521%n;
        const pool = Array.from({length:60},(_,i)=>content(i,40*(1+i%9)));
        const s = listScreen(), layers = [];
        for (let f=0;f<200;f++) s.draw(() => {
            for (let i=next(12);i>0;i--) {
                const id = next(6);
                if (!layers[id] || next(10)===0)
                    layers[id] = {a:pool[next(60)],b:pool[next(60)],c:pool[next(60)],low:f+1,high:next(3)};
                const {a,b,c,low,high} = next(4)===0 ? {a:pool[next(60)],b:pool[next(60)],c:pool[next(60)]} : layers[id];
                const key = low ? [id+1,low,high] : [];
                [() => s.triangles(a,b,...key),() => s.rectangles(c,...key)][next(2)]();
            }
        },next(5)!==0);
        s.renderer.dispose();
        assert.equal(s.device.live.size,0);
    }
});
