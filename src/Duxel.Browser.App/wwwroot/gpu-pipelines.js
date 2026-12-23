import { uiShader, uiVertexBuffers } from "./gpu-ui.js";
import { meshShader, meshVertexBuffers, compositeShader, brushShader } from "./gpu-mesh.js";
import { particleShader } from "./gpu-particles.js";
import { retainedStreams } from "./retained-streams.js";

export const samples = 4;
export const depthFormat = "depth24plus";
export const uniformBytes = 256;

// Build and check the pipelines before acquiring the visible canvas. An unsupported
// adapter or failed initialization must leave the canvas free for WebGL 2.
export async function pipelines(device, format) {
    const {VERTEX: vs, FRAGMENT: fs, COMPUTE: cs} = GPUShaderStage;
    const uniform = {visibility:vs|fs|cs, buffer:{type:"uniform",hasDynamicOffset:true}};
    const storage = visibility => ({visibility,buffer:{type:"read-only-storage"}});
    const texture = {visibility:fs,texture:{}};
    const sampler = {visibility:fs,sampler:{}};
    function layout(entries) {
        const bind = device.createBindGroupLayout({entries:[uniform,...entries].map((entry,binding)=>({binding,...entry}))});
        const pipeline = device.createPipelineLayout({bindGroupLayouts:[bind]});
        return {bind,pipeline};
    }
    const ui = layout([storage(vs|fs),storage(vs),sampler,texture,texture]);
    const modelEntries = [storage(vs),texture,sampler,{visibility:fs,texture:{sampleType:"depth"}}];
    const model = layout(modelEntries);
    const mapped = layout([...modelEntries,texture,texture]);
    const paired = device.features.has("texture-compression-bc") || device.features.has("texture-compression-etc2")
        ? layout([...modelEntries,texture,texture,texture]) : null;
    const neural = device.features.has("texture-compression-bc")
        ? layout([...modelEntries,texture,texture,texture,storage(fs)]) : null;
    const post = layout([texture,sampler]);
    const brush = layout([]);
    const step = layout([storage(cs),storage(cs),{visibility:cs,buffer:{type:"storage"}}]);
    const sprites = layout([storage(vs),storage(vs)]);
    const module = (label,code) => device.createShaderModule({ label, code });
    const shape = module("Duxel UI",uiShader);
    const mesh = module("Duxel 3D",meshShader);
    const effects = module("Duxel post processing",compositeShader);
    const bodies = module("Duxel particles",particleShader);
    const over = {srcFactor:"one",dstFactor:"one-minus-src-alpha"};
    const color = {format,blend:{color:over,alpha:over}};
    const pending = [];
    function render(label,group,shader,vertex,fragment,buffers,depth,count=samples,shadow=false) {
        const item = {layout:group.bind};
        const descriptor = {
            label, layout:group.pipeline, vertex:{module:shader,entryPoint:vertex,buffers},
            fragment:{module:shader,entryPoint:fragment,targets:shadow ? [] : [color]},
            depthStencil:{format:depthFormat,depthWriteEnabled:depth,depthCompare:depth ? "less-equal" : "always"},
            primitive:{topology:vertex==="quad" ? "triangle-strip" : "triangle-list"},
            multisample:{count}
        };
        pending.push(device.createRenderPipelineAsync(descriptor).then(value=>item.pipeline=value));
        return item;
    }
    const pair = (...args) => [render(...args,false),render(...args,true)];
    const result = {
        triangles:pair("UI triangles",ui,shape,"triangle","triangleInk",uiVertexBuffers),
        quads:pair("UI quads",ui,shape,"quad","quadInk",[]),
        meshes:pair("Scene",model,mesh,"mesh","material",meshVertexBuffers),
        mapped:pair("Material maps",mapped,mesh,"mesh","mappedMaterial",meshVertexBuffers),
        paired:paired && pair("Material pairs",paired,mesh,"mesh","pairedMaterial",meshVertexBuffers),
        neural:neural && pair("TSNC",neural,mesh,"mesh","neuralMaterial",meshVertexBuffers),
        shadow:render("Shadow map",model,mesh,"mesh","caster",meshVertexBuffers,true,1,true),
        composite:render("Composite",post,effects,"screen","composite",[],false),
        particles:pair("Particles",sprites,bodies,"polygon","tint",[]),
        step:{layout:step.bind},
        reduceBackdrop() {
            const shader = module("Duxel backdrop reduction",`
@group(0) @binding(1) var inputImage: texture_2d<f32>;
@group(0) @binding(2) var smoothSampler: sampler;
@fragment fn reduce(@builtin(position) p: vec4f) -> @location(0) vec4f {
    let uv = (p.xy * 2.0) / vec2f(textureDimensions(inputImage));
    return textureSampleLevel(inputImage, smoothSampler, uv, 0.0);
}`);
            return {layout:post.bind,pipeline:device.createRenderPipeline({
                label:"Duxel backdrop reduction", layout:post.pipeline,
                vertex:{module:effects,entryPoint:"screen"},
                fragment:{module:shader,entryPoint:"reduce",targets:[{format}]}
            })};
        },
        filter(code, prepare = false) {
            const shader = module("Duxel backdrop",code);
            const descriptor = {
                label:"Duxel backdrop", layout:post.pipeline,
                vertex:{module:effects,entryPoint:"screen"},
                fragment:{module:shader,entryPoint:"main",targets:[color]},
                depthStencil:{format:depthFormat,depthWriteEnabled:false,depthCompare:"always"},
                multisample:{count:samples}
            };
            if (!prepare) return {layout:post.bind,pipeline:device.createRenderPipeline(descriptor)};
            let pipeline, error;
            device.createRenderPipelineAsync(descriptor).then(
                value => { pipeline ??= value; },
                reason => { error = reason; }
            );
            return {
                layout:post.bind,
                get pipeline() {
                    if (error) throw error;
                    // Immediate input can precede the promise. Never omit a visible draw.
                    return pipeline ??= device.createRenderPipeline(descriptor);
                }
            };
        },
        brush(body) {
            const shader = module("Duxel shader brush",brushShader(body));
            const pipeline = device.createRenderPipeline({
                layout:brush.pipeline, vertex:{module:shader,entryPoint:"screen"},
                fragment:{module:shader,entryPoint:"brushColor",targets:[{format}]}
            });
            return {pipeline,layout:brush.bind};
        }
    };
    pending.push(device.createComputePipelineAsync({label:"Particle simulation",layout:step.pipeline,
        compute:{module:bodies,entryPoint:"simulate"}}).then(value=>result.step.pipeline=value));
    await Promise.all(pending);
    return result;
}

// Uniform pages and streamed geometry are reused across frames. Each draw receives
// a distinct slice, even if the same .NET scratch storage is reused in the next call.
export function frameBuffers(device,recordSize=uniformBytes) {
    const pages = [], streams = [], instancePages = [];
    const alignment = device.limits.minUniformBufferOffsetAlignment;
    const stride = Math.ceil(recordSize/alignment)*alignment;
    const pageBytes = stride*1024;
    const {UNIFORM,VERTEX,INDEX,COPY_DST,STORAGE} = GPUBufferUsage;
    let slot = 0, index = 0;
    function buffer(size,usage) { return device.createBuffer({size,usage:usage|COPY_DST}); }
    function constants() {
        const i = Math.floor(index/1024);
        const offset = index++ % 1024 * stride;
        if (!pages[i]) {
            const cpu = new ArrayBuffer(pageBytes);
            pages.push({ floats:new Float32Array(cpu), words:new Uint32Array(cpu), slices:[],
                binding:{buffer:buffer(pageBytes,UNIFORM),size:recordSize} });
        }
        const page = pages[i];
        const at = offset/4;
        return page.slices[offset / stride] ??= {
            binding:page.binding, offset, floats:page.floats.subarray(at,at+recordSize/4), words:page.words.subarray(at,at+recordSize/4)
        };
    }
    // Pack small immutable slices for the shadow and color passes into the same
    // upload. A large batch gets its own page and never straddles two buffers.
    let instanceIndex = 0;
    function instances(bytes) {
        let page = instancePages[instanceIndex];
        if (page?.used && page.used + bytes.byteLength > page.cpu.byteLength)
            page = instancePages[++instanceIndex];
        if (!page || page.cpu.byteLength < bytes.byteLength) {
            page?.gpu.destroy();
            const size = Math.max(128*1024,2**Math.ceil(Math.log2(bytes.byteLength)));
            page = instancePages[instanceIndex] = {gpu:buffer(size,VERTEX),cpu:new Uint8Array(size),used:0};
        }
        const offset = page.used;
        page.cpu.set(bytes,offset);
        page.used += bytes.byteLength;
        return {buffer:page.gpu,offset};
    }
    const capacityOf = length => Math.max(64,2**Math.ceil(Math.log2(length)));
    const dynamicBuffer = size => buffer(size,VERTEX|INDEX|STORAGE);
    // Dynamic geometry uses the next slot and is written in every frame.
    function dynamicStream(bytes) {
        let item = streams[slot];
        if (!item || item.gpu.size < bytes.byteLength) {
            item?.gpu.destroy();
            item = streams[slot] = { gpu: dynamicBuffer(capacityOf(bytes.byteLength)), hit: false };
        }
        slot++;
        device.queue.writeBuffer(item.gpu,0,bytes);
        return item;
    }
    const retained = retainedStreams({
        create:length => dynamicBuffer(capacityOf(length)),
        capacity:capacityOf,
        write:(gpu,bytes) => device.queue.writeBuffer(gpu,0,bytes),
        destroy:gpu => gpu.destroy(),
        spareLimit:16*1024*1024
    });
    function stream(bytes, target = -1, geometry = 0, low = 0, high = 0) {
        if (geometry === 0) return dynamicStream(bytes);
        return retained.stream(bytes,target,geometry,low,high);
    }
    function flush(screenDrawn = false) {
        for(let i=0;i*1024<index;i++) {
            const page = pages[i];
            device.queue.writeBuffer(page.binding.buffer,0,page.words.buffer,0,Math.min(1024,index-i*1024)*stride);
        }
        for(let i=0;i<=instanceIndex && i<instancePages.length;i++) {
            const page = instancePages[i];
            if (page.used) device.queue.writeBuffer(page.gpu,0,page.cpu.buffer,0,page.used);
            page.used = 0;
        }
        slot = index = instanceIndex = 0;
        retained.endFrame(screenDrawn);
    }
    function dispose() {
        for(const p of pages) p.binding.buffer.destroy();
        for(const b of streams) b.gpu.destroy();
        retained.dispose();
        for(const page of instancePages) page.gpu.destroy();
    }
    return {constants,stream,instances,flush,dispose};
}
