// node tests/Duxel.Browser.Memory.Tests/Test-BrowserMemory.cjs path/to/wwwroot
// Replaces and hides meshes for a minute and compares the vertex and index buffers with the meshes in the picture.
const http = require("node:http");
const fs = require("node:fs");
const path = require("node:path");
const { once } = require("node:events");
const { chromium } = require("playwright-core");

const root = path.resolve(process.argv[2]);
const seconds = 56, MB = 1024 * 1024;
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

const server = http.createServer((request, response) => {
    const file = path.join(root, new URL(request.url, "http://localhost").pathname.slice(1) || "index.html");
    if (!file.startsWith(root + path.sep) || !fs.statSync(file, { throwIfNoEntry: false })?.isFile())
        return response.writeHead(404).end();
    response.writeHead(200, { "Content-Type": types[path.extname(file)] || "application/octet-stream" });
    fs.createReadStream(file).pipe(response);
});

// Runs before the page's own scripts and follows every buffer that holds meshes.
function watch() {
    const meshes = globalThis.meshes = { bytes: 0, buffers: 0, uploads: 0 };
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
    const samples = [], start = Date.now();
    for (let time = 0; time < seconds;) {
        await page.waitForTimeout(500);
        const sample = await page.evaluate(() => ({
            ...meshes, drawn: parseInt(document.title), frames: duxel.stats.frames, backend: duxel.stats.renderer.backend
        }));
        samples.push({ ...sample, time: time = (Date.now() - start) / 1000 });
    }
    await context.close();
    // Nothing leaves in the first seconds, and a turn needs 16 of them to show every mesh once.
    const late = samples.filter(sample => sample.time > (mode === "rest" ? 40 : 20));
    const mean = name => late.reduce((sum, sample) => sum + sample[name], 0) / late.length;
    const bytes = mean("bytes"), drawn = mean("drawn"), limit = limits[mode](drawn);
    const uploads = late.at(-1).uploads - late[0].uploads;
    const failures = [...errors];
    if (late[0].backend !== renderer) failures.push("The page uses " + late[0].backend);
    if (!(bytes >= drawn && bytes <= limit)) failures.push(`Expected at most ${(limit / MB).toFixed(1)} MB`);
    if (mode === "rest") {
        const quiet = samples.filter(sample => sample.time > 8 && sample.time < 25);
        if (!quiet.every(sample => sample.bytes > 0 && sample.bytes <= 24 * MB * 1.2)) failures.push("The models that rest take too much");
        if (late.at(-1).frames - quiet[0].frames > 5) failures.push("The page does not rest");
    }
    if (mode === "turn" && uploads) failures.push(uploads + " meshes were uploaded again");
    console.log(failures.length ? "FAIL" : "pass", renderer.padEnd(6), mode.padEnd(7),
        `buffers ${(bytes / MB).toFixed(1)} MB, at most ${(Math.max(...samples.map(sample => sample.bytes)) / MB).toFixed(1)} MB, meshes in the picture ${(drawn / MB).toFixed(1)} MB, ${late.at(-1).buffers} buffers, ${uploads} uploads`,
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
        await Promise.all(["webgpu", "webgl2"].flatMap(renderer => Object.keys(limits).map(mode => check(browser, renderer, mode))));
    } finally {
        await browser.close();
        server.close();
    }
})().catch(error => { console.error(error); process.exitCode = 1; server.close(); });
