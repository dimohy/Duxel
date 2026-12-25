// node --test tests/Duxel.Browser.Tests/WebGpuTargets.Tests.mjs
import assert from "node:assert/strict";
import { test } from "node:test";
import { webGpuScreen } from "./SimulatedWebGpu.mjs";

const plain = first => ({first,source:"image 255"});
const timers = t => t.mock.timers.enable({apis:["setTimeout"]});
const attachments = device => [...device.textures].filter(x=>x.sampleCount===4 && (x.width!==800 || x.height!==600));
const attachmentBytes = device => attachments(device).reduce((sum,x)=>sum+x.width*x.height*16,0);

test("an animated paint group keeps its texture, attachments and bind groups", async t => {
    timers(t);
    const s = await webGpuScreen();
    const animate = i => s.frame(() => s.group(9,300,200,[[i,0]]),[[1,9]]);
    assert.deepEqual(animate(5),[{first:1,source:[plain(5)]}]);
    animate(6);
    const {created,groups} = s.device;
    for (let i=7;i<30;i++) assert.deepEqual(animate(i),[{first:1,source:[plain(i)]}]);
    assert.equal(s.device.created,created);
    assert.equal(s.device.groups,groups);
});

test("rectangles take turns with the order of their triangles", async t => {
    timers(t);
    const s = await webGpuScreen(), {turns} = s.device;
    s.frame(null,[[1,0]]);
    s.frame(() => {
        s.renderer.target(0,0,0,800,600,0,0,s.heap.put(new Float32Array([0,0,9,9,20,0,9,9,40,0,9,9])),3);
        s.content(800,600,[[1,0]]);
        for (const n of [1,1,2,1,3,1]) s.renderer.draw(1,0,1,n,n);
        // A partial repaint draws each of two rectangles in the areas that it touches.
        for (const area of [1,2,1,2,2,3,1,3]) {
            s.renderer.state(0,0,800,600,0,0,1,1,0,false,0,false,area);
            s.renderer.draw(1,0,1,1,1);
        }
    });
    // The shader takes turns inside a draw. The next draw goes on after its last rectangle.
    assert.deepEqual(turns.slice(-14),[0,1,0,0,1,0,1,1,0,0,1,1,0,0].map(x => x ^ turns.at(-14)));
});

test("a draw that samples a group before its next update still sees the old picture", async t => {
    timers(t);
    const s = await webGpuScreen();
    s.frame(() => s.group(9,300,200,[[5,0]]),[[1,9]]);
    const picture = s.frame(() => {
        s.group(10,300,200,[[2,9]]);
        s.group(9,300,200,[[6,0]]);
        s.group(11,300,200,[[3,9]]);
    },[[1,10],[1,11],[1,9]]);
    assert.deepEqual(picture,[
        {first:1,source:[{first:2,source:[plain(5)]}]},
        {first:1,source:[{first:3,source:[plain(6)]}]},
        {first:1,source:[plain(6)]}
    ]);
});

test("a texture is reused only for the same size and kind of content", async t => {
    timers(t);
    const s = await webGpuScreen();
    const show = update => s.frame(update,[[1,9]])[0].source;
    assert.deepEqual(show(() => s.group(9,300,200,[[5,0]])),[plain(5)]);
    assert.deepEqual(show(() => s.group(9,200,300,[[6,0]])),[plain(6)]);
    let {created} = s.device;
    assert.deepEqual(show(() => s.brush(9,200,300,7)),[{brush:7}]);
    assert.equal(s.device.created,++created,"A shader brush has another usage and orientation than a group");
    assert.deepEqual(show(() => s.brush(9,200,300,8)),[{brush:8}]);
    assert.equal(s.device.created,created,"A shader brush keeps its texture");
    assert.deepEqual(show(() => s.group(9,200,300,[[4,0]])),[plain(4)]);
    assert.equal(show(() => s.image(9,3)),"image 3");
    assert.deepEqual(show(() => s.group(9,200,300,[[2,0]])),[plain(2)]);
    s.frame(() => s.remove(9),[]);
    assert(![...s.device.textures].some(x=>x.sampleCount===1 && x.width===200),"A removed group is destroyed");
});

test("unused attachments are released by later frames or by an idle page", async t => {
    timers(t);
    const s = await webGpuScreen();
    s.frame(() => s.group(9,300,200,[[5,0]]),[[1,9]]);
    assert.equal(attachments(s.device).length,2);
    for (let i=0;i<12;i++) s.frame(null,[[1,9]]);
    assert.equal(attachments(s.device).length,0);
    s.frame(() => s.group(9,300,200,[[5,0]]),[[1,9]]);
    assert.equal(attachments(s.device).length,2);
    t.mock.timers.tick(2000);
    t.mock.timers.tick(2000);
    assert.equal(attachments(s.device).length,0);
    assert.deepEqual(s.frame(() => s.group(9,300,200,[[6,0]]),[[1,9]]),[{first:1,source:[plain(6)]}]);
});

test("an error creates the texture and attachments of a group again", async t => {
    timers(t);
    const s = await webGpuScreen();
    const animate = i => assert.deepEqual(s.frame(() => s.group(9,300,200,[[i,0]]),[[1,9]]),[{first:1,source:[plain(i)]}]);
    animate(5);
    animate(6);
    const {created} = s.device;
    assert.throws(() => s.device.fail("Out of memory"),/Out of memory/);
    assert.equal(attachments(s.device).length,0);
    animate(7);
    assert.equal(s.device.created,created+3);
    animate(8);
    assert.equal(s.device.created,created+3);
    assert.equal([...s.device.textures].filter(x=>x.width===300).length,3,"The old texture is destroyed");
});

test("attachments stay within the memory limit", async t => {
    timers(t);
    const s = await webGpuScreen(), limit = 64*1024*1024;
    // A growing group needs another size in every frame.
    for (let i=0;i<30;i++) {
        s.frame(() => s.group(9,700+i*8,500,[[i,0]]),[[1,9]]);
        assert(attachmentBytes(s.device)<=limit);
    }
    assert(attachments(s.device).length>0);
    s.frame(() => s.group(9,3000,2000,[[5,0]]),[[1,9]]);
    assert(!attachments(s.device).some(x=>x.width===3000),"A large group does not keep its attachments");
});
