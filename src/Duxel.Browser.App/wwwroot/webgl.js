import { backdropFields, backdropRegion, filterBytes, filterLevels } from "./backdrop.js";
import { fullscreen, sceneEffects } from "./effects.js";
import { particleRenderer } from "./particles.js";
import { rasterizeScene } from "./vector.js";
import { retainedStreams } from "./retained-streams.js";
import { vertex, fragment, shapes, shapePaint } from "./ui-shaders.js";
import { meshScenes } from "./scenes.js";
import { resourceUsage } from "./resource-usage.js";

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
    const opaqueBlocks = new Set([3,4,6,13,14,15]);
    // Chrome and Safari tell the name of the GPU in an extension only. Firefox warns about that extension.
    const names = gl.getParameter(gl.RENDERER) === "WebKit WebGL" ? gl.getExtension("WEBGL_debug_renderer_info") : null;
    const nvidia = /nvidia/i.test(gl.getParameter(names ? names.UNMASKED_RENDERER_WEBGL : gl.RENDERER));
    // The browser compiles and links in the background. Status and uniform queries wait for it, so they
    // belong to ready(), which the first use of a program calls.
    const parallel = gl.getExtension("KHR_parallel_shader_compile");
    const programs = [];
    function link(vs, fs, setup) {
        const id = gl.createProgram();
        for (const [kind, code] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) {
            const shader = gl.createShader(kind);
            gl.shaderSource(shader, "#version 300 es\nprecision highp float;\nprecision highp int;\n" + code);
            gl.compileShader(shader);
            gl.attachShader(id, shader);
            gl.deleteShader(shader);
        }
        gl.linkProgram(id);
        const p = { id, vao: gl.createVertexArray(), linked: false, setup };
        programs.push(p);
        return p;
    }
    const finished = p => p.linked || !parallel || gl.getProgramParameter(p.id, parallel.COMPLETION_STATUS_KHR);
    function ready(p) {
        if (p.linked) return p;
        const { id } = p;
        if (!gl.getProgramParameter(id, gl.LINK_STATUS)) {
            const logs = (gl.getAttachedShaders(id) || []).map(shader => gl.getShaderInfoLog(shader));
            throw new Error([gl.getProgramInfoLog(id), ...logs].filter(Boolean).join("\n") || "WebGL program failed to link");
        }
        gl.useProgram(id);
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
        if (p.instances) gl.uniform1i(p.instances, 11);
        p.linked = true;
        p.setup?.(p);
        return p;
    }
    const triangles = link(vertex, fragment);
    let quads, shapeFragment, clippedQuads, clippedTriangles;
    function createQuads(src) {
        return link(shapes, src, ({ vao }) => {
            gl.bindVertexArray(vao);
            gl.bindBuffer(gl.ARRAY_BUFFER, corners);
            attrib(0, 2, gl.FLOAT, 8, 0);
        });
    }
    function configure(compositing, ripple) {
        shapeFragment = "#define DUXEL_WEBGL\n" + compositing + "\n" + ripple + "\n" + shapePaint;
        quads = createQuads(shapeFragment);
    }
    function createClippedTriangles() {
        return link(vertex, "#define DUXEL_CLIP\n" + fragment);
    }
    const textures = new Map();
    const buffers = Array.from({ length: 5 }, () => gl.createBuffer());
    const corners = buffers[4];
    // The vertices, indices, rectangles and circles of the current list. A dynamic list uses the shared buffer
    // of each stream, and a retained layer uses its own. Index buffers cannot serve another target in WebGL.
    const streams = buffers.slice(0, 4);
    const retained = retainedStreams({
        create() {
            allocates();
            return gl.createBuffer();
        },
        capacity: length => length,
        write: (buffer, bytes, target) => fill(buffer, bytes, target, gl.STATIC_DRAW),
        destroy: buffer => gl.deleteBuffer(buffer),
        // bufferData() allocates again for each write, and WebGL keeps index buffers apart from other buffers.
        // Spares would save nothing here.
        spareLimit: 0,
        byteLimit: 64 * 1024 * 1024
    });
    const statistics = { backend: "webgl2", textureFeatures: textureFeatures(), blockBytes: 0, draws: 0, triangles: 0, meshes: 0, meshDraws: 0, meshTriangles: 0, uploaded: 0, streamHits: 0, textures: 0, models: 0, missing: 0, variants: {} };
    const images = resourceUsage(statistics,"textureUsage",textures);
    const data = (p, length) => runtime.localHeapViewU8().subarray(p >>> 0, (p >>> 0) + length);
    const floats = (p, count) => runtime.localHeapViewF32().subarray(p >>> 2, (p >>> 2) + count);
    const matrix = new Float32Array(16);
    const view = new Float32Array(4);
    let current, surface, depthScope, tick = 0;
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

    // Without a call that needs more memory, no error can depend on the device. See pollErrors.
    let allocated = true;
    const allocates = () => { allocated = true; };
    function newTexture(filter = gl.LINEAR) {
        allocates();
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
    gl.activeTexture(gl.TEXTURE0);
    const white = { id: newTexture(), flags: 0, opaque: true };
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([255,255,255,255]));
    gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthFunc(gl.LEQUAL);
    gl.bindBuffer(gl.ARRAY_BUFFER, corners);
    // The second six vertices draw the same two triangles in the other order. See draw().
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0,0, 1,0, 1,1, 0,0, 1,1, 0,1,
        1,1, 0,1, 0,0, 1,1, 0,0, 1,0]), gl.STATIC_DRAW);

    function attrib(i, count, type, stride, offset, divisor = 0, integer = false) {
        gl.enableVertexAttribArray(i);
        if (integer) gl.vertexAttribIPointer(i, count, type, stride, offset);
        else gl.vertexAttribPointer(i, count, type, type === gl.UNSIGNED_BYTE, stride, offset);
        gl.vertexAttribDivisor(i, divisor);
    }

    const scenes = meshScenes(gl, { link, ready, finished, attrib, newTexture, limit, runtime, textures, white, statistics, allocates, nvidia });
    const effects = sceneEffects(gl, link, ready, newTexture, allocates);
    const particles = particleRenderer(gl, link, ready, newTexture, runtime);
    let clear, targetBuffer, layerDepth, turn = 0, area = 0, lastArea = 0, lastCount = 0;
    const meshMapping = new Float32Array(4), identity = new Float32Array([1,1,0,0]);
    const activeViewport = new Int32Array(4), screenClip = new Int32Array(4);
    const filters = new Map();
    let scratchImage, heldImage, heldKey, heldTick, heldWidth, heldHeight;
    const filterParams = new Float32Array(filterBytes / 4);
    function defineFilter(id, code) {
        filters.set(id, link(fullscreen, code, p => gl.uniform1i(p.backdrop, 0)));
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
            allocates();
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
        const p = ready(filters.get(id));
        gl.useProgram(p.id);
        gl.bindVertexArray(p.vao);
        current = null;
        backdropFields(filterParams, surface, r, opacity, filterImage, floats(ptr, length));
        gl.uniform4fv(p["params[0]"], filterParams);
        gl.drawArrays(gl.TRIANGLES, 0, 3);
        statistics.draws++;
        statistics.filters++;
    }
    // getError() makes the browser wait until the GPU process has read every call. Error flags are sticky, so one
    // check covers several frames. While frames follow each other, it runs at the start of a frame once a fence
    // shows that the GPU has finished the frame before. A timer checks the last frame of an idle page.
    // After an error, every drawn frame checks again for the period in which recovery.js counts errors.
    const errorDelay = 250, longestDelay = 2000, errorWindow = 10000;
    let errorTimer = 0, unchecked = false, uncheckedSince = 0, checkFramesUntil = 0, fence = null;
    function checkErrors() {
        if (!unchecked) return;
        unchecked = false;
        dropFence();
        const error = gl.getError();
        // The canvas reports a lost context through its own event.
        if (error === gl.NO_ERROR || error === gl.CONTEXT_LOST_WEBGL) {
            allocated = false;
            return;
        }
        checkFramesUntil = performance.now() + errorWindow;
        // The failed call may have been an upload, for example without enough memory. Upload everything again
        // for the repaint, or a broken layer would fail in each later frame.
        retained.clear();
        scenes.forget();
        fieldGeometry = groupWidth = groupHeight = 0;
        onError(new Error("WebGL error 0x" + error.toString(16)));
    }
    function dropFence() {
        if (fence) gl.deleteSync(fence);
        fence = null;
    }
    // Call this before the first command of a frame.
    function pollErrors() {
        if (!fence) return;
        const idle = gl.getSyncParameter(fence, gl.SYNC_STATUS) === gl.SIGNALED;
        dropFence();
        // A GPU that is always behind never signals in time. Wait for it when memory may have run out.
        if (idle || allocated && performance.now() - uncheckedSince > longestDelay) checkErrors();
    }
    function scheduleErrorCheck() {
        const now = performance.now();
        if (!unchecked) uncheckedSince = now;
        unchecked = true;
        if (now < checkFramesUntil) {
            checkErrors();
            return;
        }
        if (now - uncheckedSince >= errorDelay) {
            dropFence();
            fence = gl.fenceSync(gl.SYNC_GPU_COMMANDS_COMPLETE, 0);
        }
        errorTimer ||= setTimeout(checkIdlePage, errorDelay, tick);
    }
    function checkIdlePage(seen) {
        errorTimer = 0;
        if (tick === seen) checkErrors();
        else errorTimer = setTimeout(checkIdlePage, errorDelay, tick);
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
        ++tick;
        statistics.filters = statistics.draws = statistics.triangles = statistics.meshes = statistics.uploaded = statistics.missing = 0;
        statistics.meshDraws = statistics.meshTriangles = 0;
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
        if (screenDrawn) {
            // Every depth scope starts with a clear, so the next frame needs the colors only.
            gl.bindFramebuffer(gl.FRAMEBUFFER, null);
            gl.invalidateFramebuffer(gl.FRAMEBUFFER, [gl.DEPTH]);
        }
        retained.endFrame(screenDrawn);
        screenDrawn = false;
        scenes.endFrame();
        statistics.textures = textures.size;
        scheduleErrorCheck();
        return [statistics.uploaded, statistics.draws, statistics.variants[13] || 0, statistics.meshes, statistics.meshTriangles, statistics.meshDraws, statistics.shadowDraws, statistics.postPasses, statistics.modelHits + statistics.streamHits, statistics.modelCreates, statistics.meshColorPixels, statistics.gpuMicroseconds];
    }

    function releaseTexture(item) {
        gl.deleteTexture(item.id);
        if (item.network) gl.deleteBuffer(item.network);
        statistics.blockBytes -= item.blockBytes || 0;
    }
    function texture(id, kind, format, width, height, x, y, w, h, pointer, length, color, raw, opaque) {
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
                item = {id:newTexture(), width, height, format, blockBytes:length, flags:16, opaque:opaqueBlocks.has(format)};
                textures.set(id, item);
                gl.compressedTexImage2D(gl.TEXTURE_2D, 0, block, width, height, 0, pixels);
                statistics.blockBytes += length;
            }
            images.texture(item,red,length);
            statistics.uploaded += length;
            return;
        }
        const channels = red ? gl.RED : gl.RGBA;
        const whole = (w || width) === width && (h || height) === height;
        if (kind === 1 && item) {
            item.opaque = opaque && (whole || item.opaque);
            gl.bindTexture(gl.TEXTURE_2D, item.id);
            gl.texSubImage2D(gl.TEXTURE_2D, 0, x, y, w || width, h || height, channels, gl.UNSIGNED_BYTE, pixels);
        } else {
            if (!item) {
                item = { id: newTexture() };
                textures.set(id, item);
            } else gl.bindTexture(gl.TEXTURE_2D, item.id);
            if (item.width !== width || item.height !== height) allocates();
            item.width = width;
            item.height = height;
            item.flags = red ? 1 : (color || raw ? 0 : 2);
            item.opaque = opaque && whole;
            const region = w > 0 && h > 0;
            gl.texImage2D(gl.TEXTURE_2D, 0, red ? gl.R8 : gl.RGBA8, width, height, 0, channels, gl.UNSIGNED_BYTE,
                region ? null : pixels);
            if (region && pixels)
                gl.texSubImage2D(gl.TEXTURE_2D, 0, x, y, w, h, channels, gl.UNSIGNED_BYTE, pixels);
        }
        if (length) images.texture(item,red,length);
        else if (kind === 0) item.payloadBytes = 0;
        statistics.uploaded += length;
    }

    const brushBuffer = gl.createFramebuffer(), brushPrograms = new Map();
    function brush(id, width, height, shader, w, h, fullWidth, fullHeight, x, y, inverse, params) {
        let p = brushPrograms.get(shader);
        if (!p) {
            p = link(fullscreen, `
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
        gl.useProgram(ready(p).id);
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
        item.opaque = false;
        item.width = width;
        item.height = height;
        allocates();
        gl.bindTexture(gl.TEXTURE_2D, item.id);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, target);
        textures.set(id, item);
        statistics.uploaded += width * height * 4;
    }

    // The status query waits for the GPU process too. The formats never change, so only a larger size can fail.
    let groupWidth = 0, groupHeight = 0, screenDrawn = false;
    function checkGroup(width, height) {
        if (width > 0 && height > 0 && width <= groupWidth && height <= groupHeight) return;
        allocates();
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
            // WebGL rejects a draw whose program could sample its own target. The last frame may have left the group
            // in the unit of the second image. Scenes reset the units of their maps.
            gl.activeTexture(gl.TEXTURE7);
            gl.bindTexture(gl.TEXTURE_2D, null);
            gl.activeTexture(gl.TEXTURE0);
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
    // The longest dynamic stream of each target and the most rows of clip records so far.
    const largest = [0,0,0,0,0];
    function grows(target, size) {
        if (size <= largest[target]) return;
        largest[target] = size;
        allocates();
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
            grows(target, rows);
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
        else {
            grows(target, length);
            fill(streams[target] = buffers[target], bytes, target, gl.STREAM_DRAW);
        }
        statistics.uploaded += length;
    }

    function clipState(x, y, w, h, repair) {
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
        if (visible) screenClip.set([l, s.height-b, r-l, b-t]);
    }
    function state(x, y, w, h, tx, ty, alpha, textureId, secondary, tint, clip, backdrop, repair = 0) {
        area = repair;
        clipState(x, y, w, h, repair);
        if (!visible) return;
        gl.scissor(...screenClip);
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

    function use(p) {
        if (current !== p) {
            gl.useProgram(ready(p).id);
            gl.bindVertexArray(p.vao);
            gl.uniform4fv(p.viewport, view);
            gl.uniformMatrix4fv(p.transform, false, matrix);
            current = p;
        }
        gl.uniform2f(p.move, dx, dy);
        gl.uniform1i(p.flags, flags);
        if (p.clipInfo) setClip(p.clipInfo);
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
        // Some GPUs leave a faint line on the diagonal when multisampling covers a rectangle with an equal one
        // whose triangles come in the same order. Neighbours therefore take turns, here and in the shader.
        // A partial repaint draws a command once for each area, in ascending order. All of these are one turn.
        if (area <= lastArea) turn = (turn + lastCount) & 1;
        lastArea = area || Infinity; lastCount = n;
        gl.drawArraysInstanced(gl.TRIANGLES, turn * 6, 6, n);
        statistics.triangles += 2 * n;
        statistics.variants[mode] = (statistics.variants[mode] || 0) + n;
    }

    function model(...geometry) {
        current = null;
        return scenes.model(...geometry);
    }

    function bindShadowMap(id) {
        gl.activeTexture(gl.TEXTURE6);
        gl.bindTexture(gl.TEXTURE_2D, id);
        gl.activeTexture(gl.TEXTURE0);
    }
    // Draws the batches of one scene. See DrawScene in BrowserRenderer.Meshes.cs.
    function meshes(x, y, w, h, viewPtr, resolution, isolated, scale, ...batches) {
        clipState(x, y, w, h, 0);
        if (!visible) return;
        current = null;
        scenes.load(viewPtr, ...batches);
        const shadowed = resolution > 0;
        if (shadowed) {
            bindShadowMap(white.id);
            effects.shadows(resolution);
            scenes.draw(true, false, identity);
        }
        bindShadowMap(shadowed ? effects.map : white.id);
        if (isolated) {
            const width = Math.max(1, Math.round(activeViewport[2] * scale));
            const height = Math.max(1, Math.round(activeViewport[3] * scale));
            effects.start(width, height);
            statistics.meshColorPixels += width * height;
            scenes.draw(false, shadowed, identity);
        }
        if (shadowed || isolated) {
            gl.bindFramebuffer(gl.FRAMEBUFFER, targetBuffer);
            gl.viewport(...activeViewport);
            gl.enable(gl.SCISSOR_TEST);
        }
        gl.scissor(...screenClip);
        if (isolated) {
            gl.enable(gl.BLEND);
            effects.effects.set(floats(viewPtr + 240, 4));
            effects.finish(scale);
            statistics.postPasses++;
            if (layerDepth) gl.enable(gl.DEPTH_TEST);
        } else {
            scenes.draw(false, shadowed, meshMapping);
            gl.enable(gl.BLEND);
        }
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
        scenes.dispose();
        effects.dispose();
        particles.dispose();
        for (const item of textures.values()) releaseTexture(item);
        textures.clear();
        if (heldImage) gl.deleteTexture(heldImage.id);
        if (scratchImage) gl.deleteTexture(scratchImage.id);
        retained.clear();
        for (const item of [fields, white.id]) gl.deleteTexture(item);
        for (const b of buffers) gl.deleteBuffer(b);
        for (const p of programs) {
            gl.deleteVertexArray(p.vao);
            gl.deleteProgram(p.id);
        }
        gl.deleteFramebuffer(buffer);
        gl.deleteFramebuffer(brushBuffer);
        gl.deleteRenderbuffer(depth);
    }
    return { isWebGpu: () => false, textureFeatures, configure, begin, end, checkErrors, pollErrors, brush, defineFilter, filter, vector, target, layer, upload, state, texture, draw,
        model, dropModel: scenes.dropModel, prepareLightGrids: scenes.prepareLightGrids, createLightGrid: scenes.createLightGrid,
        writeLightGrid: scenes.writeLightGrid, dropLightGrid: scenes.dropLightGrid, meshes, particleFrame, dropParticles: particles.drop, dispose, statistics };
}
