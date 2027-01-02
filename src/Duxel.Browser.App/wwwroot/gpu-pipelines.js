import { uiShader, uiVertexBuffers } from "./gpu-ui.js";
import { meshShader, lightMeshShader, meshVertexBuffers, rigidVertexBuffers, compositeShader, brushShader, depthShader } from "./gpu-mesh.js";
import { particleShader } from "./gpu-particles.js";
import { retainedStreams } from "./retained-streams.js";

export const samples = 4;
export const depthFormat = "depth24plus";
export const uniformBytes = 256;
export const sceneBytes = 512; // Scene in gpu-mesh.js, with room for more lights

// Build and check the pipelines before acquiring the visible canvas. An unsupported
// adapter or failed initialization must leave the canvas free for WebGL 2.
export async function pipelines(device, format, vendor) {
    const {VERTEX: vs, FRAGMENT: fs, COMPUTE: cs} = GPUShaderStage;
    const uniform = {visibility:vs|fs|cs, buffer:{type:"uniform",hasDynamicOffset:true}};
    const storage = visibility => ({visibility,buffer:{type:"read-only-storage"}});
    const texture = {visibility:fs,texture:{}};
    const sampler = {visibility:fs,sampler:{}};
    const bindings = entries => device.createBindGroupLayout({entries:entries.map((entry,binding)=>({binding,...entry}))});
    function layout(entries) {
        const bind = bindings([uniform,...entries]);
        return {bind,pipeline:device.createPipelineLayout({bindGroupLayouts:[bind]})};
    }
    const ui = layout([storage(vs|fs),storage(vs),sampler,texture,texture]);
    // The batches of a scene share the first group. The second one holds the textures of a material.
    const scene = bindings([uniform,storage(vs),sampler,{visibility:fs,texture:{sampleType:"depth"}}]);
    const withScene = (...groups) => device.createPipelineLayout({bindGroupLayouts:[scene,...groups]});
    function material(...entries) {
        const bind = bindings(entries);
        return {bind,pipeline:withScene(bind)};
    }
    const plain = material(texture);
    const mapped = material(texture,texture,texture);
    const paired = device.features.has("texture-compression-bc") || device.features.has("texture-compression-etc2")
        ? material(texture,texture,texture,texture) : null;
    const neural = device.features.has("texture-compression-bc")
        ? material(texture,texture,texture,texture,storage(fs)) : null;
    const outline = {bind:null,pipeline:withScene()};
    const nothing = {bind:null,pipeline:device.createPipelineLayout({bindGroupLayouts:[]})};
    const post = layout([texture,sampler]);
    const brush = layout([]);
    const step = layout([storage(cs),storage(cs),{visibility:cs,buffer:{type:"storage"}}]);
    const sprites = layout([storage(vs),storage(vs)]);
    const module = (label,code) => device.createShaderModule({ label, code });
    const shape = module("Duxel UI",uiShader);
    const mesh = module("Duxel 3D",meshShader);
    const effects = module("Duxel post processing",compositeShader);
    const bodies = module("Duxel particles",particleShader);
    const distance = module("Duxel depth",depthShader);
    const over = {srcFactor:"one",dstFactor:"one-minus-src-alpha"};
    const color = {format,blend:{color:over,alpha:over}};
    const pending = [];
    const describe = (label,group,shader,vertex,fragment,buffers,depth,targets=[color],count=samples,depthCompare=depth ? "less-equal" : "always") => ({
        label, layout:group.pipeline, vertex:{module:shader,entryPoint:vertex,buffers},
        fragment:fragment ? {module:shader,entryPoint:fragment,targets} : undefined,
        depthStencil:{format:depthFormat,depthWriteEnabled:depth,depthCompare},
        primitive:{topology:vertex==="quad" ? "triangle-strip" : "triangle-list"},
        multisample:{count}
    });
    function render(label,group,...rest) {
        const item = {layout:group.bind};
        pending.push(device.createRenderPipelineAsync(describe(label,group,...rest)).then(value=>item.pipeline=value));
        return item;
    }
    // Compiles while the app runs. A draw that comes first waits for the pipeline and is never left out.
    function prepared(layout,descriptor) {
        let pipeline, error;
        device.createRenderPipelineAsync(descriptor).then(
            value => { pipeline ??= value; },
            reason => { error = reason; }
        );
        return {
            layout,
            get pipeline() {
                if (error) throw error;
                return pipeline ??= device.createRenderPipeline(descriptor);
            }
        };
    }
    const pair = (...args) => [render(...args,false),render(...args,true)];
    // The first one discards and blends. The second one draws surfaces without holes. It needs neither,
    // so the GPU can reject hidden samples before it shades them. With NVIDIA drivers, pixels along the seams
    // of triangles change when blending is off. It stays on there.
    const opaque = vendor==="nvidia" ? color : {format};
    // Start preparing joint inputs at the first full-size upload. A rigid-only app
    // never compiles a second set of pipelines, with or without a light grid.
    let onSkinning = [];
    function prepareSkinning() {
        if (!onSkinning) return;
        for (const prepare of onSkinning) prepare();
        onSkinning = null;
    }
    function surface(label,group,shader,fragment,targets,count) {
        const args = [label,group,shader,"rigid",fragment,rigidVertexBuffers,true,targets,count];
        const rigid = shader===mesh ? render(...args) : prepared(group.bind,describe(...args));
        let skinned;
        function prepare() {
            skinned = prepared(group.bind,describe(label,group,shader,"mesh",fragment,meshVertexBuffers,true,targets,count));
        }
        if (onSkinning) onSkinning.push(prepare);
        else prepare();
        return {layout:group.bind, pipeline:isRigid => (isRigid ? rigid : skinned).pipeline};
    }
    const scenes = (label,group,name) => [
        surface(label,group,mesh,name+"Cutout"),
        surface("Solid "+label,group,mesh,name+"Solid",[opaque])
    ];
    // The programs for scenes with a light grid. Only apps that have one compile them.
    let lit;
    function lights() {
        if (lit) return lit;
        const shader = module("Duxel 3D with a light grid",lightMeshShader());
        const volume = {visibility:fs,texture:{viewDimension:"3d"}};
        const volumeLayout = bindings([sampler,volume,volume,volume,volume,volume,volume]);
        const kind = (label,{bind},name) => {
            const group = {bind,pipeline:withScene(bind,volumeLayout)};
            return [
                surface("Light "+label,group,shader,name+"Cutout"),
                surface("Solid light "+label,group,shader,name+"Solid",[opaque])
            ];
        };
        return lit = {
            volumeLayout,
            repeating:device.createSampler({addressModeU:"repeat",addressModeV:"repeat",addressModeW:"repeat",magFilter:"linear",minFilter:"linear"}),
            plain:kind("scene",plain,"plain"),
            mapped:kind("material maps",mapped,"mapped"),
            paired:paired && kind("material pairs",paired,"paired"),
            neural:neural && kind("TSNC",neural,"neural")
        };
    }
    const result = {
        lights,prepareSkinning,
        triangles:pair("UI triangles",ui,shape,"triangle","triangleInk",uiVertexBuffers),
        quads:pair("UI quads",ui,shape,"quad","quadInk",[]),
        scene,
        plain:scenes("scene",plain,"plain"),
        mapped:scenes("material maps",mapped,"mapped"),
        paired:paired && scenes("material pairs",paired,"paired"),
        neural:neural && scenes("TSNC",neural,"neural"),
        shadow:[surface("Shadow map",plain,mesh,"caster",[],1),
            surface("Solid shadow map",outline,mesh,null,[],1)],
        composite:render("Composite",post,effects,"screen","composite",[],false),
        clearDepth:render("Depth clear",nothing,distance,"far","nothing",[],true,[{format,writeMask:0}],samples,"always"),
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
            return prepare ? prepared(post.bind,descriptor) : {layout:post.bind,pipeline:device.createRenderPipeline(descriptor)};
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

// Key by resource identity, so replacing a texture or growing a stream also
// retires its bindings. No frame number or dynamic offset belongs in this key.
export function bindGroups(device) {
    const cache = new WeakMap();
    function next(map,key) {
        let value = map.get(key);
        if (!value) map.set(key,value = new WeakMap());
        return value;
    }
    return (layout,...resources) => {
        let last = next(cache,layout);
        for (const resource of resources) last = next(last,resource);
        return last.group ??= device.createBindGroup({layout,entries:resources.map((resource,binding) =>
            ({binding,resource:resource instanceof GPUBuffer ? {buffer:resource} : resource}))});
    };
}

// Data that the scenes of a frame append to one buffer. Earlier passes of the frame may still read a full
// buffer, so a larger one follows it and retire() destroys it after the submission.
export function sceneStream(device,usage,retire) {
    let gpu = null, used = 0;
    const result = {gpu:null,offset:0};
    return {
        append(bytes) {
            const end = used+bytes.byteLength;
            if (!gpu || end>gpu.size) {
                if (gpu) retire(gpu);
                gpu = device.createBuffer({size:Math.max(65536,2**Math.ceil(Math.log2(end))),usage:usage|GPUBufferUsage.COPY_DST});
                used = 0;
            }
            device.queue.writeBuffer(gpu,used,bytes);
            result.gpu = gpu;
            result.offset = used;
            used += bytes.byteLength;
            return result;
        },
        endFrame() { used = 0; },
        clear() {
            gpu?.destroy();
            gpu = null;
            used = 0;
        }
    };
}

// Uniform pages and streamed geometry are reused across frames. Each draw receives
// a distinct slice, even if the same .NET scratch storage is reused in the next call.
export function frameBuffers(device,recordSize=uniformBytes,records=1024) {
    const pages = [], streams = [];
    const alignment = device.limits.minUniformBufferOffsetAlignment;
    const stride = Math.ceil(recordSize/alignment)*alignment;
    const pageBytes = stride*records;
    const {UNIFORM,VERTEX,INDEX,COPY_DST,STORAGE} = GPUBufferUsage;
    let slot = 0, index = 0;
    function buffer(size,usage) { return device.createBuffer({size,usage:usage|COPY_DST}); }
    function constants() {
        const i = Math.floor(index/records);
        const offset = index++ % records * stride;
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
        for(let i=0;i*records<index;i++) {
            const page = pages[i];
            device.queue.writeBuffer(page.binding.buffer,0,page.words.buffer,0,Math.min(records,index-i*records)*stride);
        }
        slot = index = 0;
        retained.endFrame(screenDrawn);
    }
    function dispose() {
        for(const p of pages) p.binding.buffer.destroy();
        for(const b of streams) b.gpu.destroy();
        retained.clear();
    }
    return {constants,stream,flush,dispose};
}
