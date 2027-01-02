// Runs the actual WebGL 2 renderer on a simulated context, which keeps the state that a draw depends on.
// The picture of a texture or of the canvas is the list of draws in it.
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

// What a mesh draw reads for each instance, in the way of both mesh shaders. index, vertex, instance and bone
// return the numbers at an index. The first numbers of a vertex and of a joint matrix identify them.
export function meshInstances({count,instances,index,vertex,instance,bone,firstBone}) {
    const vertices = Array.from({length:count},(_,i) => vertex(index(i)));
    const shape = vertices.map(v => v[0]+"/"+v[1]).join(" "), skinned = vertices.some(v => v[10]>0);
    return Array.from({length:instances},(_,i) => {
        const values = instance(i), code = values[23];
        return {shape,instance:values[16],mode:code&7,bone:skinned ? bone(firstBone+(code>>3))[0] : null};
    });
}

// A volume of a light grid. Both simulated devices keep its cells like this.
export function volume([width,height,depth],bytes) {
    const cells = new Uint8Array(width*height*depth*bytes);
    return {
        cells, writes:0,
        write([x,y,z],[w,h,d],data) {
            assert(x>=0 && y>=0 && z>=0 && x+w<=width && y+h<=height && z+d<=depth,"A write stays inside the volume");
            assert.equal(data.byteLength,w*h*d*bytes,"A write has every cell of its box");
            const source = new Uint8Array(data.buffer,data.byteOffset,data.byteLength);
            for (let k=0;k<d;k++) for (let j=0;j<h;j++) {
                const from = (k*h+j)*w*bytes;
                cells.set(source.subarray(from,from+w*bytes),((z+k)*height+y+j)*width*bytes+x*bytes);
            }
            this.writes++;
        }
    };
}

// The uniforms that remain after the preprocessor.
function activeUniforms(sources) {
    const names = new Set();
    for (const source of sources) {
        const defined = new Set(), conditions = [];
        for (const line of source.split("\n")) {
            const [,directive,name] = /^\s*#(\w+)\s*(\w*)/.exec(line) ?? [];
            if (directive==="define") defined.add(name);
            else if (directive==="ifdef") conditions.push(defined.has(name));
            else if (directive==="ifndef") conditions.push(!defined.has(name));
            else if (directive==="else") conditions.push(!conditions.pop());
            else if (directive==="endif") conditions.pop();
            const uniform = /^\s*uniform\s+(?:highp\s+)?\w+\s+([^;{]+);/.exec(line);
            if (uniform && conditions.every(Boolean))
                for (const part of uniform[1].split(",")) names.add(part.trim().replace(/\[.*/,"[0]"));
        }
    }
    return [...names];
}

export function simulatedWebGl() {
    const calls = {}, draws = [], turns = [], live = new Set(), units = {}, enabled = new Set(), fences = new Set();
    const canvas = {picture:[]};
    // compiled is the answer of KHR_parallel_shader_compile for programs that nothing has waited for.
    const state = {calls,draws,turns,live,canvas,fences,textures:new Set(),tables:[],error:0,uploaded:0,compiled:true,gpu:"ANGLE (Intel)"};
    const defaultArray = {attributes:[]}, volumeUnits = {}, constantsByIndex = [];
    let array = defaultArray, vertices = null, block = null, unit = "TEXTURE0", framebuffer = null, program = null;
    const bound = type => type === "ELEMENT_ARRAY_BUFFER" ? array.indices : type === "UNIFORM_BUFFER" ? block : vertices;
    const read = buffer => {
        assert(live.has(buffer),"A deleted buffer is never drawn");
        return Buffer.from(buffer.data);
    };
    const copy = data => new Uint8Array(data.buffer.slice(data.byteOffset,data.byteOffset+data.byteLength));
    const target = () => framebuffer ? framebuffer.COLOR_ATTACHMENT0 ?? framebuffer.DEPTH_ATTACHMENT : canvas;
    // WebGL rejects a draw when any sampler of its program could read the target, even if the shader never does.
    const checkSamplers = () => {
        const types = new Map();
        for (const [name,type] of program.samplers) {
            const at = program.uniforms[name] ?? 0, texture = (type === "sampler3D" ? volumeUnits : units)["TEXTURE"+at];
            assert.notEqual(texture,target(),name+" never holds the target of the draw");
            assert.equal(types.get(at) ?? type,type,"A unit serves one type of sampler in each program");
            types.set(at,type);
            assert(type !== "sampler3D" || texture?.volume,name+" has a volume");
        }
    };
    const sample = (name,sampler) => {
        assert.equal(program.uniforms[sampler] ?? 0,Number(name.slice(7)),"The sampler "+sampler+" reads its own unit");
        assert(units[name],sampler+" has a texture");
        return units[name].picture;
    };
    const texels = (name,width) => index => {
        const {data,rowBytes} = units[name], start = (index>>8)*rowBytes/4+(index&255)*width*4;
        return data.subarray(start,start+width*4);
    };
    const setUniform = (location,value) => {
        if (!location) return;
        assert.equal(location.program,program,"A uniform belongs to the current program");
        program.uniforms[location.name] = value;
    };
    const vector = (location,data,start=0,length=data.length) => setUniform(location,[...data.subarray(start,start+(length || data.length))]);
    const methods = {
        getError() {
            const error = state.error;
            state.error = 0;
            return error;
        },
        getExtension:name => ({KHR_parallel_shader_compile:{COMPLETION_STATUS_KHR:"COMPLETION_STATUS_KHR"},
            WEBGL_debug_renderer_info:{UNMASKED_RENDERER_WEBGL:"UNMASKED_RENDERER_WEBGL"}})[name] ?? null,
        getParameter:name => ({RENDERER:"WebKit WebGL",UNMASKED_RENDERER_WEBGL:state.gpu})[name] ?? 8192,
        createShader:() => ({}),
        shaderSource(shader,source) { shader.source = source; },
        createProgram:() => ({sources:[],uniforms:{}}),
        attachShader(item,shader) { item.sources.push(shader.source); },
        linkProgram(item) {
            item.names = activeUniforms(item.sources);
            const code = item.sources.join("\n");
            item.samplers = item.names.map(name => [name,new RegExp("uniform[^;(]*\\b(sampler\\dD)\\s[^;(]*\\b"+name.replace(/\[.*/,"")+"\\b").exec(code)?.[1]])
                .filter(([,type]) => type);
        },
        getProgramParameter(item,name) {
            if (name === "ACTIVE_UNIFORMS") return item.names.length;
            if (name === "COMPLETION_STATUS_KHR") return state.compiled;
            return true;
        },
        getActiveUniform:(item,i) => ({name:item.names[i]}),
        getUniformLocation:(item,name) => ({program:item,name}),
        useProgram(item) { program = item; },
        uniform1i:setUniform, uniform1f:setUniform,
        uniform2f:(location,...values) => setUniform(location,values),
        uniform2i:(location,...values) => setUniform(location,values),
        uniform3f:(location,...values) => setUniform(location,values),
        uniform4f:(location,...values) => setUniform(location,values),
        uniform4fv:vector,
        uniformMatrix4fv:(location,_,data,start,length) => vector(location,data,start,length),
        enable(name) { enabled.add(name); },
        disable(name) { enabled.delete(name); },
        checkFramebufferStatus:() => "FRAMEBUFFER_COMPLETE",
        bindFramebuffer(_,item) { framebuffer = item; },
        framebufferTexture2D(_,attachment,__,texture) { framebuffer[attachment] = texture; },
        clear(mask) {
            const item = target();
            if (enabled.has("SCISSOR_TEST")) return;
            if (mask&0x100) (framebuffer ?? canvas).written = 0;
            if (item !== framebuffer?.DEPTH_ATTACHMENT ? mask&0x4000 : mask&0x100) item.picture = [];
        },
        invalidateFramebuffer(_,attachments) {
            assert.equal(framebuffer,null);
            assert.deepEqual(attachments,["DEPTH"],"The next frame can repaint a part of the canvas");
            canvas.written = undefined;
        },
        activeTexture(name) { unit = name; },
        createTexture() {
            const texture = {};
            state.textures.add(texture);
            return texture;
        },
        bindTexture(type,texture) {
            assert(!texture || state.textures.has(texture),"A deleted texture is never bound");
            (type === "TEXTURE_3D" ? volumeUnits : units)[unit] = texture;
        },
        deleteTexture(texture) {
            state.textures.delete(texture);
            for (const bindings of [units,volumeUnits])
                for (const name in bindings) if (bindings[name] === texture) bindings[name] = null;
        },
        texStorage3D(_,levels,format,...size) {
            const texture = volumeUnits[unit];
            assert.equal(levels,1);
            assert(!texture.volume,"A volume gets its storage once");
            texture.volume = volume(size,{RGBA16F:8,RGBA8_SNORM:4,R16F:2}[format]);
            texture.format = format;
        },
        texSubImage3D(_,level,x,y,z,width,height,depth,format,type,data) {
            const texture = volumeUnits[unit];
            assert.deepEqual([level,texture.format,type,data.constructor],{
                RGBA16F:[0,"RGBA16F","HALF_FLOAT",Uint16Array], RGBA8_SNORM:[0,"RGBA8_SNORM","BYTE",Int8Array], R16F:[0,"R16F","HALF_FLOAT",Uint16Array]
            }[texture.format]);
            assert.equal(format,texture.format === "R16F" ? "RED" : "RGBA");
            texture.volume.write([x,y,z],[width,height,depth],data);
        },
        texImage2D(_,__,format,width,height,...rest) {
            const pixels = rest.at(-1), texture = units[unit];
            texture.picture = pixels ? "image "+pixels[0] : null;
            if (format !== "RGBA32F") return;
            texture.rowBytes = width*16;
            texture.data = new Float32Array(width*height*4);
            state.tables.push(texture);
        },
        texSubImage2D(_,__,x,y,width,height,format,type,data,start=0) {
            const texture = units[unit];
            if (!texture.data) {
                texture.picture = "image "+data[0];
                return;
            }
            assert.equal(x,0);
            assert((y+height)*texture.rowBytes<=texture.data.byteLength,"Records stay inside the texture");
            for (let row=0;row<height;row++) texture.data.set(data.subarray(start+row*width*4,start+(row+1)*width*4),(y+row)*texture.rowBytes/4);
        },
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
            else if (type === "UNIFORM_BUFFER") block = buffer;
            else vertices = buffer;
        },
        bindBufferBase(_,__,buffer) { block = buffer; },
        bufferData(type,data) {
            bound(type).data = typeof data === "number" ? new Uint8Array(data) : copy(data);
            state.uploaded += data.byteLength ?? 0;
        },
        bufferSubData(type,offset,data) {
            bound(type).data.set(copy(data),offset);
            state.uploaded += data.byteLength;
        },
        vertexAttribPointer(i,_,__,normalized,stride) {
            array.attributes[i] = vertices;
            if (i === 0) array.stride = stride;
        },
        vertexAttribI4ui(i,...values) { constantsByIndex[i] = ["uint",...values]; },
        vertexAttrib4f(i,...values) { constantsByIndex[i] = ["float",...values]; },
        vertexAttribIPointer(i,_,__,stride,offset) {
            array.attributes[i] = vertices;
            if (i === 1) array.first = offset/32;
        },
        fenceSync() {
            const fence = {signaled:false};
            fences.add(fence);
            return fence;
        },
        getSyncParameter:fence => fence.signaled ? "SIGNALED" : "UNSIGNALED",
        deleteSync(fence) { fences.delete(fence); },
        drawElements() {
            checkSamplers();
            draws.push({vertices:read(array.attributes[0]),indices:read(array.indices)});
        },
        drawArraysInstanced(_,start) {
            checkSamplers();
            turns.push(start/6);
            draws.push({shapes:read(array.attributes[1])});
            target().picture?.push({first:array.first,source:sample("TEXTURE0","image")});
        },
        drawArrays() {
            checkSamplers();
            if (program.uniforms.renderScale !== undefined) target().picture.push({post:sample("TEXTURE0","layer"),effects:program.uniforms.effects});
        },
        drawElementsInstanced(_,count,type,offset,instances) {
            checkSamplers();
            const {uniforms} = program, casting = target() === framebuffer?.DEPTH_ATTACHMENT;
            const solid = program.sources[1].includes("#define SOLID"), outline = !program.names.includes("image");
            assert(!outline || casting,"The program without colors only fills the shadow map");
            if (!outline && !solid) assert.equal(uniforms.casting,Number(casting));
            assert(enabled.has("DEPTH_TEST"));
            assert.equal(enabled.has("SCISSOR_TEST"),!casting);
            const vertexData = new Float32Array(read(array.attributes[0]).buffer.slice(0)), indexData = new Uint32Array(Uint8Array.from(read(array.indices)).buffer);
            const record = texels("TEXTURE11",6), bone = texels("TEXTURE2",4);
            assert.deepEqual([uniforms.instances,uniforms.bones],[11,2]);
            const size = array.stride/4;
            if (size===9) {
                assert.equal(array.attributes.length,4);
                assert.deepEqual(constantsByIndex[4],["uint",0,0,0,0]);
                assert.deepEqual(constantsByIndex[5],["float",0,0,0,0]);
            } else assert.deepEqual([size,array.attributes.length],[14,6]);
            const items = meshInstances({count,instances,index:i => indexData[offset/4+i],vertex:i => vertexData.subarray(i*size,(i+1)*size),
                instance:i => record(uniforms.firstInstance+i),bone,firstBone:uniforms.firstBone});
            // The number of draws that the depth buffer holds.
            const depth = framebuffer ?? canvas;
            assert(depth.written>=0,"The depth buffer is cleared before it is used");
            const draw = {camera:uniforms.camera[0],image:outline ? null : sample("TEXTURE0","image"),depth:depth.written++};
            const [,width] = /#define TSNC_WIDTH (\d+)/.exec(program.sources[1]) ?? [], maps = width ? 3 : uniforms.mapped ? uniforms.mapped+1 : 0;
            if (!casting) Object.assign(draw,{
                opacity:solid ? 1 : uniforms.opacity, blended:enabled.has("BLEND"), mapping:uniforms.projectionMap,
                maps:[["TEXTURE8","normalMap"],["TEXTURE9","armMap"],["TEXTURE10","latent3"]].slice(0,maps).map(x => sample(...x)),
                network:width ? [Number(width),uniforms.activationType,new Float32Array(block.data.buffer)[0]] : null,
                shadow:uniforms.shadow[0]>0 ? sample("TEXTURE6","shadowAtlas") : null,
                light:program.names.includes("nearLight") ? {constants:uniforms["grid[0]"],
                    volumes:["nearLight","farLight","nearSides","farSides","nearSteady","farSteady"].map(name => volumeUnits["TEXTURE"+uniforms[name]].volume.cells)} : null
            });
            for (const item of items) target().picture.push({...item,...draw});
        }
    };
    const constants = {NO_ERROR:0,CONTEXT_LOST_WEBGL:0x9242,COLOR_BUFFER_BIT:0x4000,DEPTH_BUFFER_BIT:0x100};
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

export function webGlScreen(onError = error => { throw error; },gpu = "ANGLE (Intel)") {
    const device = simulatedWebGl(), heap = memory();
    device.gpu = gpu;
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
