import { backdropFields, backdropRegion, filterBytes, filterLevels } from "./backdrop.js";
import { bindGroups, pipelines, frameBuffers, depthFormat, samples } from "./gpu-pipelines.js";
import { particleSystems } from "./gpu-particles.js";
import { meshScenes } from "./gpu-scenes.js";
import { resourceUsage } from "./resource-usage.js";
import { rasterizeScene } from "./vector.js";

export async function createWebGpu(canvas, loading, onError, onLost) {
    const adapter = await navigator.gpu.requestAdapter();
    if (!adapter) throw new Error("No WebGPU adapter");
    const optional = ["texture-compression-bc","texture-compression-astc","texture-compression-etc2",
        "texture-compression-unaligned","texture-component-swizzle","timestamp-query"];
    const device = await adapter.requestDevice({requiredFeatures:optional.filter(f=>adapter.features.has(f))});
    const format = navigator.gpu.getPreferredCanvasFormat();
    let renderer;
    try {
        device.pushErrorScope("validation");
        const [programs, runtime] = await Promise.all([pipelines(device,format,adapter.info?.vendor), loading]);
        const context = canvas.getContext("webgpu");
        if (!context) throw new Error("WebGPU canvas unavailable");
        context.configure({device,format,alphaMode:"opaque",usage:GPUTextureUsage.RENDER_ATTACHMENT|GPUTextureUsage.COPY_SRC});
        renderer = createRenderer(context,device,format,programs,runtime);
        const error = await device.popErrorScope();
        if (error) throw new Error(error.message);
    } catch (error) {
        device.destroy();
        throw error;
    }
    device.addEventListener("uncapturederror", event => {
        renderer.forgetTargets();
        onError(new Error(event.error.message));
    });
    device.lost.then(info => {
        if (!renderer.disposed) onLost(new Error("WebGPU device lost. " + info.message));
    });
    const info = adapter.info;
    renderer.statistics.adapter = [info?.vendor,info?.architecture].filter(Boolean).join(" ");
    return renderer;
}

// Query only requested frames. Read back the timestamps asynchronously, never stall the render thread.
// A pass can run before others that were recorded earlier, so every pass writes its begin and its end.
function frameTimer(device) {
    const limit = 128;
    let querySet, resolve, readback, count = 0, ready = 0, generation = 0, disposed = false;
    const pool = [];
    return {
        begin(requested) {
            readback = null;
            count = 0;
            if (!requested) {
                generation++;
                ready = 0;
                return 0;
            }
            if (!querySet) {
                querySet = device.createQuerySet({type:"timestamp",count:limit});
                resolve = device.createBuffer({size:limit*8,usage:GPUBufferUsage.QUERY_RESOLVE|GPUBufferUsage.COPY_SRC});
                for (let i=0;i<3;i++)
                    pool.push(device.createBuffer({size:limit*8,usage:GPUBufferUsage.MAP_READ|GPUBufferUsage.COPY_DST}));
            }
            readback = pool.find(b=>b.mapState==="unmapped");
            const value = ready;
            ready = 0;
            return value;
        },
        writes() {
            if (!readback) return undefined;
            if (count===limit) { readback=null; return undefined; }
            count += 2;
            return {querySet,beginningOfPassWriteIndex:count-2,endOfPassWriteIndex:count-1};
        },
        finish(encoder) {
            if (!readback || !count) return;
            encoder.resolveQuerySet(querySet,0,count,resolve,0);
            encoder.copyBufferToBuffer(resolve,0,readback,0,count*8);
        },
        read() {
            if (!readback || !count) return;
            const buffer=readback, token=generation, size=count*8;
            buffer.mapAsync(GPUMapMode.READ,0,size).then(()=>{
                const stamps = new BigUint64Array(buffer.getMappedRange(0,size));
                let first = stamps[0], last = stamps[0];
                for (const stamp of stamps) {
                    if (stamp<first) first = stamp;
                    if (stamp>last) last = stamp;
                }
                const us = Math.round(Number(last-first)/1000);
                buffer.unmap();
                if (generation===token && us>0 && us<1000000) ready=us;
            },error=>{ if (!disposed) console.warn("GPU timing unavailable",error); });
        },
        dispose() {
            disposed=true;
            for (const buffer of pool) buffer.destroy();
            querySet?.destroy();
            resolve?.destroy();
        }
    };
}

function createRenderer(context, device, format, programs, runtime) {
    const timer = device.features.has("timestamp-query") ? frameTimer(device) : null;
    const {TEXTURE_BINDING,RENDER_ATTACHMENT,COPY_DST,COPY_SRC,TRANSIENT_ATTACHMENT=0} = GPUTextureUsage;
    const linear = device.createSampler({magFilter:"linear",minFilter:"linear"});
    // Feature bits and format indices are shared with BrowserRenderer and UiTextureFormat.
    const bc = device.features.has("texture-compression-bc");
    const astc = device.features.has("texture-compression-astc");
    const etc = device.features.has("texture-compression-etc2");
    const aligned = !device.features.has("texture-compression-unaligned");
    const textureFeatures = () => (bc?1:0) | (astc?2:0) | (etc?4:0) | (aligned?16:0);
    const blocks = {
        3:"bc1-rgba-unorm", 4:"bc5-rg-unorm", 5:"bc7-rgba-unorm", 6:"bc1-rgba-unorm-srgb", 7:"bc7-rgba-unorm-srgb",
        9:"astc-4x4-unorm", 10:"astc-4x4-unorm-srgb", 11:"etc2-rgba8unorm", 12:"etc2-rgba8unorm-srgb",
        13:"etc2-rgb8unorm", 14:"etc2-rgb8unorm-srgb", 15:"eac-rg11unorm"
    };
    const opaqueBlocks = new Set(device.features.has("texture-component-swizzle") ? [3,4,6,13,14,15] : [4,13,14,15]);
    const stats = {backend:"webgpu",textures:0,models:0,variants:{},textureFeatures:textureFeatures(),blockBytes:0};
    const textures = new Map(), brushes = new Map();
    const images = resourceUsage(stats,"textureUsage",textures);
    const retired = [];
    const retire = (...items) => retired.push(...items);
    const particles = particleSystems(device,retire);
    const frame = frameBuffers(device);
    const empty = device.createBuffer({size:64,usage:GPUBufferUsage.STORAGE});
    const repairFields = new Float32Array(8);
    let repairBuffer, screenDrawn = false;
    const bytes = (ptr,n) => runtime.localHeapViewU8().subarray(ptr>>>0,(ptr>>>0)+n);
    const floats = (ptr,n) => runtime.localHeapViewF32().subarray(ptr>>>2,(ptr>>>2)+n);
    // The command buffers of the frame in the order of submission. early runs before encoder.
    const commands = [];
    let encoder, early, pass, background, backgroundRgba, tick = 0;
    let surface, destination, depthScope, depth, visible, source, other, flags, clipIndex;
    let map, screen, effect, earlyScene = false, onePassFrames = 0;
    const matrix = new Float32Array(16), viewport = new Float32Array(4), shift = new Float32Array(4);
    const region = new Int32Array(4), scissor = new Int32Array(4);
    const meshMapping = new Float32Array(4);
    const mapping = new Float32Array(4);
    const identity = new Float32Array([1,1,0,0]);
    const buffers = [];
    const uploaded = [];
    const groups = [];
    // An animated group needs its attachments again in the next frame. Large ones live for one frame only.
    const groupFrames = 8, groupBytes = 64*1024*1024, groupDelay = 2000;
    let groupTimer = 0;
    const bindGroup = bindGroups(device);
    const lastClip = new Int32Array(4);
    let lastPipeline, lastVertices, lastIndices, turn = 0, area = 0, lastArea = 0, lastCount = 0;
    const dynamicOffset = new Uint32Array(1);

    function applyClip() {
        const x = scissor[0], y = scissor[1], w = scissor[2], h = scissor[3];
        if (lastClip[0]===x && lastClip[1]===y && lastClip[2]===w && lastClip[3]===h) return;
        pass.setScissorRect(x,y,w,h);
        lastClip[0]=x; lastClip[1]=y; lastClip[2]=w; lastClip[3]=h;
    }

    function image(width,height,pixelFormat,usage,sampleCount=1,mipLevelCount=1) {
        if (width<=0 || height<=0 || Math.max(width,height)>device.limits.maxTextureDimension2D)
            throw new RangeError("Invalid WebGPU texture dimensions: "+width+" x "+height);
        const gpu = device.createTexture({size:[width,height],format:pixelFormat,usage,sampleCount,mipLevelCount});
        return {gpu,view:gpu.createView(),width,height,flags:0};
    }
    const white = image(1,1,"rgba8unorm",TEXTURE_BINDING|COPY_DST);
    white.opaque = true;
    device.queue.writeTexture({texture:white.gpu},new Uint8Array([255,255,255,255]),{},[1,1]);
    const neutralDepth = image(1,1,depthFormat,TEXTURE_BINDING|RENDER_ATTACHMENT).view;
    const scenes = meshScenes(device,programs,runtime,{textures,white,linear,empty,neutralDepth,retire,stats});

    function replace(id,item) {
        const old = textures.get(id);
        if (old) {
            retire(old.gpu);
            if (old.network) retire(old.network);
            stats.blockBytes -= old.blockBytes || 0;
            images.retire(old);
        }
        if (item) textures.set(id,item);
        else textures.delete(id);
        return item;
    }
    // An animated paint group or shader brush draws into the texture of its last update. The passes of a frame
    // run in order, so an earlier pass still samples the old content. Queue writes never change these textures.
    function drawable(id,width,height,usage) {
        const old = textures.get(id);
        if (old?.usage===usage && old.width===width && old.height===height) return old;
        const item = image(width,height,format,usage);
        item.usage = usage;
        return replace(id,item);
    }
    function texture(id,kind,layout,width,height,x,y,w,h,ptr,length,color,raw,opaque) {
        if (kind===2) { replace(id,null); return; }
        const red = layout===2;
        let item = textures.get(id);
        const block = blocks[layout];
        if (block && kind===1 && (item?.layout!==layout || item.width!==width || item.height!==height))
            throw new Error("Compressed update requires a matching WebGPU texture");
        if (!item || kind!==1) {
            item = replace(id,image(width,height,block || (red?"r8unorm":"rgba8unorm"),TEXTURE_BINDING|COPY_DST));
            item.flags = red ? 1 : color || raw ? 0 : 2;
            if (block) {
                item.layout = layout;
                stats.blockBytes += item.blockBytes = length;
                item.flags = 16;
                if (layout===3 || layout===6) {
                    // Duxel uses BC1 RGB. Preserve opaque black when a BC1 block uses its fourth index.
                    if (device.features.has("texture-component-swizzle"))
                        item.view = item.gpu.createView({swizzle:"rgb1"});
                    else item.flags |= 32;
                }
            }
        }
        w ||= width; h ||= height;
        const whole = w===width && h===height;
        item.opaque = block ? opaqueBlocks.has(layout) : opaque && (whole || kind===1 && item.opaque);
        if (!length) return;
        // Copies use the physical (padded) block extent, even for an unaligned logical edge.
        if (block) { w = (w+3)&~3; h = (h+3)&~3; }
        device.queue.writeTexture({texture:item.gpu,origin:[x,y]},bytes(ptr,length),
            {bytesPerRow:block ? length/(h/4) : w*(red ? 1 : 4)},[w,h]);
        images.texture(item,red,length);
        stats.uploaded += length;
    }
    function vector(id,width,height,sceneWidth,sceneHeight,viewWidth,viewHeight,x,y,stretch,clear,ptr,length,commands) {
        const canvas = rasterizeScene(floats(ptr,length*4),commands,width,height,sceneWidth,sceneHeight,
            viewWidth || width,viewHeight || height,x,y,stretch,clear);
        const item = replace(id,image(width,height,"rgba8unorm",RENDER_ATTACHMENT|TEXTURE_BINDING|COPY_DST));
        device.queue.copyExternalImageToTexture({source:canvas},{texture:item.gpu},[width,height]);
        stats.uploaded += width*height*4;
    }

    function bind(p,shader,u,...resources) {
        if (lastPipeline!==shader.pipeline) p.setPipeline(lastPipeline = shader.pipeline);
        setGroup(p,shader,u,...resources);
    }
    function setGroup(p,shader,u,...resources) {
        dynamicOffset[0] = u.offset;
        p.setBindGroup(0,bindGroup(shader.layout,u.binding,...resources),dynamicOffset,0,1);
    }
    function closePass() {
        pass?.end();
        pass = lastPipeline = lastVertices = lastIndices = null;
        lastClip[2] = -1;
    }
    function brush(id,width,height,code,w,h,fullWidth,fullHeight,x,y,inverse,params) {
        closePass();
        const item = drawable(id,width,height,RENDER_ATTACHMENT|TEXTURE_BINDING);
        if (!brushes.has(code)) brushes.set(code,programs.brush(code));
        const u = frame.constants();
        u.floats.set(floats(params,12));
        u.floats.set(floats(inverse,4),12);
        u.floats.set([w,h,fullWidth||width,fullHeight||height],16);
        u.floats.set(floats(inverse+16,2),20);
        u.floats.set([x,y],22);
        encoder ??= device.createCommandEncoder();
        pass = encoder.beginRenderPass({colorAttachments:[{view:item.view,loadOp:"clear",storeOp:"store"}]});
        bind(pass,brushes.get(code),u);
        pass.draw(3);
        closePass();
    }

    const filters = new Map();
    let scratchImage, heldImage, heldKey, heldTick, heldWidth, heldHeight, filterFrame;
    let reduction, filtered;
    function reduceBackdrop(item,r,lastLevel,u) {
        reduction ??= programs.reduceBackdrop();
        const levels = item.levels ??= Array.from({length:filterLevels},(_,baseMipLevel)=>
            item.gpu.createView({baseMipLevel,mipLevelCount:1}));
        for (let i=1;i<=lastLevel;i++) {
            pass=encoder.beginRenderPass({colorAttachments:[{view:levels[i],loadOp:"clear",storeOp:"store"}]});
            bind(pass,reduction,u,levels[i-1],linear);
            pass.setScissorRect(0,0,r.width>>i,r.height>>i);
            pass.draw(3);
            closePass();
        }
    }
    function defineFilter(id,code,prepare=false) {
        filters.set(id,programs.filter(code,prepare));
    }
    function filter(id, x, y, w, h, margin, ptr, length, snapshot=0, lastLevel=0) {
        if (!visible) return;
        const r = backdropRegion(surface,x+shift[0],y+shift[1],w,h,margin);
        if (!r) return;
        closePass();
        let filterImage = snapshot ? heldImage : scratchImage;
        lastLevel = Math.min(lastLevel,Math.floor(Math.log2(Math.min(r.width,r.height))));
        const capture = !snapshot || heldKey!==snapshot || heldWidth!==r.width || heldHeight!==r.height || filterImage?.lastLevel!==lastLevel;
        if (!filterImage || r.width>filterImage.width || r.height>filterImage.height) {
            if (filterImage) retire(filterImage.gpu);
            filterImage = image(Math.max(filterImage?.width||0,(r.width+63)&~63),
                Math.max(filterImage?.height||0,(r.height+63)&~63),format,COPY_DST|TEXTURE_BINDING|RENDER_ATTACHMENT,1,filterLevels);
        }
        if (snapshot) {
            heldImage=filterImage;
            heldKey=snapshot;
            heldTick=tick;
            heldWidth=r.width;
            heldHeight=r.height;
        } else scratchImage=filterImage;
        if (capture) encoder.copyTextureToTexture({texture:destination.outputTexture,origin:[r.l,r.t]},
            {texture:filterImage.gpu},[r.width,r.height]);
        filterFrame ??= frameBuffers(device,filterBytes);
        const u = filterFrame.constants();
        filterImage.lastLevel=lastLevel;
        if (capture && lastLevel) reduceBackdrop(filterImage,r,lastLevel,u);
        backdropFields(u.floats,surface,r,shift[2],filterImage,floats(ptr,length));
        render(destination);
        applyClip();
        filtered ??= device.createSampler({magFilter:"linear",minFilter:"linear",mipmapFilter:"linear"});
        bind(pass,filters.get(id),u,filterImage.view,filtered);
        pass.draw(3);
        stats.draws++;
        stats.filters++;
    }

    function begin(clear,profile) {
        stats.gpuMicroseconds = timer?.begin(profile) ?? -1;
        backgroundRgba = clear | 0xff000000;
        background = [(clear&255)/255,((clear>>>8)&255)/255,((clear>>>16)&255)/255,1];
        ++tick;
        Object.assign(stats,{draws:0,filters:0,triangles:0,meshes:0,uploaded:0,missing:0,variants:{},modelHits:0,streamHits:0,
            modelCreates:0,particles:0,shadowDraws:0,postPasses:0,meshColorPixels:0,computePasses:0,meshDraws:0,meshTriangles:0});
        surface = destination = null;
    }
    function finishCommands() {
        closePass();
        if (early) commands.push(early.finish());
        if (encoder) commands.push(encoder.finish());
        encoder = early = null;
        earlyScene = false;
    }
    // The samples of a target that needs only one pass are dropped after they have been resolved. A tile-based GPU
    // then never writes them to memory, and does not even reserve any where the browser knows transient attachments.
    function attachments(old,width,height,onePass,withColor=false) {
        if (old?.width===width && old.height===height && (onePass || !old.transient)) {
            old.onePass = onePass;
            return old;
        }
        if (old) {
            retire(old.depth.gpu,old.msaa.gpu);
            if (old.color) retire(old.color.gpu);
        }
        const transient = onePass ? TRANSIENT_ATTACHMENT : 0;
        const msaa = image(width,height,format,RENDER_ATTACHMENT|transient,samples);
        const depth = image(width,height,depthFormat,RENDER_ATTACHMENT|transient,samples);
        const color = withColor ? image(width,height,format,RENDER_ATTACHMENT|TEXTURE_BINDING) : null;
        return {width,height,msaa,depth,color,onePass,transient};
    }
    // Other attachments serve every kind of frame. Replace them only when their memory has been useless for a second.
    function screenAttachments(width,height,onePass) {
        onePassFrames = onePass ? onePassFrames+1 : 0;
        if (onePassFrames===60 && TRANSIENT_ATTACHMENT && !screen.transient) {
            retire(screen.depth.gpu,screen.msaa.gpu);
            screen = null;
        }
        return screen = attachments(screen,width,height,onePass);
    }
    // Keep the most recent sizes within the limit. Both attachments use four bytes for each sample.
    function releaseGroups(oldest) {
        groups.sort((a,b)=>b.used-a.used);
        let bytes = 0, kept = 0;
        for (const g of groups) {
            const size = g.width*g.height*samples*8;
            if (g.used>=oldest && bytes+size<=groupBytes) {
                bytes += size;
                groups[kept++] = g;
            } else retire(g.depth.gpu,g.msaa.gpu);
        }
        groups.length = kept;
        // No later frame ages the attachments when the page becomes idle.
        if (kept && !groupTimer) groupTimer = setTimeout(releaseIdleGroups,groupDelay,tick);
    }
    function releaseIdleGroups(seen) {
        groupTimer = 0;
        if (groups.some(g=>g.used>seen)) groupTimer = setTimeout(releaseIdleGroups,groupDelay,tick);
        else destroyGroups();
    }
    function destroyGroups() {
        for (const g of groups) {
            g.depth.gpu.destroy();
            g.msaa.gpu.destroy();
        }
        groups.length = 0;
    }
    // A failed allocation returns an invalid texture. After an error, the next update of a paint group or
    // shader brush creates its texture again. The event never arrives during a frame.
    function forgetTargets() {
        for (const item of textures.values()) item.usage = undefined;
        destroyGroups();
        scenes.forget();
    }
    function beginPass(recorder,to,clear=null,clearDepth=false) {
        const storeOp = to.onePass ? "discard" : "store";
        const colorAttachments = to.msaa ? [{view:to.msaa.view,resolveTarget:to.output,
            loadOp:clear ? "clear" : "load",storeOp,clearValue:clear || [0,0,0,0]}] : [];
        return recorder.beginRenderPass({colorAttachments,timestampWrites:timer?.writes(),depthStencilAttachment:{view:to.depth.view,
            depthLoadOp:clearDepth ? "clear" : "load",depthStoreOp:storeOp,depthClearValue:1}});
    }
    function render(...options) {
        closePass();
        pass = beginPass(encoder,...options);
    }
    // The pass of a target stays open from here to the next target or end(). With onePass, nothing may interrupt it.
    function target(id,x,y,w,h,width,height,areas=0,count=0,onePass=false) {
        let out;
        if (id) {
            out = drawable(id,width,height,RENDER_ATTACHMENT|TEXTURE_BINDING|COPY_SRC);
            out.flags = 4;
            // Reuse a temporary multisample attachment across frames and paint groups of the same size.
            const index = groups.findIndex(a=>a.width===width && a.height===height && (onePass || !a.transient));
            destination = attachments(groups[index],width,height,onePass);
            if (index<0) groups.push(destination);
            destination.used = tick;
            destination.output = out.view;
            destination.outputTexture = out.gpu;
        } else {
            const current = context.getCurrentTexture();
            width = current.width;
            height = current.height;
            screenDrawn = true;
            destination = screenAttachments(width,height,onePass);
            destination.output = current.createView();
            destination.outputTexture = current;
        }
        const repairs = count ? floats(areas,count*4).slice() : null;
        surface = {x,y,width,height,sx:width/w,sy:height/h,repairs};
        depthScope = null;
        // Start another command buffer, so that meshes() can still place passes in front of the one opened here.
        finishCommands();
        encoder = device.createCommandEncoder();
        // The multisample attachment belongs to Duxel. Load its previous
        // scene, then resolve to the new canvas texture on this submission.
        render(destination,id ? [0,0,0,0] : repairs ? null : background,!repairs);
        if (repairs) clearRepairs(count);
    }
    function layer(ptr,x,y,w,h,writesDepth,scope) {
        // A list without rectangles or circles must not keep the buffers, and so the bind groups, of the list before it.
        for (let i=0;i<4;i++) {
            if (!uploaded[i]) buffers[i] = undefined;
            uploaded[i] = false;
        }
        matrix.set(floats(ptr,16));
        viewport.set([x,y,w,h]);
        const s = surface;
        region.set([Math.round((x-s.x)*s.sx),Math.round((y-s.y)*s.sy),
            Math.round(w*s.sx),Math.round(h*s.sy)]);
        // A scrolled scene can have negative coordinates. Keep the WebGPU viewport in bounds.
        mapping.set([region[2]/s.width,region[3]/s.height,(region[0]*2+region[2])/s.width-1,
            1-(region[1]*2+region[3])/s.height]);
        // Mesh projections follow the exact viewport. Only the scissor is integral.
        const px = (x-s.x)*s.sx, py = (y-s.y)*s.sy, pw = w*s.sx, ph = h*s.sy;
        meshMapping[0] = pw/s.width; meshMapping[1] = ph/s.height;
        meshMapping[2] = (px*2+pw)/s.width-1; meshMapping[3] = 1-(py*2+ph)/s.height;
        depth = writesDepth ? 1 : 0;
        if (writesDepth && depthScope!==scope) {
            if (depthScope!==null) clearDepth();
            depthScope = scope;
        }
    }
    // Another pass would have to store and load all samples.
    function clearDepth() {
        scissor.set([0,0,surface.width,surface.height]);
        applyClip();
        pass.setPipeline(lastPipeline = programs.clearDepth.pipeline);
        pass.draw(3);
    }
    function upload(target,ptr,length,geometry,low,high) {
        const stream = frame.stream(bytes(ptr,length),target,geometry,low,high);
        buffers[target] = stream.gpu;
        uploaded[target] = true;
        if (stream.hit) stats.streamHits++;
        else stats.uploaded += length;
    }
    function clipState(x,y,w,h,repair) {
        const s = surface;
        // project() maps a layer into the full target before GPU clipping. Restore
        // the layer viewport here, including when scrolling exposes just one edge.
        let l = Math.max(0,region[0],Math.floor((x-s.x)*s.sx));
        let t = Math.max(0,region[1],Math.floor((y-s.y)*s.sy));
        let r = Math.min(s.width,region[0]+region[2],Math.ceil((x+w-s.x)*s.sx));
        let b = Math.min(s.height,region[1]+region[3],Math.ceil((y+h-s.y)*s.sy));
        if (repair) {
            const p=s.repairs,i=(repair-1)*4;
            l=Math.max(l,p[i]); t=Math.max(t,p[i+1]);
            r=Math.min(r,p[i]+p[i+2]); b=Math.min(b,p[i+1]+p[i+3]);
        }
        visible = l<r && t<b;
        if (!visible) return;
        scissor[0]=l; scissor[1]=t; scissor[2]=r-l; scissor[3]=b-t;
    }
    function state(x,y,w,h,tx,ty,alpha,textureId,secondary,tint,clip,backdrop,repair=0) {
        area = repair;
        clipState(x,y,w,h,repair);
        if (!visible) return;
        applyClip();
        source = textures.get(textureId);
        if (!source && textureId>2) stats.missing++;
        source ??= white;
        const paired = backdrop && !(source.flags&4);
        other = secondary && (!backdrop || paired) ? textures.get(secondary) : white;
        if (!other && secondary>2) stats.missing++;
        other ??= white;
        flags = source.flags | (tint ? 2 : 0) | (paired ? 8 : 0);
        shift[0]=tx; shift[1]=ty; shift[2]=alpha; shift[3]=flags;
        clipIndex = clip;
    }
    function constants() {
        const u = frame.constants();
        u.floats.set(matrix);
        u.floats.set(viewport,16);
        u.floats.set(shift,20);
        u.floats.set(mapping,24);
        return u;
    }
    function draw(kind,variant,offset,count,n) {
        if (!visible || !count) return;
        const u = constants();
        const mode = kind===2 ? 14 : variant;
        const stride = mode===6 || mode===7 || mode===11 || mode===12 ? 4 : n ? 2*count/n : 0;
        u.words[28]=mode; u.words[29]=offset; u.words[30]=stride; u.words[31]=clipIndex;
        const shader = kind===0 ? programs.triangles[depth] : programs.quads[depth];
        bind(pass,shader,u,buffers[2] || empty,buffers[3] || empty,linear,source.view,other.view);
        if (kind===0) {
            if (lastVertices !== buffers[0]) pass.setVertexBuffer(0,lastVertices = buffers[0]);
            if (lastIndices !== buffers[1]) pass.setIndexBuffer(lastIndices = buffers[1],"uint32");
            pass.drawIndexed(count,1,offset,variant);
            stats.triangles += count/3;
        } else {
            // Some GPUs leave a faint line on the diagonal when multisampling covers a rectangle with an equal one
            // whose triangles come in the same order. Neighbours therefore take turns, here and in the shader.
            // A partial repaint draws a command once for each area, in ascending order. All of these are one turn.
            if (area<=lastArea) turn = (turn+lastCount)&1;
            lastArea = area || Infinity; lastCount = n;
            pass.draw(4,n,turn*4);
            stats.triangles += 2*n;
            stats.variants[mode] = (stats.variants[mode] || 0)+n;
        }
        stats.draws++;
    }
    // Draws the batches of one scene. See DrawScene in BrowserRenderer.Meshes.cs.
    function meshes(x,y,w,h,viewPtr,resolution,isolated,scale,...batches) {
        clipState(x,y,w,h,0);
        if (!visible) return;
        scenes.load(viewPtr,...batches);
        // The shadow map and an isolated surface need passes of their own. Those of the first scene in a target
        // run before the open pass, which then keeps its attachments. Later scenes draw into the same textures,
        // so they have to interrupt it.
        let recorder = encoder;
        if (resolution || isolated) {
            if (earlyScene) closePass();
            else recorder = early ??= device.createCommandEncoder();
            earlyScene = true;
        }
        if (resolution) {
            if (map?.width!==resolution) {
                if (map) retire(map.gpu);
                map = image(resolution,resolution,depthFormat,TEXTURE_BINDING|RENDER_ATTACHMENT);
            }
            const shadowPass = beginPass(recorder,{depth:map},null,true);
            scenes.draw(shadowPass,true,null,identity);
            shadowPass.end();
        }
        const shadowMap = resolution ? map.view : null;
        if (isolated) {
            const width = Math.max(1,Math.round(region[2]*scale)), height = Math.max(1,Math.round(region[3]*scale));
            effect = attachments(effect,width,height,true,true);
            effect.output = effect.color.view;
            stats.meshColorPixels += width*height;
            const colorPass = beginPass(recorder,effect,[0,0,0,0],true);
            scenes.draw(colorPass,false,shadowMap,identity);
            colorPass.end();
        }
        if (!pass) render(destination);
        applyClip();
        if (isolated) {
            const u = frame.constants();
            u.floats.set(floats(viewPtr+240,4));
            u.floats.set(region,4);
            u.floats[8] = scale;
            bind(pass,programs.composite,u,effect.color.view,linear);
            pass.draw(3);
            stats.postPasses++;
        } else {
            scenes.draw(pass,false,shadowMap,meshMapping);
            lastPipeline = lastVertices = lastIndices = null;
        }
    }
    function particleFrame(id,ptr,preserve,count,x,y,w,h,dt,radius,speed,sides,maxSides,maxSpin,collisions,maxRadius) {
        const prepared = particles.prepare(id,ptr ? bytes(ptr,count*48) : null,count,preserve);
        const {system} = prepared;
        early ??= device.createCommandEncoder();
        const compute = early.beginComputePass();
        compute.setPipeline(programs.step.pipeline);
        let u;
        for(let step=0; step<=collisions; step++) {
            u = constants();
            u.floats.set([x,y,w,h,dt,radius,speed,maxRadius],28);
            u.words.set([count,step ? count : prepared.preserve,step,sides],36);
            u.floats[40] = maxSpin;
            const input = step ? system.front : prepared.input;
            setGroup(compute,programs.step,u,system.seeds,input,particles.writable(system));
            compute.dispatchWorkgroups(Math.ceil(count/64));
            [system.front,system.back] = [system.back,system.front];
            stats.computePasses++;
        }
        compute.end();
        if (visible) {
            applyClip();
            bind(pass,programs.particles[depth],u,system.seeds,particles.show(system));
            pass.draw((maxSides-2)*3,count);
            stats.draws++;
        }
        stats.particles += count;
        if (ptr) stats.uploaded += count*48;
    }

    // WebGPU cannot clear a rectangle with a load operation. Draw an
    // opaque, oversized background quad through each integer pixel scissor.
    function clearRepairs(count) {
        const {x,y,width:w,height:h,sx,sy} = surface;
        const color = new Uint32Array(repairFields.buffer);
        if (!repairBuffer || repairFields[2]!==w+4 || repairFields[3]!==h+4 || color[4]!==backgroundRgba>>>0) {
            repairBuffer ??= device.createBuffer({size:64,usage:GPUBufferUsage.STORAGE|GPUBufferUsage.COPY_DST});
            repairFields.set([-2,-2,w+4,h+4]);
            color[4] = backgroundRgba;
            device.queue.writeBuffer(repairBuffer,0,repairFields);
        }
        buffers[2] = repairBuffer;
        matrix.set([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]);
        viewport.set([0,0,w,h]);
        region.set(viewport);
        mapping.set(identity);
        depth = 0;
        for (let i=1;i<=count;i++) {
            state(x,y,w/sx,h/sy,0,0,1,0,0,false,0,false,i);
            draw(1,0,0,1,1);
        }
    }
    function end() {
        if (heldImage && heldTick!==tick) {
            retire(heldImage.gpu);
            heldImage=heldKey=null;
        }
        closePass();
        frame.flush(screenDrawn);
        screenDrawn = false;
        filterFrame?.flush();
        scenes.endFrame();
        particles.endFrame();
        timer?.finish(encoder);
        finishCommands();
        device.queue.submit(commands);
        commands.length = 0;
        timer?.read();
        screen.output = screen.outputTexture = null;
        for (const g of groups) g.output = g.outputTexture = null;
        releaseGroups(tick-groupFrames);
        buffers.length = 0;
        for(const item of retired) item.destroy();
        retired.length = 0;
        images.released();
        stats.textures = textures.size;
        return [stats.uploaded,stats.draws,stats.variants[13] || 0,stats.meshes,stats.meshTriangles,stats.meshDraws,
            stats.shadowDraws,stats.postPasses,stats.modelHits+stats.streamHits,stats.modelCreates,stats.meshColorPixels,stats.gpuMicroseconds];
    }
    function dispose() {
        this.disposed = true;
        clearTimeout(groupTimer);
        timer?.dispose();
        particles.dispose();
        frame.dispose();
        repairBuffer?.destroy();
        filterFrame?.dispose();
        scenes.dispose();
        heldImage?.gpu.destroy();
        scratchImage?.gpu.destroy();
        filters.clear();
        context.unconfigure();
        device.destroy();
        textures.clear();
        images.released();
        brushes.clear();
    }
    return {isWebGpu:()=>true,textureFeatures,forgetTargets,workDone:()=>device.queue.onSubmittedWorkDone(),begin,end,brush,defineFilter,filter,vector,target,layer,upload,state,texture,draw,
        model:scenes.model,dropModel:scenes.dropModel,prepareLightGrids() { programs.lights(); },createLightGrid:scenes.createLightGrid,
        writeLightGrid:scenes.writeLightGrid,dropLightGrid:scenes.dropLightGrid,meshes,particleFrame,dropParticles:particles.drop,dispose,statistics:stats};
}
