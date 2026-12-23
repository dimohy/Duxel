// node --test tests/Duxel.Browser.Tests/GeometryStreams.Tests.mjs
// A simulated WebGPU device runs queue writes before the draws of a frame, as a real one does.
import assert from "node:assert/strict";
import { test } from "node:test";

globalThis.GPUBufferUsage ??= {UNIFORM:64,VERTEX:32,INDEX:16,COPY_DST:8,STORAGE:128};
const root = process.env.DUXEL_BROWSER_SCRIPTS ? new URL(process.env.DUXEL_BROWSER_SCRIPTS) : new URL("../../src/Duxel.Browser.App/wwwroot/",import.meta.url);
const { frameBuffers } = await import(new URL("gpu-pipelines.js",root));

function simulatedDevice() {
    const device = {
        created:0, written:0, live:new Set(), limits:{minUniformBufferOffsetAlignment:256},
        createBuffer({size}) {
            const buffer = {size,data:new Uint8Array(size),destroy() {
                assert(device.live.delete(buffer),"A buffer is destroyed once");
            }};
            device.live.add(buffer);
            device.created++;
            return buffer;
        },
        queue:{writeBuffer(buffer,offset,bytes) {
            assert(device.live.has(buffer),"A destroyed buffer is never written");
            buffer.data.set(bytes,offset);
            device.written += bytes.byteLength;
        }}
    };
    return device;
}

function screen() {
    const device = simulatedDevice(), frame = frameBuffers(device);
    let draws = [];
    return {
        device, frame,
        stream(bytes,...key) {
            const item = frame.stream(bytes,...key);
            draws.push([item.gpu,bytes.slice()]);
            return item;
        },
        submit(drawn = true) {
            const written = device.written;
            frame.flush(drawn);
            for (const [gpu,bytes] of draws) {
                assert(device.live.has(gpu),"A buffer drawn in this frame is still alive");
                assert(Buffer.compare(gpu.data.subarray(0,bytes.length),bytes)===0,"Every draw reads its own geometry");
            }
            draws = [];
            device.written = 0;
            return written;
        }
    };
}

const content = (seed,length) => Uint8Array.from({length},(_,i)=>(seed*31+i*7)&255);

test("a stream added before retained layers does not upload them again", () => {
    const s = screen();
    const layers = Array.from({length:20},(_,i)=>content(i,4000));
    const draw = extra => {
        for (let i=0;i<extra;i++) s.stream(content(90+i,100+i*3000));
        const hits = layers.map((bytes,i)=>s.stream(bytes,2,i+1,7)).filter(item=>item.hit).length;
        return [hits,s.submit()];
    };
    assert.deepEqual(draw(0),[0,80000]);
    assert.deepEqual(draw(0),[20,0]);
    assert.deepEqual(draw(1),[20,100]);
    assert.deepEqual(draw(2),[20,3200]);
    assert.deepEqual(draw(0),[20,0]);
    layers.reverse();
    assert.equal(s.stream(layers[0],2,20,7).hit,true,"Reordered layers keep their buffers");
});

test("a changed layer uploads itself only", () => {
    const s = screen(), a = content(1,300), b = content(2,300);
    s.stream(a,0,1,1); s.stream(b,0,2,1); s.submit();
    const changed = content(3,300);
    assert.equal(s.stream(changed,0,1,2).hit,false);
    assert.equal(s.stream(b,0,2,1).hit,true);
    assert.equal(s.submit(),300);
    assert.equal(s.stream(changed,0,1,2,1).hit,false,"Both halves of the revision count");
    s.submit();
    // The vertices and indices of a layer share its revision and can have the same length.
    s.stream(content(4,300),0,3,1);
    assert.equal(s.stream(content(5,300),1,3,1).hit,false,"Vertices and indices have their own buffers");
    s.submit();
});

test("copies of a layer with different revisions keep their buffers", () => {
    const s = screen(), copies = Array.from({length:10},(_,i)=>content(i,500+i*300));
    const draw = order => {
        const items = order.map(i=>s.stream(copies[i],2,1,i+1));
        assert.equal(new Set(items.map(item=>item.gpu)).size,order.length);
        return s.submit();
    };
    const order = copies.map((_,i)=>i);
    assert(draw(order)>0);
    assert.equal(draw(order),0);
    assert(draw(order.toReversed())>0);
    const same = s.stream(copies[0],2,1,1), again = s.stream(copies[0],2,1,1);
    assert.equal(same.gpu,again.gpu,"Neighboring copies with the same revision share a buffer");
});

test("a layer that replaces a hidden one takes its buffer, and unused buffers are released", () => {
    const s = screen(), page = content(1,5000), popup = content(2,3000);
    const show = (frames,id) => {
        let item;
        for (let i=0;i<frames;i++) {
            s.stream(page,0,1,1);
            if (id) item = s.stream(popup,0,id,1);
            s.submit();
        }
        return item?.gpu;
    };
    const first = show(20,2);
    show(20);
    for (let id=3;id<9;id++) {
        assert.equal(show(20,id),first,"Every popup uses the same buffer");
        show(20);
    }
    assert.equal(s.device.live.size,2);
    for (let i=0;i<1000;i++) s.submit(false);
    assert.equal(s.device.live.size,2,"Texture updates do not age layers");
    show(280);
    assert.equal(s.device.live.size,1);
    assert.equal(s.stream(page,0,1,1).hit,true,"The visible layer stays");
});

test("unused buffers of many sizes stay within the memory limit", () => {
    const s = screen(), megabyte = 1024*1024;
    // Every size is used once, so no later layer can take the buffer.
    for (let i=0;i<7;i++) for (let copy=0;copy<4;copy++) s.stream(new Uint8Array(megabyte/4*2**i),0,1+i*4+copy,1);
    s.submit();
    for (let i=0;i<32;i++) s.submit();
    let held = 0;
    for (const {size} of s.device.live) held += size;
    assert(held <= 16*megabyte,"Held bytes: "+held);
    s.stream(content(1,64));
    s.submit();
    s.frame.dispose();
    assert.equal(s.device.live.size,0);
});

test("layers with a new identity in every frame reuse earlier buffers", () => {
    const s = screen();
    for (let i=0;i<400;i++) {
        s.stream(content(i,5000),0,10+i,1);
        s.submit();
    }
    assert(s.device.created<=32,"Created buffers: "+s.device.created);
});

test("random frames always draw the requested geometry", () => {
    for (let seed=1;seed<=20;seed++) {
        let state = seed*7919;
        const next = n => (state = (state*1103515245+12345)&0x7fffffff)%65521%n;
        const s = screen(), layers = [];
        for (let f=0;f<400;f++) {
            const streams = next(14);
            for (let i=0;i<streams;i++) {
                if (next(4)===0) { s.stream(content(next(250),4*(1+next(600)))); continue; }
                const id = next(9), target = next(4), at = id*4+target;
                if (!layers[at] || next(12)===0) layers[at] = {bytes:content(next(250),4*(1+next(600))),low:f+1,high:next(3)};
                const {bytes,low,high} = layers[at];
                s.stream(bytes,target,id+1,low,high);
            }
            s.submit(next(5)!==0);
        }
        s.frame.dispose();
        assert.equal(s.device.live.size,0);
    }
});
