// node scripts/Test-GalleryBrowser.cjs path/to/wwwroot new-artifact-folder [--verify]
// Append --capture-pages <en|ko|ja|zh-Hans> [page IDs...] instead of --verify for a visual audit.
// Both options require a DuxelGalleryVerification=true build.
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

const capture = process.argv[4] === "--capture-pages";
const captureScheme = process.env.DUXEL_GALLERY_CAPTURE_SCHEME || "dark";
if (capture) assert(["dark", "light"].includes(captureScheme), "Use dark or light for DUXEL_GALLERY_CAPTURE_SCHEME");
const verify = capture || process.argv[4] === "--verify";
assert(capture ? ["en", "ko", "ja", "zh-Hans"].includes(process.argv[5]) : process.argv.length === (verify ? 5 : 4),
    "Use wwwroot outputDirectory [--verify | --capture-pages language [page IDs...]]");

async function checkWebHeader(page, korean) {
    const version = fs.readFileSync(path.join(__dirname, "../Directory.Build.props"), "utf8")
        .match(/<DuxelVersion>([^<]+)<\/DuxelVersion>/)[1];
    const nodes = await page.evaluate(() => duxel.semantics());
    const logos = nodes.filter(n => n.role === "Image" && n.name === (korean ? "Duxel 로고" : "Duxel logo"));
    assert.equal(logos.length, 1, "The web navigation should have one logo");
    const [logo] = logos;
    const title = nodes.find(n => n.role === "Label" && n.name === (korean ? "Duxel 갤러리" : "Duxel Gallery")
        && n.x >= logo.x + logo.w && n.y + n.h >= logo.y);
    const build = nodes.find(n => n.role === "Label" && n.name === (korean ? "버전 " : "Version ") + version);
    const filter = nodes.find(n => n.role === "ComboBox" && n.name === (korean ? "예제 필터" : "Example filter"));
    const search = nodes.find(n => n.role === "SearchBox" && n.name === (korean ? "갤러리 메뉴 검색" : "Search gallery menu"));
    assert(title && build && filter && search, "Missing web navigation title, version, filter or search");
    assert([logo, title, build].every(n => n.w > 0 && n.h > 0 && n.y + n.h <= filter.y)
        && filter.y + filter.h <= search.y, "Web header overlaps the filter or search");
    assert.equal(filter.value, korean ? "모든 테마" : "All themes");
    assert(title.x + title.w <= build.x || title.y + title.h <= build.y, "Version overlaps the title");
}

// The control adapter lives in this local test runner, never in a shipped
// script or preview. It also needs an explicitly instrumented Wasm build.
function verificationPage(file) {
    const html = fs.readFileSync(file, "utf8");
    const marker = "const gallery = site.exports.GallerySite;";
    assert(html.includes(marker), "Missing Gallery startup");
    return html.replace(marker, marker + `
                window.gallery = { pages: () => gallery.Pages().split("\\n"), select: gallery.Select, selection: gallery.Selection };
                window.gallery.repaint = () => { site.exports.Host.Repaint(); site.requestFrame(); };
                window.duxel.semantics = () => JSON.parse(gallery.Semantics());`);
}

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
    if (verify && file === path.join(root, "index.html")) {
        const html = Buffer.from(verificationPage(file));
        bytes += html.length;
        res.writeHead(200, { "Content-Length": html.length, "Content-Type": types[".html"] });
        res.end(html);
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

// A first draw can still be the loading frame. The readout appears only
// after the texture is available. Its units are shared by all four locales.
const textureReadouts = new Map([
    ["Texture formats and mip levels", " B · "],
    ["Texture compression", " KiB"]
]);

async function waitForTextureReadout(page, title) {
    const unit = textureReadouts.get(title);
    if (!unit) return;
    await page.waitForFunction(({ title, unit }) => gallery.selection() === title &&
        duxel.semantics().some(n => n.name.includes(unit) && n.name.includes(" · ")), { title, unit });
}

function screenshotDifference(page, a, b) {
    return page.evaluate(async ([first,second]) => {
        const read = async png => {
            const image = await createImageBitmap(new Blob([Uint8Array.from(atob(png), c => c.charCodeAt(0))],{type:"image/png"}));
            const canvas = document.createElement("canvas");
            canvas.width = image.width;
            canvas.height = image.height;
            const ctx = canvas.getContext("2d");
            ctx.drawImage(image,0,0);
            const pixels = ctx.getImageData(0,0,image.width,image.height).data;
            image.close();
            return pixels;
        };
        const [x,y] = await Promise.all([read(first),read(second)]);
        if (x.length !== y.length) throw Error("Screenshots have different sizes");
        let total = 0, peak = 0;
        for (let i = 0; i < x.length; i++) {
            const delta = Math.abs(x[i]-y[i]);
            total += delta;
            peak = Math.max(peak,delta);
        }
        return { mean:total/x.length, peak };
    }, [a.toString("base64"),b.toString("base64")]);
}

// Observe the interaction itself. A later repair, such as a fading scrollbar,
// does not necessarily draw any glass.
async function watchGlass(page, title) {
    await page.evaluate(title => {
        const log = window.glassRepairs = [];
        const start = performance.now();
        let seen = duxel.stats.frames;
        function observe() {
            if (window.glassRepairs !== log || performance.now() - start > 5000) return;
            const { frames, renderer, size } = duxel.stats;
            if (frames !== seen && gallery.selection() === title) {
                const { filters, repaintPixels, repaintRegions, missing } = renderer;
                log.push({ filters, repaintPixels, repaintRegions, missing, full: size[0] * size[1] });
            }
            seen = frames;
            requestAnimationFrame(observe);
        }
        requestAnimationFrame(observe);
    }, title);
}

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
            const frames = await page.evaluate(() => window.glassRepairs?.slice(-6));
            if (frames) console.error("Recent Liquid Glass frames", frames);
            throw e;
        }
    };
    async function open(query) {
        const start = performance.now();
        const previous = bytes;
        await page.goto(rendererQuery(base + query), { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2 || !document.querySelector("#status")?.children.length || document.querySelector("#status").dataset.state,
            null, { timeout: 60000 });
        assert.equal(await page.locator("#status").isVisible(), false, await page.locator("#status").textContent());
        assert(await page.evaluate(() => performance.getEntriesByType("resource").some(entry => entry.name.endsWith(".wasm"))));
        console.log(query, Math.round(performance.now() - start), "ms", bytes - previous, "bytes");
    }
    async function element(name, role) {
        const node = await page.evaluate(([name, role]) => duxel.semantics().find(n =>
            (!role || n.role === role) && (!name || n.name === name) &&
            (role !== "Option" || n.w > 0 && n.h > 0)), [name, role]);
        assert(node, "Missing " + (name || role));
        return node;
    }
    async function click(name, role) {
        const n = await element(name, role);
        const last = await page.evaluate(() => duxel.stats.frames);
        await page.mouse.click(n.x + (n.role === "Switch" ? 16 : n.w / 2), n.y + n.h / 2);
        // Hover and press can advance the frame counter before the release toggles the value.
        if (n.role === "Switch") {
            assert.equal(typeof n.checked, "boolean", "Missing checked state for " + name);
            await waitFor(({ frame, name, checked }) => duxel.stats.frames > frame &&
                duxel.semantics().some(s => s.role === "Switch" && s.name === name && s.checked === checked),
                { frame: last, name, checked: !n.checked });
        } else {
            await waitFor(frame => duxel.stats.frames > frame, last);
        }
    }
    async function select(title) {
        // Sample the frame requested by Select inside the browser. A second
        // round trip through Playwright can observe a later texture cleanup
        // with no screen draws, or stale counts from a retained frame.
        const info = await page.evaluate(t => new Promise((resolve, reject) => {
            const { stats } = duxel;
            const before = stats.frames;
            const status = document.querySelector("#status");
            const timeout = setTimeout(() => reject(Error("No frame after selecting " + t)), 20000);
            gallery.select(t);
            function inspect() {
                if (stats.frames === before && status.hidden) return requestAnimationFrame(inspect);
                clearTimeout(timeout);
                resolve({
                    title: gallery.selection(), renderer: { ...stats.renderer },
                    error: stats.renderer.backend === "webgpu" ? 0 : document.querySelector("#duxel").getContext("webgl2").getError(),
                    status: status.hidden ? "" : status.textContent
                });
            }
            requestAnimationFrame(inspect);
        }), title);
        assert.equal(info.status, "", title);
        assert.equal(info.title, title);
        if (expected) assert.equal(info.renderer.backend, expected, info.renderer.fallbackReason || title);
        assert.equal(info.error, 0, title + " rendering error");
        assert.equal(info.renderer.missing, 0, title + " textures");
        assert(info.renderer.draws > 0 && info.renderer.repaintPixels > 0,
            title + " did not paint the screen: " + JSON.stringify(info.renderer));
        assert.equal(errors.length, 0, title + "\n" + errors.slice(0, 4).join("\n"));
        return info.renderer;
    }
    if (capture) {
        const language = process.argv[5];
        const query = new URLSearchParams({ lang: language, theme: captureScheme,
            galleryTheme: process.env.DUXEL_GALLERY_SHELL_THEME || "Fluent 2",
            widgetTheme: process.env.DUXEL_GALLERY_START_THEME || "Fluent 2" });
        await page.setViewportSize({ width: 1440, height: 900 });
        await page.emulateMedia({ reducedMotion: "reduce" });
        await open("?" + query);
        const pages = await page.evaluate(() => gallery.pages());
        const titles = process.argv.length > 6 ? process.argv.slice(6) : pages;
        assert(titles.length > 0 && new Set(titles).size === titles.length, "Expected distinct page IDs");
        for (const title of titles) assert(pages.includes(title), "Unknown page: " + title);
        const report = [];
        for (const title of titles) {
            if (await page.evaluate(() => gallery.selection()) !== title) await select(title);
            await waitForTextureReadout(page, title);
            // Let the browser composite the new frame, including newly loaded text.
            await page.evaluate(async () => {
                await document.fonts.ready;
                await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
            });
            const name = String(report.length + 1).padStart(3, "0") + "-" + language;
            await snapshot(name);
            const info = await page.evaluate(() => ({
                title: gallery.selection(), backend: duxel.stats.renderer.backend,
                missing: duxel.stats.renderer.missing, nodes: duxel.semantics().length
            }));
            assert.equal(info.title, title);
            if (expected) assert.equal(info.backend, expected, title);
            assert(info.nodes > 0 && info.missing === 0, title);
            assert.equal(errors.length, 0, errors.slice(0, 4).join("\n"));
            report.push({ ...info, screenshot: name + ".png" });
        }
        fs.writeFileSync(path.join(output, "pages.json"), JSON.stringify(report, null, 2));
        console.log("Captured", report.length, "pages", query.toString());
        return;
    }
    await open("?lang=ko");
    await checkWebHeader(page, true);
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
    const originalPixels = await page.evaluate(() => duxel.stats.renderer.meshColorPixels);
    assert(originalPixels > 0);
    const checkScale = async percent => {
        await click("3D " + percent + "%", "Button");
        await waitFor(({total,percent}) => {
            const r = duxel.stats.renderer;
            return r.meshes > 0 && Math.abs(r.meshColorPixels / total - (percent / 100) ** 2) < .01 &&
                duxel.semantics().some(n => n.name.startsWith("3D " + percent + "% · 색상 버퍼 ") &&
                    n.name.replaceAll(",", "").includes(r.meshColorPixels + "픽셀"));
        }, {total:originalPixels,percent});
        const updated = await element("윈드포스트 3D 미리 보기", "Pane");
        for (const key of ["x","y","w","h"]) assert.equal(updated[key],pane[key], "UI bounds: " + key);
        const scaled = await page.evaluate(() => duxel.stats.renderer);
        assert.equal(scaled.meshes, scene.meshes);
        assert.equal(scaled.shadowDraws, scene.shadowDraws);
    };
    await checkScale(75);
    await checkScale(50);
    assert(!withShadows.equals(await page.screenshot({ clip })), "Scale changes the scene");
    await snapshot("windpost-half");
    await click("법선 표시", "Switch");
    await waitFor(() => duxel.stats.renderer.meshColorPixels === 0 &&
        duxel.semantics().some(n => n.name.startsWith("3D 100% · 화면에 직접 그리기")));
    await click("법선 표시", "Switch");
    await waitFor(() => duxel.semantics().some(n => n.name.startsWith("3D 50% · 색상 버퍼 ")));
    await checkScale(100);
    await click("3D 자동 조절", "Switch");
    await click("풍차 돌리기", "Switch");
    const start = await page.evaluate(() => duxel.stats.frames);
    await waitFor(n => duxel.stats.frames > n + 9, start);
    await click("풍차 돌리기", "Switch");
    await click("3D 자동 조절", "Switch");
    const paused = await page.screenshot({ clip });
    await click("그림자 표시");
    await waitFor(() => duxel.stats.renderer.shadowDraws === 0);
    const noShadows = await page.screenshot({ clip });
    assert(!paused.equals(noShadows), "The shadow toggle should change the scene");
    await click("후처리");
    await waitFor(() => duxel.stats.renderer.postPasses === 0);
    assert(!noShadows.equals(await page.screenshot({ clip })), "The post-process switch should change the scene");

    const material = await select("Texture compression");
    await waitFor(() => duxel.stats.renderer.meshes > 0 &&
        duxel.semantics().some(n => n.name.includes(" KiB") && n.name.includes(" · ")));
    const centerCrop = async name => {
        const bounds = await element(name + " 미리 보기", "Pane");
        return { x: Math.round(bounds.x + bounds.w * .23) - 36, y: Math.round(bounds.y + (bounds.h - 36) / 2) - 36,
            width: 72, height: 72 };
    };
    const glaze = await centerCrop("텍스처 압축");
    const readGlaze = async () => {
        await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
        return page.screenshot({ clip: glaze });
    };
    const caps = material.textureFeatures;
    const deviceMode = caps & 2 ? "ASTC 4×4" : caps & 4 ? "EAC RG11" : caps & 1 ? "BC5 × 4" : "RGBA8";
    const deviceKib = { "BC5 × 4":512, "EAC RG11":512, "ASTC 4×4":384, RGBA8:1536 }[deviceMode];
    for (const mode of ["RGBA8", "BC1", "BC7", "기기별 형식", "TSNC"]) {
        await click(mode, "Button");
        const device = mode === "기기별 형식";
        const fallback = mode !== "RGBA8" && !(caps & 1) && !device;
        const actual = device || fallback ? deviceMode : mode;
        const kib = device || fallback ? deviceKib : { RGBA8:1536, BC1:256, BC7:320, TSNC:160 }[mode];
        const label = fallback || (device && actual === "RGBA8") ? mode + " 선택 · 실제 출력 " + actual : actual;
        await waitFor(({label,kib,actual}) => duxel.stats.renderer.blockBytes === (actual === "RGBA8" ? 0 : 1024*kib) &&
            duxel.semantics().some(n => n.name.startsWith(label + " · " + kib + " KiB")), {label,kib,actual});
        if (device) await snapshot("device-material");
    }
    // Compare shading modes with the same texture format and camera.
    const litGlaze = await readGlaze();
    await click("법선 표시", "Switch");
    const mapped = await readGlaze();
    assert(!litGlaze.equals(mapped), "Surface normals must be visible");
    await snapshot("normal-map");
    await click("법선 표시", "Switch");
    await click("GPU 시간 측정", "Button");
    await waitFor(() => duxel.semantics().some(n => n.name.includes("전체 프레임 · GPU 시간 중앙값 ") ||
        n.name.includes("GPU 시간 측정 미지원")));
    await snapshot("gpu-time");
    await click("색상만 보기", "Switch");
    assert(!litGlaze.equals(await readGlaze()), "A lit sphere and its base color should differ");
    await snapshot("compression");
    const portable = await select("Texture formats and mip levels");
    const features = portable.textureFeatures;
    const format = features & 2 ? "ASTC 4×4" : features & 9 ? "BC7" : features & 4 ? "ETC2" : "RGBA8";
    const full = format === "ETC2" ? 12288 : format === "RGBA8" ? 0 : 24576;
    async function expectLevel(format, mip, bytes) {
        await waitFor(({format,mip,bytes}) => duxel.stats.renderer.blockBytes === bytes &&
            duxel.semantics().some(n => n.name.includes(format + " · 밉 레벨 " + mip + " ·")), {format,mip,bytes});
    }
    await expectLevel(format, full ? 1 : 0, full/4);
    await click("1/4 크기", "Button");
    await expectLevel(format, full ? 2 : 0, full/16);
    await click("표시 크기에 맞추기", "Switch");
    await expectLevel(format, 0, full);
    await click("원본 크기", "Button");
    await snapshot("portable-texture");
    await click("GPU 압축", "Switch");
    await expectLevel("RGBA8", 0, 0);
    await click("GPU 압축", "Switch");
    await expectLevel(format, 0, full);
    const downloads = await page.evaluate(() => performance.getEntriesByType("resource")
        .map(e => new URL(e.name).pathname.split("/").pop()).filter(s => s.endsWith(".ktx2")));
    const expectedFiles = [];
    if (full) expectedFiles.push("Materials.alpine-lake-" +
        (format === "ETC2" ? "etc-rgb" : format === "BC7" ? "bc7" : "astc") + ".ktx2");
    if (deviceMode === "ASTC 4×4")
        for (const part of ["color","normal","arm"]) expectedFiles.push("Materials.Celadon-" + part + "-astc.ktx2");
    if (deviceMode === "EAC RG11")
        for (const part of ["rg","xy","or","bm"]) expectedFiles.push("Materials.Celadon-" + part + "-eac-rg11.ktx2");
    assert.deepEqual(downloads.sort(), expectedFiles.sort(), "Fetch each compatible variant only once");
    await select("Font atlas");
    assert.equal(await page.evaluate(() => duxel.stats.renderer.blockBytes), 0, "Retired compressed image");
    const glyph = await centerCrop("글꼴 아틀라스");
    // Pointer movement can submit a frame before the release reaches the Gallery.
    // The browser's built-in sample starts at D, then u.
    const glyphReady = code => waitFor(code => duxel.semantics().some(n => n.name.includes(code + " · ")), code);
    await glyphReady("U+0044");
    const firstGlyph = await page.screenshot({ clip: glyph });
    await click("다음 글자", "Button");
    await glyphReady("U+0075");
    assert(!firstGlyph.equals(await page.screenshot({ clip: glyph })), "The displayed glyph must change");
    await click("이전 글자", "Button");
    await glyphReady("U+0044");
    assert(firstGlyph.equals(await page.screenshot({ clip: glyph })), "Selecting the same glyph restores its pixels");
    assert.equal((await element("픽셀 격자", "Switch")).checked, true);
    await click("픽셀 격자", "Switch");
    await waitFor(() => duxel.semantics().some(n => n.name === "픽셀 격자" && n.role === "Switch" && n.checked === false));
    assert(!firstGlyph.equals(await page.screenshot({ clip: glyph })), "The grid and filtered texture must differ");
    await snapshot("font-atlas");

    await open("?lang=ko&theme=light&page=Widgets%20and%20input");
    await waitFor(() => duxel.semantics().some(n => n.name === "물약 사용" && n.role === "Button"));
    // The desktop frame height is 1.2 lines at 16 px plus 7 px of padding
    // on each side. A blank atlas must not collapse the browser's line box.
    const expectedHeight = await page.evaluate(() => {
        const ctx = document.createElement("canvas").getContext("2d");
        ctx.font = "2048px " + (document.querySelector("#duxel").style.fontFamily || "system-ui, sans-serif");
        const m = ctx.measureText("Hg");
        return ((m.fontBoundingBoxAscent || 2048) + (m.fontBoundingBoxDescent || 512)) / 2048 * 16 * 1.2 + 14;
    });
    const clear = await element("지우기", "Button");
    assert(Math.abs(clear.h - expectedHeight) < .5, `Immediate button height: ${clear.h} vs ${expectedHeight}`);
    await snapshot("immediate-player");
    await click("물약 사용", "Button");
    await waitFor(() => duxel.semantics().some(n => n.value?.includes("int uses = 1;")));
    await click("위젯 찾기", "Edit");
    await waitFor(() => document.activeElement.tagName === "TEXTAREA");
    await page.keyboard.insertText("InputDouble4");
    await waitFor(() => duxel.semantics().some(n => n.name === "4 X" && n.value === "0.125"));
    await snapshot("immediate-number");
    await click("지우기", "Button");
    await waitFor(() => duxel.semantics().some(n => n.value?.includes("int uses = 1;")));

    // A new page resets demo state and clears the search filter for the complete navigation run.
    await open("?lang=en&theme=light");
    await checkWebHeader(page, false);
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

    // Content that expands to the viewport covers the trigger and slides
    // the action into the sidebar while the tooltip opens.
    await select("Material 3 / TooltipBox");
    const filter = await element("Filter options", "Button");
    await page.mouse.move(filter.x + filter.w / 2, filter.y + filter.h / 2);
    await waitFor(() => duxel.semantics().some(n => n.role === "Tooltip" && n.name === "Filter options"));
    await page.waitForTimeout(400);
    const help = await element("Filter options", "Tooltip");
    const apply = await element("Apply", "Button");
    assert(help.x >= filter.x + filter.w && help.x + help.w <= apply.x + apply.w + 12,
        "The Material tooltip should fit next to the filter and wrap the Apply button");
    await snapshot("filter-tooltip");
    await click("Apply", "Button");
    await waitFor(() => duxel.semantics().some(n => n.role === "Label" && n.name === "Changes saved") &&
        !duxel.semantics().some(n => n.role === "Tooltip" && n.name === "Filter options"));

    // Switching the preview theme keeps the same sample and the user's input.
    await select("Widget.Switch");
    await click("Allow notifications", "Switch");
    for (const theme of ["Fluent 2", "Material 3", "Liquid Glass"]) {
        const current = await element("Widget theme", "ComboBox");
        if (current.value !== theme) {
            await click("Widget theme", "ComboBox");
            await waitFor(value => duxel.semantics().some(n =>
                n.name === value && n.role === "Option" && n.w > 0 && n.h > 0), theme);
            if (current.value === "Material 3") {
                // A fractional shadow must not resample the text after the menu stops growing.
                await page.waitForTimeout(500);
                const row = await element("Fluent 2", "Option");
                const clip = { x: row.x + 8, y: row.y + 6, width: row.w - 16, height: row.h - 12 };
                const settled = await page.screenshot({ clip });
                await page.keyboard.press("Escape");
                await waitFor(() => !duxel.semantics().some(n => n.role === "Option" && n.w > 0 && n.h > 0));
                await page.emulateMedia({ reducedMotion: "reduce" });
                await click("Widget theme", "ComboBox");
                await waitFor(() => duxel.semantics().some(n => n.role === "Option" && n.name === "Fluent 2" && n.w > 0));
                // Rendering into a smaller target can round glyph coverage differently
                // along a single stem. Compare the pixels, independent of PNG encoding.
                const diff = await screenshotDifference(page, settled, await page.screenshot({ clip }));
                assert(diff.mean < .03 && diff.peak <= 8, "Material menu text changed after the opening animation " + JSON.stringify(diff));
                await page.emulateMedia({ reducedMotion: null });
            }
            await click(theme, "Option");
        }
        await waitFor(value => gallery.selection() === "Widget.Switch" &&
            duxel.semantics().some(n => n.name === "Example filter" && n.role === "ComboBox" && n.value === "All themes") &&
            duxel.semantics().some(n => n.name === "Widget theme" && n.role === "ComboBox" && n.value === value) &&
            duxel.semantics().some(n => n.name === "Allow notifications" && n.role === "Switch" && n.checked === false), theme);
    }
    // The filter only controls navigation. It has some of the same option
    // names as the example's own selector, including when its list is closed.
    for (const value of ["Material 3", "All themes"]) {
        await click("Example filter", "ComboBox");
        await waitFor(label => duxel.semantics().some(n =>
            n.role === "Option" && n.name === label && n.w > 0 && n.h > 0), value);
        await click(value, "Option");
        await waitFor(label => gallery.selection() === "Material 3" &&
            duxel.semantics().some(n => n.name === "Example filter" && n.value === label), value);
    }
    await select("Widget.Switch");
    assert.equal((await element("Widget theme", "ComboBox")).value, "Liquid Glass");
    await select("Liquid Glass / Button");
    await click("Increment", "Button");
    await waitFor(() => duxel.semantics().some(n => n.name === "1" && n.role === "Label"));
    // Standard commands use solid bezels. Exercise an explicitly tinted surface.
    await watchGlass(page, "Liquid Glass / Button");
    await click("Size and tint", "Tab");
    await waitFor(() => gallery.selection() === "Liquid Glass / Button" &&
        glassRepairs.some(f => f.filters > 0 && f.repaintPixels > 0 && !f.missing));
    await watchGlass(page, "Liquid Glass / Button");
    await click("Save", "Button");
    await waitFor(() => glassRepairs.some(f => f.filters > 0 && f.repaintRegions > 0 &&
        f.repaintPixels > 0 && f.repaintPixels < f.full / 2 && !f.missing));
    assert.equal((await element("Example filter", "ComboBox")).value, "All themes");
    await element("Liquid Glass", "Label");
    await page.emulateMedia({ reducedMotion: "no-preference" });
    await select("Liquid Glass / ActionButton");
    await watchGlass(page, "Liquid Glass / ActionButton");
    await click("Deploy to production", "Button");
    await waitFor(() => duxel.semantics().some(n => n.name === "Deploy to production" && !n.enabled));
    // The button animates locally while the job runs, then the wave crosses
    // the viewport. A retained button frame alone must not satisfy this check.
    await waitFor(() => {
        const busy = glassRepairs.findIndex(f => f.filters > 0 && f.repaintPixels > 0 && f.repaintPixels < f.full / 2);
        return busy >= 0 && glassRepairs.slice(busy + 1).filter(f =>
            f.filters >= 2 && f.repaintPixels === f.full && !f.missing).length >= 2;
    });
    await click("Start over", "Button");
    await waitFor(() => duxel.semantics().some(n => n.name === "Deploy to production" && n.enabled));
    await page.emulateMedia({ reducedMotion: null });
    await select("Liquid Glass / Checkbox");
    await watchGlass(page, "Liquid Glass / Checkbox");
    // Keep the text fixed even when the user presses the caption itself.
    // Also check that the indicator actually changes on press and release.
    const box = await element("Remember this device", "Checkbox");
    assert(box.checked && box.w > 45 && box.h >= 16);
    const row = { x: Math.floor(box.x), y: Math.floor(box.y) - 3, width: Math.ceil(box.w), height: Math.ceil(box.h) + 6 };
    const caption = () => page.screenshot({ clip: { ...row, x: row.x + 20, width: row.width - 20 } });
    const mark = () => page.screenshot({ clip: { ...row, width: 18 } });
    await page.mouse.move(box.x + box.w / 2, box.y + box.h / 2);
    const restingLabel = await caption(), restingMark = await mark();
    await page.mouse.down();
    try {
        await page.waitForTimeout(100);
        assert(!restingMark.equals(await mark()), "Checkbox press was not visible");
        assert(restingLabel.equals(await caption()), "Pressing a checkbox changed the label");
    } finally {
        await page.mouse.up();
    }
    await waitFor(() => duxel.semantics().some(n => n.name === "Remember this device" &&
        n.role === "Checkbox" && n.checked === false));
    assert(!restingMark.equals(await mark()), "Toggling a checkbox left the mark unchanged");
    assert(restingLabel.equals(await caption()), "Releasing a checkbox changed the label");
    console.log("Passed independent example filter and stationary checkbox label");
    // A native-style checkbox on a plain background needs no backdrop sampling.
    await waitFor(() => glassRepairs.some(f => f.filters === 0 && f.repaintRegions > 0 &&
        f.repaintPixels > 0 && f.repaintPixels < f.full / 2 && !f.missing));
    await select("Liquid Glass / DropdownMenu");
    await watchGlass(page, "Liquid Glass / DropdownMenu");
    await click("Options", "Button");
    await waitFor(() => duxel.semantics().some(n => n.role === "MenuItem" && n.name === "Rename"));
    await waitFor(() => glassRepairs.some(f => f.filters > 0 && f.repaintPixels > 0 && f.repaintPixels < f.full));
    await page.evaluate(() => { delete window.glassRepairs; });
    assert.equal(await page.evaluate(() => duxel.semantics().filter(n => n.role === "MenuItem" && n.focus).length), 0,
        "A pointer-opened menu should initially focus its container");
    await page.keyboard.press("ArrowDown");
    await waitFor(() => duxel.semantics().some(n => n.name === "Rename" && n.focus));
    await page.keyboard.press("ArrowUp");
    await waitFor(() => duxel.semantics().some(n => n.name === "Delete" && n.focus));
    await page.keyboard.press("Escape");
    await waitFor(() => duxel.semantics().some(n => n.name === "Options" && n.role === "Button" && n.focus));
    await page.keyboard.press("Enter");
    await waitFor(() => duxel.semantics().some(n => n.name === "Rename" && n.focus));
    await page.keyboard.press("Escape");
    await waitFor(() => duxel.semantics().every(n => n.role !== "MenuItem"));
    await select("Liquid Glass / Select");
    await click("Delivery", "ComboBox");
    await waitFor(() => duxel.semantics().some(n => n.name === "Standard" && n.focus));
    // NSPopUpButton stops at the first and last enabled choices, even with
    // a disabled final item. Wait for a fresh frame before checking either end.
    for (const [key, label] of [
        ["ArrowUp", "Standard"], ["ArrowDown", "Express"], ["ArrowDown", "Same day"],
        ["ArrowDown", "Same day"], ["ArrowUp", "Express"], ["ArrowUp", "Standard"]
    ]) {
        const previous = await page.evaluate(() => duxel.stats.frames);
        await page.keyboard.press(key);
        await waitFor(([frame, option]) => duxel.stats.frames > frame &&
            duxel.semantics().some(n => n.name === option && n.role === "Option" && n.focus), [previous, label]);
    }
    await page.keyboard.press("Escape");
    await waitFor(() => duxel.semantics().every(n => n.role !== "Option"));
    await select("Liquid Glass / Menu");
    await click("View", "Tab");
    await waitFor(() => duxel.semantics().some(n => n.name === "View" && n.role === "Button"));
    await click("View", "Button");
    await waitFor(() => duxel.semantics().some(n => n.name === "Sidebar" && n.role === "MenuItem"));
    await click("Sidebar", "MenuItem");
    await waitFor(() => duxel.semantics().some(n => n.name === "Sidebar" && n.checked === false));
    await click("Date modified", "MenuItem");
    await waitFor(() => duxel.semantics().some(n => n.name === "Date modified" && n.selected));
    assert.equal((await element("Name", "MenuItem")).selected, false);
    await click("Refresh", "MenuItem");
    await waitFor(() => duxel.semantics().every(n => n.role !== "MenuItem"));
    await select("Liquid Glass / Dialog");
    await click("Confirm", "Tab");
    await waitFor(() => duxel.semantics().some(n => n.name === "Confirm" && n.selected));
    await page.keyboard.press("F8");
    await waitFor(() => duxel.semantics().some(n => n.name === "I agree" && n.focus));
    const canPublish = () => page.evaluate(() => duxel.semantics().some(n =>
        n.role === "Button" && n.name === "Publish" && n.enabled));
    assert.equal(await canPublish(), false, "A submit action must reflect the form validator");
    await page.keyboard.press("Space");
    await waitFor(() => duxel.semantics().some(n => n.name === "I agree" && n.checked));
    assert.equal(await canPublish(), true);
    await snapshot("glass-confirm");
    await click("Cancel", "Button");
    await waitFor(() => duxel.semantics().every(n => n.name !== "I agree"));
    await select("Liquid Glass / Search");
    await click("Search", "ComboBox");
    await waitFor(() => document.activeElement.tagName === "TEXTAREA");
    await page.keyboard.insertText("ａ");
    await waitFor(() => duxel.semantics().some(n => n.name === "Search" && n.value === "ａ"));
    await page.keyboard.press("Escape");

    let exampleTop;
    for (const theme of ["Fluent 2", "Material 3", "Liquid Glass"]) {
        const query = new URLSearchParams({ lang: "en", theme: "dark", galleryTheme: theme,
            widgetTheme: theme, page: "macOS / SearchBox" });
        await open("?" + query);
        let wide;
        for (const width of [1440, 860, 1280]) {
            await page.setViewportSize({ width, height: 900 });
            await waitFor(w => duxel.stats.size[0] === w &&
                duxel.semantics().some(n => n.name === "Settings" && n.x + n.w > w - 16 && n.x + n.w <= w), width);
            const controls = await page.evaluate(() => duxel.semantics().filter(n => n.y < 60 &&
                (n.role === "Switch" || n.role === "Button" && n.name === "Settings")));
            if (width === 1440) wide = new Map(controls.map(n => [n.name, n.w]));
            if (width === 1280) for (const n of controls)
                assert(Math.abs(n.w - wide.get(n.name)) <= .5, theme + " clips " + n.name + " after resizing");
            if (theme === "Liquid Glass" && width !== 860) {
                const encoded = (await page.screenshot()).toString("base64");
                const offsets = await page.evaluate(inspectPixels, { encoded, check: "toolbar-ink", box: controls });
                assert(offsets.length === 5 && offsets.every(v => Math.abs(v) <= 1),
                    `Liquid Glass toolbar ink at ${width}: ${offsets.join(", ")}`);
            }
            const centers = controls.map(n => n.y + n.h / 2);
            assert(controls.some(n => n.name === "V-Sync") && controls.some(n => n.name === "Toggle theme")
                && (width === 860 || controls.length === 5), theme + " missing toolbar controls at " + width);
            assert(Math.max(...centers) - Math.min(...centers) <= .5,
                theme + " toolbar centers at " + width + ": " + centers.join(", "));
            if (width >= 1280) {
                assert(centers.every(y => Math.abs(y - 24) <= .5), theme + " must center on the 48px title bar");
                const field = await element("Search", "SearchBox");
                exampleTop ??= field.y;
                assert.equal(field.y, exampleTop, theme + " must keep the example aligned at " + width);
            }
        }
    }
    const search = await element("Search", "SearchBox");
    async function checkFocusRing(focused, box = search) {
        // A hover frame can still show the old field. Wait for the actual focus
        // transfer before checking the first composited image of the new state.
        await waitFor(({ name, focused }) => duxel.semantics().some(n =>
            n.role === "SearchBox" && n.name === name && n.focus === focused), { name: box.name, focused });
        await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
        const image = await page.screenshot();
        const edges = await page.evaluate(inspectPixels, { encoded: image.toString("base64"), check: "search-ring", box });
        const matches = edges.every(v => focused ? v >= .9 : v === 0);
        if (!matches) fs.writeFileSync(path.join(output, "search-ring-failure.png"), image);
        assert(matches, `Search ring coverage for ${box.name} (focused=${focused}): ${edges.join(", ")}`);
    }
    await checkFocusRing(false);
    await click("Search", "SearchBox");
    await waitFor(() => document.activeElement.tagName === "TEXTAREA");
    await checkFocusRing(true);
    await page.keyboard.insertText("서울");
    await waitFor(() => duxel.semantics().some(n => n.role === "SearchBox" && n.value === "서울"));
    await checkFocusRing(true);
    await click("Clear search", "Button");
    await waitFor(() => duxel.semantics().some(n => n.name === "Search" && !n.value));
    await checkFocusRing(true);
    await page.mouse.click(search.x - 2, search.y + search.h / 2);
    await waitFor(() => !duxel.semantics().some(n => n.role === "SearchBox" && n.focus));
    await checkFocusRing(false);

    {
        const widths = await page.evaluate(async () => {
            const { createTextServices } = await import("./duxel/text.js");
            const { text } = createTextServices("sans-serif");
            return ["i", "W", "글", "A\u0301"].map(s => {
                const args = ["", 14, s, .25, false];
                const [, , , , advance] = text.metrics(...args);
                return [advance, text.advances(...args, false), text.advances(...args, true)];
            });
        });
        for (const [width, natural, hinted] of widths) {
            assert(Math.abs(natural.at(-1) - width) < .01, "Editable text retains subpixel advances");
            assert(Math.abs(hinted.at(-1) - .25 - Math.round(width - .25)) < .01,
                "Static text snaps the glyph advance and keeps fractional tracking");
        }
    }

    {
        await select("Material 3 / Text");
        const samples = await page.evaluate(() => duxel.semantics().filter(n => n.name === "Compose" && n.role === "Label"));
        const [solid, outline] = samples;
        assert(outline && solid.x === outline.x && solid.y < outline.y, "Missing fill and stroke examples");
        const encodedText = (await page.screenshot()).toString("base64");
        const [fill, stroke] = await Promise.all([solid, outline].map(box =>
            page.evaluate(inspectPixels, { encoded: encodedText, check: "text-outline", box })));
        assert(fill.core > 0 && stroke.ink > fill.ink * .25 && stroke.core < fill.core * .25,
            "Text outline was empty or filled: " + JSON.stringify({ fill, stroke }));
        assert(solid.h >= 29 && outline.h >= 29 && !fill.clipped && !stroke.clipped,
            "The 29 px text must fit its line, including descenders");
    }

    // The navigation column has different clipping parents from the example.
    await open("?" + new URLSearchParams({ lang: "ko", theme: "light", galleryTheme: "Liquid Glass",
        page: "macOS / SearchBox" }));
    const menuSearch = await element("갤러리 메뉴 검색", "SearchBox");
    await click(menuSearch.name, menuSearch.role);
    // A pending resize or hover frame can precede the frame that transfers IME focus.
    await waitFor(() => document.activeElement.tagName === "TEXTAREA");
    await page.keyboard.insertText("버튼");
    await waitFor(name => duxel.semantics().some(n => n.name === name && n.value === "버튼"), menuSearch.name);
    await checkFocusRing(true, menuSearch);
    await page.keyboard.press("Escape");
    await waitFor(name => duxel.semantics().some(n => n.name === name && !n.value), menuSearch.name);
    await click("검색", "SearchBox");
    await checkFocusRing(false, menuSearch);
    await checkFocusRing(true, await element("검색", "SearchBox"));
    await open("?lang=en&theme=light");

    const pages = await page.evaluate(() => gallery.pages());
    assert.equal(pages.filter(page => page.startsWith("Liquid Glass / ")).length, 21);
    assert.equal(pages.filter(page => page.startsWith("macOS / ")).length, 15);
    assert.equal(pages.filter(page => page.startsWith("Widget.")).length, 10);
    assert(pages.length >= 365 && new Set(pages).size === pages.length);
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
    if (verify) fs.writeFileSync(name, verificationPage(path.join(root, "preview.html")));
    else fs.copyFileSync(path.join(root, "preview.html"), name);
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
            !document.querySelector("#status")?.children.length || document.querySelector("#status").dataset.state, null, { timeout: 45000 });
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
        if (verify) {
            assert(await page.evaluate(() => gallery.pages().length >= 314 && gallery.selection() === "Button"));
            const button = await page.evaluate(() => duxel.semantics().find(n => n.name === "문서 만들기"));
            await page.mouse.click(button.x + button.w / 2, button.y + button.h / 2);
            await page.waitForFunction(() => duxel.semantics().some(n => /클릭 횟수\s*:\s*1/.test(n.name)));
        } else await assertPublicPlayer(page);
        await page.screenshot({ path: path.join(output, "standalone.png") });
        if (verify) {
            // Switch from an idle page without a pointer event to force the first caption to lay itself out.
            for (const title of textureReadouts.keys()) {
                await page.evaluate(title => gallery.select(title), title);
                await waitForTextureReadout(page, title);
            }
        }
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

async function compactHeader(page, base) {
    // The switch and title share a line. Compare their measured boxes and
    // the entire title in pixels, including the last glyph, across a resize.
    await page.emulateMedia({ reducedMotion: "reduce" });
    for (const theme of ["Fluent 2", "Material 3", "Liquid Glass"]) {
        const query = new URLSearchParams({ inspect: "1", lang: "en", theme: "dark", page: "Widget.Text",
            galleryTheme: theme, widgetTheme: theme });
        await page.goto(rendererQuery(base + "?" + query), { waitUntil: "domcontentloaded" });
        async function header(width) {
            await page.setViewportSize({ width, height: 844 });
            await page.waitForFunction(w => window.duxel?.stats?.frames >= 2 &&
                duxel.stats.size[0] === Math.round(w * devicePixelRatio) &&
                duxel.semantics().some(n => n.name === "Settings" && n.x + n.w > w - 16 && n.x + n.w <= w), width);
            const nodes = await page.evaluate(() => duxel.semantics().filter(n => n.y < 60));
            const title = nodes.find(n => n.name === "Duxel Gallery" && n.role === "Label");
            const switches = nodes.filter(n => n.name === "Toggle theme" && n.role === "Switch");
            const settings = nodes.find(n => n.name === "Settings" && n.role === "Button");
            assert.equal(switches.length, 1, theme);
            const [toggle] = switches;
            assert(title?.w > 0 && title.x + title.w <= toggle.x && toggle.x + toggle.w <= settings.x + .01, theme);
            const encoded = (await page.screenshot()).toString("base64");
            const ink = await page.evaluate(inspectPixels, { encoded, check: "compact-title", box: title });
            return { ink, toggle };
        }
        const wide = await header(640);
        // At 320 px the macOS body font still fits the full switch label.
        // Check both the phone layout and a width that requires the short form.
        const phone = await header(320);
        const narrow = await header(288);
        assert(wide.ink > 0 && phone.ink === wide.ink && narrow.ink === wide.ink,
            theme + " clipped the compact title");
        assert(phone.toggle.w === wide.toggle.w || phone.toggle.w === narrow.toggle.w,
            theme + " partially clipped the switch caption");
        if (theme !== "Fluent 2") assert(narrow.toggle.w < wide.toggle.w, theme + " kept its caption");
        const { x, y, w, h } = narrow.toggle;
        await page.touchscreen.tap(x + w / 2, y + h / 2);
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "Toggle theme" && n.checked));
        const restored = await header(640);
        assert(restored.toggle.checked && restored.toggle.focus, theme + " lost state or focus after widening");
        await page.keyboard.press("Space");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "Toggle theme" && !n.checked && n.focus));
        const again = await header(320);
        assert(!again.toggle.checked && again.toggle.focus && again.toggle.w === phone.toggle.w,
            theme + " lost state, focus or width after narrowing");
        const compact = await header(288);
        assert(!compact.toggle.checked && compact.toggle.focus && compact.toggle.w === narrow.toggle.w,
            theme + " lost state, focus or width when the caption disappeared");
    }
}

async function localClock(browser, base) {
    // Force the same instant across midnight, a fractional offset and a DST change.
    const cases = [
        ["Asia/Seoul", "2026-12-31T16:37:44Z", "01:37", "January 2027"],
        ["Asia/Kathmandu", "2026-12-31T16:37:44Z", "22:22", "December 2026"],
        ["America/Los_Angeles", "2026-03-08T09:59:30Z", "01:59", "March 2026"],
        ["America/Los_Angeles", "2026-03-08T10:00:30Z", "03:00", "March 2026"]
    ];
    for (const [timezoneId, instant, time, month] of cases) {
        const page = await browser.newPage({ timezoneId, locale: "en-US", viewport: { width: 1440, height: 900 } });
        try {
            await page.clock.setFixedTime(new Date(instant));
            const route = new URLSearchParams({ lang: "en", galleryTheme: "Liquid Glass", page: "Liquid Glass / SlideToConfirm" });
            await page.goto(rendererQuery(base + "?" + route));
            await page.waitForFunction(() => window.duxel?.stats?.frames >= 2 && !!window.gallery);
            const clock = await page.evaluate(() => duxel.semantics().find(n => /^\d{2}:\d{2}$/.test(n.name))?.name);
            assert.equal(clock, time, "Alarm in " + timezoneId + " at " + instant);
            await page.evaluate(() => gallery.select("Calendar"));
            await page.waitForFunction(() => gallery.selection() === "Calendar" && duxel.semantics().some(n => n.role === "Grid"));
            const header = await page.evaluate(() => duxel.semantics().find(n => n.role === "Grid").name);
            assert.equal(header, month, "Calendar in " + timezoneId + " at " + instant);
        } finally {
            await page.close();
        }
    }
    console.log("Passed local alarm and calendar across midnight, fractional offsets and daylight saving time");
}

async function alarmLayout(browser, base) {
    // A short heading lets the width of the digits determine where the row wraps.
    const title = "Liquid Glass / SlideToConfirm";
    const route = new URLSearchParams({ lang: "zh-Hans", galleryTheme: "Liquid Glass", page: title });
    const page = await browser.newPage({ timezoneId: "UTC" });
    try {
        for (const width of [1440, 760, 410]) {
            await page.setViewportSize({ width, height: 900 });
            let initial;
            for (const time of ["19:10", "19:11", "11:11", "20:08"]) {
                await page.clock.setFixedTime(new Date("2026-12-30T" + time + ":12Z"));
                if (!initial) await page.goto(rendererQuery(base + "?" + route));
                else await page.evaluate(name => gallery.select(name), title);
                await page.waitForFunction(t => window.duxel?.stats?.frames >= 2 && !!window.gallery &&
                    duxel.semantics().some(n => n.role === "Label" && n.name === t), time);
                const { clock, controls } = await page.evaluate(t => {
                    const nodes = duxel.semantics();
                    return {
                        clock: nodes.find(n => n.role === "Label" && n.name === t),
                        controls: nodes.filter(n => n.name === "稍后提醒" || n.name === "滑动关闭")
                            .map(({ role, x, y, w, h }) => ({ role, x, y, w, h }))
                    };
                }, time);
                assert.deepEqual(controls.map(n => n.role), ["Button", "Slider"]);
                assert(controls.every(n => n.x >= 0 && n.x + n.w <= width && n.w > 0 && n.h > 0 && n.y + n.h <= 900));
                const [snooze, stop] = controls;
                assert(snooze.y + snooze.h <= stop.y);
                assert(width === 1440 ? clock.x + clock.w <= snooze.x : clock.y + clock.h <= snooze.y);
                initial ??= controls;
                assert.deepEqual(controls, initial, "Alarm moved at " + time + " in a " + width + "px window");
            }
        }
    } finally {
        await page.close();
    }
    console.log("Passed alarm layout across changing digits and wrapping");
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
    const button = (name, role) => page.evaluate(([name, role]) => duxel.semantics().find(n =>
        n.name === name && (role ? n.role === role : n.role !== "Label")), [name, role]);
    async function checkEditor(title, name) {
        await page.goto(rendererQuery(base + "?inspect=1&lang=ko&page=" + title), { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2, null, { timeout: 60000 });
        const editor = () => page.evaluate(name => duxel.semantics().find(n => n.role === "Edit" && n.name === name), name);
        const initial = await editor();
        assert(initial, "Missing " + title + " on a phone");
        if (title === "CodeEditor") {
            // The default four-line sample fits the editor. Add enough wrapped code to pan.
            await page.mouse.click(initial.x + 145, initial.y + 62);
            await page.keyboard.press("Control+a");
            await page.waitForFunction(() => duxel.semantics().some(n => n.name === "C#" &&
                Math.abs(n.caret - n.anchor) === n.value.length));
            const text = Array.from({length: 82}, (_, i) => "const int N" + i + " = " + i + "; ").join("");
            await page.keyboard.insertText(text);
            await page.waitForFunction(t => duxel.semantics().some(n => n.name === "C#" && n.value === t), text);
            await page.keyboard.press("Control+Home");
            await page.waitForFunction(() => duxel.semantics().some(n => n.name === "C#" && n.scrollY === 0));
        }
        const x = initial.x + 128, y = initial.y + 130;
        await contact("Start", x, y);
        await page.waitForFunction(name => duxel.semantics().some(n => n.name === name && n.anchor !== n.caret), name);
        const word = await editor();
        assert.match(word.value.slice(Math.min(word.anchor, word.caret), Math.max(word.anchor, word.caret)), /^\w+$/);
        await contact("Move", x + 54, y + 27);
        await page.waitForFunction(([name, start]) => duxel.semantics().some(n => n.name === name &&
            Math.abs(n.anchor - n.caret) > start), [name, Math.abs(word.anchor - word.caret)]);
        await page.waitForTimeout(120); // let the magnifier spring settle on the next line
        const encoded = (await page.screenshot({ path: path.join(output, title + "-lens.png"), scale: "css" })).toString("base64");
        const ink = await page.evaluate(inspectPixels, { encoded, check: "magnifier",
            box: { x: x + 20, y: y - 27, w: 68, h: 24 } });
        assert(ink > 25, title + " has an empty magnifier");
        assert.equal(await button("복사"), undefined);
        await contact("End");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "복사" && n.role !== "Label"));
        const copy = await button("복사");
        assert(copy.y > initial.y && copy.y + copy.h <= y && y - copy.y - copy.h < 50,
            title + " toolbar must follow the selection");
        const dismissByCopy = async copy => {
            await page.touchscreen.tap(copy.x + copy.w / 2, copy.y + copy.h / 2);
            await page.waitForFunction(() => !duxel.semantics().some(n => n.name === "복사" && n.role !== "Label"));
            const copied = await editor();
            assert.equal(copied.anchor, copied.caret);
            return copied;
        };
        const copied = await dismissByCopy(copy);
        const start = copied.scrollY;
        await swipe(x, initial.y + 189, initial.y + 69);
        // The finger travelled 120 logical pixels. The rest must be momentum.
        await page.waitForFunction(([name, before]) => duxel.semantics().some(n => n.name === name &&
            n.scrollY > before + 124), [name, start], { timeout: 4000 });
        const scrolled = await editor();
        assert.equal(scrolled.anchor, scrolled.caret, title + " selected text during a swipe");
        assert.equal(await button("복사"), undefined);
        // Stop a fling with a touch, then hold to select at the new position.
        await contact("Start", initial.x + 110, scrolled.y + 81);
        await page.waitForFunction(name => duxel.semantics().some(n => n.name === name && n.anchor !== n.caret), name);
        const held = await editor();
        await page.waitForTimeout(90);
        assert.equal((await editor()).scrollY, held.scrollY, title + " kept moving during selection");
        await contact("End");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "복사" && n.role !== "Label"));
        if (title === "CodeView")
            assert.match(held.value.slice(Math.min(held.anchor, held.caret), Math.max(held.anchor, held.caret)), /^\w+$/);
        await dismissByCopy(await button("복사"));
        // Start clear of the editable field’s insertion handle. A drag on it moves the caret.
        await swipe(initial.x + 232, y, y - 170);
        await page.waitForFunction(([name, offset]) => duxel.semantics().some(n => n.name === name &&
            n.scrollY > offset + 80), [name, held.scrollY]);
    }
    try {
        await checkEditor("CodeView", "CodeView 미리 보기");
        await checkEditor("CodeEditor", "C#");
        const menu = await button("탐색 메뉴 열기");
        await page.evaluate(() => {
            const ctx = CanvasRenderingContext2D.prototype;
            const draw = ctx.fillText;
            window.menuRasters = 0;
            ctx.fillText = function (...args) { window.menuRasters++; return draw.apply(this, args); };
        });
        await page.touchscreen.tap(menu.x + 10, menu.y + 10);
        // The drawer scrolls the selected page into view, even when it is far from Overview.
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "CodeEditor" && n.role === "Link"));
        // The link enters from the right before the leading logo is on screen.
        await page.waitForFunction(() => duxel.semantics().some(n =>
            n.name === "Duxel 로고" && n.role === "Image" && n.x > 0 && n.w > 0));
        await checkWebHeader(page, true);
        const navigation = await page.evaluate(() => ({
            links: duxel.semantics().filter(n => n.role === "Link").length,
            scrollY: duxel.semantics().find(n => n.name === "갤러리 탐색" && n.scrollY > 0)?.scrollY,
            rasters: window.menuRasters
        }));
        assert(navigation.links >= 5 && navigation.rasters <= 32 + navigation.links * 8,
            "Opening the drawer rasterized offscreen labels or lost visible links " + JSON.stringify(navigation));
        assert(navigation.scrollY > 50, "The navigation drawer did not reveal CodeEditor");
        await swipe(138, 310, 750);
        await page.waitForFunction(offset => duxel.semantics().some(n =>
            n.name === "갤러리 탐색" && n.scrollY < offset - 50), navigation.scrollY);
        // Touch must scroll the page over a control. Releasing over a submenu must not
        // look like a mouse leaving the menu after the browser dispatches pointerleave.
        await page.goto(rendererQuery(base + "?inspect=1&lang=en&page=" +
            encodeURIComponent("Liquid Glass / Tabs")), { waitUntil: "domcontentloaded" });
        const waitNode = (name, role) => page.waitForFunction(([name, role]) =>
            window.duxel?.stats?.frames > 1 && duxel.semantics().some(n => n.name === name &&
                n.role === role && n.enabled), [name, role]);
        async function tap(name, role) {
            await waitNode(name, role);
            const n = await page.evaluate(([name, role]) => duxel.semantics().find(n =>
                n.name === name && n.role === role && n.enabled), [name, role]);
            await page.touchscreen.tap(n.x + n.w / 2, n.y + n.h / 2);
        }
        await tap("No lens", "Tab");
        await waitNode("Sent", "RadioButton");
        const drafts = await button("Drafts", "RadioButton");
        assert(!drafts.enabled && drafts.w >= 48, "Custom tabs must reserve their label padding");
        await tap("Sent", "RadioButton");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "Sent" && n.role === "RadioButton" && n.selected));
        await page.keyboard.press("ArrowLeft");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "Inbox" && n.role === "RadioButton" && n.selected));
        await tap("Icons", "Tab");
        await waitNode("List", "RadioButton");
        const list = await button("List", "RadioButton");
        await swipe(list.x + list.w / 2, list.y + list.h / 2, list.y - 60);
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "Gallery page" && n.scrollY > 40));
        assert.equal((await button("Grid", "RadioButton"))?.selected, true, "A vertical drag must not change the active tab");
        await page.evaluate(() => gallery.select("Liquid Glass / Button"));
        await tap("Size and tint", "Tab");
        await waitNode("Clear glass", "Button");
        const material = await button("material", "Label"), clear = await button("Clear glass", "Button");
        assert(material.y + material.h + 11 <= clear.y && Math.abs(material.x - clear.x) < 1,
            "On phones the property label belongs above the row");
        await swipe(16, 710, 388);
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "C# example source" &&
            n.value?.includes("Glass.Button(") && n.value.includes("Dux.Wrap(")));
        await page.evaluate(() => gallery.select("Liquid Glass / Input"));
        await waitNode("Email", "Edit");
        const email = await button("Email", "Edit");
        const beforeValidation = await button("Subscribe", "Button");
        assert(beforeValidation.y >= email.y + email.h + 7, "Narrow fields stack the submit button below the input");
        await tap("Subscribe", "Button");
        await page.waitForFunction(y => duxel.semantics().some(n => n.name === "Subscribe" &&
            n.role === "Button" && Math.abs(n.y - y - 44) < 1), beforeValidation.y);
        assert.equal((await button("Email", "Edit")).y, email.y, "The error must not shift the input");
        await page.screenshot({ path: path.join(output, "mobile-email-validation.png") });
        await page.waitForFunction(y => duxel.semantics().some(n => n.name === "Subscribe" &&
            n.role === "Button" && Math.abs(n.y - y) < 1), beforeValidation.y);
        await page.evaluate(() => gallery.select("Liquid Glass / Menu"));
        await tap("More", "Button");
        await tap("Move to", "MenuItem");
        await waitNode("Favourites", "MenuItem");
        await page.waitForTimeout(720);
        assert.equal((await button("Move to", "MenuItem"))?.expansion, "Expanded", "The submenu closed after lifting a finger");
        await tap("Favourites", "MenuItem");
        await page.waitForFunction(() => duxel.semantics().every(n => n.role !== "MenuItem"));
        await compactHeader(page, base);
        assert.deepEqual(errors, []);
        console.log("Passed phone editing, compact header, navigation, touch scrolling and Liquid Glass submenus", navigation);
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
        if (check === "text-outline") {
            const bright = k => pixels[k] > 140;
            // An ordinary bold glyph has a solid core. A 1.5 px outline
            // still has edges, but should have very few solid 3x3 patches.
            const ink = scan(x, y, x + w, y + h, bright);
            const stride = 4 * buffer.width;
            const core = scan(x, y, x + w, y + h, k => {
                for (let j = k - stride; j <= k + stride; j += stride)
                    if (!bright(j - 4) || !bright(j) || !bright(j + 4)) return false;
                return true;
            });
            return { ink, core, clipped: scan(x, y + h - 2, x + w, y + h, bright) };
        }
        if (check === "switch-label") {
            // The raised lens casts a shadow into the margin. Compare the
            // label strokes so the shadow cannot masquerade as moving type.
            let top = buffer.height, bottom = -1, sum = 0;
            const bright = (_, r, g, b) => Math.min(r, g, b) >= 128;
            const thumb = scan(x, y, x + 54, y + h, bright);
            const count = scan(x + 60, y, x + w, y + h, (k, r, g, b) => {
                if (!bright(k, r, g, b)) return false;
                const row = Math.floor(k / (4 * buffer.width));
                top = Math.min(top, row);
                bottom = Math.max(bottom, row);
                sum += row;
                return true;
            });
            return { top, bottom, mean: sum / count, count, thumb };
        }
        if (check === "toolbar-ink") {
            // Measure the painted thumb, glyphs and gear. A line box can be
            // centered while its fallback font sits several pixels too high.
            function ink(item, left, right) {
                let first = buffer.height, last = -1;
                scan(item.x + left, item.y, item.x + right, item.y + item.h, (k, r, g, b) => {
                    if (Math.min(r, g, b) < 96) return false;
                    const row = Math.floor(k / (4 * buffer.width));
                    first = Math.min(first, row);
                    last = Math.max(last, row);
                    return true;
                });
                if (last <= first) throw Error("Missing painted control: " + item.name);
                return (first + last + 1) / (2 * sy);
            }
            function verifyGear(item) {
                // At 1x the 20-DIP settings glyph covers about 68 pixels of ink
                // on desktop. Recover alpha from its own foreground and background.
                // GPU and software MSAA use different sample positions.
                if (sx !== 1 || sy !== 1) return;
                let min = 255, max = 0, total = 0;
                const area = scan(item.x, item.y, item.x + item.w, item.y + item.h, (_, r) => {
                    min = Math.min(min, r);
                    max = Math.max(max, r);
                    total += r;
                    return true;
                });
                const coverage = (total - min * area) / (max - min);
                if (!(coverage >= 64 && coverage <= 75)) throw Error("Unexpected settings icon coverage: " + coverage);
            }
            return box.map(item => {
                const center = item.y + item.h / 2;
                if (item.role === "Button") {
                    verifyGear(item);
                    return ink(item, 0, item.w) - center;
                }
                if (item.h !== 24) throw Error("Unexpected switch size: " + item.name);
                const thumb = ink(item, 0, 54);
                const label = ink(item, 60, item.w);
                return Math.max(Math.abs(thumb - center), Math.abs(label - thumb));
            });
        }
        if (check === "search-ring") {
            // Sample the two outer pixels on each straight edge. A ring
            // clipped to the field still paints blue pixels in its corners.
            const blue = (_, r, g, b) => b > r + 60 && g > r + 30;
            const left = Math.round(x * sx), top = Math.round(y * sy);
            const width = Math.round(w * sx), height = Math.round(h * sy);
            const dx = Math.round(16 * sx), dy = Math.round(9 * sy);
            const tx = Math.round(2 * sx), ty = Math.round(2 * sy);
            function coverage(x, y, w, h) {
                return scan(x / sx, y / sy, (x + w) / sx, (y + h) / sy, blue) / (w * h);
            }
            return [
                coverage(left + dx, top - ty, width - dx * 2, ty),
                coverage(left + dx, top + height, width - dx * 2, ty),
                coverage(left - tx, top + dy, tx, height - dy * 2),
                coverage(left + width, top + dy, tx, height - dy * 2)
            ];
        }
        if (check === "compact-title")
            return scan(x, y, x + w, y + h, (_, r, g, b) => Math.min(r, g, b) > 125);
        if (check === "code-rows") {
            // Count consecutive rows of the dark theme selection fill, even on an empty line.
            // A font-size rectangle with vertical padding leaves a visible break every line.
            let longest = 0, run = 0;
            for (let j = Math.ceil((y + 3) * sy); j < Math.floor((y + h - 5) * sy); j++) {
                let selected = 0;
                for (let i = Math.ceil((x + 27) * sx); i < Math.floor((x + 128) * sx); i++) {
                    const k = 4 * (j * buffer.width + i);
                    const r = pixels[k], g = pixels[k + 1], b = pixels[k + 2];
                    if (r < 70 && g >= 74 && g - r > 19 && b - r > 38) selected++;
                }
                run = selected >= 3 ? run + 1 : 0;
                longest = Math.max(longest, run);
            }
            return longest / sy;
        }
        if (check === "beacons") {
            const cyan = (_, r, g, b) => Math.abs(r-65) <= 2 && Math.abs(g-163) <= 2 && Math.abs(b-179) <= 2;
            const picked = (_, r, g, b) => r >= 253 && Math.abs(g-215) <= 2 && Math.abs(b-115) <= 2;
            const top = Math.max(y, viewport.y);
            return {
                inside: scan(x+1,top+1,x+w*.72,y+h-2,cyan),
                above: scan(x,0,x+w,top-2,cyan),
                below: scan(x,y+h+2,x+w,innerHeight,cyan),
                gold: scan(x+w*.5-29,y+h*.5-29,x+w*.5+29,y+h*.5+29,picked)
            };
        }
        if (check === "glaze") {
            const cx = x+w*.23, cy = y+h*.5;
            // Compare samples one CSS pixel apart. Adjacent device pixels
            // lose contrast as the display density increases.
            const step = 4 * Math.max(1, Math.round(sx));
            let variation = 0;
            const count = scan(cx-32,cy-32,cx+32,cy+32,(k,r,g,b) => {
                variation += Math.abs(2*r - pixels[k-step] - pixels[k+step])
                    + Math.abs(2*g - pixels[k-step+1] - pixels[k+step+1])
                    + Math.abs(2*b - pixels[k-step+2] - pixels[k+step+2]);
                return true;
            });
            return variation / (3*count);
        }
        if (check === "magnifier")
            return scan(x, y, x + w, y + h, (_, r, g, b) => g > 130 && b > 120);
        if (check === "moon") {
            // Leave a margin for the panel edge and the scrollbar. The canvas
            // inside the scene is blue, the gutters on this dark page neutral.
            const blue = (_, r, g, b) => b - r > 14 && b - g > 6;
            const top = Math.max(y, viewport.y), bottom = Math.min(y + h, viewport.y + viewport.h);
            return {
                // Classify the size in CSS pixels, while keeping single-pixel leaks visible.
                sail: scan(x + w * .45, y + h * .45, x + w * .55, y + h * .85,
                    (_, r, g, b) => r > 195 && r - b > 40) / (sx * sy),
                content: scan(x + 4, top + 3, x + w - 4, bottom - 3, blue) / (sx * sy),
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
            // At 21:00 the two sides of the moon must show the crescent and
            // the glow behind it, even on the clipped, scrollable Gallery page.
            const unit = height / 112, cx = x + .334 * w;
            const side = (offset, test) => scan(cx + offset * unit, y + 20 * unit,
                cx + (offset + 3) * unit, y + 23 * unit, test);
            return {
                content: scan(...region, ridge), gaps: scan(...region, gap),
                lit: side(-8, (_, r, g, b) => r > 230 && g > 215 && b > 160),
                halo: side(2, (_, r, g, b) => r > 70 && r < 160 && b > r)
            };
        }
        const grip = (_, r, g, b) => b > 241 && r < 116 && g - r > 65;
        return { handles: scan(x + 45, y + 68, x + w - 16, y + 98, grip),
            marker: scan(x, y, x + w, y + h, (_, r, g, b) => r === 33 && g === 105 && b === 235) };
    });
}

// Drive the stream buffers without relying on frame rate or a particular GPU. A retained stream has a buffer
// for each geometry and target, and all dynamic streams of a frame position share one.
async function checkStreamReuse() {
    const { frameBuffers } = await import("./duxel/gpu-pipelines.js");
    let writes = 0, alive = 0;
    const frame = frameBuffers({
        limits: { minUniformBufferOffsetAlignment: 256 },
        createBuffer({ size }) { alive++; return { size, destroy() { alive--; } }; },
        queue: { writeBuffer() { writes++; } }
    });
    function check(hit, buffers, target, id, low, high, size = 48) {
        const before = writes;
        const stream = frame.stream(new Uint8Array(size), target, id, low, high);
        if (stream.hit !== hit || writes - before !== (hit ? 0 : 1) || alive !== buffers)
            throw new Error("Wrong geometry upload for " + [target, id, low, high, size]);
        frame.flush();
    }
    check(false, 1, 1, 1, 5, 3);
    check(true, 1, 1, 1, 5, 3);
    check(false, 1, 1, 1, 5, 4);
    check(false, 1, 1, 1, 6, 4);
    check(false, 2, 1, 2, 6, 4);
    check(false, 3, 2, 2, 6, 4);
    check(false, 3, 2, 2, 6, 4, 16);
    check(false, 3, 2, 2, 6, 4, 256);
    check(true, 3, 2, 2, 6, 4, 256);
    check(false, 4, 2, 0, 0, 0);
    check(false, 4, 2, 0, 0, 0);
    check(true, 4, 2, 2, 6, 4, 256);
    frame.dispose();
    if (alive !== 0) throw new Error("Leaked a stream on disposal");
}

function sceneProbe(page, scale) {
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
    return { node, pixels, paint };
}

async function checkFractionalSwitches(browser, base) {
    const scale = 1.25;
    const page = await browser.newPage({
        viewport: { width: 1510, height: 720 }, deviceScaleFactor: scale, locale: "ko-KR", hasTouch: true
    });
    const { pixels, paint } = sceneProbe(page, scale);
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    page.on("console", event => { if (event.type() === "error") errors.push(event.text()); });
    try {
        // A 25-device-pixel thumb and a 15-pixel caption can both be
        // within half a pixel of the track, a full pixel apart.
        const query = new URLSearchParams({ inspect: "1", lang: "ko", theme: "dark",
            page: "Widget.Switch", galleryTheme: "Liquid Glass", widgetTheme: "Liquid Glass" });
        await page.goto(rendererQuery(base + "?" + query), { waitUntil: "domcontentloaded" });
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2);
        const switches = await page.evaluate(() => duxel.semantics().filter(n =>
            n.role === "Switch" && n.y < 48));
        assert.equal(switches.length, 4);
        const offsets = await pixels("toolbar-ink", switches, "switch-labels");
        assert(offsets.every(v => v * scale <= .501), "Switch ink in CSS pixels: " + offsets.join(", "));
        const item = switches.find(n => n.name === "V-Sync");
        const rest = await pixels("switch-label", item, "switch-rest");
        assert(rest.count > 100, "Missing V-Sync label");
        await page.mouse.move(item.x + 27, item.y + item.h / 2);
        await watchGlass(page, "Widget.Switch");
        await paint(() => page.mouse.down());
        await page.waitForTimeout(360);
        const held = await pixels("switch-label", item, "switch-held");
        // The animated thumb samples a wider background than it repaints.
        // Exclude simultaneous counter updates, which add a separate region.
        const peak = await page.evaluate(() => {
            const local = glassRepairs.filter(f => f.filters > 0 && f.repaintRegions === 1 && !f.missing);
            delete window.glassRepairs;
            return Math.max(0, ...local.map(f => f.repaintPixels));
        });
        assert(peak > 0 && peak <= 110 * 44 * scale * scale, "Unexpected switch repair size: " + peak);
        const clip = { x: Math.floor(item.x) - 40, y: 0, width: Math.ceil(item.w) + 80, height: 88 };
        const partial = await page.screenshot({ clip });
        await watchGlass(page, "Widget.Switch");
        await page.evaluate(() => gallery.repaint());
        await page.waitForFunction(() => glassRepairs.some(f => f.repaintPixels === f.full && !f.missing));
        await page.evaluate(() => { delete window.glassRepairs; });
        const full = await page.screenshot({ clip });
        assert.equal((await screenshotDifference(page, partial, full)).peak, 0, "Retained switch differs from a full repaint");
        await page.mouse.up();
        assert(held.thumb < rest.thumb / 2, "The thumb did not lift");
        assert(held.top === rest.top && held.bottom === rest.bottom && Math.abs(held.mean - rest.mean) < .1,
            "Lifting the switch moved its label");
        assert.deepEqual(errors, []);
        console.log("Passed fractional switch alignment and press at 125%");
    } finally {
        await page.close();
    }
}

async function sceneAndInputChecks(browser, base, scale) {
    const context = await browser.newContext({
        viewport: { width: 1510, height: 720 }, deviceScaleFactor: scale, locale: "ko-KR", hasTouch: true
    });
    const page = await context.newPage();
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    page.on("console", event => { if (event.type() === "error") errors.push(event.text()); });
    const { node, pixels, paint } = sceneProbe(page, scale);
    const select = async title => {
        const before = await page.evaluate(t => {
            const frame = duxel.stats.frames;
            gallery.select(t);
            return frame;
        }, title);
        await page.waitForFunction(([f, t]) => duxel.stats.frames > f && gallery.selection() === t, [before, title]);
    };
    // Exercise the same screens with touch input on a high-density display.
    const tap = (x, y) => paint(() => scale === 2 ? page.touchscreen.tap(x, y) : page.mouse.click(x, y));
    const click = async name => {
        const button = await node(name);
        assert(button, name);
        await tap(button.x + 15, button.y + button.h / 2);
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
                // Chromium sends this wheel distance in physical pixels.
                await page.mouse.wheel(0, 186 * scale);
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
        await select("Camera and picking");
        const camera = await node("카메라와 객체 선택 미리 보기");
        const checkBeacons = async (label, box = camera) => {
            const sample = await pixels("beacons", box, "camera-" + label);
            assert(sample.inside > 600 && sample.above === 0 && sample.below === 0,
                "Beacons outside their preview or missing at " + label + ": " + JSON.stringify(sample));
            return sample;
        };
        await checkBeacons("initial");
        await click("확대");
        await click("확대");
        await checkBeacons("zoom4");
        const cx = camera.x + camera.w/2, cy = camera.y + camera.h/2;
        await tap(cx, cy);
        assert((await checkBeacons("selected")).gold > 80, "The selected beacon must be under the pointer");
        await click("화면 밖 객체 제외");
        assert((await checkBeacons("all")).gold > 80, "Culling must not change selection");
        await click("오른쪽으로 이동");
        await checkBeacons("pan");
        await page.mouse.move(camera.x+42,camera.y+camera.h+12);
        await paint(() => page.mouse.wheel(0,120 * scale));
        await page.waitForFunction(y => duxel.semantics().some(n => n.name === "카메라와 객체 선택 미리 보기" && n.y < y),camera.y);
        const scrolled = await node("카메라와 객체 선택 미리 보기");
        assert(scrolled.y < camera.y, "Scroll must move the camera preview");
        await checkBeacons("scroll",scrolled);
        await select("Layers and caching");
        const panels = await node("레이어 합성과 캐시 미리 보기");
        const panelClip = { x: panels.x+4, y: panels.y+4, width: panels.w-8, height: panels.h-8 };
        const panelImage = async () => {
            await page.mouse.move(1,1);
            return page.screenshot({clip:panelClip});
        };
        // MSAA edge coverage can round by one or two channel units across a replay.
        // Compare visible pixels, independent of PNG metadata or encoding.
        const difference = (a, b) => screenshotDifference(page, a, b);
        const same = async (a,b) => {
            const { mean, peak } = await difference(a,b);
            assert(mean < .03 && peak <= 4, "Cache changed the visible layers "+JSON.stringify({mean,peak}));
        };
        const initial = await panelImage();
        await click("순서 뒤집기");
        const reversed = await panelImage();
        assert((await difference(initial,reversed)).mean > 1, "Reversing overlapping panels must change the visible geometry");
        await click("도형 재사용");
        await click("다시 그리기");
        await same(reversed,await panelImage());
        await click("도형 재사용");
        await click("다시 그리기");
        await same(reversed,await panelImage());
        await click("도형 내용 변경");
        const changed = await panelImage();
        assert((await difference(changed,reversed)).mean > .1, "An artwork change must invalidate cached geometry");
        await click("앞 레이어 숨기기");
        assert((await difference(changed,await panelImage())).mean > 1, "Hiding the front panel must expose its neighbor");
        await click("앞 레이어 숨기기");
        const x = panels.x + panels.w*.5, y = panels.y + panels.h*.5;
        await page.mouse.move(x,y);
        await page.mouse.down();
        await page.mouse.move(x+60,y+13,{steps:6});
        await page.mouse.up();
        const moved = await panelImage();
        assert((await difference(moved,changed)).mean > .1, "Dragging a retained layer must move the visible panel");
        await click("레이어 비쳐 보기");
        assert((await difference(moved,await panelImage())).mean > .1, "Dimming retained layers must affect composition");
        await select("Texture compression");
        const sphere = await node("텍스처 압축 미리 보기");
        await click("RGBA8");
        await click("법선 표시");
        const detail = await pixels("glaze",sphere,"normal-map");
        assert(detail > 1, "Missing tangent-space normal detail: "+detail);
        const bx = sphere.x + sphere.w*.23, by = sphere.y + sphere.h*.5;
        const center = { x:Math.round(bx)-32,y:Math.round(by)-32,width:64,height:64 };
        const normals = await page.screenshot({clip:center});
        for (const mode of ["BC1","BC7","TSNC"]) {
            await click(mode);
            const error = await difference(normals,await page.screenshot({clip:center}));
            assert(error.mean < 4, mode+" normal map mismatch "+JSON.stringify(error));
        }
        await page.mouse.move(bx,by);
        await page.mouse.down();
        await page.mouse.move(bx+68,by,{steps:6});
        await page.mouse.up();
        await page.mouse.move(1,1);
        assert((await difference(normals,await page.screenshot({clip:center}))).mean > 2, "Normal pattern should rotate with the glaze");
        await select("Windmill Hill");
        await click("달밤");
        await page.waitForFunction(() => duxel.semantics().some(n => n.name === "한낮"));
        const ridge = await pixels("ridge", await node("windmill-workshop"), "windmill-night");
        assert(ridge.content > 7500 && ridge.gaps < 20, "Ridge seams " + JSON.stringify(ridge));
        assert(ridge.lit > 20 && ridge.halo > 20, "Crescent or halo missing " + JSON.stringify(ridge));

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
            // Stop at the start of the last row, then include its closing brace.
            const sampleSource = (await node(name)).value;
            assert(sampleSource.endsWith("\n}"), title + " final code row");
            const move = async (key, caret, anchor = caret) => {
                await page.keyboard.press(key);
                await page.waitForFunction(([name, caret, anchor]) => duxel.semantics().some(n =>
                    n.name === name && n.caret === caret && n.anchor === anchor), [name, caret, anchor]);
            };
            await move("Control+End", sampleSource.length);
            await move("Home", sampleSource.length - 1);
            // Any other frame, such as the one of the blinking caret, can come before the key.
            await page.keyboard.press("ArrowUp");
            await page.waitForFunction(([name, end]) => duxel.semantics().some(n => n.name === name && n.caret < end), [name, sampleSource.length - 1]);
            const start = (await node(name)).caret;
            await move("Shift+ArrowDown", sampleSource.length - 1, start);
            await move("Shift+ArrowDown", sampleSource.length, start);
            assert.equal(await word(), sampleSource.slice(start), title + " missing final brace");
            await page.keyboard.press("ArrowDown");
            await page.waitForFunction(name => duxel.semantics().some(n =>
                n.name === name && n.caret === n.anchor), name);
            await move("Control+Home", 0);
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
            const selectAll = async () => {
                await page.keyboard.press("Control+a");
                await page.waitForFunction(name => duxel.semantics().some(n => n.name === name &&
                    n.role === "Edit" && n.value.length && Math.abs(n.anchor - n.caret) === n.value.length), name);
            };
            await selectAll();
            const height = await pixels("code-rows", box, title + "-all");
            assert(height >= (title === "CodeEditor" ? 37 : 120), title + " has gaps between selected lines: " + height);
            if (title === "CodeView") continue;

            // Keep these copy and paste checks independent of the user's system clipboard.
            await page.evaluate(() => {
                window.clip = { text: "", reads: 0, mode: "ready" };
                Object.defineProperty(navigator, "clipboard", { configurable: true, value: {
                    async writeText(text) { clip.text = text; },
                    async readText() {
                        clip.reads++;
                        if (clip.mode === "deny") throw new DOMException("denied", "NotAllowedError");
                        if (clip.mode === "wait") await new Promise(resolve => { clip.finish = resolve; });
                        return clip.text;
                    }
                } });
            });
            const menu = async label => {
                await page.mouse.click(box.x + 110, box.y + 20, { button: "right" });
                await page.waitForFunction(label => duxel.semantics().some(n => n.role === "MenuItem" && n.name === label), label);
                const item = await page.evaluate(label => duxel.semantics().find(n => n.role === "MenuItem" && n.name === label), label);
                await page.mouse.click(item.x + item.w / 2, item.y + item.h / 2);
                await page.waitForFunction(() => !duxel.semantics().some(n => n.role === "MenuItem"));
            };
            const beforePaste = await word();
            await menu("복사");
            assert.equal(await page.evaluate(() => clip.text), beforePaste);
            await menu("모두 선택");
            assert.equal(await word(), beforePaste);
            assert.equal(await page.evaluate(() => clip.reads), 0, "Merely opening a menu read the clipboard");
            const code = 'int n = 1;\n\nstring name = "한글";';
            await page.evaluate(s => clip.text = s, code);
            await menu("붙여넣기");
            const waitForValue = text => page.waitForFunction(text => duxel.semantics().some(n => n.name === "C#" &&
                n.value.replace(/\r/g, "") === text.replace(/\r/g, "")), text);
            await waitForValue(code);
            await selectAll();
            assert(await pixels("code-rows", box, "empty-line") >= 57, "Blank line interrupts code selection");
            await page.keyboard.press("Control+z");
            await waitForValue(beforePaste);
            for (const mode of ["deny", "wait"]) {
                await selectAll();
                await page.evaluate(mode => { clip.mode = mode; }, mode);
                await menu("붙여넣기");
                if (mode === "wait") {
                    await page.waitForFunction(() => !!clip.finish);
                    await page.keyboard.press("Home");
                    await page.waitForFunction(() => duxel.semantics().some(n => n.name === "C#" && n.caret === n.anchor));
                    await page.evaluate(() => clip.finish());
                }
                await paint(() => page.mouse.move(x + (mode === "wait" ? 2 : 4), y));
                assert.equal((await node("C#")).value, beforePaste, mode + " paste changed text");
            }
            assert.equal(await page.evaluate(() => clip.reads), 3);
            await page.evaluate(() => { delete navigator.clipboard; delete window.clip; });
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


async function assertPublicPlayer(page) {
    const available = await page.evaluate(() => ({
        ready: document.querySelector("#duxel").dataset.ready,
        inspect: "semantics" in window.duxel || "observe" in window.duxel || "gallery" in window,
        draws: window.duxel.stats.renderer.draws
    }));
    assert.equal(available.ready, "true");
    assert.equal(available.inspect, false, "Testing API is present in a production player");
    assert(available.draws > 0);
}

// Compare the final WebAssembly output against a direct Canvas draw. The
// enlarged bitmap on this page is an example asset, not the body text.
async function checkTextCoverage(browser, base) {
    const page = await browser.newPage({
        viewport: { width: 1600, height: 1000 }, deviceScaleFactor: 1.14, locale: "ko-KR", reducedMotion: "reduce"
    });
    try {
        await page.addInitScript(() => {
            const draw = CanvasRenderingContext2D.prototype.fillText;
            CanvasRenderingContext2D.prototype.fillText = function (text, x, y, ...options) {
                if (text.startsWith("글자 모양을 확대하고"))
                    window.bodySample = { text, font: this.font, spacing: this.letterSpacing, x, y };
                return draw.call(this, text, x, y, ...options);
            };
        });
        for (const [theme, bg, fg] of [["light", 247, 31], ["dark", 32, 243]]) {
            await page.goto(rendererQuery(base + "?lang=ko&page=Font%20atlas&theme=" + theme), { waitUntil: "domcontentloaded" });
            await page.waitForFunction(() => window.duxel?.stats?.frames >= 2 && window.bodySample, null, { timeout: 60000 });
            const hangul = await page.evaluate(() => {
                if (![...document.fonts].some(f => f.family === "GalleryHangul")) return null;
                const canvas = document.createElement("canvas");
                const ctx = canvas.getContext("2d", { willReadFrequently: true });
                function coverage(weight) {
                    ctx.clearRect(0, 0, canvas.width, canvas.height);
                    ctx.font = weight + " 100px " + document.querySelector("#duxel").style.fontFamily;
                    ctx.fillText("갤러리", 0, 110);
                    const data = ctx.getImageData(0, 0, canvas.width, canvas.height).data;
                    let sum = 0;
                    for (let i = 3; i < data.length; i += 4) sum += data[i];
                    return sum;
                }
                const ink = [400, 600, 700].map(coverage);
                return { ink, advance: ctx.measureText("갤러리").width / 3 };
            });
            if (hangul) {
                assert(Math.abs(hangul.advance - 92) < 0.5, `Unexpected Hangul advance: ${hangul.advance}`);
                assert(hangul.ink.every(v => v > 0 && v === hangul.ink[0]),
                    `Hangul should use the same regular face as desktop across weights: ${hangul.ink}`);
            }
            const png = await page.screenshot({ clip: { x: 393, y: 100, width: 900, height: 34 }, scale: "device" });
            const [actual, reference] = await page.evaluate(async ({ png, bg, fg }) => {
                const image = await createImageBitmap(new Blob([Uint8Array.from(atob(png), c => c.charCodeAt(0))]));
                const canvas = document.createElement("canvas");
                canvas.width = image.width;
                canvas.height = image.height;
                const ctx = canvas.getContext("2d", { willReadFrequently: true });
                function contrast() {
                    const rgba = ctx.getImageData(0, 0, canvas.width, canvas.height).data;
                    let sum = 0;
                    for (let i = 0; i < rgba.length; i += 4) sum += Math.abs(rgba[i] - bg);
                    return sum;
                }
                ctx.drawImage(image, 0, 0);
                image.close();
                const actual = contrast();
                const { text, font, spacing, x, y } = window.bodySample;
                ctx.fillStyle = `rgb(${bg},${bg},${bg})`;
                ctx.fillRect(0, 0, canvas.width, canvas.height);
                ctx.font = font;
                ctx.letterSpacing = spacing;
                ctx.fillStyle = `rgb(${fg},${fg},${fg})`;
                ctx.fillText(text, x, y);
                return [actual, contrast()];
            }, { png: png.toString("base64"), bg, fg });
            assert(reference > 0 && Math.abs(actual / reference - 1) < .01,
                `Body text contrast on ${theme} background differs from Canvas (${actual} vs ${reference})`);
        }
    } finally {
        await page.close();
    }
}

async function publicDrawer(browser, base) {
    const page = await browser.newPage({
        viewport: { width: 390, height: 844 }, deviceScaleFactor: 3, hasTouch: true, locale: "ko-KR"
    });
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    page.on("console", m => { if (m.type() === "error") errors.push(m.text()); });
    try {
        await page.goto(rendererQuery(base + "?inspect=1&lang=ko&page=CodeView"), {waitUntil: "domcontentloaded"});
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2, null, { timeout: 60000 });
        await assertPublicPlayer(page);
        const image = name => page.screenshot({ path: path.join(output, name + ".png"), scale: "css",
            clip: { x: 6, y: 140, width: 265, height: 530 } });
        const before = await image("public-code");
        const frame = await page.evaluate(() => duxel.stats.frames);
        await page.touchscreen.tap(26, 30);
        await page.waitForFunction(f => duxel.stats.frames > f, frame);
        await page.waitForTimeout(400);
        const open = await image("public-menu");
        assert(!before.equals(open), "Menu tap did not change the image");
        if (engine === chromium) {
            const input = await page.context().newCDPSession(page);
            const drag = (type, y) => input.send("Input.dispatchTouchEvent", {
                type: "touch" + type, touchPoints: y ? [{ x: 137, y, id: 1 }] : []
            });
            await drag("Start", 665);
            for (let y = 645; y >= 165; y -= 20) await drag("Move", y);
            await drag("End");
            await page.waitForTimeout(350);
            assert(!open.equals(await image("public-scroll")), "Menu drag did not change the image");
        }
        await assertPublicPlayer(page);
        assert.deepEqual(errors, []);
        console.log("Passed production Gallery without test APIs", await page.evaluate(() => duxel.stats.renderer.backend));
    } finally { await page.close(); }
}

async function run() {
    const files = fs.readdirSync(root, { recursive: true });
    const modules = files.filter(f => f.endsWith(".wasm"));
    assert.deepEqual(modules, [path.join("_framework", "dotnet.native.wasm")]);
    assert(!files.some(f => /\.(dll|pdb|webcil|exe)(\.gz|\.br)?$/i.test(f)), "Unexpected managed or desktop output");
    const bundle = fs.readFileSync(path.join(root, "_framework", "duxel.assets"));
    assert.equal(bundle.toString("ascii", 0, 4), "DXA1");
    assert(!bundle.includes(Buffer.from(".duxel/Materials.alpine-lake-")) && !bundle.includes(Buffer.from(".duxel/Materials.Celadon-")), "Device variants must not be in the startup download");
    assert.equal(files.filter(f => f.endsWith(".ktx2")).length, 10);
    const wasm = new WebAssembly.Module(fs.readFileSync(path.join(root, modules[0])));
    const exports = WebAssembly.Module.exports(wasm).filter(e => e.kind === "function").map(e => e.name);
    for (const name of ["duxel_Host_Frame", "duxel_Host_Compose", "duxel_GallerySite_Weather"])
        assert(exports.includes(name), "Missing native export " + name);
    assert(!exports.includes("duxel_Host_Semantics"), "The browser host must not carry inspection hooks");
    for (const method of ["Pages", "Selection", "Select", "Semantics"])
        assert.equal(exports.includes("duxel_GallerySite_" + method), verify, "Unexpected build mode for " + method);
    assert(!files.some(f => /\.(?:symbols|cpuprofile)$/i.test(f)), "Diagnostic artifacts found");
    if (capture) assert(!fs.existsSync(output), "Use a new capture directory");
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
        if (!capture) await standalone(browser);
        const page = await browser.newPage({ viewport: { width: 1280, height: 900 }, locale: "ko-KR" });
        const base = "http://127.0.0.1:" + server.address().port + "/demo/";
        if (!verify) {
            await page.close();
            if (engine === chromium) await checkTextCoverage(browser, base);
            await publicDrawer(browser, base);
            return;
        }
        await exercise(page, base);
        await page.close();
        if (capture) return;
        await require("./Test-GalleryBrowser.Controls.cjs")(browser,
            rendererQuery(base + "?lang=ko&page=" + encodeURIComponent("가상 목록")));
        await localClock(browser, base);
        await alarmLayout(browser, base);
        await checkFractionalSwitches(browser, base);
        if (engine === chromium) {
            await mobile(browser, base);
            for (const scale of [1, 1.25, 2]) await sceneAndInputChecks(browser, base, scale);
        }
        if (channel === "chrome" && expected !== "webgl2") await compatibility(browser, base);
    } finally {
        await browser.close();
    }
}
run().catch(e => { console.error(e); process.exitCode = 1; }).finally(() => server.close());
