// node scripts/Test-BrowserStart.cjs path/to/wwwroot
// Checks that a first visit requests every file once and that a reload after an update takes no file from the old version.
// DUXEL_BROWSER selects an installed browser. With DUXEL_BROWSER=webkit, set DUXEL_BROWSER_PATH to Playwright's WebKit.
const http = require("node:http");
const fs = require("node:fs");
const path = require("node:path");
const { once } = require("node:events");
const { chromium, webkit } = require("playwright-core");

const root = path.resolve(process.argv[2]);
const channel = process.env.DUXEL_BROWSER || "chrome";
const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".wasm": "application/wasm", ".css": "text/css" };
let version = 1, requests = [];

const server = http.createServer((request, response) => {
    const name = new URL(request.url, "http://localhost").pathname.slice(1) || "index.html";
    const file = path.join(root, name);
    if (!file.startsWith(root + path.sep) || !fs.statSync(file, { throwIfNoEntry: false })?.isFile())
        return response.writeHead(404).end();
    const compressed = fs.existsSync(file + ".br"), tag = `"${version}"`;
    requests.push(name);
    const headers = {
        "Content-Type": types[path.extname(file)] || "application/octet-stream", "Cache-Control": "no-cache", ETag: tag,
        ...(compressed ? { "Content-Encoding": "br" } : {})
    };
    if (request.headers["if-none-match"] === tag) return response.writeHead(304, headers).end();
    response.writeHead(200, headers);
    fs.createReadStream(compressed ? file + ".br" : file).pipe(response);
});

function report(name, wrong) {
    console.log(wrong.length ? "FAIL" : "pass", channel, name, wrong.length ? `- ${wrong.length} files: ${wrong.slice(0, 5).join(", ")}` : "");
    if (wrong.length) process.exitCode = 1;
}

(async () => {
    server.listen(0, "127.0.0.1");
    await once(server, "listening");
    const options = process.env.DUXEL_BROWSER_PATH ? { executablePath: process.env.DUXEL_BROWSER_PATH } : { channel };
    const browser = await (channel === "webkit" ? webkit : chromium).launch(options);
    try {
        const page = await browser.newPage();
        const ready = () => page.waitForFunction(() => document.querySelector("canvas")?.dataset.ready === "true", null, { timeout: 60000 });
        await page.goto(`http://127.0.0.1:${server.address().port}/?renderer=webgl2`);
        await ready();
        await page.waitForTimeout(500);
        const files = [...new Set(requests)];
        for (const name of ["_framework/dotnet.native.wasm", "_framework/duxel.assets", "_framework/icudt.dat", "duxel/duxel.js"])
            if (!files.includes(name)) report("the start loads " + name, [name]);
        report(`a first visit requests ${files.length} files once`, files.filter(name => requests.indexOf(name) !== requests.lastIndexOf(name)));

        version = 2;
        requests = [];
        await page.evaluate(() => { delete document.querySelector("canvas").dataset.ready; setTimeout(() => location.reload(), 0); });
        await page.waitForTimeout(500);
        await ready();
        await page.waitForTimeout(500);
        report("a reload asks for the new version of every file", files.filter(name => !requests.includes(name)));
    } finally {
        await browser.close();
        server.close();
    }
})().catch(error => { console.error(error.message); process.exitCode = 1; server.close(); });
