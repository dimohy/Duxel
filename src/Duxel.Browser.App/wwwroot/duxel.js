import { dotnet, duxelExports } from "../_framework/dotnet.js";
import { fetchAssets, mountAssets, resourceDownloads, shapeShaders, useRequestedFiles } from "./assets.js";
import { createRenderer as createWebGl } from "./webgl.js";
import { createWebGpu } from "./webgpu.js";
import { createTextServices } from "./text.js";
import { unicode } from "./unicode.js";
import { connectInput } from "./input.js";
import { createRecovery } from "./recovery.js";
import { createFrameRate } from "./frame-rate.js";

/** Start an actual .NET entry point. Assets are relative to this module, including in a subdirectory. */
export async function start(canvas, status, contacts = null) {
    const text = createTextServices(canvas.style.fontFamily);
    const query = new URLSearchParams(location.search);
    const events = new AbortController();
    const { signal } = events;
    // Compile the shaders while the browser fetches, compiles and mounts the app.
    const packed = fetchAssets();
    useRequestedFiles(dotnet);
    const loading = Promise.all([dotnet.create(), packed]).then(async ([runtime, assets]) => {
        await mountAssets(runtime.Module.FS, assets, text.loadAsset);
        return runtime;
    });
    let stopped = false, repaint = false, drawing = false;
    let host, input, request = null, timer = 0, frames = 0;
    let fallbackReason;
    const { tolerate, recover } = createRecovery(status, () => { stopped = true; }, () => {
        repaint = true;
        requestFrame();
    });
    let runtime;
    const [, renderer] = await Promise.all([loading.then(value => runtime = value), createRenderer(packed)]);
    const gpu = renderer.isWebGpu();
    async function createRenderer(packed) {
        if (query.get("renderer") === "webgl2" || !navigator.gpu) return createGl(packed);
        try {
            return await createWebGpu(canvas, loading, tolerate, recover);
        } catch (error) {
            await loading; // A failed app load must not trigger graphics fallback.
            // A canvas that has acquired a GPUCanvasContext cannot switch context types.
            const fresh = canvas.cloneNode(false);
            canvas.replaceWith(fresh);
            canvas = fresh;
            fallbackReason = error.message;
            console.warn("WebGPU initialization failed, using WebGL 2:", fallbackReason);
            return createGl(packed);
        }
    }
    async function createGl(packed) {
        // The canvas is black until the first frame draws into it.
        canvas.style.visibility = "hidden";
        canvas.addEventListener("webglcontextlost", event => {
            event.preventDefault();
            recover(new Error("WebGL context lost."));
        }, { signal });
        // The renderer reads the memory of the app only while the app calls it.
        const memory = {
            localHeapViewU8: () => runtime.localHeapViewU8(),
            localHeapViewU32: () => runtime.localHeapViewU32(),
            localHeapViewF32: () => runtime.localHeapViewF32()
        };
        const renderer = createWebGl(canvas, memory, tolerate);
        renderer.configure(...shapeShaders(await packed));
        return renderer;
    }
    // BrowserRenderer.DrawRecord uses 16 consecutive 32-bit words. Refresh
    // views for every batch because Wasm memory can grow between imports.
    const { state, draw, target } = renderer;
    // Outlines are a diagnostic layer. Never copy their green pixels back
    // into a lens or leave them in the retained multisample attachment.
    const outlines = [];
    let canvasBounds;
    renderer.highlight = (pointer, count) => {
        if (count || outlines.length) {
            const values = runtime.localHeapViewF32();
            while (outlines.length > count) outlines.pop().remove();
            const sx = canvasBounds.width / canvas.width, sy = canvasBounds.height / canvas.height;
            for (let i = 0, at = pointer >>> 2; i < count; i++, at += 4) {
                if (i === outlines.length) {
                    const frame = document.createElement("div");
                    frame.setAttribute("aria-hidden", "true");
                    frame.style.cssText = "position:fixed;pointer-events:none;box-sizing:border-box;z-index:2147483647";
                    document.body.appendChild(frame);
                    outlines.push(frame);
                }
                const style = outlines[i].style;
                style.left = canvasBounds.left + values[at] * sx + "px";
                style.top = canvasBounds.top + values[at+1] * sy + "px";
                style.width = values[at+2] * sx + "px";
                style.height = values[at+3] * sy + "px";
                style.boxShadow = "inset 0 0 0 " + (2 * sx) + "px #1aff4d";
            }
        }
    };
    renderer.target = (id,x,y,w,h,width,height,areas,count,onePass) => {
        if (!id) {
            const values = runtime.localHeapViewF32();
            let pixels = count ? 0 : canvas.width * canvas.height;
            for (let i = 0, at = areas >>> 2; i < count; i++, at += 4)
                pixels += values[at+2] * values[at+3];
            renderer.statistics.repaintRegions = count || 1;
            renderer.statistics.repaintPixels = pixels;
        }
        target(id,x,y,w,h,width,height,areas,count,onePass);
    };
    const { begin } = renderer;
    renderer.begin = (background, profile) => {
        drawing = true;
        return begin(background, profile);
    };
    renderer.batch = (pointer, count) => {
        const f = runtime.localHeapViewF32(), i = runtime.localHeapViewI32();
        for (let at = pointer >>> 2, end = at + count * 16; at < end; at += 16) {
            const flags = i[at + 9];
            state(f[at], f[at + 1], f[at + 2], f[at + 3], f[at + 4], f[at + 5], f[at + 6],
                i[at + 7], i[at + 8], (flags & 1) !== 0, i[at + 10], (flags & 2) !== 0, flags >>> 2);
            draw(i[at + 11], i[at + 12], i[at + 13], i[at + 14], i[at + 15]);
        }
    };
    if (fallbackReason) renderer.statistics.fallbackReason = fallbackReason;
    canvas.dataset.renderer = renderer.statistics.backend;
    const reducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
    const rate = createFrameRate();
    let synced = true, parked = 0, refreshing = false, follows = false, waiting = false;
    // A chain of zero-delay timers is clamped to at least 4 ms. Post one
    // task per unsynced frame so input and the compositor can still run.
    const tasks = new MessageChannel();
    let posted = false, blocked = false;
    // Check completion in groups. Leave a second group available while the
    // browser delivers the first completion, but don't grow the GPU backlog.
    const groupSize = 4;
    let submitted = 0, completed = 0;
    tasks.port1.onmessage = () => {
        posted = false;
        if (request !== tasks) return;
        if (submitted - completed >= 2 * groupSize) {
            blocked = true;
            return;
        }
        frame(performance.now());
    };
    const stats = { frames: 0, frameMs: 0, size: [0, 0], renderer: renderer.statistics };

    function requestFrame() {
        waiting = false;
        if (request !== null || stopped || !host || document.hidden) return;
        clearTimeout(timer);
        if (synced) {
            follows = refreshing;
            request = requestAnimationFrame(refresh);
        } else {
            request = tasks;
            if (!posted) {
                posted = true;
                tasks.port2.postMessage(null);
            }
        }
    }

    /** Requests a frame for the time that the app asked for. An event can still ask for an earlier one. */
    function awaitFrame() {
        requestFrame();
        waiting = true;
    }

    function cancelFrame() {
        if (typeof request === "number") cancelAnimationFrame(request);
        blocked = false;
        request = null;
        clearTimeout(timer);
    }

    /** Draws at a refresh of the display. A target frame rate leaves some of them out. */
    function refresh(time) {
        refreshing = true;
        request = null;
        if (rate.due(time, follows, waiting)) frame(time);
        else if (waiting) awaitFrame();
        else requestFrame();
        refreshing = false;
    }

    function frame(time) {
        request = null;
        if (stopped || document.hidden) return;
        const bounds = canvas.getBoundingClientRect();
        if (!bounds.width || !bounds.height) return;
        const scale = window.devicePixelRatio || 1;
        const w = Math.max(1, Math.round(bounds.width * scale));
        const h = Math.max(1, Math.round(bounds.height * scale));
        if (canvas.width !== w) canvas.width = w;
        if (canvas.height !== h) canvas.height = h;
        const start = performance.now();
        drawing = false;
        try {
            if (!gpu) renderer.pollErrors();
            if (repaint) {
                repaint = false;
                host.Repaint();
            }
            const idle = parked ? Math.max(0, time - parked) * .001 : 0;
            parked = 0;
            canvasBounds = bounds;
            renderer.statistics.repaintRegions = renderer.statistics.repaintPixels = 0;
            // Use the same pixel grid for layout and projection. At fractional
            // zoom, stretching a snapped glyph over half a pixel softens its edges.
            const wait = host.Frame(rate.time(time), w / scale, h / scale, scale, idle, !document.hasFocus(), reducedMotion.matches);
            // Without display pacing, the WebGL error check after every drawn frame also limits the queued commands.
            if (!gpu && !synced) renderer.checkErrors();
            if (gpu && !synced && ++submitted % groupSize === 0) {
                const through = submitted;
                renderer.workDone().then(() => {
                    completed = Math.max(completed, through);
                    if (blocked) {
                        blocked = false;
                        request = null;
                        requestFrame();
                    }
                }, recover);
            }
            stats.frames = ++frames;
            stats.frameMs = performance.now() - start;
            stats.size[0] = w;
            stats.size[1] = h;
            if (frames === 1) {
                status.hidden = true;
                canvas.style.visibility = "";
                canvas.dataset.ready = "true";
                canvas.focus({ preventScroll: true });
            }
            const sleep = wait > 0 && synced ? rate.sleep(wait) : wait;
            if (wait === 0 || frames < 2) requestFrame();
            else if (request === null) {
                parked = performance.now();
                if (sleep === 0) awaitFrame();
                else if (sleep > 0) timer = setTimeout(awaitFrame, synced ? sleep - (parked - time) : Math.ceil(sleep));
            }
        } catch (error) {
            // The context discards a frame that fails while composing, so the
            // next one can start clean. A failure while drawing loses texture
            // updates, and a WebAssembly trap leaves the app state unknown.
            if (error.managed && !drawing && frames) tolerate(error);
            else recover(error, frames > 0);
        }
    }

    // Bind the exported WASM functions once. Text is exchanged synchronously
    // through the generated JS imports, so strings never outlive a call.
    let argument, response, failure;
    function bind(group, methods) {
        const bound = Object.create(null);
        for (const name of methods) {
            const run = runtime.Module["_duxel_" + group + "_" + name];
            if (typeof run !== "function") throw new Error("Missing native export " + group + "." + name);
            bound[name] = (...args) => {
                if (typeof args[0] === "string") argument = args.shift();
                try {
                    const result = run(...args);
                    if (failure !== undefined) throw Object.assign(new Error(failure), { managed: true });
                    return result ?? response;
                } finally {
                    argument = response = failure = undefined;
                }
            };
        }
        return bound;
    }
    runtime.setModuleImports("duxel", {
        argument: () => argument,
        returnText: value => { response = value; },
        reportError: message => { failure = message; },
        ...text, unicode, gl: renderer, requestFrame,
        fetchResource: resourceDownloads(runtime.Module.FS, requestFrame, signal),
        normalize: (text, decompose) => text.normalize(decompose ? "NFKD" : "NFKC"),
        utcOffsetMinutes: unixMilliseconds => -new Date(unixMilliseconds).getTimezoneOffset(),
        query: key => query.get(key) || "",
        setTitle(title) { document.title = title; },
        setQuery(key, value) {
            query.set(key, value);
            const next = new URL(location.href);
            next.searchParams.set(key, value);
            history.replaceState(history.state, "", next);
        },
        navigate(lang, page) {
            const next = new URL(location.href);
            next.searchParams.set("lang", lang);
            if (page) next.searchParams.set("page", page);
            location.assign(next);
        },
        setCursor: (type, text, sync, target) => {
            // Only the display can space the frames evenly.
            synced = sync || target > 0;
            rate.target = target;
            input.setCursor(type, text);
        },
        copy: text => input.copy(text),
        canRequestPaste: () => typeof navigator.clipboard?.readText === "function",
        readClipboard: request => input.readClipboard(request),
        caret: (x, y) => input.caret(x, y)
    });

    const assembly = runtime.getConfig().mainAssemblyName;
    const result = await runtime.runMain(assembly, []);
    if (result !== 0) throw new Error(failure ?? (assembly + " exited with " + result));
    const exports = Object.create(null);
    for (const [group, methods] of Object.entries(duxelExports)) exports[group] = bind(group, methods);
    host = exports.Host;
    // A browser clipboard event is writable only during synchronous dispatch.
    input = connectInput(canvas, host, requestFrame, signal, () => {
        cancelFrame();
        frame(performance.now());
    }, contacts);

    const observer = new ResizeObserver(requestFrame);
    observer.observe(canvas);
    window.addEventListener("resize", requestFrame, { signal });
    reducedMotion.addEventListener("change", requestFrame, { signal });
    document.addEventListener("visibilitychange", requestFrame, { signal });
    window.addEventListener("pagehide", event => {
        if (event.persisted) return;
        stopped = true;
        cancelFrame();
        tasks.port1.close();
        tasks.port2.close();
        observer.disconnect();
        events.abort();
        try { host.Close(); }
        catch (error) { console.error(error); } // the app may have trapped before a reload
        for (const frame of outlines) frame.remove();
        renderer.dispose();
    }, { signal });
    window.duxel = { stats, requestFrame };
    requestFrame();
    return { exports, ...window.duxel };
}
