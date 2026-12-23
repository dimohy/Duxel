// Runs the actual WebGL 2 renderer on a simulated context, which keeps the state that a draw depends on.
import assert from "node:assert/strict";

const root = process.env.DUXEL_BROWSER_SCRIPTS ? new URL(process.env.DUXEL_BROWSER_SCRIPTS) : new URL("../../src/Duxel.Browser.App/wwwroot/",import.meta.url);
const { createRenderer } = await import(new URL("webgl.js",root));

// Wasm memory with a simple allocator. The renderer receives addresses, as it does from .NET.
export function memory() {
    const heap = new ArrayBuffer(16*1024*1024);
    let end = 64;
    return {
        put(bytes) {
            const at = end;
            new Uint8Array(heap).set(new Uint8Array(bytes.buffer,bytes.byteOffset,bytes.byteLength),at);
            end = Math.ceil((end+bytes.byteLength)/16)*16;
            return at;
        },
        localHeapViewU8:() => new Uint8Array(heap),
        localHeapViewU32:() => new Uint32Array(heap),
        localHeapViewF32:() => new Float32Array(heap)
    };
}

export function simulatedWebGl() {
    const calls = {}, draws = [], live = new Set();
    const state = {calls,draws,live,error:0,uploaded:0};
    const defaultArray = {attributes:[]};
    let array = defaultArray, vertices = null;
    const bound = type => type === "ELEMENT_ARRAY_BUFFER" ? array.indices : vertices;
    const read = buffer => {
        assert(live.has(buffer),"A deleted buffer is never drawn");
        return Buffer.from(buffer.data);
    };
    const methods = {
        getError() {
            const error = state.error;
            state.error = 0;
            return error;
        },
        getExtension:() => null,
        getParameter:() => 8192,
        getProgramParameter:(_,name) => name === "ACTIVE_UNIFORMS" ? 0 : true,
        getShaderParameter:() => true,
        checkFramebufferStatus:() => "FRAMEBUFFER_COMPLETE",
        createVertexArray:() => ({attributes:[]}),
        bindVertexArray(item) { array = item ?? defaultArray; },
        createBuffer() {
            const buffer = {data:new Uint8Array(0)};
            live.add(buffer);
            return buffer;
        },
        deleteBuffer(buffer) { live.delete(buffer); },
        bindBuffer(type,buffer) {
            assert(live.has(buffer),"A deleted buffer is never bound");
            // WebGL keeps index buffers apart from all other buffers.
            const indices = type === "ELEMENT_ARRAY_BUFFER";
            assert.equal(buffer.indices ??= indices,indices);
            if (indices) array.indices = buffer;
            else vertices = buffer;
        },
        bufferData(type,bytes) {
            bound(type).data = new Uint8Array(bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength));
            state.uploaded += bytes.byteLength;
        },
        vertexAttribPointer(i) { array.attributes[i] = vertices; },
        vertexAttribIPointer(i) { array.attributes[i] = vertices; },
        drawElements() { draws.push({vertices:read(array.attributes[0]),indices:read(array.indices)}); },
        drawArraysInstanced() { draws.push({shapes:read(array.attributes[1])}); }
    };
    const constants = {NO_ERROR:0,CONTEXT_LOST_WEBGL:0x9242};
    const gl = new Proxy({drawingBufferWidth:800,drawingBufferHeight:600},{
        get(target,name) {
            if (name in target) return target[name];
            if (/^[A-Z]/.test(name)) return constants[name] ?? name;
            return target[name] = (...args) => {
                calls[name] = (calls[name] ?? 0)+1;
                return name in methods ? methods[name](...args) : name.startsWith("create") ? {} : undefined;
            };
        }
    });
    state.context = gl;
    return state;
}

export function webGlScreen(onError = error => { throw error; }) {
    const device = simulatedWebGl(), heap = memory();
    const renderer = createRenderer({getContext:() => device.context},heap,onError);
    renderer.configure("","");
    const identity = heap.put(new Float32Array([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]));
    const layer = () => renderer.layer(identity,0,0,800,600,false,0);
    return {
        device, heap, renderer, layer,
        group(id,width,height) { renderer.target(id,0,0,width,height,width,height); },
        frame(content = () => {},screen = true) {
            renderer.begin(0,false);
            if (screen) renderer.target(0,0,0,800,600,0,0);
            else this.group(9,800,600);
            content();
            return renderer.end();
        }
    };
}
