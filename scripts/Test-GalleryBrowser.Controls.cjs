// Run from Test-GalleryBrowser with the instrumented local Gallery.
const assert = require("node:assert/strict");

async function navigation(page) {
    // Real address-bar focus is controlled by the browser UI. Check both cancellation
    // and delivery to the app, including keyup after the modifier is released.
    const result = await page.evaluate(async () => {
        const input = await import("./duxel/input.js");
        const canvas = document.createElement("canvas");
        canvas.tabIndex = 0;
        document.body.appendChild(canvas);
        const abort = new AbortController();
        const log = [];
        let captures = 0;
        canvas.setPointerCapture = () => captures++;
        const host = {
            Key: (...args) => log.push(["key", ...args]),
            Pointer: () => log.push(["pointer"]),
            InsertText: text => log.push(["text", text]),
            Compose: text => log.push(["ime", text]),
            Blur() {}
        };
        const bridge = input.connectInput(canvas, host, () => {}, abort.signal, () => {});
        const cancelled = [];
        const press = (key, code, mods = {}) => {
            for (const type of ["keydown", "keyup"]) {
                const event = new KeyboardEvent(type, { key, code, bubbles: true, cancelable: true,
                    ...(type === "keydown" ? mods : {}) });
                if (!document.activeElement.dispatchEvent(event)) cancelled.push([type, code]);
            }
        };
        try {
            canvas.focus();
            for (const editing of [false, true]) {
                bridge.setCursor(0, editing);
                for (const [key, code] of [["d", "KeyD"], ["ArrowLeft", "ArrowLeft"], ["ArrowRight", "ArrowRight"]])
                    press(key, code, { altKey: true });
                for (const code of ["KeyL", "KeyD", "Tab", "PageDown"])
                    press(code, code, { ctrlKey: true });
                press("l", "KeyL", { metaKey: true });
                press("F6", "F6");
                for (const button of [3, 4]) {
                    for (const type of ["pointerdown", "pointerup"]) {
                        const event = new PointerEvent(type, { button, buttons: type === "pointerdown" ? 1 << button : 0,
                            isPrimary: true, pointerType: "mouse", bubbles: true, cancelable: true });
                        if (!canvas.dispatchEvent(event)) cancelled.push([type, button]);
                    }
                }
                if (!canvas.dispatchEvent(new WheelEvent("wheel", { ctrlKey: true, cancelable: true })))
                    cancelled.push(["zoom"]);
            }
            const reserved = log.splice(0);
            const blocked = cancelled.splice(0);
            press("ArrowDown", "ArrowDown", { altKey: true });
            press(" ", "Space", { ctrlKey: true });
            const target = document.activeElement;
            target.dispatchEvent(new CompositionEvent("compositionstart"));
            target.dispatchEvent(new CompositionEvent("compositionupdate", { data: "한" }));
            target.dispatchEvent(new CompositionEvent("compositionend", { data: "한" }));
            target.dispatchEvent(new InputEvent("input", { data: "한" }));
            return { reserved, blocked, captures, log };
        } finally {
            abort.abort();
            canvas.remove();
        }
    });
    assert.deepEqual(result.reserved, []);
    assert.deepEqual(result.blocked, []);
    assert.equal(result.captures, 0);
    assert.deepEqual(result.log.map(([kind, value, down]) => [kind, value, down]), [
        ["key", "DownArrow", true], ["key", "DownArrow", false],
        ["key", "Space", true], ["key", "Space", false],
        ["ime", "한", undefined], ["ime", "", undefined], ["text", "한", undefined]
    ]);
}

async function compareScreenshots(page, images) {
    return page.evaluate(async images => {
        const rgba = await Promise.all(images.map(async data => {
            const img = new Image();
            img.src = "data:image/png;base64," + data;
            await img.decode();
            const canvas = document.createElement("canvas");
            canvas.width = img.width;
            canvas.height = img.height;
            const ctx = canvas.getContext("2d");
            ctx.drawImage(img, 0, 0);
            return ctx.getImageData(0, 0, img.width, img.height).data;
        }));
        let changed = 0;
        for (let i = 0; i < rgba[0].length; i += 4)
            if (rgba[0][i] !== rgba[1][i] || rgba[0][i+1] !== rgba[1][i+1] || rgba[0][i+2] !== rgba[1][i+2]) changed++;
        return changed;
    }, images.map(img => img.toString("base64")));
}

module.exports = async function checkBrowserControls(browser, url) {
    const width = 1490, height = 870;
    const page = await browser.newPage({ viewport: { width, height }, locale: "ko-KR" });
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    const click = async name => {
        const hit = await page.evaluate(label => duxel.semantics().find(n => n.name === label), name);
        assert(hit && hit.w > 0, name);
        await page.mouse.click(hit.x + 12, hit.y + hit.h / 2);
        await page.waitForTimeout(300);
    };
    try {
        await page.goto(url);
        await page.waitForFunction(() => window.duxel?.stats?.frames >= 2);
        assert.equal(await page.evaluate(() => gallery.selection()), "가상 목록");
        await navigation(page);
        await click("중간");
        await click("V-Sync");
        await click("이벤트 대기 모드");
        await click("갱신 영역 강조");
        // Without V-Sync several submissions fit into one animation callback.
        // Inspect the host's completed frames, including those with no screen pass.
        await page.evaluate(() => {
            const { stats } = duxel;
            let frame = stats.frames;
            window.samples = [];
            Object.defineProperty(stats, "frames", {
                get: () => frame,
                set(value) {
                    frame = value;
                    const { repaintPixels, repaintRegions } = stats.renderer;
                    let area = 0, boxes = 0;
                    for (const node of document.querySelectorAll("div[aria-hidden=true]")) {
                        if (!node.style.boxShadow) continue;
                        boxes++;
                        // Fractional CSS canvas bounds (for example in Firefox) need
                        // the inverse of the highlight transform before counting pixels.
                        const canvas = document.querySelector("#duxel");
                        const rect = canvas.getBoundingClientRect();
                        const w = Math.round(parseFloat(node.style.width) * canvas.width / rect.width);
                        const h = Math.round(parseFloat(node.style.height) * canvas.height / rect.height);
                        area += w * h;
                    }
                    samples.push({ repaintPixels, repaintRegions, area, boxes });
                }
            });
        });
        const sample = async (action, highlighted = true) => {
            await page.evaluate(() => samples.length = 0);
            await action();
            await page.waitForTimeout(350);
            const frames = await page.evaluate(() => samples.slice());
            assert(frames.length, "Event mode was still active");
            const painted = frames.filter(f => f.repaintPixels);
            for (const f of painted) {
                assert(f.repaintPixels < width * height, "Virtual list repainted the entire window");
                assert.equal(f.area, highlighted ? f.repaintPixels : 0);
                assert.equal(f.boxes, highlighted ? f.repaintRegions : 0);
            }
            return painted.length;
        };
        await page.waitForTimeout(550);
        assert.equal(await sample(async () => {}), 0, "An idle list kept repainting");
        assert(await sample(() => page.mouse.move(830, 510, { steps: 12 })));
        assert(await sample(() => page.mouse.wheel(0, 460)));
        await click("갱신 영역 강조");
        assert(await sample(() => page.mouse.move(810, 620, { steps: 12 }), false));
        await page.mouse.move(4, 4);
        await page.waitForTimeout(650);
        // Exclude the live FPS strip. Returning to the original viewport invalidates
        // the retained surface and redraws the same list from scratch.
        const shot = () => page.screenshot({ clip: { x: 0, y: 55, width, height: height - 55 } });
        const partial = await shot();
        for (const h of [height + 1, height]) {
            await page.evaluate(() => samples.length = 0);
            await page.setViewportSize({ width, height: h });
            await page.waitForFunction(pixels => samples.some(s => s.repaintPixels === pixels), width * h);
        }
        await page.waitForTimeout(350);
        assert.equal(await compareScreenshots(page, [partial, await shot()]), 0, "Stale pixels after scrolling");
        assert.deepEqual(errors, []);
        console.log("Passed browser shortcuts, side buttons, IME and virtual list partial redraw");
    } finally {
        await page.close();
    }
};
