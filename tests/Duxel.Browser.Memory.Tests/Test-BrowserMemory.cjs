// node tests/Duxel.Browser.Memory.Tests/Test-BrowserMemory.cjs path/to/wwwroot
// Replaces and hides meshes for a minute and compares the vertex and index buffers with the meshes in the picture.
const http = require("node:http");
const fs = require("node:fs");
const path = require("node:path");
const { once } = require("node:events");
const { chromium } = require("playwright-core");

const root = path.resolve(process.argv[2]);
const seconds = 56, MB = 1024 * 1024;
const quadBytes = 4 * 36 + 6 * 4; // Four rigid vertices, six indices.
const sparseReserved = (4096 + 8192 + 9 * 16384) * (36 + 2 * 4);
const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".wasm": "application/wasm", ".css": "text/css" };
// Models that rest may take 24 MB. Shared buffers have some room left.
const limits = {
    mark: drawn => drawn * 1.2 + MB,
    repaint: drawn => (drawn + 24 * MB) * 1.2 + MB,
    turn: () => 24 * MB,
    tour: drawn => (drawn + 24 * MB) * 1.3 + MB,
    // No model is left after 30 seconds. WebGPU keeps the small buffer of the instances.
    rest: () => MB / 8
};
const occupancy = {
    sparse: () => sparseReserved + MB / 8,
    return: drawn => drawn * 3.3
};

const server = http.createServer((request, response) => {
    const file = path.join(root, new URL(request.url, "http://localhost").pathname.slice(1) || "index.html");
    if (!file.startsWith(root + path.sep) || !fs.statSync(file, { throwIfNoEntry: false })?.isFile())
        return response.writeHead(404).end();
    response.writeHead(200, { "Content-Type": types[path.extname(file)] || "application/octet-stream" });
    fs.createReadStream(file).pipe(response);
});

// Runs before the page's own scripts and follows every buffer that holds meshes.
function watch() {
    const meshes = globalThis.meshes = { bytes: 0, buffers: 0, uploads: 0, times: [] };
    let last = 0;
    new MutationObserver(() => {
        const stats = globalThis.duxel?.stats;
        if (stats?.frames > last) {
            last = stats.frames;
            meshes.times.push(stats.frameMs);
        }
    }).observe(document, { subtree: true, childList: true, characterData: true });
    if (new URLSearchParams(location.search).get("mode") === "deadline") {
        // Title updates run in Render. Sample after the draw and its buffer deletions have finished.
        const observer = new MutationObserver(() => {
            if (!document.title.startsWith("0 ")) return;
            const { frames, renderer } = duxel.stats;
            (meshes.idle ??= []).push({ at: performance.now(), frames, buffers: meshes.buffers, bytes: meshes.bytes,
                pixels: renderer.repaintPixels });
        });
        observer.observe(document, { subtree: true, childList: true, characterData: true });
    }
    const sizes = new WeakMap();
    const add = (buffer, size) => { sizes.set(buffer, size); meshes.bytes += size; meshes.buffers++; };
    const drop = buffer => {
        if (!sizes.has(buffer)) return;
        meshes.bytes -= sizes.get(buffer);
        meshes.buffers--;
        sizes.delete(buffer);
    };
    const wrap = (type, name, before) => {
        const original = type.prototype[name];
        type.prototype[name] = function (...args) {
            before.apply(this, args);
            return original.apply(this, args);
        };
    };
    const bound = new Map(), VERTICES = 0x8892, STATIC = 0x88e4;
    wrap(WebGL2RenderingContext, "bindBuffer", (target, buffer) => bound.set(target, buffer));
    wrap(WebGL2RenderingContext, "bufferData", (target, size, usage) => {
        if (usage === STATIC && typeof size === "number") add(bound.get(target), size);
    });
    wrap(WebGL2RenderingContext, "bufferSubData", target => {
        if (target === VERTICES && sizes.has(bound.get(target))) meshes.uploads++;
    });
    wrap(WebGL2RenderingContext, "deleteBuffer", drop);
    if (!globalThis.GPUDevice) return;
    const create = GPUDevice.prototype.createBuffer;
    GPUDevice.prototype.createBuffer = function (options) {
        const buffer = create.call(this, options);
        // Only meshes have buffers of exactly this use.
        if ([GPUBufferUsage.VERTEX, GPUBufferUsage.INDEX].includes(options.usage & ~GPUBufferUsage.COPY_DST)) add(buffer, options.size);
        return buffer;
    };
    wrap(GPUBuffer, "destroy", function () { drop(this); });
    wrap(GPUQueue, "writeBuffer", buffer => { if (sizes.has(buffer) && buffer.usage & GPUBufferUsage.INDEX) meshes.uploads++; });
}

async function check(browser, renderer, mode) {
    const context = await browser.newContext({ viewport: { width: 500, height: 500 } });
    const page = await context.newPage(), errors = [];
    page.on("pageerror", error => errors.push(error.message));
    page.on("console", message => { if (message.type() === "error") errors.push(message.text()); });
    await page.addInitScript(watch);
    await page.goto(`http://127.0.0.1:${server.address().port}/?mode=${mode}&renderer=${renderer}`);
    await page.waitForFunction(() => /^\d+ \d/.test(document.title), null, { timeout: 60000 });
    if (mode === "deadline") {
        await page.waitForFunction(() => meshes.idle?.length, null, { timeout: 10000 });
        await page.waitForTimeout(1500);
        const sample = await page.evaluate(() => ({ ...meshes, backend: duxel.stats.renderer.backend,
            geometry: duxel.stats.renderer.geometry }));
        await context.close();
        const first = sample.idle[0], released = sample.idle.find(s => s.bytes <= MB / 8);
        const elapsed = released ? Math.round(released.at - first.at) : null;
        if (sample.backend !== renderer) errors.push("The page uses " + sample.backend);
        if (!sample.uploads || first.bytes <= MB / 8) errors.push("The fixture did not leave an uploaded mesh pending");
        if (!released || first.buffers - released.buffers !== 2 || elapsed > 1000)
            errors.push("The vertex and index buffers were not both released on time");
        if (sample.geometry.reservedBytes || sample.geometry.usedBytes || sample.geometry.pages.length)
            errors.push("The idle renderer reports live geometry after releasing both buffers");
        if (sample.idle.length > 3) errors.push("Cleanup kept waking the page");
        if (sample.idle.slice(1).some(frame => frame.pixels !== 0)) errors.push("Cleanup repainted the page");
        console.log(errors.length ? "FAIL" : "pass", renderer, mode, { elapsed, frames: sample.idle, errors });
        if (errors.length) process.exitCode = 1;
        return;
    }
    const samples = [], start = Date.now();
    for (let time = 0; time < seconds;) {
        await page.waitForTimeout(500);
        const sample = await page.evaluate(() => {
            const { frames, renderer } = duxel.stats;
            const geometry = renderer.geometry;
            const { pages, reservedBytes, usedBytes, uploadedBytes, reuploadedBytes } = geometry;
            const sum = key => pages.reduce((n, row) => n + row[key], 0);
            const valid = sum("models") === renderer.models && sum("usedBytes") === usedBytes &&
                sum("reservedBytes") === reservedBytes && reservedBytes <= meshes.bytes &&
                pages.every(p => p.stride === 36 && p.usedBytes > 0 && p.usedBytes <= p.reservedBytes && p.reuploadedBytes <= p.uploadedBytes);
            return { ...meshes, times: meshes.times.splice(0), drawn: parseInt(document.title), frames, backend: renderer.backend,
                valid, reservedBytes, usedBytes, uploadedBytes, reuploadedBytes, pages: pages.length };
        });
        samples.push({ ...sample, time: time = (Date.now() - start) / 1000 });
    }
    await context.close();
    // Nothing leaves in the first seconds, and a turn needs 16 of them to show every mesh once.
    const late = samples.filter(sample => sample.time > (mode === "rest" ? 40 : 20));
    const mean = name => late.reduce((sum, sample) => sum + sample[name], 0) / late.length;
    const bytes = mean("bytes"), drawn = mean("drawn"), limit = (limits[mode] ?? occupancy[mode])(drawn);
    const uploads = late.at(-1).uploads - late[0].uploads;
    const times = late.flatMap(sample => sample.times).sort((a,b) => a-b);
    const p95 = times[Math.ceil(.95 * times.length)-1] ?? 0;
    const last = late.at(-1), repeat = last.reuploadedBytes - late[0].reuploadedBytes;
    const ratio = mean("reservedBytes") ? (100 * mean("usedBytes") / mean("reservedBytes")).toFixed(2) + "%" : "empty";
    const failures = [...errors];
    if (late[0].backend !== renderer) failures.push("The page uses " + late[0].backend);
    if (!samples.every(s => s.valid && s.usedBytes >= s.drawn && s.reuploadedBytes <= s.uploadedBytes))
        failures.push("Page totals disagree with the live models or observed buffers");
    if (!(bytes >= drawn && bytes <= limit)) failures.push(`Expected at most ${(limit / MB).toFixed(1)} MB`);
    if (mode === "rest") {
        const quiet = samples.filter(sample => sample.time > 8 && sample.time < 25);
        if (!quiet.every(sample => sample.bytes > 0 && sample.bytes <= 24 * MB * 1.2)) failures.push("The models that rest take too much");
        if (late.at(-1).frames - quiet[0].frames > 5) failures.push("The page does not rest");
    }
    if (mode === "turn" && uploads) failures.push(uploads + " meshes were uploaded again");
    if (mode !== "return" && last.reuploadedBytes) failures.push("Unexpected re-upload of previously resident geometry");
    if (mode === "return" && (!repeat || repeat !== uploads * 24 * 24 * quadBytes))
        failures.push("Repeat visits must account for every re-upload after the first tour");
    if (mode === "sparse" && (uploads || last.usedBytes !== 11 * 16 * 16 * quadBytes ||
        last.uploadedBytes !== 150 * 16 * 16 * quadBytes || last.reservedBytes !== sparseReserved))
        failures.push("The surviving patches changed or were uploaded twice");
    if (mode !== "rest" && !times.length) failures.push("No frame times were recorded");
    console.log(failures.length ? "FAIL" : "pass", renderer.padEnd(6), mode.padEnd(7),
        `buffers ${(bytes / MB).toFixed(1)} MB, at most ${(Math.max(...samples.map(sample => sample.bytes)) / MB).toFixed(1)} MB, meshes in the picture ${(drawn / MB).toFixed(1)} MB, ${late.at(-1).buffers} buffers, ${uploads} uploads`,
        `pages ${last.pages}, used ${last.usedBytes}/${last.reservedBytes} bytes, average occupancy ${ratio}, re-uploaded ${repeat} bytes, p95 ${p95.toFixed(2)} ms (${times.length} frames)`,
        ...failures.slice(0, 3));
    if (failures.length) process.exitCode = 1;
}

(async () => {
    server.listen(0, "127.0.0.1");
    await once(server, "listening");
    const browser = await chromium.launch({
        channel: process.env.DUXEL_BROWSER || "chrome",
        args: ["--enable-unsafe-webgpu", "--disable-renderer-backgrounding", "--disable-background-timer-throttling", "--disable-backgrounding-occluded-windows"]
    });
    try {
        const renderers = ["webgpu", "webgl2"];
        await Promise.all(renderers.map(renderer => check(browser, renderer, "deadline")));
        if (!process.argv.includes("--deadline")) {
            if (!process.argv.includes("--occupancy"))
                await Promise.all(renderers.flatMap(renderer => Object.keys(limits).map(mode => check(browser, renderer, mode))));
            await Promise.all(renderers.flatMap(renderer => Object.keys(occupancy).map(mode => check(browser, renderer, mode))));
        }
    } finally {
        await browser.close();
        server.close();
    }
})().catch(error => { console.error(error); process.exitCode = 1; server.close(); });
