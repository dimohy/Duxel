// Files live in the app's private Emscripten filesystem. The browser can
// download the data and compile the executable in parallel.
export async function fetchAssets() {
    const preview = await globalThis.duxelPreview;
    const url = preview ? preview("_framework/duxel.assets") : new URL("../_framework/duxel.assets", import.meta.url);
    const response = await fetch(url);
    if (!response.ok) throw new Error("Duxel assets HTTP " + response.status);
    return response.arrayBuffer();
}

function* packedFiles(buffer) {
    const header = new DataView(buffer);
    if (buffer.byteLength < 4 || header.getUint32(0) !== 0x44584131) throw new Error("Invalid Duxel asset pack");
    const utf8 = new TextDecoder("utf-8", { fatal: true });
    for (let p = 4; p < buffer.byteLength;) {
        const nameLength = header.getUint16(p, true);
        const length = header.getUint32(p + 2, true);
        p += 6;
        const name = utf8.decode(new Uint8Array(buffer, p, nameLength));
        if (name.split("/").some(s => !s || s === "." || s === "..") || /[\\\0]/.test(name))
            throw new Error("Invalid Duxel asset path");
        p += nameLength;
        yield { name, data: new Uint8Array(buffer, p, length) };
        p += length;
    }
}

// WebGL draws shapes with the shaders of the desktop renderer, which every app ships as resources.
export function shapeShaders(buffer) {
    const text = new Map();
    for (const { name, data } of packedFiles(buffer))
        if (name.startsWith(".duxel/Shaders.")) text.set(name.slice(15), new TextDecoder().decode(data));
    return ["imgui_brush_stack", "imgui_patterned_ripple"].map(name => {
        if (!text.has(name)) throw new Error("Missing Duxel shader " + name);
        return text.get(name);
    });
}

export async function mountAssets(fs, buffer, loadAsset) {
    const directories = new Set();
    const pending = [];
    for (const { name, data } of packedFiles(buffer)) {
        const path = "/" + name;
        const dir = path.slice(0, path.lastIndexOf("/"));
        if (dir && !directories.has(dir)) {
            fs.mkdirTree(dir);
            directories.add(dir);
        }
        fs.writeFile(path, data);
        if (!name.startsWith(".duxel/") && /\.(?:otf|ttf|woff2|png|bmp|gif|jpe?g|ico|webp)$/i.test(name))
            pending.push(loadAsset(path, data));
        if (pending.length === 8) {
            await Promise.all(pending);
            pending.length = 0;
        }
    }
    await Promise.all(pending);
}

// The application chooses a resource after querying the live renderer. Keep optional files out of startup.
export function resourceDownloads(fs, requestFrame, signal) {
    const state = new Map();
    return name => {
        if (state.has(name)) return state.get(name);
        state.set(name, 0);
        const controller = new AbortController();
        const cancel = () => controller.abort();
        signal.addEventListener("abort", cancel, {once:true});
        const deadline = setTimeout(cancel, 15000);
        async function download() {
            try {
                const preview = await globalThis.duxelPreview;
                const url = preview ? preview("resources/" + name)
                    : new URL("../resources/" + encodeURIComponent(name), import.meta.url);
                const response = await fetch(url, {signal:controller.signal});
                if (!response.ok) throw new Error("HTTP " + response.status);
                const data = new Uint8Array(await response.arrayBuffer());
                if (signal.aborted) return;
                fs.mkdirTree("/.duxel");
                fs.writeFile("/.duxel/" + name, data);
                state.delete(name);
            } catch (error) {
                state.set(name, -1);
                if (!signal.aborted) console.warn("Duxel resource", name, error);
            } finally {
                clearTimeout(deadline);
                signal.removeEventListener("abort", cancel);
                if (!signal.aborted) requestFrame();
            }
        }
        void download();
        return 0;
    };
}
