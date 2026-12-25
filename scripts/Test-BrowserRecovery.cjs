// node scripts/Test-BrowserRecovery.cjs path/to/wwwroot new-artifact-folder
// Breaks a running page from outside and checks that it continues, reloads or offers a restart.
// Works with public output. All fault injection stays in this runner.
const { strict: assert } = require("node:assert");
const { once } = require("node:events");
const fs = require("node:fs");
const http = require("node:http");
const path = require("node:path");
const { chromium } = require("playwright-core");

const root = path.resolve(process.argv[2]);
const output = path.resolve(process.argv[3]);
const channel = process.env.DUXEL_BROWSER || "chrome";
const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".wasm": "application/wasm", ".css": "text/css" };

const server = http.createServer((req, res) => {
    const name = new URL(req.url, "http://localhost").pathname.slice("/demo/".length) || "index.html";
    const file = path.resolve(root, name);
    if (!file.startsWith(root + path.sep) || !fs.statSync(file, { throwIfNoEntry: false })?.isFile())
        return res.writeHead(404).end();
    const compressed = fs.existsSync(file + ".br");
    res.writeHead(200, {
        "Content-Type": types[path.extname(file)] || "application/octet-stream", "Cache-Control": "max-age=600",
        ...(compressed ? { "Content-Encoding": "br" } : {})
    });
    fs.createReadStream(compressed ? file + ".br" : file).pipe(res);
});

// Runs before the page's own scripts. It keeps the live device and context reachable for a test.
function instrument() {
    const faults = globalThis.faults = { throwing: 0, thrown: 0, reported: 0 };
    // Composing a frame measures text through Canvas 2D. An exception here reaches the app as a managed exception.
    const { prototype } = CanvasRenderingContext2D;
    for (const name of ["measureText", "fillText"]) {
        const original = prototype[name];
        prototype[name] = function (...args) {
            if (faults.throwing > 0) { faults.throwing--; faults.thrown++; throw new Error("Injected frame error"); }
            return original.apply(this, args);
        };
    }
    if (globalThis.GPUAdapter) {
        const request = GPUAdapter.prototype.requestDevice;
        GPUAdapter.prototype.requestDevice = async function (...args) {
            const device = faults.device = await request.apply(this, args);
            device.addEventListener("uncapturederror", () => faults.reported++);
            // device.destroy() reports an intentional shutdown. A driver reset reports another reason.
            const actual = device.lost;
            Object.defineProperty(device, "lost", { value: Promise.race([actual, new Promise(resolve => faults.loseDevice = resolve)]) });
            return device;
        };
    }
    const context = HTMLCanvasElement.prototype.getContext;
    HTMLCanvasElement.prototype.getContext = function (type, ...args) {
        const result = context.call(this, type, ...args);
        if (type === "webgl2" && this.id === "duxel" && !faults.gl) {
            faults.gl = result;
            const getError = result.getError;
            result.getError = function () { const error = getError.call(this); if (error) faults.reported++; return error; };
        }
        return result;
    };
}

const lose = page => page.evaluate(() => {
    if (duxel.stats.renderer.backend === "webgpu") faults.loseDevice({ reason: "unknown", message: "Injected loss" });
    else faults.gl.getExtension("WEBGL_lose_context").loseContext();
});
const invalid = page => page.evaluate(() => {
    if (duxel.stats.renderer.backend === "webgpu") {
        faults.device.createBuffer({ size: 4, usage: GPUBufferUsage.MAP_READ | GPUBufferUsage.STORAGE });
        faults.device.queue.submit([]);
    } else faults.gl.enable(0xbad);
});
// Move over the menu and back. Each stop draws a hover state.
async function hover(page) {
    await page.mouse.move(120, 420);
    await page.waitForTimeout(120);
    await page.mouse.move(120, 520);
    await page.waitForTimeout(120);
}
const state = page => page.evaluate(() => {
    const status = document.querySelector("#status");
    return { reported: window.faults?.reported, thrown: window.faults?.thrown, kind: status.dataset.state, frames: window.duxel?.stats?.frames, hidden: status.hidden, text: status.hidden ? "" : status.innerText, reloads: Number(sessionStorage.getItem("test-loads")) - 1 };
});
async function ready(page) {
    await page.waitForFunction(() => window.duxel?.stats?.frames >= 2 && document.querySelector("#status").hidden, null, { timeout: 60000 });
    await page.waitForTimeout(500);
}
async function advances(page) {
    const before = (await state(page)).frames;
    await page.evaluate(() => duxel.requestFrame());
    await page.waitForFunction(n => duxel.stats.frames > n, before, { timeout: 5000 });
    assert.equal((await state(page)).hidden, true, "Status covers the page");
}
async function reloaded(page, count) {
    await page.waitForFunction(n => Number(sessionStorage.getItem("test-loads")) === n + 1, count, { timeout: 15000 });
    await ready(page);
}

// Fails when the page stops, reloads or shows a message.
async function running(page) {
    await advances(page);
    assert.equal((await state(page)).reloads, 0, "The page reloaded");
}
async function breakPersistently(page) {
    await page.evaluate(() => { faults.throwing = Infinity; });
    await page.setViewportSize({ width: 1100, height: 800 }); // wrap and measure the text again
    await page.mouse.move(700, 400);
    await page.mouse.wheel(0, 600);
}
const status = (page, kind) => page.waitForFunction(kind => {
    const status = document.querySelector("#status");
    return !status.hidden && status.dataset.state === kind;
}, kind, { timeout: 15000 });
const shot = (page, name) => page.screenshot({ path: path.join(output, page.label + "-" + name + ".png") });

const cases = {
    async "one graphics error keeps the page running"(page) {
        await hover(page);
        await page.waitForTimeout(900);
        const before = await page.screenshot();
        await invalid(page);
        await hover(page);
        await page.waitForTimeout(900);
        assert((await state(page)).reported >= 1, "The fault did not reach the page");
        await running(page);
        assert(before.equals(await page.screenshot()), "The picture changed after the error");
    },
    async "one frame exception keeps the page running"(page) {
        await page.evaluate(() => { faults.throwing = 1; });
        await page.setViewportSize({ width: 1100, height: 800 });
        await page.mouse.move(700, 400);
        await page.mouse.wheel(0, 600);
        await page.waitForFunction(() => faults.thrown === 1, null, { timeout: 5000 });
        await page.waitForTimeout(900);
        await running(page);
        await shot(page, "after");
    },
    async "a persistent exception reloads the page"(page) {
        await breakPersistently(page);
        await status(page, "reconnecting");
        assert((await state(page)).thrown >= 5);
        await reloaded(page, 1);
        await advances(page);
    },
    async "a persistent graphics error reloads the page"(page) {
        await page.evaluate(() => {
            // Break every frame that draws.
            const { device, gl } = faults;
            if (duxel.stats.renderer.backend === "webgpu") {
                const submit = device.queue.submit;
                device.queue.submit = function (commands) {
                    submit.call(this, commands);
                    device.createBuffer({ size: 4, usage: GPUBufferUsage.MAP_READ | GPUBufferUsage.STORAGE });
                    submit.call(this, []);
                };
            } else {
                const bind = gl.bindVertexArray;
                gl.bindVertexArray = function (array) { bind.call(this, array); gl.enable(0xbad); };
            }
        });
        await hover(page);
        await reloaded(page, 1);
        await advances(page);
    },
    async "a lost device reloads the page"(page) {
        await lose(page);
        await status(page, "reconnecting");
        assert.match((await state(page)).text, /다시 연결하고 있어요/);
        await shot(page, "reconnecting");
        await reloaded(page, 1);
        await advances(page);
    },
    async "a device that something else destroys reloads the page"(page) {
        if (page.renderer !== "webgpu") return;
        await page.evaluate(() => faults.device.destroy());
        await reloaded(page, 1);
        await advances(page);
    },
    async "repeated losses stop at a restart button"(page) {
        for (let i = 1; i <= 2; i++) {
            await lose(page);
            await reloaded(page, i);
        }
        await lose(page);
        await status(page, "stopped");
        await page.waitForTimeout(2500);
        assert.equal((await state(page)).reloads, 2, "The page keeps reloading");
        assert.equal(await page.locator("#status a").count(), page.renderer === "webgpu" ? 1 : 0);
        await shot(page, "stopped");
        await page.locator("#status button").click();
        await reloaded(page, 3);
        await lose(page); // a manual restart allows automatic recovery again
        await reloaded(page, 4);
    },
    async "a hidden page waits for the visitor"(page) {
        const hide = value => page.evaluate(value => {
            Object.defineProperty(document, "hidden", { value, configurable: true });
            document.dispatchEvent(new Event("visibilitychange"));
        }, value);
        await hide(true);
        await lose(page);
        await page.waitForTimeout(2500);
        assert.equal((await state(page)).reloads, 0, "A background page reloaded");
        await hide(false);
        await reloaded(page, 1);
    },
    async "an offline page offers a restart"(page) {
        await page.context().setOffline(true);
        await lose(page);
        await status(page, "stopped");
        await page.context().setOffline(false);
        await page.locator("#status button").click();
        await reloaded(page, 1);
    }
};

// Stops the whole graphics process, so it needs a browser of its own.
const crash = {
    async "a graphics process crash reloads the page"(page) {
        const session = await page.context().browser().newBrowserCDPSession();
        await session.send("Browser.crashGpuProcess").catch(() => {});
        await reloaded(page, 1);
        await advances(page);
        page.recovered = await page.evaluate(() => duxel.stats.renderer.backend);
    }
};

async function run() {
    fs.mkdirSync(output, { recursive: true });
    server.listen(0, "127.0.0.1");
    await once(server, "listening");
    const base = `http://127.0.0.1:${server.address().port}/demo/?lang=ko`;
    const browser = await chromium.launch({ channel });
    console.log(channel, browser.version());
    let failed = 0;
    async function check(browser, renderer, name, test) {
        const context = await browser.newContext({ viewport: { width: 1280, height: 900 }, locale: "ko-KR" });
        const page = await context.newPage();
        page.renderer = renderer;
        page.label = renderer + "-" + name.replaceAll(" ", "-");
        const log = [];
        page.on("console", m => log.push(m.type() + " " + m.text()));
        page.on("pageerror", e => log.push("pageerror " + e.message));
        await context.addInitScript(instrument);
        await context.addInitScript(() => sessionStorage.setItem("test-loads", Number(sessionStorage.getItem("test-loads")) + 1));
        try {
            await page.goto(base + (renderer === "webgl2" ? "&renderer=webgl2" : ""));
            await ready(page);
            assert.equal(await page.evaluate(() => duxel.stats.renderer.backend), renderer);
            await test(page);
            console.log("pass", renderer, name, page.recovered ? "with " + page.recovered : "");
        } catch (error) {
            failed++;
            console.log("FAIL", renderer, name, "-", error.message.split("\n")[0], JSON.stringify(await state(page).catch(() => null)));
            await shot(page, "failed").catch(() => {});
        }
        fs.writeFileSync(path.join(output, page.label + ".log"), log.join("\n"));
        await context.close();
    }
    const queue = ["webgpu", "webgl2"].flatMap(renderer => Object.entries(cases).map(([name, test]) => [browser, renderer, name, test]));
    const workers = Array.from({ length: 4 }, async () => {
        while (queue.length) await check(...queue.shift());
    });
    await Promise.all([...workers, ...["webgpu", "webgl2"].map(async renderer => {
        const own = await chromium.launch({ channel });
        for (const [name, test] of Object.entries(crash)) await check(own, renderer, name, test);
        await own.close();
    })]);
    await browser.close();
    if (failed) throw new Error(failed + " recovery checks failed");
}
run().catch(e => { console.error(e.message); process.exitCode = 1; }).finally(() => server.close());
