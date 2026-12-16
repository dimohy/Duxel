// node scripts/Test-GalleryWebsite.cjs site-url new-output-directory [--local-landing]
// --local-landing uses the checkout's homepage files with the specified production Gallery.
const assert = require("node:assert/strict");
const { chromium } = require("playwright-core");
const fs = require("node:fs");
const path = require("node:path");
const [site, output, option] = process.argv.slice(2);
assert(site && output && (!option || option === "--local-landing"));
const base = new URL(site);
const renderer = process.env.DUXEL_RENDERER || "webgpu";
const cases = [
    [1440, 1, "ko"], [1028, 1.25, "ko"], [780, 1.25, "en"],
    [390, 2, "ko"], [320, 2, "en"], [360, 3, "ko", 844]
];
fs.mkdirSync(output);

async function verify(browser, width, deviceScaleFactor, lang, rotate) {
    const viewport = { width, height: 900 };
    const mobile = width <= 480;
    const context = await browser.newContext({
        locale: lang, viewport, deviceScaleFactor, hasTouch: mobile, isMobile: mobile, reducedMotion: "reduce"
    });
    const page = await context.newPage();
    const id = [width, deviceScaleFactor, lang, renderer].join("-");
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    // Keep one real request pending. The poster must stand on its own for a cold load.
    let resume;
    const waiting = new Promise(resolve => { resume = resolve; });
    try {
        if (option === "--local-landing") {
            const src = path.resolve(__dirname, "../Website");
            for (const name of ["index.html", "site.css", "site.js", "windmill-poster.js", "windmill.png"]) {
                const url = new URL(name === "index.html" ? "./" : name, base);
                await page.route(u => u.origin === base.origin && u.pathname === url.pathname,
                    route => route.fulfill({ path: path.join(src, name) }));
            }
        }
        const wasm = url => url.origin === base.origin && url.pathname.endsWith("/_framework/dotnet.native.wasm");
        await page.route(wasm, async route => { await waiting; await route.continue(); });
        const loading = page.waitForRequest(request => wasm(new URL(request.url())));
        const url = new URL(base);
        url.searchParams.set("renderer", renderer);
        url.searchParams.set("lang", lang);
        await Promise.all([page.goto(url.href, { waitUntil: "domcontentloaded" }), loading]);
        await page.evaluate(() => document.fonts.ready);
        const scene = page.locator("#scene");
        const capture = async phase => (await scene.screenshot({
            path: path.join(output, id + "-" + phase + ".png"), scale: "device"
        })).toString("base64");
        if (rotate) {
            await capture("portrait");
            await page.setViewportSize({ width: rotate, height: width });
        }
        const view = await scene.boundingBox();
        const frozen = await capture("poster");
        assert.equal(await page.locator("#scene.ready").count(), 0);
        assert.equal(await page.locator("#motion").isDisabled(), true);
        resume();
        await page.locator("#scene.ready").waitFor();
        const live = await capture("first");
        const result = await page.evaluate(comparePixels, { frozen, live, view });
        console.log(id, JSON.stringify(result));
        assert.equal(await scene.locator("canvas").count(), 0, "Release the poster after the first frame");
        assert.equal(await page.locator("#backend").textContent(), renderer === "webgpu" ? "WebGPU" : "WebGL 2");
        const clockExpected = view.width * 112 / view.height > 165;
        assert(result.clock.every(n => clockExpected ? n > 2250 : n < 200), id + " clock cropped");
        assert.deepEqual(result.gaps, [0, 0], id + " one-pixel gaps in adjacent blocks");
        // Antialiasing differs on rotated sails and text. A cropped or shifted scene fails this limit.
        assert(result.changed < .075 && result.mae < 4, id + " poster does not match WindmillScene");
        assert.deepEqual(errors, []);
        const night = page.locator('[data-hour="21"]');
        await night.click();
        assert.equal(await night.getAttribute("aria-pressed"), "true");
        assert.equal(await page.locator("#motion").isEnabled(), true);
        return { id, ...result };
    } finally {
        resume();
        await context.close();
    }
}

function comparePixels({ frozen, live, view }) {
    async function frame(encoded) {
        const raw = Uint8Array.from(atob(encoded), c => c.charCodeAt(0));
        const image = await createImageBitmap(new Blob([raw], { type: "image/png" }));
        const { width, height } = image;
        const ctx = new OffscreenCanvas(width, height).getContext("2d");
        ctx.drawImage(image, 0, 0);
        image.close();
        const { data } = ctx.getImageData(0, 0, width, height);
        const sx = width / view.width, sy = height / view.height;
        const count = (left, top, right, bottom, test) => {
            let n = 0;
            for (let y = Math.floor(top * sy); y < bottom * sy; y++)
                for (let x = Math.ceil(left * sx); x < right * sx; x++)
                    if (test((y * width + x) * 4)) n++;
            return n;
        };
        const clock = count(19, 19, 119, 47, i => data[i] < 70 && data[i+1] < 88 && data[i+2] < 95) / (sx * sy);
        const ridge = i => (data[i] === 168 && data[i+1] === 132 && data[i+2] === 154)
            || (data[i] === 113 && data[i+1] === 110 && data[i+2] === 137);
        const gaps = count(2, .4 * view.height, view.width - 4, .6 * view.height,
            i => !ridge(i) && ridge(i-4) && ridge(i+4) && data[i-4] === data[i+4]);
        return { data, clock: Math.round(clock), gaps };
    }
    return Promise.all([frame(frozen), frame(live)]).then(([a, b]) => {
        if (a.data.length !== b.data.length) throw Error("The preview dimensions changed on startup");
        let changed = 0, sum = 0;
        const pixels = b.data.length / 4;
        for (let i = 0; i < b.data.length; i += 4) {
            const distance = Math.abs(a.data[i] - b.data[i]) + Math.abs(a.data[i + 1] - b.data[i + 1]) +
                Math.abs(a.data[i + 2] - b.data[i + 2]);
            if (distance > 60) changed++;
            sum += distance;
        }
        return { clock: [a.clock, b.clock], gaps: [a.gaps, b.gaps], changed: changed / pixels, mae: sum / (3 * pixels) };
    });
}

(async () => {
    const browser = await chromium.launch({ channel: process.env.DUXEL_BROWSER || "chrome", headless: true });
    try {
        const results = [];
        for (const test of cases)
            results.push(await verify(browser, ...test));
        fs.writeFileSync(path.join(output, "results.json"), JSON.stringify(results, null, 2));
    } finally {
        await browser.close();
    }
})().catch(error => { console.error(error); process.exitCode = 1; });
