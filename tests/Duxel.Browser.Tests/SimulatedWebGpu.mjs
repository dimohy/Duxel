// Runs the actual WebGPU renderer on a simulated device. As on a real one, queue writes run at once and
// the passes of a frame run in order at submission. The picture of a texture is the list of draws in it.
import assert from "node:assert/strict";
import { memory } from "./SimulatedWebGl.mjs";

globalThis.GPUBufferUsage = {UNIFORM:64,VERTEX:32,INDEX:16,COPY_DST:8,STORAGE:128};
globalThis.GPUTextureUsage = {COPY_SRC:1,COPY_DST:2,TEXTURE_BINDING:4,RENDER_ATTACHMENT:16};
globalThis.GPUShaderStage = {VERTEX:1,FRAGMENT:2,COMPUTE:4};
globalThis.GPUBuffer = class {
    constructor(device,size) {
        this.device = device;
        this.size = size;
        this.data = new Uint8Array(size);
    }
    destroy() {
        assert(!this.destroyed);
        this.destroyed = true;
    }
};

const root = process.env.DUXEL_BROWSER_SCRIPTS ? new URL(process.env.DUXEL_BROWSER_SCRIPTS) : new URL("../../src/Duxel.Browser.App/wwwroot/",import.meta.url);
const { createWebGpu } = await import(new URL("webgpu.js",root));

function simulatedDevice() {
    const textures = new Set(), alive = resource => assert(!resource.destroyed,"A destroyed resource is never used");
    const device = {
        textures, created:0, groups:0, features:new Set(),
        limits:{minUniformBufferOffsetAlignment:256,maxTextureDimension2D:8192},
        lost:new Promise(() => {}),
        pushErrorScope() {}, popErrorScope:async () => null, addEventListener(_,listener) { device.fail = message => listener({error:{message}}); }, destroy() {},
        createBindGroupLayout:() => ({}), createPipelineLayout:() => ({}), createShaderModule:() => ({}), createSampler:() => ({}),
        createRenderPipelineAsync:async () => ({}), createComputePipelineAsync:async () => ({}),
        createRenderPipeline:() => ({}),
        createBuffer:({size}) => new GPUBuffer(device,size),
        createBindGroup({entries}) {
            device.groups++;
            return {entries};
        },
        createTexture({size:[width,height],format,usage,sampleCount=1}) {
            const texture = {
                width,height,format,usage,sampleCount,picture:null,
                createView:() => ({texture}),
                destroy() {
                    alive(texture);
                    texture.destroyed = true;
                    textures.delete(texture);
                }
            };
            textures.add(texture);
            device.created++;
            return texture;
        },
        createCommandEncoder() {
            const passes = [];
            return {
                beginRenderPass({colorAttachments:[color]}) {
                    const pass = {color,draws:[]};
                    let group, offset;
                    passes.push(pass);
                    const draw = () => pass.draws.push({entries:group.entries,offset});
                    return {
                        setPipeline() {}, setScissorRect() {}, setVertexBuffer() {}, setIndexBuffer() {}, end() {},
                        setBindGroup(_,value,offsets) {
                            group = value;
                            offset = offsets[0];
                        },
                        draw, drawIndexed:draw
                    };
                },
                finish:() => passes
            };
        },
        queue:{
            writeBuffer(buffer,offset,data,start=0,length=(data.length ?? data.byteLength)-start) {
                alive(buffer);
                const size = data.BYTES_PER_ELEMENT ?? 1;
                const source = new Uint8Array(data.buffer ?? data,(data.byteOffset ?? 0)+start*size,length*size);
                buffer.data.set(source,offset);
            },
            writeTexture({texture},bytes) {
                alive(texture);
                texture.picture = "image "+bytes[0];
            },
            submit([passes]) {
                for (const {color,draws} of passes) {
                    const target = color.view.texture;
                    alive(target);
                    const picture = color.loadOp === "clear" ? [] : [...target.picture];
                    for (const {entries,offset} of draws) {
                        const words = new Uint32Array(entries[0].resource.buffer.data.buffer,offset,64);
                        const seen = entries.slice(1).filter(e=>e.resource.texture).map(e => {
                            alive(e.resource.texture);
                            assert.notEqual(e.resource.texture,target,"A pass never samples its own target");
                            return e.resource.texture.picture;
                        });
                        // A UI draw has its first element at word 29. A shader brush has its parameters first.
                        picture.push(seen.length ? {first:words[29],source:seen[0]} : {brush:words[0]});
                    }
                    target.picture = picture;
                    if (color.resolveTarget) color.resolveTarget.texture.picture = picture;
                }
            }
        }
    };
    return device;
}

export async function webGpuScreen(width = 800, height = 600) {
    const device = simulatedDevice(), heap = memory();
    Object.defineProperty(globalThis,"navigator",{configurable:true,value:{gpu:{
        getPreferredCanvasFormat:() => "bgra8unorm",
        requestAdapter:async () => ({features:new Set(),requestDevice:async () => device})
    }}});
    let canvas;
    const context = {
        configure() {}, unconfigure() {},
        getCurrentTexture:() => canvas = {width,height,createView() { return {texture:this}; }}
    };
    const renderer = await createWebGpu({getContext:() => context},Promise.resolve(heap),error => { throw error; },() => {});
    const identity = heap.put(new Float32Array([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]));
    const shapes = heap.put(new Uint8Array(4096)), parameters = new Map();
    function content(w,h,draws) {
        renderer.upload(2,shapes,4096,0,0,0);
        renderer.layer(identity,0,0,w,h,false,0);
        for (const [first,texture] of draws) {
            renderer.state(0,0,w,h,0,0,1,texture,0,false,0,false);
            renderer.draw(1,0,first,1,1);
        }
    }
    return {
        device, renderer,
        // Each draw is [first element, texture id].
        group(id,w,h,draws) {
            renderer.target(id,0,0,w,h,w,h);
            content(w,h,draws);
        },
        brush(id,w,h,value) {
            if (!parameters.has(value)) parameters.set(value,heap.put(new Uint32Array([value,...new Array(11).fill(0)])));
            renderer.brush(id,w,h,"return first;",w,h,0,0,0,0,identity,parameters.get(value));
        },
        image(id,value) {
            const pixels = heap.put(new Uint8Array([value,0,0,255]));
            renderer.texture(id,0,0,1,1,0,0,1,1,pixels,4,false,false);
        },
        remove(id) { renderer.texture(id,2,0,0,0,0,0,0,0,0,0,false,false); },
        frame(updates,draws) {
            renderer.begin(0,false);
            updates?.();
            if (draws) {
                renderer.target(0,0,0,width,height,0,0);
                content(width,height,draws);
            }
            renderer.end();
            return draws && canvas.picture;
        }
    };
}
