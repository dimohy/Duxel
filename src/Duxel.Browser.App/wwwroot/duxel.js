import { dotnet } from "../_framework/dotnet.js";
import { createRenderer } from "./webgl.js";
import { createWebGpu } from "./webgpu.js";
import { createTextServices } from "./text.js";
import { unicode } from "./unicode.js";
import { connectInput } from "./input.js";

/** Start an actual .NET entry point. Assets are relative to this module, including in a subdirectory. */
export async function start(canvas, status) {
    const runtime = await dotnet.create();
    const query = new URLSearchParams(location.search);
    let renderer;
    let fallbackReason;
    if (query.get("renderer") !== "webgl2" && navigator.gpu) {
        try {
            renderer = await createWebGpu(canvas, runtime, error => {
                fail(error);
                const retry = document.createElement("a");
                const url = new URL(location.href);
                url.searchParams.set("renderer", "webgl2");
                retry.href = url.href;
                retry.textContent = document.documentElement.lang === "ko" ? "WebGL 2로 다시 열기" : "Reopen with WebGL 2";
                status.append(" ", retry);
            });
        } catch (error) {
            // A canvas that has acquired a GPUCanvasContext cannot switch context types.
            const fresh = canvas.cloneNode(false);
            canvas.replaceWith(fresh);
            canvas = fresh;
            fallbackReason = error.message;
            console.warn("WebGPU initialization failed, using WebGL 2:", fallbackReason);
        }
    }
    renderer ??= createRenderer(canvas, runtime);
    if (fallbackReason) renderer.statistics.fallbackReason = fallbackReason;
    canvas.dataset.renderer = renderer.statistics.backend;
    const events = new AbortController();
    const { signal } = events;
    const reducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
    let synced = true, parked = 0;
    let host, input, request = 0, timer = 0, stopped = false, frames = 0;
    const stats = { frames: 0, frameMs: 0, size: [0, 0], renderer: renderer.statistics };

    function fail(error) {
        stopped = true;
        status.textContent = error.message;
        status.hidden = false;
        console.error(error);
    }

    function requestFrame() {
        if (!request && !stopped && host && !document.hidden) {
            clearTimeout(timer);
            request = synced ? requestAnimationFrame(frame) : -setTimeout(() => frame(performance.now()), 0);
        }
    }

    function frame(time) {
        request = 0;
        if (stopped || document.hidden) return;
        const bounds = canvas.getBoundingClientRect();
        if (!bounds.width || !bounds.height) return;
        const scale = window.devicePixelRatio || 1;
        const w = Math.max(1, Math.round(bounds.width * scale));
        const h = Math.max(1, Math.round(bounds.height * scale));
        if (canvas.width !== w) canvas.width = w;
        if (canvas.height !== h) canvas.height = h;
        const start = performance.now();
        try {
            const idle = parked ? Math.max(0, time - parked) * .001 : 0;
            parked = 0;
            const wait = host.Frame(time, bounds.width, bounds.height, scale, idle, !document.hasFocus(), reducedMotion.matches);
            stats.frames = ++frames;
            stats.frameMs = performance.now() - start;
            stats.size = [w, h];
            if (frames === 1) {
                status.hidden = true;
                canvas.dataset.ready = "true";
                canvas.focus({ preventScroll: true });
            }
            if (wait === 0 || frames < 2) requestFrame();
            else if (!request) {
                parked = performance.now();
                if (wait > 0) timer = setTimeout(requestFrame, wait);
            }
        } catch (error) { console.error(String(error.stack)); fail(error); }
    }

    runtime.setModuleImports("duxel", {
        ...createTextServices(), unicode, gl: renderer, requestFrame,
        normalize: text => text.normalize("NFKC"),
        query: key => query.get(key) || "",
        navigate(lang, page) {
            const next = new URL(location.href);
            next.searchParams.set("lang", lang);
            if (page) next.searchParams.set("page", page);
            location.assign(next);
        },
        setCursor: (type, text, sync) => { synced = sync; input.setCursor(type, text); },
        copy: text => input.copy(text),
        caret: (x, y) => input.caret(x, y)
    });

    const assembly = runtime.getConfig().mainAssemblyName;
    const result = await runtime.runMain(assembly, []);
    if (result !== 0) throw new Error(assembly + " exited with " + result);
    const exports = await runtime.getAssemblyExports(assembly);
    host = (await runtime.getAssemblyExports("Duxel.Browser.App.dll")).Duxel.Browser.BrowserApp;
    // A browser clipboard event is writable only during synchronous dispatch.
    input = connectInput(canvas, host, requestFrame, signal, () => {
        if (request > 0) cancelAnimationFrame(request);
        else if (request < 0) clearTimeout(-request);
        clearTimeout(timer);
        frame(performance.now());
    });

    const observer = new ResizeObserver(requestFrame);
    observer.observe(canvas);
    window.addEventListener("resize", requestFrame, { signal });
    reducedMotion.addEventListener("change", requestFrame, { signal });
    document.addEventListener("visibilitychange", requestFrame, { signal });
    canvas.addEventListener("webglcontextlost", event => {
        event.preventDefault();
        fail(new Error("WebGL context lost. Reload to resume."));
    }, { signal });
    window.addEventListener("pagehide", event => {
        if (event.persisted) return;
        stopped = true;
        if (request > 0) cancelAnimationFrame(request);
        else clearTimeout(-request);
        clearTimeout(timer);
        observer.disconnect();
        events.abort();
        host.Close();
        renderer.dispose();
    }, { signal });
    window.duxel = { stats, semantics: () => JSON.parse(host.Semantics()), requestFrame };
    requestFrame();
    return { exports, ...window.duxel };
}
