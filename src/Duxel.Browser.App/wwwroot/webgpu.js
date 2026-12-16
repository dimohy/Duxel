import { backdropFields, backdropRegion, filterBytes, filterLevels } from "./backdrop.js";
import { pipelines, frameBuffers, depthFormat, samples } from "./gpu-pipelines.js";
import { particleSystems } from "./gpu-particles.js";
import { rasterizeScene } from "./vector.js";

export async function createWebGpu(canvas, loading, onFailure) {
    const adapter = await navigator.gpu.requestAdapter();
    if (!adapter) throw new Error("No WebGPU adapter");
    const device = await adapter.requestDevice();
    const format = navigator.gpu.getPreferredCanvasFormat();
    let renderer;
    try {
        device.pushErrorScope("validation");
        const [programs, runtime] = await Promise.all([pipelines(device,format), loading]);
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
    device.addEventListener("uncapturederror", event => onFailure(new Error(event.error.message)));
    device.lost.then(info => {
        if (info.reason !== "destroyed") onFailure(new Error("WebGPU device lost. " + info.message));
    });
    const info = adapter.info;
    renderer.statistics.adapter = [info?.vendor,info?.architecture].filter(Boolean).join(" ");
    return renderer;
}

function createRenderer(context, device, format, programs, runtime) {
    const {TEXTURE_BINDING,RENDER_ATTACHMENT,COPY_DST} = GPUTextureUsage;
    const linear = device.createSampler({magFilter:"linear",minFilter:"linear"});
    const stats = {backend:"webgpu",textures:0,models:0,variants:{}};
    const textures = new Map(), models = new Map(), brushes = new Map();
    const retired = [];
    const retire = (...items) => retired.push(...items);
    const particles = particleSystems(device,retire);
    const frame = frameBuffers(device);
    const empty = device.createBuffer({size:64,usage:GPUBufferUsage.STORAGE});
    const bytes = (ptr,n) => runtime.localHeapViewU8().subarray(ptr>>>0,(ptr>>>0)+n);
    const floats = (ptr,n) => runtime.localHeapViewF32().subarray(ptr>>>2,(ptr>>>2)+n);
    let encoder, pass, background, backgroundRgba, tick = 0, modelBytes = 0, meshTriangles, meshDraws;
    let surface, destination, depthScope, depth, visible, source, other, flags, clipIndex;
    let casting, offscreen, shadows, map, screen, effect, active;
    const matrix = new Float32Array(16), viewport = new Float32Array(4), shift = new Float32Array(4);
    const region = new Int32Array(4), scissor = new Int32Array(4);
    const mapping = new Float32Array(4), post = new Float32Array(4);
    const identity = new Float32Array([1,1,0,0]);
    const buffers = [];
    const groups = [];
    // Key by resource identity, so replacing a texture or growing a stream also
    // retires its bindings. No frame number or dynamic offset belongs in this key.
    const bindings = new WeakMap();
    const lastClip = new Int32Array(4);
    let lastPipeline, lastVertices, lastIndices;
    const dynamicOffset = new Uint32Array(1);

    function nextKey(map,key) {
        let next = map.get(key);
        if (!next) map.set(key,next = new WeakMap());
        return next;
    }

    function clipTo(x,y,w,h) {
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
    device.queue.writeTexture({texture:white.gpu},new Uint8Array([255,255,255,255]),{},[1,1]);
    const neutralDepth = image(1,1,depthFormat,TEXTURE_BINDING|RENDER_ATTACHMENT);

    function replace(id,item) {
        const old = textures.get(id);
        if (old) retire(old.gpu);
        if (item) textures.set(id,item);
        else textures.delete(id);
        return item;
    }
    function texture(id,kind,layout,width,height,x,y,w,h,ptr,length,color,raw) {
        if (kind===2) { replace(id,null); return; }
        const red = layout===2;
        let item = textures.get(id);
        if (!item || kind!==1) {
            item = replace(id,image(width,height,red?"r8unorm":"rgba8unorm",TEXTURE_BINDING|COPY_DST));
            item.flags = red ? 1 : color || raw ? 0 : 2;
        }
        if (!length) return;
        const stride = (w || width)*(red ? 1 : 4);
        device.queue.writeTexture({texture:item.gpu,origin:[x,y]},bytes(ptr,length),
            {bytesPerRow:stride},[w || width,h || height]);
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
        if (lastPipeline!==shader.pipeline) {
            p.setPipeline(shader.pipeline);
            lastPipeline = shader.pipeline;
        }
        let cache = nextKey(nextKey(bindings,shader.layout),u.binding);
        for (const resource of resources) cache = nextKey(cache,resource);
        if (!cache.group) {
            const entries = [{binding:0,resource:u.binding}];
            for(let i=0;i<resources.length;i++) {
                const r = resources[i];
                entries.push({binding:i+1,resource:r instanceof GPUBuffer ? {buffer:r} : r});
            }
            cache.group = device.createBindGroup({layout:shader.layout,entries});
        }
        dynamicOffset[0] = u.offset;
        p.setBindGroup(0,cache.group,dynamicOffset,0,1);
    }
    function closePass() {
        pass?.end();
        pass = lastPipeline = lastVertices = lastIndices = null;
        lastClip[2] = -1;
    }
    function brush(id,width,height,code,w,h,fullWidth,fullHeight,x,y,inverse,params) {
        closePass();
        const item = replace(id,image(width,height,format,RENDER_ATTACHMENT|TEXTURE_BINDING));
        if (!brushes.has(code)) brushes.set(code,programs.brush(code));
        const u = frame.constants();
        u.floats.set(floats(params,12));
        u.floats.set(floats(inverse,4),12);
        u.floats.set([w,h,fullWidth||width,fullHeight||height],16);
        u.floats.set(floats(inverse+16,2),20);
        u.floats.set([x,y],22);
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
        clipTo(...scissor);
        filtered ??= device.createSampler({magFilter:"linear",minFilter:"linear",mipmapFilter:"linear"});
        bind(pass,filters.get(id),u,filterImage.view,filtered);
        pass.draw(3);
        stats.draws++;
        stats.filters++;
    }

    function begin(clear) {
        backgroundRgba = clear | 0xff000000;
        background = [(clear&255)/255,((clear>>>8)&255)/255,((clear>>>16)&255)/255,1];
        ++tick;
        meshTriangles = meshDraws = 0;
        Object.assign(stats,{draws:0,filters:0,triangles:0,meshes:0,uploaded:0,missing:0,variants:{},modelHits:0,streamHits:0,
            modelCreates:0,particles:0,shadowDraws:0,postPasses:0,computePasses:0});
        encoder = device.createCommandEncoder();
        casting = offscreen = shadows = false;
        surface = destination = active = null;
    }
    function attachments(old,width,height,withColor) {
        if (old?.width===width && old.height===height) return old;
        if (old) {
            retire(old.depth.gpu,old.msaa.gpu);
            if (old.color) retire(old.color.gpu);
        }
        const msaa = image(width,height,format,RENDER_ATTACHMENT,samples);
        const depth = image(width,height,depthFormat,RENDER_ATTACHMENT,samples);
        const color = withColor ? image(width,height,format,RENDER_ATTACHMENT|TEXTURE_BINDING) : null;
        return {width,height,msaa,depth,color};
    }
    function render(to,clear=null,clearDepth=false) {
        closePass();
        active = to;
        const colorAttachments = to.msaa ? [{view:to.msaa.view,resolveTarget:to.output,
            loadOp:clear ? "clear" : "load",storeOp:"store",clearValue:clear || [0,0,0,0]}] : [];
        pass = encoder.beginRenderPass({colorAttachments,depthStencilAttachment:{view:to.depth.view,
            depthLoadOp:clearDepth ? "clear" : "load",depthStoreOp:"store",depthClearValue:1}});
    }
    function target(id,x,y,w,h,width,height,areas=0,count=0) {
        let out;
        if (id) {
            out = replace(id,image(width,height,format,RENDER_ATTACHMENT|TEXTURE_BINDING|GPUTextureUsage.COPY_SRC));
            out.flags = 4;
            // Reuse a temporary multisample attachment across paint groups of the same size.
            const index = groups.findIndex(a=>a.width===width && a.height===height);
            if (index>=0) destination = groups[index];
            else {
                destination = attachments(null,width,height,false);
                groups.push(destination);
            }
            destination.output = out.view;
            destination.outputTexture = out.gpu;
        } else {
            const current = context.getCurrentTexture();
            width = current.width;
            height = current.height;
            destination = screen = attachments(screen,width,height,false);
            destination.output = current.createView();
            destination.outputTexture = current;
        }
        const repairs = count ? floats(areas,count*4).slice() : null;
        surface = {x,y,width,height,sx:width/w,sy:height/h,repairs};
        depthScope = null;
        // The multisample attachment belongs to Duxel. Load its previous
        // scene, then resolve to the new canvas texture on this submission.
        render(destination,id ? [0,0,0,0] : repairs ? null : background,!repairs);
        if (repairs) clearRepairs(count);
    }
    function layer(ptr,x,y,w,h,writesDepth,scope) {
        matrix.set(floats(ptr,16));
        viewport.set([x,y,w,h]);
        const s = surface;
        region.set([Math.round((x-s.x)*s.sx),Math.round((y-s.y)*s.sy),
            Math.round(w*s.sx),Math.round(h*s.sy)]);
        // A scrolled scene can have negative coordinates. Keep the WebGPU viewport in bounds.
        mapping.set([region[2]/s.width,region[3]/s.height,(region[0]*2+region[2])/s.width-1,
            1-(region[1]*2+region[3])/s.height]);
        depth = writesDepth ? 1 : 0;
        if (writesDepth && depthScope!==scope) {
            if (depthScope!==null) render(destination,null,true);
            depthScope = scope;
        }
    }
    function upload(target,ptr,length,geometry,low,high) {
        const stream = frame.stream(bytes(ptr,length),target,geometry,low,high);
        buffers[target] = stream.gpu;
        if (stream.hit) stats.streamHits++;
        else stats.uploaded += length;
    }
    function state(x,y,w,h,tx,ty,alpha,textureId,secondary,tint,clip,backdrop,repair=0) {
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
        if (!casting) {
            if (offscreen) clipTo(l-region[0],t-region[1],r-l,b-t);
            else clipTo(l,t,r-l,b-t);
        }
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
            pass.draw(4,n);
            stats.triangles += 2*n;
            stats.variants[mode] = (stats.variants[mode] || 0)+n;
        }
        stats.draws++;
    }
    function model(id,vertexPtr,size,indexPtr,count) {
        function immutable(pointer,length,usage) {
            const buffer = device.createBuffer({size:length,usage,mappedAtCreation:true});
            new Uint8Array(buffer.getMappedRange()).set(bytes(pointer,length));
            buffer.unmap();
            return buffer;
        }
        const item = {vertices:immutable(vertexPtr,size,GPUBufferUsage.VERTEX),
            indices:immutable(indexPtr,count*4,GPUBufferUsage.INDEX),count,bytes:size+count*4,last:tick};
        models.set(id,item);
        modelBytes += item.bytes;
        stats.uploaded += item.bytes;
        stats.modelCreates++;
    }
    function hasModel(id) {
        if (!models.has(id)) return false;
        stats.modelHits++;
        return true;
    }
    function mesh(id,viewPtr,instancePtr,count,joints,paletteSize) {
        if (!visible || !count) return;
        const m = models.get(id);
        m.last = tick;
        const instances = frame.instances(bytes(instancePtr,count*96));
        const bones = paletteSize ? frame.stream(bytes(joints,paletteSize*64)).gpu : empty;
        const u = frame.constants();
        u.floats.set(floats(viewPtr,59));
        if (casting) u.floats.copyWithin(0,40,56);
        if (!shadows) u.floats[56] = 0;
        u.floats[59] = shift[2];
        u.floats.set(casting || offscreen ? identity : mapping,60);
        if (offscreen) post.set(floats(viewPtr+240,4));
        bind(pass,casting ? programs.shadow : programs.meshes[depth],u,bones,source.view,linear,
            shadows && !casting ? map.view : neutralDepth.view);
        pass.setVertexBuffer(0,lastVertices = m.vertices);
        pass.setVertexBuffer(1,instances.buffer,instances.offset);
        pass.setIndexBuffer(lastIndices = m.indices,"uint32");
        pass.drawIndexed(m.count,count);
        stats.uploaded += count*96+paletteSize*64;
        stats.draws++;
        if (casting) { stats.shadowDraws++; return; }
        meshDraws++;
        meshTriangles += m.count*count/3;
        stats.triangles += m.count*count/3;
        stats.meshes += count;
    }
    function scene(phase,resolution,postEnabled) {
        casting = phase===0;
        offscreen = phase===1 && postEnabled;
        shadows = phase===1 && resolution>0;
        if (casting) {
            if (map?.width!==resolution) {
                if (map) retire(map.gpu);
                map = image(resolution,resolution,depthFormat,TEXTURE_BINDING|RENDER_ATTACHMENT);
            }
            render({depth:map},null,true);
        } else if (offscreen) {
            effect = attachments(effect,Math.max(region[2],1),Math.max(region[3],1),true);
            effect.output = effect.color.view;
            render(effect,[0,0,0,0],true);
        } else {
            if (active!==destination) render(destination);
            if (phase===2 && postEnabled && visible) {
                clipTo(scissor[0],scissor[1],scissor[2],scissor[3]);
                const u = frame.constants();
                u.floats.set(post);
                u.floats.set(region,4);
                bind(pass,programs.composite,u,effect.color.view,linear);
                pass.draw(3);
                stats.postPasses++;
            }
        }
    }
    function particleFrame(id,ptr,preserve,count,x,y,w,h,dt,radius,speed,sides,maxSides,maxSpin,collisions,maxRadius) {
        const prepared = particles.prepare(id,ptr ? bytes(ptr,count*48) : null,count,preserve);
        const {system} = prepared;
        closePass();
        let u;
        const compute = encoder.beginComputePass();
        for(let step=0; step<=collisions; step++) {
            u = constants();
            u.floats.set([x,y,w,h,dt,radius,speed,maxRadius],28);
            u.words.set([count,step ? count : prepared.preserve,step,sides],36);
            u.floats[40] = maxSpin;
            bind(compute,programs.step,u,system.seeds,step ? system.front : prepared.input,system.back);
            compute.dispatchWorkgroups(Math.ceil(count/64));
            [system.front,system.back] = [system.back,system.front];
            stats.computePasses++;
        }
        compute.end();
        render(destination);
        if (visible) {
            clipTo(scissor[0],scissor[1],scissor[2],scissor[3]);
            bind(pass,programs.particles[depth],u,system.seeds,system.front);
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
        const fields = new Float32Array(8);
        fields.set([-2,-2,w+4,h+4]);
        new Uint32Array(fields.buffer)[4] = backgroundRgba;
        buffers[2] = frame.stream(fields).gpu;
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
        frame.flush();
        filterFrame?.flush();
        device.queue.submit([encoder.finish()]);
        encoder = null;
        screen.output = screen.outputTexture = null;
        for (const g of groups) { retire(g.depth.gpu,g.msaa.gpu); }
        groups.length = buffers.length = 0;
        for (const [id,m] of models) {
            if (tick-m.last>240 || (modelBytes>96*1024*1024 && tick!==m.last)) {
                retire(m.vertices,m.indices);
                modelBytes -= m.bytes;
                models.delete(id);
            }
        }
        for(const item of retired) item.destroy();
        retired.length = 0;
        stats.textures = textures.size;
        stats.models = models.size;
        return [stats.uploaded,stats.draws,stats.variants[13] || 0,stats.meshes,meshTriangles,meshDraws,
            stats.shadowDraws,stats.postPasses,stats.modelHits+stats.streamHits,stats.modelCreates];
    }
    function dispose() {
        particles.dispose();
        frame.dispose();
        filterFrame?.dispose();
        heldImage?.gpu.destroy();
        scratchImage?.gpu.destroy();
        filters.clear();
        context.unconfigure();
        device.destroy();
        textures.clear();
        models.clear();
        brushes.clear();
    }
    return {isWebGpu:()=>true,workDone:()=>device.queue.onSubmittedWorkDone(),begin,end,brush,defineFilter,filter,vector,target,layer,upload,state,texture,draw,
        model,hasModel,mesh,scene,particleFrame,dropParticles:particles.drop,dispose,statistics:stats};
}
