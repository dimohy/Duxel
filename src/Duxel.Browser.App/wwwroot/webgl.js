import { backdropFields, backdropRegion, filterBytes, filterLevels } from "./backdrop.js";
import { fullscreen, sceneEffects } from "./effects.js";
import { particleRenderer } from "./particles.js";
import { rasterizeScene } from "./vector.js";
import { retainedStreams } from "./retained-streams.js";
import { vertex, fragment, shapes, shapePaint } from "./ui-shaders.js";
import { meshVertex, meshFragment } from "./mesh-shaders.js";

export function createRenderer(canvas, runtime, onError) {
    const gl = canvas.getContext("webgl2", { alpha: false, depth: true, antialias: true, premultipliedAlpha: true, preserveDrawingBuffer: true });
    if (!gl) throw new Error("Duxel requires WebGL 2. Check your browser's graphics settings.");
    // Enable only formats that this context really exposes. BPTC can exist without RGTC or S3TC.
    const bptc = gl.getExtension("EXT_texture_compression_bptc");
    const bc = bptc && gl.getExtension("EXT_texture_compression_rgtc")
        && gl.getExtension("WEBGL_compressed_texture_s3tc") && gl.getExtension("WEBGL_compressed_texture_s3tc_srgb");
    const astc = gl.getExtension("WEBGL_compressed_texture_astc");
    const etc = gl.getExtension("WEBGL_compressed_texture_etc");
    const textureFeatures = () => (bc?1:0) | (astc?2:0) | (etc?4:0) | (bptc && !bc?8:0) | 16;
    // UiTextureFormat -> compressedTexImage2D internal format.
    const blocks = {3:0x83f0,4:0x8dbd,5:0x8e8c,6:0x8c4c,7:0x8e8d,
        9:0x93b0,10:0x93d0,11:0x9278,12:0x9279,13:0x9274,14:0x9275,15:0x9272};
    const programs = [];
    function link(vs, fs, prepare = false) {
        if (prepare) gl.getExtension("KHR_parallel_shader_compile");
        const id = gl.createProgram();
        for (const [kind, code] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) {
            const shader = gl.createShader(kind);
            gl.shaderSource(shader, "#version 300 es\nprecision highp float;\nprecision highp int;\n" + code);
            gl.compileShader(shader);
            if (!prepare && !gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(shader));
            gl.attachShader(id, shader);
            gl.deleteShader(shader);
        }
        gl.linkProgram(id);
        programs.push(id);
        return { id, vao: null };
    }
    function program(vs, fs) {
        return initialize(link(vs, fs));
    }
    function initialize(p) {
        const { id } = p;
        if (!gl.getProgramParameter(id, gl.LINK_STATUS)) {
            const logs = (gl.getAttachedShaders(id) || []).map(shader => gl.getShaderInfoLog(shader));
            throw new Error([gl.getProgramInfoLog(id), ...logs].filter(Boolean).join("\n") || "WebGL program failed to link");
        }
        gl.useProgram(id);
        p.vao = gl.createVertexArray();
        for (let i = 0; i < gl.getProgramParameter(id, gl.ACTIVE_UNIFORMS); ++i) {
            const name = gl.getActiveUniform(id, i).name;
            p[name] = gl.getUniformLocation(id, name);
        }
        if (p.fields) gl.uniform1i(p.fields, 1);
        if (p.secondary) gl.uniform1i(p.secondary, 7);
        if (p.bones) gl.uniform1i(p.bones, 2);
        // Units 3–5 belong to the integer textures used by the particle simulation.
        if (p.normalMap) gl.uniform1i(p.normalMap, 8);
        if (p.armMap) gl.uniform1i(p.armMap, 9);
        if (p.latent3) gl.uniform1i(p.latent3, 10);
        if (p.shadowAtlas) gl.uniform1i(p.shadowAtlas, 6);
        return p;
    }
    const triangles = program(vertex, fragment);
    let quads, shapeFragment, clippedQuads, clippedTriangles;
    function createQuads(src) {
        const p = program(shapes, src);
        gl.bindVertexArray(p.vao);
        gl.bindBuffer(gl.ARRAY_BUFFER, corners);
        attrib(0, 2, gl.FLOAT, 8, 0);
        gl.bindVertexArray(null);
        return p;
    }
    function configure(compositing, ripple) {
        shapeFragment = "#define DUXEL_WEBGL\n" + compositing + "\n" + ripple + "\n" + shapePaint;
        quads = createQuads(shapeFragment);
    }
    function createClippedTriangles() {
        return program(vertex, "#define DUXEL_CLIP\n" + fragment);
    }
    const basicMesh = program(meshVertex, meshFragment);
    const decoders = new Map();
    function neuralMesh(width) {
        let shader = decoders.get(width);
        if (!shader) {
            shader = program(meshVertex, "#define TSNC_WIDTH " + width + "\n" + meshFragment);
            gl.uniformBlockBinding(shader.id, gl.getUniformBlockIndex(shader.id, "TsncCoefficients"), 0);
            decoders.set(width, shader);
            current = null;
        }
        return shader;
    }
    const effects = sceneEffects(gl, program, newTexture);
    const particles = particleRenderer(gl, program, newTexture, runtime);
    const textures = new Map(), models = new Map();
    const buffers = Array.from({ length: 6 }, () => gl.createBuffer());
    const corners = buffers[4], instances = buffers[5];
    // The vertices, indices, rectangles and circles of the current list. A dynamic list uses the shared buffer
    // of each stream, and a retained layer uses its own. Index buffers cannot serve another target in WebGL.
    const streams = buffers.slice(0, 4);
    const retained = retainedStreams({
        create: () => gl.createBuffer(),
        capacity: length => length,
        write: (buffer, bytes, target) => fill(buffer, bytes, target, gl.STATIC_DRAW),
        destroy: buffer => gl.deleteBuffer(buffer),
        // bufferData() allocates again for each write, and WebGL keeps index buffers apart from other buffers.
        // Spares would save nothing here.
        spareLimit: 0,
        byteLimit: 64 * 1024 * 1024
    });
    const statistics = { backend: "webgl2", textureFeatures: textureFeatures(), blockBytes: 0, draws: 0, triangles: 0, meshes: 0, uploaded: 0, streamHits: 0, textures: 0, models: 0, missing: 0, variants: {} };
    const data = (p, length) => runtime.localHeapViewU8().subarray(p >>> 0, (p >>> 0) + length);
    const floats = (p, count) => runtime.localHeapViewF32().subarray(p >>> 2, (p >>> 2) + count);
    const matrix = new Float32Array(16);
    const view = new Float32Array(4);
    let current, surface, depthScope, tick = 0, modelBytes = 0;
    let dx, dy, opacity, source, flags, visible, clipIndex;
    let fieldInts, fieldFloats, fieldCount, fieldGeometry = 0, fieldLow, fieldHigh;
    function setClip(location) {
        // Each UiRectFilledPrimitive occupies eight 32-bit fields (two RGBA texels).
        let index = clipIndex - 1, steps = 0;
        while (true) {
            if (index < 0 || index >= fieldCount) throw new RangeError("Invalid WebGL mask index.");
            const start = index * 8;
            const kind = -fieldFloats[start + 6];
            if (kind === 6 || kind === 7 || kind === 10 || kind === 11) {
                const count = fieldFloats[start + 5];
                if (!Number.isInteger(count) || count < 3 || index + 1 + (kind & 1) + count > fieldCount)
                    throw new RangeError("Invalid WebGL polygon mask.");
                steps += count - 1;
            }
            ++steps;
            const parent = fieldInts[start + 4];
            if (kind <= 0 || parent >= 0) break;
            index += parent;
        }
        gl.uniform2i(location, (clipIndex - 1) * 2, steps);
    }
    const buffer = gl.createFramebuffer(), depth = gl.createRenderbuffer();
    const limit = gl.getParameter(gl.MAX_TEXTURE_SIZE);

    function newTexture(filter = gl.LINEAR) {
        const id = gl.createTexture();
        gl.bindTexture(gl.TEXTURE_2D, id);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, filter);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, filter);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
        return id;
    }
    gl.activeTexture(gl.TEXTURE1);
    const fields = newTexture(gl.NEAREST);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA32UI, 1, 1, 0, gl.RGBA_INTEGER, gl.UNSIGNED_INT, null);
    gl.activeTexture(gl.TEXTURE2);
    const bones = newTexture(gl.NEAREST);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA32F, 4, 1, 0, gl.RGBA, gl.FLOAT, null);
    gl.activeTexture(gl.TEXTURE0);
    const white = { id: newTexture(), flags: 0 };
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([255,255,255,255]));
    gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthFunc(gl.LEQUAL);
    gl.bindBuffer(gl.ARRAY_BUFFER, corners);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0,0, 1,0, 1,1, 0,0, 1,1, 0,1]), gl.STATIC_DRAW);

    function attrib(i, count, type, stride, offset, divisor = 0, integer = false) {
        gl.enableVertexAttribArray(i);
        if (integer) gl.vertexAttribIPointer(i, count, type, stride, offset);
        else gl.vertexAttribPointer(i, count, type, type === gl.UNSIGNED_BYTE, stride, offset);
        gl.vertexAttribDivisor(i, divisor);
    }

    function releaseModel(id, m) {
        gl.deleteBuffer(m.vertices);
        gl.deleteBuffer(m.indices);
        modelBytes -= m.bytes;
        models.delete(id);
    }

    let clear, meshTriangles, meshDraws, targetBuffer, layerDepth;
    const meshMapping = new Float32Array(4);
    const activeViewport = new Int32Array(4), screenClip = new Int32Array(4);
    let casting = false, offscreen = false;
    const filters = new Map();
    let scratchImage, heldImage, heldKey, heldTick, heldWidth, heldHeight;
    const filterParams = new Float32Array(filterBytes / 4);
    function defineFilter(id, code, prepare = false) {
        // Status and uniform queries can block until the driver finishes linking.
        filters.set(id, link(fullscreen, code, prepare));
    }
    function filter(id, x, y, w, h, margin, ptr, length, snapshot=0, lastLevel=0) {
        if (!visible) return;
        const r = backdropRegion(surface, x+dx, y+dy, w, h, margin);
        if (!r) return;
        gl.activeTexture(gl.TEXTURE0);
        let filterImage = snapshot ? heldImage : scratchImage;
        lastLevel = Math.min(lastLevel,Math.floor(Math.log2(Math.min(r.width,r.height))));
        const capture = !snapshot || heldKey!==snapshot || heldWidth!==r.width || heldHeight!==r.height || filterImage?.lastLevel!==lastLevel;
        if (!filterImage || r.width > filterImage.width || r.height > filterImage.height) {
            if (filterImage) gl.deleteTexture(filterImage.id);
            const width = Math.max(filterImage?.width || 0, (r.width+63)&~63);
            const height = Math.max(filterImage?.height || 0, (r.height+63)&~63);
            filterImage = { id: gl.createTexture(), width, height };
            gl.bindTexture(gl.TEXTURE_2D, filterImage.id);
            // The default framebuffer has no alpha. RGB8 can copy from both
            // that surface and the alpha-bearing offscreen paint groups.
            gl.texStorage2D(gl.TEXTURE_2D, filterLevels, gl.RGB8, width, height);
            gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
            gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
        } else gl.bindTexture(gl.TEXTURE_2D, filterImage.id);
        if (snapshot) {
            heldImage=filterImage;
            heldKey=snapshot;
            heldTick=tick;
            heldWidth=r.width;
            heldHeight=r.height;
        } else scratchImage=filterImage;
        if (capture) {
            gl.copyTexSubImage2D(gl.TEXTURE_2D, 0, 0, 0, r.l, surface.height-r.t-r.height, r.width, r.height);
            if (filterImage.lastLevel !== lastLevel)
                gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAX_LEVEL, lastLevel);
            filterImage.lastLevel = lastLevel;
            if (lastLevel) gl.generateMipmap(gl.TEXTURE_2D);
        }
        const p = filters.get(id);
        if (!p.vao) {
            initialize(p);
            gl.uniform1i(p.backdrop, 0);
        } else gl.useProgram(p.id);
        gl.bindVertexArray(p.vao);
        current = null;
        backdropFields(filterParams, surface, r, opacity, filterImage, floats(ptr, length));
        gl.uniform4fv(p["params[0]"], filterParams);
        gl.drawArrays(gl.TRIANGLES, 0, 3);
        statistics.draws++;
        statistics.filters++;
    }
    // getError() makes the browser wait until the GPU process has read the whole frame. Error flags are sticky,
    // so a timer finds the errors of several frames at once, also after the last frame of an idle page.
    // After an error, every drawn frame checks again for the period in which recovery.js counts errors.
    const errorDelay = 250, errorWindow = 10000;
    let errorTimer = 0, unchecked = false, checkFramesUntil = 0;
    function checkErrors() {
        if (!unchecked) return;
        unchecked = false;
        const error = gl.getError();
        // The canvas reports a lost context through its own event.
        if (error === gl.NO_ERROR || error === gl.CONTEXT_LOST_WEBGL) return;
        checkFramesUntil = performance.now() + errorWindow;
        // The failed call may have been an upload, for example without enough memory. Upload everything again
        // for the repaint, or a broken layer would fail in each later frame.
        retained.clear();
        fieldGeometry = groupWidth = groupHeight = 0;
        onError(new Error("WebGL error 0x" + error.toString(16)));
    }
    function scheduleErrorCheck() {
        unchecked = true;
        if (performance.now() < checkFramesUntil) checkErrors();
        else errorTimer ||= setTimeout(() => {
            errorTimer = 0;
            checkErrors();
        }, errorDelay);
    }
    const timer = gl.getExtension("EXT_disjoint_timer_query_webgl2");
    const pending = [], available = [];
    let measuring;
    function beginTiming(requested) {
        if (!timer) return -1;
        // A clock discontinuity invalidates every outstanding sample.
        if (!requested || (pending.length && gl.getParameter(timer.GPU_DISJOINT_EXT))) {
            while (pending.length) gl.deleteQuery(pending.pop());
            if (!requested) return 0;
        }
        let us = 0;
        while (pending.length && gl.getQueryParameter(pending[0], gl.QUERY_RESULT_AVAILABLE)) {
            const query = pending.shift();
            const value = Math.round(gl.getQueryParameter(query, gl.QUERY_RESULT) / 1000);
            if (value > 0 && value < 1000000) us = value;
            available.push(query);
        }
        if (pending.length < 4) {
            measuring = available.pop() || gl.createQuery();
            gl.beginQuery(timer.TIME_ELAPSED_EXT, measuring);
        }
        return us;
    }
    function begin(background, profile) {
        statistics.gpuMicroseconds = beginTiming(profile);
        clear = background;
        meshDraws = meshTriangles = 0;
        ++tick;
        statistics.filters = statistics.draws = statistics.triangles = statistics.meshes = statistics.uploaded = statistics.missing = 0;
        statistics.variants = {};
        statistics.modelHits = statistics.modelCreates = statistics.streamHits = 0;
        current = null;
        statistics.particles = statistics.shadowDraws = statistics.postPasses = statistics.meshColorPixels = 0;
    }
    function end() {
        if (measuring) {
            gl.endQuery(timer.TIME_ELAPSED_EXT);
            pending.push(measuring);
            measuring = null;
        }
        if (heldImage && heldTick!==tick) {
            gl.deleteTexture(heldImage.id);
            heldImage=heldKey=null;
        }
        gl.bindVertexArray(null);
        retained.endFrame(screenDrawn);
        screenDrawn = false;
        for (const [id, m] of models) {
            if (tick - m.last > 240 || (modelBytes > 96 * 1024 * 1024 && tick !== m.last)) releaseModel(id, m);
        }
        statistics.textures = textures.size;
        statistics.models = models.size;
        scheduleErrorCheck();
        return [statistics.uploaded, statistics.draws, statistics.variants[13] || 0, statistics.meshes, meshTriangles, meshDraws, statistics.shadowDraws, statistics.postPasses, statistics.modelHits + statistics.streamHits, statistics.modelCreates, statistics.meshColorPixels, statistics.gpuMicroseconds];
    }

    function releaseTexture(item) {
        gl.deleteTexture(item.id);
        if (item.network) gl.deleteBuffer(item.network);
        statistics.blockBytes -= item.blockBytes || 0;
    }
    function texture(id, kind, format, width, height, x, y, w, h, pointer, length, color, raw) {
        let item = textures.get(id);
        if (kind === 2) {
            if (item) releaseTexture(item);
            textures.delete(id);
            return;
        }
        if (width > limit || height > limit) throw new RangeError("Texture exceeds WebGL limit " + limit);
        const red = format === 2;
        const pixels = length > 0 ? data(pointer, length) : null;
        const block = blocks[format];
        if (kind === 0 && item && (item.blockBytes || block)) {
            releaseTexture(item);
            textures.delete(id);
            item = null;
        }
        if (block) {
            if (kind === 1) {
                if (item?.format !== format || item.width !== width || item.height !== height)
                    throw new Error("Compressed update requires a matching WebGL texture");
                gl.bindTexture(gl.TEXTURE_2D, item.id);
                gl.compressedTexSubImage2D(gl.TEXTURE_2D, 0, x, y, w || width, h || height, block, pixels);
            } else {
                item = {id:newTexture(), width, height, format, blockBytes:length, flags:16};
                textures.set(id, item);
                gl.compressedTexImage2D(gl.TEXTURE_2D, 0, block, width, height, 0, pixels);
                statistics.blockBytes += length;
            }
            statistics.uploaded += length;
            return;
        }
        const channels = red ? gl.RED : gl.RGBA;
        if (kind === 1 && item) {
            gl.bindTexture(gl.TEXTURE_2D, item.id);
            gl.texSubImage2D(gl.TEXTURE_2D, 0, x, y, w || width, h || height, channels, gl.UNSIGNED_BYTE, pixels);
        } else {
            if (!item) {
                item = { id: newTexture() };
                textures.set(id, item);
            } else gl.bindTexture(gl.TEXTURE_2D, item.id);
            item.flags = red ? 1 : (color || raw ? 0 : 2);
            const region = w > 0 && h > 0;
            gl.texImage2D(gl.TEXTURE_2D, 0, red ? gl.R8 : gl.RGBA8, width, height, 0, channels, gl.UNSIGNED_BYTE,
                region ? null : pixels);
            if (region && pixels)
                gl.texSubImage2D(gl.TEXTURE_2D, 0, x, y, w, h, channels, gl.UNSIGNED_BYTE, pixels);
        }
        statistics.uploaded += length;
    }

    const brushBuffer = gl.createFramebuffer(), brushPrograms = new Map();
    function brush(id, width, height, shader, w, h, fullWidth, fullHeight, x, y, inverse, params) {
        let p = brushPrograms.get(shader);
        if (!p) {
            p = program(fullscreen, `
                uniform vec4 first, second, third, inverseTransform, camera, offset;
                out vec4 pixel;
                vec4 shade(vec2 point, vec4 first, vec4 second, vec4 third) {
                    ${shader}
                }
                void main() {
                    vec2 pos = (gl_FragCoord.xy + offset.zw) * camera.xy / camera.zw;
                    pos = mat2(inverseTransform.xy, inverseTransform.zw) * pos + offset.xy;
                    pixel = clamp(shade(pos,first,second,third),0.0,1.0);
                }`);
            brushPrograms.set(shader,p);
        }
        texture(id,0,0,width,height,0,0,width,height,0,0,true,false);
        gl.bindFramebuffer(gl.FRAMEBUFFER,brushBuffer);
        gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,textures.get(id).id,0);
        gl.bindTexture(gl.TEXTURE_2D,null);
        gl.disable(gl.BLEND);
        gl.disable(gl.SCISSOR_TEST);
        gl.disable(gl.DEPTH_TEST);
        gl.viewport(0,0,width,height);
        gl.useProgram(p.id);
        gl.bindVertexArray(p.vao);
        gl.uniform4fv(p.first,floats(params,4));
        gl.uniform4fv(p.second,floats(params+16,4));
        gl.uniform4fv(p.third,floats(params+32,4));
        gl.uniform4fv(p.inverseTransform,floats(inverse,4));
        gl.uniform4f(p.camera,w,h,fullWidth || width,fullHeight || height);
        gl.uniform4f(p.offset,...floats(inverse+16,2),x,y);
        gl.drawArrays(gl.TRIANGLES,0,3);
        gl.enable(gl.BLEND);
        current = null;
    }

    function vector(id, width, height, sceneWidth, sceneHeight, viewWidth, viewHeight, x, y, stretch,
        background, pointer, length, commands) {
        const target = rasterizeScene(floats(pointer, length * 4), commands, width, height, sceneWidth, sceneHeight,
            viewWidth || width, viewHeight || height, x, y, stretch, background);
        const item = textures.get(id) || { id: newTexture(), flags: 0 };
        gl.bindTexture(gl.TEXTURE_2D, item.id);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, target);
        textures.set(id, item);
        statistics.uploaded += width * height * 4;
    }

    // The status query waits for the GPU process too. The formats never change, so only a larger size can fail.
    let groupWidth = 0, groupHeight = 0, screenDrawn = false;
    function checkGroup(width, height) {
        if (width > 0 && height > 0 && width <= groupWidth && height <= groupHeight) return;
        if (gl.checkFramebufferStatus(gl.FRAMEBUFFER) !== gl.FRAMEBUFFER_COMPLETE) throw new Error("Incomplete Duxel paint group.");
        groupWidth = Math.max(groupWidth, width);
        groupHeight = Math.max(groupHeight, height);
    }
    function target(id, x, y, w, h, width, height, areas = 0, count = 0) {
        if (!id) {
            width = gl.drawingBufferWidth;
            height = gl.drawingBufferHeight;
            gl.bindFramebuffer(gl.FRAMEBUFFER, null);
            screenDrawn = true;
        } else {
            texture(id, 0, 0, width, height, 0, 0, width, height, 0, 0, true, false);
            const item = textures.get(id);
            item.flags = 4;
            gl.bindTexture(gl.TEXTURE_2D, null);
            gl.bindFramebuffer(gl.FRAMEBUFFER, buffer);
            gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, item.id, 0);
            gl.bindRenderbuffer(gl.RENDERBUFFER, depth);
            gl.renderbufferStorage(gl.RENDERBUFFER, gl.DEPTH_COMPONENT24, width, height);
            gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, depth);
            checkGroup(width, height);
        }
        targetBuffer = id ? buffer : null;
        // Preserve the colour buffer between presentations. The Wasm caller
        // lends its memory only during this call.
        const repairs = count ? floats(areas, count * 4).slice() : null;
        surface = { x, y, width, height, sx: width / w, sy: height / h, repairs };
        depthScope = null;
        gl.disable(gl.SCISSOR_TEST);
        if (id) gl.clearColor(0, 0, 0, 0);
        else gl.clearColor((clear & 255) / 255, ((clear >>> 8) & 255) / 255, ((clear >>> 16) & 255) / 255, 1);
        if (!repairs) gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
        gl.enable(gl.SCISSOR_TEST);
        if (repairs) {
            for (let i = 0; i < repairs.length; i += 4) {
                gl.scissor(repairs[i], height - repairs[i+1] - repairs[i+3], repairs[i+2], repairs[i+3]);
                gl.clear(gl.COLOR_BUFFER_BIT);
            }
        }
    }

    function layer(ptr, x, y, w, h, writesDepth, scope) {
        matrix.set(floats(ptr, 16));
        view.set([x, y, w, h]);
        current = null;
        const s = surface;
        activeViewport.set([Math.round((x - s.x) * s.sx), s.height - Math.round((y + h - s.y) * s.sy),
            Math.round(w * s.sx), Math.round(h * s.sy)]);
        gl.viewport(...activeViewport);
        // gl.viewport rounds to whole pixels. Restore the fractional offset and scale in clip space.
        const width = Math.max(1,activeViewport[2]), height = Math.max(1,activeViewport[3]);
        meshMapping[0] = w*s.sx/width; meshMapping[1] = h*s.sy/height;
        meshMapping[2] = (((x-s.x)*2+w)*s.sx-2*activeViewport[0])/width-1;
        meshMapping[3] = (2*(s.height-activeViewport[1])-((y-s.y)*2+h)*s.sy)/height-1;
        layerDepth = writesDepth;
        if (writesDepth) {
            gl.enable(gl.DEPTH_TEST);
            if (scope !== depthScope) {
                gl.disable(gl.SCISSOR_TEST);
                gl.clear(gl.DEPTH_BUFFER_BIT);
                gl.enable(gl.SCISSOR_TEST);
                depthScope = scope;
            }
        } else gl.disable(gl.DEPTH_TEST);
    }

    function fill(buffer, bytes, target, usage) {
        const type = target === 1 ? gl.ELEMENT_ARRAY_BUFFER : gl.ARRAY_BUFFER;
        if (target === 1) {
            // The index binding belongs to the vertex array. use() binds the one it draws with.
            gl.bindVertexArray(triangles.vao);
            triangles.indices = buffer;
            current = null;
        }
        gl.bindBuffer(type, buffer);
        gl.bufferData(type, bytes, usage);
    }
    function upload(target, pointer, length, geometry = 0, low = 0, high = 0) {
        if (target === 4) {
            // The texture still holds the records of the last list that needed them.
            if (geometry !== 0 && geometry === fieldGeometry && low === fieldLow && high === fieldHigh
                && fieldCount === length / 32) return;
            fieldGeometry = geometry;
            fieldLow = low;
            fieldHigh = high;
            // Variable-length brush records use a texel buffer only when this list references them.
            const rows = Math.ceil(length / 4096);
            if (rows > limit) throw new RangeError("Too many records in one gradient stream.");
            const packed = new Uint32Array(1024 * rows);
            fieldInts = new Int32Array(packed.buffer);
            fieldFloats = new Float32Array(packed.buffer);
            fieldCount = length / 32;
            packed.set(runtime.localHeapViewU32().subarray(pointer >>> 2, (pointer >>> 2) + length / 4));
            gl.activeTexture(gl.TEXTURE1);
            gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA32UI, 256, rows, 0, gl.RGBA_INTEGER, gl.UNSIGNED_INT, packed);
            gl.activeTexture(gl.TEXTURE0);
            statistics.uploaded += packed.byteLength;
            return;
        }
        const bytes = data(pointer, length);
        const own = geometry !== 0 ? retained.stream(bytes, target, geometry, low, high) : null;
        if (own?.hit) {
            streams[target] = own.gpu;
            statistics.streamHits++;
            return;
        }
        if (own) streams[target] = own.gpu;
        else fill(streams[target] = buffers[target], bytes, target, gl.STREAM_DRAW);
        statistics.uploaded += length;
    }

    function state(x, y, w, h, tx, ty, alpha, textureId, secondary, tint, clip, backdrop, repair = 0) {
        const s = surface;
        let l = Math.max(0, Math.floor((x - s.x) * s.sx));
        let t = Math.max(0, Math.floor((y - s.y) * s.sy));
        let r = Math.min(s.width, Math.ceil((x + w - s.x) * s.sx));
        let b = Math.min(s.height, Math.ceil((y + h - s.y) * s.sy));
        if (repair) {
            const p = s.repairs, i = (repair - 1) * 4;
            l = Math.max(l, p[i]); t = Math.max(t, p[i+1]);
            r = Math.min(r, p[i]+p[i+2]); b = Math.min(b, p[i+1]+p[i+3]);
        }
        visible = l < r && t < b;
        if (!visible) return;
        screenClip.set([l, s.height-b, r-l, b-t]);
        // Composite with the screen clip. Filters need the neighboring texels outside it.
        if (!offscreen) gl.scissor(...screenClip);
        dx = tx; dy = ty; opacity = alpha;
        source = textures.get(textureId);
        if (!source && textureId > 2) statistics.missing++;
        source ??= white;
        // WebGL draws paint groups onto transparent RGBA with scalar coverage.
        // Only explicit black/white image pairs need the two-matte LCD decoder.
        const paired = backdrop && !(source.flags & 4);
        if (secondary && (!backdrop || paired)) {
            gl.activeTexture(gl.TEXTURE7);
            const other = textures.get(secondary);
            if (!other && secondary > 2) statistics.missing++;
            gl.bindTexture(gl.TEXTURE_2D, other?.id || white.id);
            gl.activeTexture(gl.TEXTURE0);
        }
        clipIndex = clip;
        flags = source.flags | (tint ? 2 : 0) | (paired ? 8 : 0);
        gl.bindTexture(gl.TEXTURE_2D, source.id);
    }

    function use(p, isMesh = false) {
        if (current !== p) {
            gl.useProgram(p.id);
            gl.bindVertexArray(p.vao);
            if (!isMesh) {
                gl.uniform4fv(p.viewport, view);
                gl.uniformMatrix4fv(p.transform, false, matrix);
            }
            current = p;
        }
        if (!isMesh) {
            gl.uniform2f(p.move, dx, dy);
            gl.uniform1i(p.flags, flags);
            if (p.clipInfo) setClip(p.clipInfo);
        }
        gl.uniform1f(p.opacity, opacity);
        statistics.draws++;
    }

    function draw(kind, variant, offset, count, n) {
        if (!visible || !count) return;
        if (kind === 0) {
            const p = clipIndex ? (clippedTriangles ??= createClippedTriangles()) : triangles;
            use(p);
            if (p.indices !== streams[1]) gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, p.indices = streams[1]);
            const start = variant * 20;
            gl.bindBuffer(gl.ARRAY_BUFFER, streams[0]);
            attrib(0, 2, gl.FLOAT, 20, start);
            attrib(1, 2, gl.FLOAT, 20, start + 8);
            attrib(2, 4, gl.UNSIGNED_BYTE, 20, start + 16);
            gl.drawElements(gl.TRIANGLES, count, gl.UNSIGNED_INT, offset * 4);
            statistics.triangles += count / 3;
            return;
        }
        const p = clipIndex ? (clippedQuads ??= createQuads("#define DUXEL_CLIP\n" + shapeFragment)) : quads;
        use(p);
        const circle = kind === 2;
        const mode = circle ? 14 : variant;
        const stride = circle ? 20 : 32 * (count / n);
        const start = offset * (circle ? 20 : 32);
        const variable = mode === 6 || mode === 7 || mode === 11 || mode === 12;
        gl.uniform1i(p.mode, mode);
        if (variable) {
            gl.uniform1i(p.first, offset * 2);
        }
        gl.bindBuffer(gl.ARRAY_BUFFER, circle ? streams[3] : streams[2]);
        const used = circle ? 1 : Math.min(4, stride / 16);
        for (let i=0; i<4; ++i) {
            if (i < used) attrib(1+i, 4, gl.UNSIGNED_INT, variable ? 64 : stride, start + 16 * i, 1, true);
            else {
                gl.disableVertexAttribArray(1+i);
                gl.vertexAttribI4ui(1+i, 0, 0, 0, 0);
            }
        }
        gl.drawArraysInstanced(gl.TRIANGLES, 0, 6, n);
        statistics.triangles += 2 * n;
        statistics.variants[mode] = (statistics.variants[mode] || 0) + n;
    }

    function model(id, vertexPtr, size, indexPtr, count) {
        gl.bindVertexArray(basicMesh.vao);
        current = null;
        const model = { vertices: gl.createBuffer(), indices: gl.createBuffer(), count, bytes: size + count * 4, last: tick };
        gl.bindBuffer(gl.ARRAY_BUFFER, model.vertices);
        gl.bufferData(gl.ARRAY_BUFFER, data(vertexPtr, size), gl.STATIC_DRAW);
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, model.indices);
        gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, data(indexPtr, count * 4), gl.STATIC_DRAW);
        models.set(id, model);
        statistics.modelCreates++;
        statistics.uploaded += model.bytes;
        modelBytes += model.bytes;
    }

    function scene(phase, resolution, post, scale) {
        current = null;
        casting = phase === 0;
        offscreen = phase === 1 && post;
        gl.activeTexture(gl.TEXTURE6);
        gl.bindTexture(gl.TEXTURE_2D, phase === 1 && resolution ? effects.map : white.id);
        gl.activeTexture(gl.TEXTURE0);
        if (casting) {
            effects.shadows(resolution);
            gl.disable(gl.BLEND);
            return;
        }
        gl.enable(gl.BLEND);
        gl.enable(gl.SCISSOR_TEST);
        if (offscreen) {
            const w = Math.max(1, Math.round(activeViewport[2]*scale));
            const h = Math.max(1, Math.round(activeViewport[3]*scale));
            effects.start(w, h);
            statistics.meshColorPixels += w*h;
            return;
        }
        gl.bindFramebuffer(gl.FRAMEBUFFER, targetBuffer);
        gl.viewport(...activeViewport);
        if (phase === 2 && post) {
            gl.scissor(...screenClip);
            effects.finish(scale);
            statistics.postPasses++;
            if (layerDepth) gl.enable(gl.DEPTH_TEST);
        }
    }

    let boundNormal, boundArm, boundFourth;
    function mesh(id, viewPtr, instancePtr, count, joints, paletteSize, normal, arm, fourth, weights, size, width, activation) {
        if (!visible || !count) return;
        const inline = fourth && width && !casting;
        const meshes = inline ? neuralMesh(width) : basicMesh;
        use(meshes, true);
        if (inline) {
            if (!source.network) {
                source.network = gl.createBuffer();
                gl.bindBuffer(gl.UNIFORM_BUFFER, source.network);
                gl.bufferData(gl.UNIFORM_BUFFER, data(weights, size), gl.STATIC_DRAW);
                statistics.uploaded += size;
            }
            gl.bindBufferBase(gl.UNIFORM_BUFFER, 0, source.network);
            gl.uniform1i(meshes.activationType, activation);
        }
        const m = models.get(id);
        m.last = tick;
        gl.bindBuffer(gl.ARRAY_BUFFER, m.vertices);
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, m.indices);
        attrib(0, 3, gl.FLOAT, 56, 0);
        attrib(1, 3, gl.FLOAT, 56, 12);
        attrib(2, 2, gl.FLOAT, 56, 24);
        attrib(3, 4, gl.UNSIGNED_BYTE, 56, 32);
        attrib(4, 4, gl.UNSIGNED_BYTE, 56, 36, 0, true);
        attrib(5, 4, gl.FLOAT, 56, 40);
        gl.bindBuffer(gl.ARRAY_BUFFER, instances);
        gl.bufferData(gl.ARRAY_BUFFER, data(instancePtr, count * 96), gl.STREAM_DRAW);
        for (let i = 0; i < 5; ++i) attrib(6 + i, 4, gl.FLOAT, 96, 16 * i, 1);
        attrib(11, 3, gl.FLOAT, 96, 80, 1);
        attrib(12, 1, gl.UNSIGNED_INT, 96, 92, 1, true);
        gl.uniform1i(meshes.casting, Number(casting));
        const hasMaps = normal && !casting;
        if (!inline) gl.uniform1i(meshes.mapped, hasMaps ? (fourth ? 2 : 1) : 0);
        const n = hasMaps ? textures.get(normal).id : white.id;
        const a = hasMaps ? textures.get(arm).id : white.id;
        const d = hasMaps && fourth ? textures.get(fourth).id : white.id;
        if (boundNormal !== n || boundArm !== a || boundFourth !== d) {
            gl.activeTexture(gl.TEXTURE8);
            gl.bindTexture(gl.TEXTURE_2D, boundNormal = n);
            gl.activeTexture(gl.TEXTURE9);
            gl.bindTexture(gl.TEXTURE_2D, boundArm = a);
            gl.activeTexture(gl.TEXTURE10);
            gl.bindTexture(gl.TEXTURE_2D, boundFourth = d);
            gl.activeTexture(gl.TEXTURE0);
        }
        if (casting || offscreen) gl.uniform4f(meshes.projectionMap,1,1,0,0);
        else gl.uniform4fv(meshes.projectionMap,meshMapping);
        gl.uniformMatrix4fv(meshes.camera, false, floats(viewPtr + (casting ? 160 : 0),16));
        gl.uniformMatrix4fv(meshes.lightCamera, false, floats(viewPtr + 160,16));
        gl.uniform3fv(meshes.shadow, floats(viewPtr + 224,3));
        if (offscreen) effects.effects.set(floats(viewPtr + 240,4));
        const names = ["eyeAmbient", "sunlight", "lightFog", "haze", "pointRange", "pointColor"];
        for (let i = 0; i < names.length; ++i) gl.uniform4fv(meshes[names[i]], floats(viewPtr + 64 + i * 16, 4));
        if (paletteSize) {
            gl.activeTexture(gl.TEXTURE2);
            gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA32F, 4, paletteSize, 0, gl.RGBA, gl.FLOAT, floats(joints, paletteSize * 16));
            gl.activeTexture(gl.TEXTURE0);
        }
        gl.drawElementsInstanced(gl.TRIANGLES, m.count, gl.UNSIGNED_INT, 0, count);
        statistics.uploaded += 96 * count + paletteSize * 64;
        if (casting) {
            statistics.shadowDraws++;
            return;
        }
        statistics.triangles += (m.count / 3) * count;
        statistics.meshes += count;
        meshTriangles += (m.count / 3) * count;
        meshDraws++;
    }

    function particleFrame(...args) {
        particles.render(...args, p => {
            gl.bindFramebuffer(gl.FRAMEBUFFER, targetBuffer);
            gl.viewport(...activeViewport);
            if (layerDepth) gl.enable(gl.DEPTH_TEST);
            current = null;
            use(p);
        });
        statistics.particles += args[3];
        statistics.uploaded += args[1] ? args[3] * 48 : 0;
    }

    function dispose() {
        clearTimeout(errorTimer);
        for (const query of [...pending, ...available]) gl.deleteQuery(query);
        effects.dispose();
        particles.dispose();
        for (const item of textures.values()) releaseTexture(item);
        if (heldImage) gl.deleteTexture(heldImage.id);
        if (scratchImage) gl.deleteTexture(scratchImage.id);
        for (const p of filters.values()) if (p.vao) gl.deleteVertexArray(p.vao);
        for (const [id, m] of models) releaseModel(id, m);
        retained.clear();
        for (const item of [bones, fields, white.id]) gl.deleteTexture(item);
        for (const b of buffers) gl.deleteBuffer(b);
        for (const p of [triangles, quads, clippedTriangles, clippedQuads, basicMesh, ...decoders.values()]) if (p) gl.deleteVertexArray(p.vao);
        for (const p of programs) gl.deleteProgram(p);
        gl.deleteFramebuffer(buffer);
        gl.deleteFramebuffer(brushBuffer);
        for (const p of brushPrograms.values()) gl.deleteVertexArray(p.vao);
        gl.deleteRenderbuffer(depth);
    }
    return { isWebGpu: () => false, textureFeatures, configure, begin, end, checkErrors, brush, defineFilter, filter, vector, target, layer, upload, state, texture, draw, model, hasModel(id) {
            if (!models.has(id)) return false;
            statistics.modelHits++;
            return true;
        },
        mesh, scene, particleFrame, dropParticles: particles.drop, dispose, statistics };
}
