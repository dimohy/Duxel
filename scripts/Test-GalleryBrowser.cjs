// node scripts/Test-GalleryBrowser.cjs path/to/wwwroot new-artifact-folder
// Checks the native WebAssembly module, compressed resources and browser rendering surface.
const { strict: assert } = require("node:assert");
const { once } = require("node:events");
const { pathToFileURL } = require("node:url");
const fs = require("node:fs");
const http = require("node:http");
const path = require("node:path");
const { chromium, firefox, webkit } = require("playwright-core");
const channel = process.env.DUXEL_BROWSER || "chrome";
const expected = process.env.DUXEL_RENDERER || (process.env.DUXEL_WEBGL === "software" ? "webgl2" : "");
function rendererQuery(url) { return expected === "webgl2" ? url + "&renderer=webgl2" : url; }
const engine = channel === "firefox" ? firefox : channel === "webkit" ? webkit : chromium;

const root = path.resolve(process.argv[2]);
const output = path.resolve(process.argv[3]);
const types = {
    ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".mjs": "text/javascript",
    ".wasm": "application/wasm", ".json": "application/json", ".css": "text/css",
    ".png": "image/png", ".svg": "image/svg+xml", ".otf": "font/otf"
};

let bytes = 0;
const server = http.createServer((req, res) => {
    const url = new URL(req.url, "http://localhost");
    const relative = url.pathname.slice("/demo/".length);
    const file = path.resolve(root, relative || "index.html");
    if (!url.pathname.startsWith("/demo/") || !file.startsWith(root + path.sep) ||
        !fs.statSync(file, { throwIfNoEntry: false })?.isFile()) {
        res.writeHead(404).end();
        return;
    }
    const compressed = /\bbr\b/.test(req.headers["accept-encoding"] || "") && fs.existsSync(file + ".br");
    const asset = compressed ? file + ".br" : file;
    const size = fs.statSync(asset).size;
    bytes += size;
    res.writeHead(200, {
        "Content-Length": size,
        "Content-Type": types[path.extname(file)] || "application/octet-stream",
        ...(compressed ? { "Content-Encoding": "br" } : {})
    });
    fs.createReadStream(asset).pipe(res);
});

async function exercise(page, base) {
    const errors = [];
    page.on("pageerror", e => errors.push(e.stack || e.message));
    page.on("console", e => {
        const message = e.text();
        if (e.type() === "error" || message.includes("WebGL: INVALID_")) errors.push(message);
        fs.appendFileSync(path.join(output, "browser.log"), e.type() + " " + message + "\n");
    });
    page.on("response", r => { if (!r.ok()) errors.push(r.status() + " " + r.url()); });

    const snapshot = name => page.screenshot({ path: path.join(output, name + ".png") });
    const waitFor = async (test, value) => {
        try {
            await page.waitForFunction(test, value, { timeout: 20000 });
        } catch (e) {
            if (await page.locator("#status").isVisible()) throw Error(await page.locator("#status").textContent());
            await snapshot("timeout");
            throw e;
        }
    };
    async function open(query) {
        const start = performance.now();
        const previous = bytes;
        await page.goto(rendererQuery(base + query), { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2 || !document.querySelector("#status")?.children.length,
            null, { timeout: 60000 });
        assert.equal(await page.locator("#status").isVisible(), false, await page.locator("#status").textContent());
        assert(await page.evaluate(() => performance.getEntriesByType("resource").some(entry => entry.name.endsWith(".wasm"))));
        console.log(query, Math.round(performance.now() - start), "ms", bytes - previous, "bytes");
    }
    async function element(name, role) {
        const node = await page.evaluate(([name, role]) => duxel.semantics().find(n =>
            (!role || n.role === role) && (!name || n.name === name)), [name, role]);
        assert(node, "Missing " + (name || role));
        return node;
    }
    async function click(name, role) {
        const n = await element(name, role);
        const last = await page.evaluate(() => duxel.stats.frames);
        await page.mouse.click(n.x + (n.role === "Switch" ? 16 : n.w / 2), n.y + n.h / 2);
        await waitFor(frame => duxel.stats.frames > frame, last);
    }
    async function select(title) {
        const before = await page.evaluate(t => {
            const frame = duxel.stats.frames;
            gallery.select(t);
            return frame;
        }, title);
        await waitFor(frame => duxel.stats.frames > frame || !document.querySelector("#status").hidden, before);
        const info = await page.evaluate(() => ({
            title: gallery.selection(), renderer: duxel.stats.renderer,
            error: duxel.stats.renderer.backend === "webgpu" ? 0 : document.querySelector("#duxel").getContext("webgl2").getError(),
            status: document.querySelector("#status").hidden ? "" : document.querySelector("#status").textContent
        }));
        assert.equal(info.status, "", title);
        assert.equal(info.title, title);
        if (expected) assert.equal(info.renderer.backend, expected, info.renderer.fallbackReason || title);
        assert.equal(info.error, 0, title + " rendering error");
        assert.equal(info.renderer.missing, 0, title + " textures");
        assert(info.renderer.draws > 0, title);
        assert.equal(errors.length, 0, title + "\n" + errors.slice(0, 4).join("\n"));
        return info.renderer;
    }
    await open("?lang=ko");
    await snapshot("start-ko");
    await click("테마 전환");
    await page.waitForTimeout(450);
    await snapshot("light-ko");
    await click("", "SearchBox");
    await waitFor(() => document.activeElement.tagName === "TEXTAREA");
    await page.keyboard.insertText("Ｂｕｔｔｏｎ");
    await waitFor(() => duxel.semantics().some(n => n.role === "SearchBox" && n.value === "Ｂｕｔｔｏｎ"));
    await page.keyboard.press("Enter");
    await waitFor(() => gallery.selection() === "Button");
    await click("문서 만들기", "Button");
    await waitFor(() => duxel.semantics().some(n => /클릭 횟수\s*:\s*1/.test(n.name)));
    await snapshot("button-ko");
    await click("", "SearchBox");
    await waitFor(() => document.activeElement.tagName === "TEXTAREA");
    await page.keyboard.press("Control+a");
    if (engine === chromium) {
        const cdp = await page.context().newCDPSession(page);
        await cdp.send("Input.imeSetComposition", { text: "풍", selectionStart: 1, selectionEnd: 1 });
        await page.waitForTimeout(220);
        await snapshot("preedit");
        await cdp.send("Input.insertText", { text: "풍차" });
    } else await page.keyboard.insertText("풍차");
    await waitFor(() => duxel.semantics().some(n => n.role === "SearchBox" && n.value === "풍차"));
    await page.keyboard.press("Enter");
    await waitFor(() => gallery.selection() === "Windmill Hill");
    const wind = await element("풍속", "Slider");
    const y = wind.y + wind.h / 2;
    await page.mouse.move(wind.x + wind.w * .5, y);
    await page.mouse.down();
    await page.mouse.move(wind.x + wind.w * .85, y, { steps: 5 });
    await page.mouse.up();
    await click("달밤", "Button");
    await waitFor(() => duxel.semantics().some(n => n.name === "한낮"));
    await snapshot("windmill");
    await page.setViewportSize({ width: 530, height: 750 });
    await waitFor(() => duxel.stats.size[0] === 530 && duxel.stats.size[1] === 750);
    assert.equal(await page.evaluate(() => gallery.selection()), "Windmill Hill");
    await snapshot("compact");
    await page.setViewportSize({ width: 1280, height: 900 });
    await waitFor(() => duxel.stats.size[0] === 1280);

    await select("GPU particle simulation");
    await click("한 단계 진행");
    await click("입자 64개 추가");
    await waitFor(() => duxel.stats.renderer.particles === 128);
    await click("입자 가득 채우기");
    await waitFor(() => duxel.stats.renderer.particles === 512);
    assert(await page.evaluate(() => duxel.stats.renderer.backend !== "webgpu" || duxel.stats.renderer.computePasses > 0));
    await snapshot("particles");
    const scene = await select("Windpost 3D");
    assert(scene.meshes > 0 && scene.shadowDraws > 0 && scene.postPasses > 0);
    await click("풍차 돌리기");
    const pane = await element("윈드포스트 3D 미리 보기", "Pane");
    const clip = { x: pane.x + 10, y: pane.y + 10, width: pane.w - 20, height: pane.h - 20 };
    const withShadows = await page.screenshot({ clip });
    await snapshot("windpost");
    await click("그림자 표시");
    await waitFor(() => duxel.stats.renderer.shadowDraws === 0);
    const noShadows = await page.screenshot({ clip });
    assert(!withShadows.equals(noShadows), "The shadow toggle should change the scene");
    await click("후처리");
    await waitFor(() => duxel.stats.renderer.postPasses === 0);
    assert(!noShadows.equals(await page.screenshot({ clip })), "The post-process switch should change the scene");

    // A new page resets demo state and clears the search filter for the complete navigation run.
    await open("?lang=en&theme=light");
    await element("Build UI with Duxel");
    await snapshot("start-en");
    await click("Explore Button", "Button");
    await waitFor(() => gallery.selection() === "Button");
    await select("렌더링");
    const geometry = await element("Static geometry example");
    const patch = (x, y) => page.screenshot({
        clip: { x: Math.floor(geometry.x) + x - 4, y: Math.floor(geometry.y) + y - 4, width: 8, height: 8 }
    });
    const solid = await patch(110, 72);
    const neighbor = await patch(310, 72);
    const triangle = await patch(490, 100);
    await click("Circular cutout: Off");
    await waitFor(() => duxel.semantics().some(n => n.name === "Circular cutout: On"));
    const hole = await patch(110, 72);
    const corner = await patch(30, 30);
    assert(!solid.equals(hole), "The hole should reveal the two-tone background");
    await click("Rounded clipping: Off");
    await waitFor(() => duxel.semantics().some(n => n.name === "Rounded clipping: On"));
    assert(!corner.equals(await patch(30, 30)), "The rounded corner should clip the rectangle");
    assert(hole.equals(await patch(110, 72)), "Both clips should remain active");
    assert(neighbor.equals(await patch(310, 72)) && triangle.equals(await patch(490, 100)),
        "The masks must keep the interior shapes visible");
    await snapshot("nested-clips");

    // Polygon masks and a cached transparent paint group share this example. Check
    // final pixels too: a successful draw can still produce an all-white toolbar.
    await select("Material 3 / HorizontalFloatingToolbar");
    const action = await element("Apply", "Button");
    const bar = await element("Toolbar with custom colors", "Toolbar");
    const pixels = await page.evaluate(async ({ png, action, bar }) => {
        const image = await createImageBitmap(new Blob([Uint8Array.from(atob(png), c => c.charCodeAt(0))]));
        const canvas = document.createElement("canvas");
        canvas.width = image.width;
        canvas.height = image.height;
        const context = canvas.getContext("2d", { willReadFrequently: true });
        context.drawImage(image, 0, 0);
        image.close();
        const { data } = context.getImageData(action.x, action.y, action.w, action.h);
        let ink = 0;
        for (let i = 0; i < data.length; i += 4) if (Math.max(data[i], data[i+1], data[i+2]) < 145) ++ink;
        const green = (x, y) => {
            const [r, g, b] = context.getImageData(bar.x + x, bar.y + y, 1, 1).data;
            return Math.abs(r - 25) + Math.abs(g - 72) + Math.abs(b - 64) < 10;
        };
        return { ink, cut: green(5, 5), body: green(5, bar.h / 2), opposite: green(bar.w - 5, bar.h - 5) };
    }, { png: (await page.screenshot()).toString("base64"), action, bar });
    assert(pixels.ink > 20, "The composited Apply button should have readable text");
    assert(!pixels.cut && pixels.body && !pixels.opposite, "The six-sided toolbar should have two cut corners");
    await snapshot("floating-toolbar");

    const pages = await page.evaluate(() => gallery.pages());
    assert(pages.length >= 314 && new Set(pages).size === pages.length);
    const report = [];
    for (const title of pages) {
        const start = performance.now();
        const { draws, triangles, meshes } = await select(title);
        report.push({ title, draws, triangles, meshes, elapsedMs: Math.round(performance.now() - start) });
    }
    fs.writeFileSync(path.join(output, "pages.json"), JSON.stringify(report, null, 2));
    assert.equal(errors.length, 0, errors.slice(0, 4).join("\n"));
    const input = engine === chromium ? "IME" : "Korean text";
    console.log("Passed", report.length, "screens, pointer,", input + ", resize, clips, particles, shadows and post-processing");
}

async function standalone(browser) {
    const name = path.join(output, "Duxel Gallery 한글.html");
    fs.copyFileSync(path.join(root, "preview.html"), name);
    const page = await browser.newPage({ viewport: { width: 1280, height: 800 }, locale: "ko-KR", offline: true });
    const errors = [];
    page.on("pageerror", e => errors.push(e.stack || e.message));
    page.on("console", e => { if (e.type() === "error") errors.push(e.text()); });
    page.on("request", req => {
        if (!req.isNavigationRequest() && !/^(blob|data):/.test(req.url())) errors.push(req.url());
    });
    try {
        await page.goto(rendererQuery(pathToFileURL(name).href + "?lang=ko&page=Button"), { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2 ||
            !document.querySelector("#status")?.children.length, null, { timeout: 45000 });
        assert.equal(await page.locator("#status").isVisible(), false, await page.locator("#status").textContent());
        const label = await page.evaluate(() => {
            if (duxel.stats.renderer.backend === "webgpu") return duxel.stats.renderer.adapter;
            const gl = document.querySelector("#duxel").getContext("webgl2");
            const extension = gl.getExtension("WEBGL_debug_renderer_info");
            return extension ? gl.getParameter(extension.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER);
        });
        const renderer = await page.evaluate(() => duxel.stats.renderer);
        if (expected) assert.equal(renderer.backend, expected, renderer.fallbackReason);
        console.log(renderer.backend, label);
        assert(await page.evaluate(() => gallery.pages().length >= 314 && gallery.selection() === "Button"));
        const button = await page.evaluate(() => duxel.semantics().find(n => n.name === "문서 만들기"));
        await page.mouse.click(button.x + button.w / 2, button.y + button.h / 2);
        await page.waitForFunction(() => duxel.semantics().some(n => /클릭 횟수\s*:\s*1/.test(n.name)));
        await page.screenshot({ path: path.join(output, "standalone.png") });
        assert.equal(errors.length, 0, errors.slice(0, 4).join("\n"));
        console.log("Passed offline single-file Gallery", fs.statSync(name).size, "bytes");
    } catch (error) {
        console.error(errors.slice(0, 4));
        throw error;
    } finally { await page.close(); }
}

// Exercise the real compatibility renderer when WebGPU is unavailable or cannot
// initialize. Never force WebGL in this pass. The context test needs a real GPU.
async function compatibility(browser, base) {
    const cases = ["unavailable", "adapter", "device"];
    if (expected === "webgpu") cases.push("canvas");
    for (const mode of cases) {
        const page = await browser.newPage({ viewport: { width: 880, height: 273 } });
        const errors = [];
        page.on("pageerror", error => errors.push(error.message));
        try {
            await page.addInitScript(mode => {
                if (mode === "canvas") {
                    const native = HTMLCanvasElement.prototype.getContext;
                    HTMLCanvasElement.prototype.getContext = function (name, ...args) {
                        if (name === "webgpu") {
                            // Acquire the context first. A failed canvas cannot be rebound to WebGL.
                            native.call(this, name, ...args);
                            return null;
                        }
                        return native.call(this, name, ...args);
                    };
                } else {
                    const gpu = mode === "unavailable" ? undefined : {
                        requestAdapter: async () => mode === "adapter" ? null : {
                            requestDevice: async () => { throw new Error("No test device"); }
                        }
                    };
                    Object.defineProperty(navigator, "gpu", { value: gpu });
                }
            }, mode);
            await page.goto(base + "?demo=windmill", { waitUntil: "domcontentloaded" });
            await page.waitForFunction(() => window.duxel?.stats?.frames >= 2 && window.windmill);
            const info = await page.evaluate(() => {
                const { backend, draws, fallbackReason } = duxel.stats.renderer;
                const canvas = document.getElementById("duxel");
                return { backend, draws, fallbackReason, name: canvas.dataset.renderer, error: canvas.getContext("webgl2").getError() };
            });
            assert.equal(info.backend, "webgl2");
            assert.equal(info.name, "webgl2");
            if (mode !== "unavailable") assert(info.fallbackReason);
            assert(info.draws > 0);
            assert.equal(info.error, 0);
            assert.deepEqual(errors, []);
            console.log("Passed automatic WebGL 2 fallback:", mode);
        } finally { await page.close(); }
    }
}

async function mobile(browser, base) {
    const context = await browser.newContext({
        viewport: { width: 390, height: 844 }, isMobile: true, deviceScaleFactor: 3, locale: "ko-KR", hasTouch: true
    });
    const page = await context.newPage();
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    page.on("console", event => { if (event.type() === "error") errors.push(event.text()); });
    const input = await context.newCDPSession(page);
    const contact = (type, x, y) => input.send("Input.dispatchTouchEvent", {
        type: "touch" + type, touchPoints: x === undefined ? [] : [{ x, y, id: 1 }]
    });
    async function swipe(x, from, to) {
        await contact("Start", x, from);
        for (let n = 1; n <= 10; n++) {
            await page.waitForTimeout(18);
            await contact("Move", x, from + (to - from) * n / 10);
        }
        await contact("End");
    }
    const editor = () => page.evaluate(() => duxel.semantics().find(n => n.role === "Edit" && n.value?.includes("Message60")));
    const button = name => page.evaluate(name => duxel.semantics().find(n => n.name === name && n.role !== "Label"), name);
    try {
        await page.goto(rendererQuery(base + "?inspect=1&lang=ko&page=CodeView"), { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2, null, { timeout: 60000 });
        const initial = await editor();
        assert(initial, "Missing CodeView on a phone");
        const x = initial.x + 110, y = initial.y + 103;
        await swipe(x, y, y - 136);
        await page.waitForFunction(() => duxel.semantics().some(n => n.role === "Edit" && n.scrollY > 80));
        const scrolled = await editor();
        assert.equal(scrolled.anchor, scrolled.caret, "Swiping must leave no selection");
        assert.equal(await button("복사"), undefined);
        await contact("Start", x, scrolled.y + 81);
        await page.waitForFunction(() => duxel.semantics().some(n => n.role === "Edit" && n.anchor !== n.caret));
        await contact("End");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "복사" && n.role !== "Label"));
        const word = await editor();
        assert.match(word.value.slice(Math.min(word.anchor, word.caret), Math.max(word.anchor, word.caret)), /^\w+$/);
        const copy = await button("복사");
        await page.touchscreen.tap(copy.x + copy.w / 2, copy.y + copy.h / 2);
        await page.waitForFunction(() => !duxel.semantics().some(n => n.name === "복사"));
        const copied = await editor();
        assert.equal(copied.anchor, copied.caret);
        await swipe(x, y, y - 170);
        await page.waitForFunction(offset => duxel.semantics().some(n => n.role === "Edit" && n.scrollY > offset + 80), word.scrollY);
        const menu = await button("탐색 메뉴 열기");
        await page.touchscreen.tap(menu.x + 10, menu.y + 10);
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "갤러리 탐색"));
        await swipe(138, 660, 150);
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "갤러리 탐색" && n.scrollY > 50));
        assert.deepEqual(errors, []);
        console.log("Passed phone CodeView swipe, long press, copy, next swipe and navigation");
    } catch (error) {
        await page.screenshot({ path: path.join(output, "mobile-failure.png") });
        throw error;
    } finally {
        await context.close();
    }
}

function inspectPixels({ encoded, check, box, viewport }) {
    const data = Uint8Array.from(atob(encoded), c => c.charCodeAt(0));
    return createImageBitmap(new Blob([data], { type: "image/png" })).then(image => {
        const buffer = document.createElement("canvas");
        buffer.width = image.width;
        buffer.height = image.height;
        const ctx = buffer.getContext("2d");
        ctx.drawImage(image, 0, 0);
        image.close();
        const pixels = ctx.getImageData(0, 0, buffer.width, buffer.height).data;
        const sx = buffer.width / innerWidth, sy = buffer.height / innerHeight;
        const { x, y, w, h } = box;
        function scan(left, top, right, bottom, match) {
            let count = 0;
            for (let j = Math.max(0, Math.ceil(top * sy)); j < Math.min(buffer.height, Math.floor(bottom * sy)); j++) {
                for (let i = Math.max(0, Math.ceil(left * sx)); i < Math.min(buffer.width, Math.floor(right * sx)); i++) {
                    const k = 4 * (j * buffer.width + i);
                    if (match(k, pixels[k], pixels[k + 1], pixels[k + 2])) count++;
                }
            }
            return count;
        }
        if (check === "moon") {
            // Leave a margin for the panel edge and the scrollbar. The canvas
            // inside the scene is blue, the gutters on this dark page neutral.
            const blue = (_, r, g, b) => b - r > 14 && b - g > 6;
            const top = Math.max(y, viewport.y), bottom = Math.min(y + h, viewport.y + viewport.h);
            return {
                sail: scan(x + w * .45, y + h * .45, x + w * .55, y + h * .85,
                    (_, r, g, b) => r > 195 && r - b > 40),
                content: scan(x + 4, top + 3, x + w - 4, bottom - 3, blue),
                left: scan(x - 11, top, x - 3, bottom, blue),
                above: scan(x + 1, top - 7, x + w - 1, top - 3, blue),
                below: scan(x + 2, bottom + 2, x + w - 3, bottom + 7, blue)
            };
        }
        if (check === "tooltip") {
            // A dark popup needs both the surface pixels and legible light text.
            const body = [x + 6, y + 5, x + w - 6, y + h - 5];
            return {
                dark: scan(...body, (_, r, g, b) => Math.max(r, g, b) < 65),
                light: scan(...body, (_, r, g, b) => Math.min(r, g, b) > 180)
            };
        }
        if (check === "ridge") {
            // Sample solid horizontal runs on the two night-time ridges.
            const height = Math.min(332, Math.max(184, w * .31));
            const ridge = k => (pixels[k] === 71 && pixels[k+1] === 77 && pixels[k+2] === 128)
                || (pixels[k] === 49 && pixels[k+1] === 63 && pixels[k+2] === 112);
            const gap = k => !ridge(k) && ridge(k - 4) && ridge(k + 4) && pixels[k - 4] === pixels[k + 4];
            const region = [x + 2, y + .4 * height, x + w - 4, y + .63 * height];
            return { content: scan(...region, ridge), gaps: scan(...region, gap) };
        }
        const grip = (_, r, g, b) => b > 241 && r < 116 && g - r > 65;
        return { handles: scan(x + 45, y + 68, x + w - 16, y + 98, grip),
            marker: scan(x, y, x + w, y + h, (_, r, g, b) => r === 33 && g === 105 && b === 235) };
    });
}

// Drive the same stream slots without relying on frame rate or a particular GPU.
async function checkStreamReuse() {
    const { frameBuffers } = await import("./duxel/gpu-pipelines.js");
    let writes = 0, alive = 0;
    const frame = frameBuffers({
        limits: { minUniformBufferOffsetAlignment: 256 },
        createBuffer({ size }) { alive++; return { size, destroy() { alive--; } }; },
        queue: { writeBuffer() { writes++; } }
    });
    function check(hit, target, id, low, high, size = 48) {
        const before = writes;
        const stream = frame.stream(new Uint8Array(size), target, id, low, high);
        if (stream.hit !== hit || writes - before !== (hit ? 0 : 1) || alive !== 1)
            throw new Error("Wrong geometry upload for " + [target, id, low, high, size]);
        frame.flush();
    }
    check(false, 1, 1, 5, 3);
    check(true, 1, 1, 5, 3);
    check(false, 1, 1, 5, 4);
    check(false, 1, 1, 6, 4);
    check(false, 1, 2, 6, 4);
    check(false, 2, 2, 6, 4);
    check(false, 2, 2, 6, 4, 16);
    check(false, 2, 2, 6, 4, 256);
    check(true, 2, 2, 6, 4, 256);
    check(false, 2, 0, 0, 0);
    check(false, 2, 0, 0, 0);
    check(false, 2, 2, 6, 4, 256);
    frame.dispose();
    if (alive !== 0) throw new Error("Leaked a stream on disposal");
}

async function sceneAndInputChecks(browser, base, scale) {
    const context = await browser.newContext({
        viewport: { width: 1510, height: 720 }, deviceScaleFactor: scale, locale: "ko-KR", hasTouch: true
    });
    const page = await context.newPage();
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    page.on("console", event => { if (event.type() === "error") errors.push(event.text()); });
    const node = name => page.evaluate(name => duxel.semantics().find(n => n.name === name), name);
    const pixels = async (check, box, label) => {
        const screenshot = await page.screenshot({ path: path.join(output, label + "-" + scale + ".png") });
        return page.evaluate(inspectPixels, { encoded: screenshot.toString("base64"), check, box,
            viewport: await node("갤러리 페이지") });
    };
    const paint = async action => {
        const frame = await page.evaluate(() => duxel.stats.frames);
        await action();
        await page.waitForFunction(f => duxel.stats.frames > f, frame);
    };
    const select = title => paint(() => page.evaluate(t => gallery.select(t), title));
    const click = async name => {
        const button = await node(name);
        assert(button, name);
        await paint(() => page.mouse.click(button.x + 15, button.y + button.h / 2));
    };
    try {
        await page.goto(rendererQuery(base + "?inspect=1&lang=ko&page=Moonlake"), { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2, null, { timeout: 60000 });
        if (expected) assert.equal(await page.evaluate(() => duxel.stats.renderer.backend), expected);
        await click("애니메이션 정지");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "애니메이션 재생"));
        if (await page.evaluate(() => duxel.stats.renderer.backend === "webgpu")) {
            assert(await page.evaluate(() => duxel.stats.renderer.streamHits > 0), "No retained lake geometry");
            if (scale === 1) await page.evaluate(checkStreamReuse);
        }
        for (const phase of ["initial", "2D", "3D", "scrolled"]) {
            if (phase === "2D" || phase === "3D") await click(phase + " 보트 경주");
            if (phase === "scrolled") {
                await click("호수 풍경");
                await page.mouse.move(1124, 546);
                await page.mouse.wheel(0, 186);
                await page.waitForFunction(() => duxel.semantics().some(n => n.name === "갤러리 페이지" && n.scrollY > 145));
            }
            const box = await node("Moonlake 미리 보기");
            assert.equal(await page.evaluate(() => duxel.stats.renderer.missing), 0);
            const result = await pixels("moon", box, "moon-" + phase);
            if (phase === "2D") assert(result.sail > 24 && result.sail < 1100, "Missing chart boat");
            if (phase === "3D") assert(result.sail > 1100, "Missing chase boat");
            assert(result.content > 50000, "Missing lake");
            assert.equal(result.left + result.above + result.below, 0, "Lake outside scene on " + phase + JSON.stringify(result));
        }
        await select("Windmill Hill");
        await click("달밤");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "한낮"));
        const ridge = await pixels("ridge", await node("windmill-workshop"), "windmill-night");
        assert(ridge.content > 7500 && ridge.gaps < 20, "Ridge seams " + JSON.stringify(ridge));

        const cdp = await context.newCDPSession(page);
        for (const [title, name] of [["CodeView", "CodeView 미리 보기"], ["CodeEditor", "C#"]]) {
            await select(title);
            const box = await node(name);
            const x = Math.round(box.x + 160), y = Math.round(box.y + 62);
            const word = async () => {
                const n = await node(name);
                return n.value.slice(Math.min(n.caret, n.anchor), Math.max(n.caret, n.anchor));
            };
            await cdp.send("Input.dispatchTouchEvent", { type: "touchStart", touchPoints: [{ x, y, id: 1 }] });
            await page.waitForFunction(name => duxel.semantics().some(n => n.name === name && n.anchor !== n.caret), name);
            await cdp.send("Input.dispatchTouchEvent", { type: "touchEnd", touchPoints: [] });
            await page.waitForFunction(() => duxel.semantics().some(n => n.name === "복사" && n.role !== "Label"));
            const selection = await word();
            assert(selection.length);
            assert((await pixels("selection", box, title + "-touch")).handles > 400, title + " missing touch handles");
            await paint(() => page.mouse.move(x + 34, y));
            await page.waitForFunction(() => !duxel.semantics().some(n => n.name === "복사" && n.role !== "Label"));
            assert.equal(await word(), selection, title + " lost selection");
            const clean = async label => {
                const image = await pixels("selection", box, title + "-" + label);
                assert(image.handles < 150 && image.marker === 0, title + " " + label + JSON.stringify(image));
            };
            await clean("hover");
            await page.mouse.move(x - 55, y);
            await page.mouse.down();
            await page.mouse.move(x + 85, y, { steps: 6 });
            await page.mouse.up();
            await page.waitForFunction(name => duxel.semantics().some(n => n.name === name && Math.abs(n.caret - n.anchor) > 9), name);
            await clean("mouse");
            await paint(() => page.mouse.click(x + 206, y));
            await page.waitForFunction(name => duxel.semantics().some(n => n.name === name && n.caret === n.anchor), name);
            await clean("caret");
            if (title === "CodeEditor") {
                const lines = ['    return Fluent.Button("Seve!");', '    return Fluent.Button("Save");'];
                await page.keyboard.press("Control+a");
                await page.waitForFunction(() => duxel.semantics().some(n => n.name === "C#" &&
                    Math.abs(n.anchor - n.caret) === n.value.length));
                await page.keyboard.insertText(lines[0]);
                await page.waitForFunction(line => duxel.semantics().some(n => n.name === "C#" && n.value === line), lines[0]);
                await page.keyboard.press("Enter");
                await page.waitForFunction(() => duxel.semantics().some(n => n.name === "C#" && n.value.endsWith("\n    ")));
                await page.keyboard.insertText(lines[1].trimStart()); // The editor carries indentation across Enter.
                await page.waitForFunction(lines => duxel.semantics().some(n => n.name === "C#" &&
                    n.value.replace(/\r/g, "") === lines.join("\n")), lines);
                await paint(() => page.mouse.click(box.x + 190, box.y + 41));
                await page.keyboard.press("End");
                await page.waitForFunction(() => duxel.semantics().some(n => n.name === "C#" &&
                    n.caret === n.value.length && n.anchor === n.caret));
                await clean("line-end");
            }
        }
        if (scale === 1) {
            await select("Button");
            await page.mouse.move(425, 26);
            await page.waitForFunction(() => duxel.semantics().some(n => n.name?.includes("주사율")));
            const tip = await page.evaluate(() => duxel.semantics().find(n => n.role === "Tooltip" && n.name?.includes("주사율")));
            const help = await pixels("tooltip", tip, "fps-help");
            assert(help.dark > 4000 && help.light > 200, "Unreadable FPS help " + JSON.stringify(help));
            await click("이벤트 대기 모드");
            await click("V-Sync");
            const before = await page.evaluate(() => duxel.stats.frames);
            await page.waitForFunction(f => duxel.stats.frames > f + 30, before);
            await click("V-Sync");
            await click("이벤트 대기 모드");
            await page.waitForTimeout(550);
            const parked = await page.evaluate(() => duxel.stats.frames);
            await page.waitForTimeout(180);
            assert((await page.evaluate(() => duxel.stats.frames)) - parked < 4, "Unsynced frame task survived idle mode");
            await paint(() => page.mouse.move(310, 170));
            assert(!await page.evaluate(() => performance.getEntriesByType("measure")
                .some(e => e.name.startsWith("clr.callCsFunction:duxel:"))), "Interop retained per-draw timings");
        }
        assert.deepEqual(errors, []);
        console.log("Passed scene and pointer regressions, scale", scale);
    } catch (error) {
        await page.screenshot({ path: path.join(output, "scene-failure-" + scale + ".png") });
        throw error;
    } finally {
        await context.close();
    }
}


async function run() {
    const files = fs.readdirSync(root, { recursive: true });
    const modules = files.filter(f => f.endsWith(".wasm"));
    assert.deepEqual(modules, [path.join("_framework", "dotnet.native.wasm")]);
    assert(!files.some(f => /\.(dll|pdb|webcil|exe)(\.gz|\.br)?$/i.test(f)), "Unexpected managed or desktop output");
    const bundle = fs.readFileSync(path.join(root, "_framework", "duxel.assets"));
    assert.equal(bundle.toString("ascii", 0, 4), "DXA1");
    const wasm = new WebAssembly.Module(fs.readFileSync(path.join(root, modules[0])));
    const exports = WebAssembly.Module.exports(wasm).filter(e => e.kind === "function").map(e => e.name);
    for (const name of ["duxel_Host_Frame", "duxel_Host_Compose", "duxel_GallerySite_Pages", "duxel_GallerySite_Select"])
        assert(exports.includes(name), "Missing native export " + name);
    fs.mkdirSync(output, { recursive: true });
    assert(!fs.existsSync(path.join(output, "browser.log")) && !fs.existsSync(path.join(output, "pages.json")), "Use a new output directory");
    server.listen(0, "127.0.0.1");
    await once(server, "listening");
    const browser = await engine.launch(engine === chromium ? {
        channel,
        args: process.env.DUXEL_WEBGL === "software" ? ["--enable-unsafe-swiftshader", "--use-angle=swiftshader"] : []
    } : {});
    console.log(channel, browser.version());
    try {
        await standalone(browser);
        const page = await browser.newPage({ viewport: { width: 1280, height: 900 }, locale: "ko-KR" });
        const base = "http://127.0.0.1:" + server.address().port + "/demo/";
        await exercise(page, base);
        await page.close();
        if (engine === chromium) {
            await mobile(browser, base);
            for (const scale of [1, 1.25]) await sceneAndInputChecks(browser, base, scale);
        }
        if (channel === "chrome" && expected !== "webgl2") await compatibility(browser, base);
    } finally {
        await browser.close();
    }
}
run().catch(e => { console.error(e); process.exitCode = 1; }).finally(() => server.close());
