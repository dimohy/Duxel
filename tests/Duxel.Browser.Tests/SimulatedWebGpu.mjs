// Runs the actual WebGPU renderer on a simulated device. As on a real one, queue writes run at once and
// the passes of a frame run in order at submission. The picture of a texture is the list of draws in it.
import assert from "node:assert/strict";
import { memory, meshInstances, volume } from "./SimulatedWebGl.mjs";

globalThis.GPUBufferUsage = {UNIFORM:64,VERTEX:32,INDEX:16,COPY_DST:8,STORAGE:128};
globalThis.GPUTextureUsage = {COPY_SRC:1,COPY_DST:2,TEXTURE_BINDING:4,RENDER_ATTACHMENT:16};
globalThis.GPUShaderStage = {VERTEX:1,FRAGMENT:2,COMPUTE:4};
globalThis.GPUBuffer = class {
    constructor(device,size) {
        this.device = device;
        this.size = size;
        this.data = new Uint8Array(size);
    }
    getMappedRange() { return this.data.buffer; }
    unmap() {}
    destroy() {
        assert(!this.destroyed);
        this.destroyed = true;
    }
};

const root = process.env.DUXEL_BROWSER_SCRIPTS ? new URL(process.env.DUXEL_BROWSER_SCRIPTS) : new URL("../../src/Duxel.Browser.App/wwwroot/",import.meta.url);
const { createWebGpu } = await import(new URL("webgpu.js",root));

function simulatedDevice() {
    const textures = new Set(), buffers = new Set(), alive = resource => assert(!resource.destroyed,"A destroyed resource is never used");
    const device = {
        textures, buffers, created:0, groups:0, turns:[], pipelines:[], features:new Set(),
        limits:{minUniformBufferOffsetAlignment:256,maxTextureDimension2D:8192},
        lost:new Promise(() => {}),
        pushErrorScope() {}, popErrorScope:async () => null, addEventListener(_,listener) { device.fail = message => listener({error:{message}}); }, destroy() {},
        createBindGroupLayout:() => ({}), createPipelineLayout:() => ({}), createShaderModule:() => ({}), createSampler:() => ({}),
        createRenderPipelineAsync:async descriptor => {
            device.pipelines.push(descriptor.label);
            await device.compiling;
            return descriptor;
        },
        createComputePipelineAsync:async descriptor => descriptor,
        createRenderPipeline(descriptor) {
            device.pipelines.push("Now "+descriptor.label);
            return descriptor;
        },
        createBuffer({size,usage}) {
            const buffer = new GPUBuffer(device,size);
            buffer.usage = usage;
            buffers.add(buffer);
            return buffer;
        },
        createBindGroup({entries}) {
            device.groups++;
            return {entries};
        },
        createTexture({size:[width,height,...depth],dimension="2d",format,usage,sampleCount=1}) {
            const cells = {rgba16float:8,rgba8snorm:4,r16float:2}[format];
            assert.equal(depth.length,Number(dimension==="3d"));
            const texture = {
                width,height,format,usage,sampleCount,picture:null,
                volume:dimension==="3d" ? volume([width,height,...depth],cells) : null, cellBytes:cells,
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
            let open = null, finished = false;
            return {
                beginRenderPass({colorAttachments:[color],depthStencilAttachment:depth}) {
                    assert(!open && !finished,"Passes follow each other");
                    const pass = open = {color,depth,draws:[]}, state = {groups:[],vertices:[]};
                    passes.push(pass);
                    const draw = (...range) => {
                        assert.equal(open,pass);
                        if (range.length === 3) device.turns.push(range[2]/4);
                        pass.draws.push({...state,groups:[...state.groups],vertices:[...state.vertices],range});
                    };
                    return {
                        setPipeline(pipeline) { state.pipeline = pipeline; },
                        setScissorRect(...area) { state.scissor = area; },
                        setVertexBuffer(slot,buffer,offset=0) { state.vertices[slot] = {buffer,offset}; },
                        setIndexBuffer(buffer) { state.indices = buffer; },
                        setBindGroup(i,{entries},offsets) {
                            state.groups[i] = entries;
                            if (offsets) state.offset = offsets[0];
                        },
                        draw, drawIndexed:draw,
                        end() {
                            assert.equal(open,pass,"A pass ends once");
                            open = null;
                        }
                    };
                },
                beginComputePass() {
                    assert(!open && !finished,"Passes follow each other");
                    const pass = open = {steps:[]};
                    let pipeline, step;
                    passes.push(pass);
                    return {
                        setPipeline(value) { pipeline = value; },
                        setBindGroup(_,{entries},offsets) { step = {entries,offset:offsets[0]}; },
                        dispatchWorkgroups() {
                            assert(pipeline.compute);
                            pass.steps.push(step);
                        },
                        end() {
                            assert.equal(open,pass,"A pass ends once");
                            open = null;
                        }
                    };
                },
                finish() {
                    assert(!open && !finished,"An encoder finishes once, after its passes");
                    finished = true;
                    return passes;
                }
            };
        },
        queue:{
            writeBuffer(buffer,offset,data,start=0,length=(data.length ?? data.byteLength)-start) {
                alive(buffer);
                const size = data.BYTES_PER_ELEMENT ?? 1;
                const source = new Uint8Array(data.buffer ?? data,(data.byteOffset ?? 0)+start*size,length*size);
                buffer.data.set(source,offset);
            },
            writeTexture({texture,origin},bytes,{bytesPerRow,rowsPerImage},size) {
                alive(texture);
                if (texture.volume) {
                    assert.deepEqual([bytesPerRow,rowsPerImage],[size[0]*texture.cellBytes,size[1]]);
                    texture.volume.write(origin,size,bytes);
                } else texture.picture = "image "+bytes[0];
            },
            submit(buffers) {
                device.passes = buffers.flat();
                device.depthClears = 0;
                for (const {steps,color,depth,draws} of device.passes) {
                    if (steps) {
                        steps.forEach(simulate);
                        continue;
                    }
                    const target = (color ?? depth).view.texture;
                    if (color) attach(target,color.loadOp,color.storeOp);
                    if (depth) attach(depth.view.texture,depth.depthLoadOp,depth.depthStoreOp);
                    const picture = (color?.loadOp ?? depth.depthLoadOp) === "clear" ? [] : [...target.picture];
                    // The number of draws that the depth buffer holds. Every draw that reads it reports them.
                    let written = depth?.depthLoadOp === "load" ? depth.view.texture.written : 0;
                    for (const draw of draws) {
                        const {groups:[entries],pipeline,offset,scissor} = draw, {label} = pipeline;
                        assert.deepEqual([pipeline.multisample?.count ?? 1,pipeline.fragment?.targets.length ?? 0,Boolean(pipeline.depthStencil)],
                            [target.sampleCount,color ? 1 : 0,Boolean(depth)],label+" fits its pass");
                        if (label === "Depth clear") {
                            assert.deepEqual(scissor,[0,0,target.width,target.height],"The whole depth buffer is cleared");
                            assert.deepEqual([pipeline.depthStencil.depthCompare,pipeline.fragment.targets[0].writeMask],["always",0]);
                            device.depthClears++;
                            written = 0;
                            continue;
                        }
                        const under = pipeline.depthStencil?.depthWriteEnabled ? {depth:written++} : {};
                        const read = e => {
                            alive(e.resource.texture);
                            assert.notEqual(e.resource.texture,target,"A pass never samples its own target");
                            return e.resource.texture.picture;
                        };
                        const constants = entries[0].resource.buffer;
                        alive(constants);
                        const words = new Uint32Array(constants.data.buffer,offset,entries[0].resource.size/4);
                        const seen = entries.slice(1).filter(e=>e.resource.texture);
                        // Only meshes draw a range of instances. A UI draw has its first element at word 29.
                        // A shader brush has its parameters first.
                        if (draw.range.length === 5) picture.push(...meshes(draw,words,read,!color).map(item => ({...item,...under})));
                        else if (label === "Composite") picture.push({post:read(seen[0]),effects:[...new Float32Array(words.buffer,offset,4)]});
                        else if (label === "Particles") picture.push({system:storage(entries[1])[0],steps:storage(entries[2])[0],...under});
                        else picture.push(seen.length ? {first:words[29],source:read(seen[0]),...under} : {brush:words[0]});
                    }
                    target.picture = picture;
                    if (depth) depth.view.texture.written = written;
                    if (color?.resolveTarget) color.resolveTarget.texture.picture = picture;
                }
            }
        }
    };
    // Samples survive a pass only when it stores them.
    function attach(texture,loadOp,storeOp) {
        alive(texture);
        if (loadOp === "load") assert(texture.stored,"A pass loads only samples that an earlier one has stored");
        if (texture.usage&GPUTextureUsage.TRANSIENT_ATTACHMENT) {
            assert.equal(texture.usage,GPUTextureUsage.TRANSIENT_ATTACHMENT|GPUTextureUsage.RENDER_ATTACHMENT);
            assert.deepEqual([loadOp,storeOp],["clear","discard"],"A transient attachment lives for one pass");
        }
        texture.stored = storeOp === "store";
    }
    const storage = ({resource:{buffer}}) => {
        alive(buffer);
        return new Float32Array(buffer.data.buffer);
    };
    // The first number of a particle buffer counts the steps since the first number of the seeds was written.
    function simulate({entries:[params,,input,output],offset}) {
        const preserve = new Uint32Array(params.resource.buffer.data.buffer,offset)[37];
        assert.notEqual(input.resource.buffer,output.resource.buffer);
        storage(output)[0] = (preserve ? storage(input)[0] : 0)+1;
    }
    function meshes({groups:[scene,material,lights],vertices,indices,pipeline:{label,fragment,vertex},offset,range},words,read,casting) {
        const floats = new Float32Array(words.buffer,offset,words.length);
        const numbers = ({buffer,offset},stride) => {
            alive(buffer);
            const all = new Float32Array(buffer.data.buffer);
            return i => all.subarray(offset/4+i*stride,offset/4+(i+1)*stride);
        };
        alive(indices);
        const indexData = new Uint32Array(indices.data.buffer), [count,instances,first,base,firstInstance] = range;
        const record = numbers(vertices[1],24);
        const layout = vertex.buffers[0];
        assert.deepEqual([vertex.entryPoint,layout.attributes.length],layout.arrayStride===36 ? ["rigid",4] : ["mesh",6]);
        const items = meshInstances({count,instances,index:i => indexData[first+i]+base,vertex:numbers(vertices[0],layout.arrayStride/4),
            instance:i => record(firstInstance+i),bone:numbers({buffer:scene[1].resource.buffer,offset:0},16),firstBone:words[64]});
        const outline = label === "Solid shadow map";
        assert.equal(/shadow map/i.test(label),casting);
        const draw = {camera:floats[0],image:outline ? null : read(material[0])};
        const atlas = read(scene[3]);
        const network = label.endsWith("TSNC") ? material[4].resource.buffer.data.buffer : null;
        if (!casting) Object.assign(draw,{opacity:floats[59],blended:Boolean(fragment.targets[0].blend),mapping:[...floats.subarray(60,64)],
            maps:label.endsWith("scene") ? [] : material.slice(1).filter(e => e.resource.texture).map(read),
            network:network && [new Uint32Array(network)[0]*4,new Uint32Array(network)[1],new Float32Array(network)[4]],
            shadow:floats[56]>0 ? atlas : null,
            light:/^(Solid l|L)ight /.test(label) ? {constants:[...floats.subarray(68,116)],volumes:lights.slice(1).map(e => {
                alive(e.resource.texture);
                return e.resource.texture.volume.cells;
            })} : null});
        return items.map(item => ({...item,...draw}));
    }
    return device;
}

export async function webGpuScreen(width = 800, height = 600, features = [], vendor = "intel") {
    const device = simulatedDevice(), heap = memory();
    device.features = new Set(features);
    Object.defineProperty(globalThis,"navigator",{configurable:true,value:{gpu:{
        getPreferredCanvasFormat:() => "bgra8unorm",
        requestAdapter:async () => ({features:device.features,info:{vendor},requestDevice:async () => device})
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
        device, renderer, heap, identity, content,
        get picture() { return canvas.picture; },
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
