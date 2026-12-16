const query = new URLSearchParams(location.search);
const lang = query.get("lang") || (navigator.language.startsWith("ko") ? "ko" : "en");
const english = lang === "en";
const locale = english ? "en" : "ko";
const $ = selector => document.querySelector(selector);

function localize() {
    document.documentElement.lang = locale;
    if (english) {
        document.title = "Duxel · C# UI for desktop and web";
        for (const el of document.querySelectorAll("[data-en]")) el.textContent = el.dataset.en;
        for (const el of document.querySelectorAll("[data-en-title]")) el.title = el.dataset.enTitle;
        for (const link of document.querySelectorAll('a[href$=".ko.md"]')) link.href = link.href.replace(".ko.md", ".md");
        for (const image of document.querySelectorAll('img[src$=".ko.png"]')) image.src = image.src.replace(".ko.png", ".en.png");
        $(".lang").textContent = "한국어";
        $(".lang").hreflang = "ko";
    }
    const next = new URL(location.href);
    next.searchParams.set("lang", english ? "ko" : "en");
    $(".lang").href = next.href;
    for (const link of document.querySelectorAll('a[href^="gallery/"]')) {
        const url = new URL(link.href);
        url.searchParams.set("lang", locale);
        if (query.get("renderer") === "webgl2") url.searchParams.set("renderer", "webgl2");
        link.href = url.href;
    }
}

localize();
const frame = $("iframe");
const pause = $("#motion");
const wind = $("input");
const timeButtons = document.querySelectorAll("[data-hour]");
const reduced = matchMedia("(prefers-reduced-motion: reduce)");
let paused = reduced.matches;
let hour = 17;
let visible = true;

function update() {
    const playing = !paused && Number(wind.value) > 0;
    pause.title = playing ? (english ? "Pause" : "일시 정지") : (english ? "Play" : "재생");
    pause.setAttribute("aria-label", pause.title);
    pause.querySelector("use").setAttribute("href", playing ? "#pause" : "#play");
    wind.setAttribute("aria-valuetext", wind.value + " m/s");
    for (const button of timeButtons) button.setAttribute("aria-pressed", Number(button.dataset.hour) === hour);
    frame.contentWindow?.windmill?.(hour, playing && visible ? Number(wind.value) : 0);
}

for (const button of timeButtons) button.addEventListener("click", () => {
    hour = Number(button.dataset.hour);
    update();
});
wind.addEventListener("input", () => { paused = false; update(); });
pause.addEventListener("click", () => {
    if (Number(wind.value) === 0) { wind.value = 6; paused = false; }
    else paused = !paused;
    update();
});
reduced.addEventListener("change", () => { if (reduced.matches) { paused = true; update(); } });
new IntersectionObserver(([entry]) => {
    visible = entry.isIntersecting;
    update();
}).observe(frame);

// Swap on the first live frame. A cross-fade here ghosts the moving sails.
window.addEventListener("message", event => {
    if (event.origin !== location.origin || event.source !== frame.contentWindow || event.data !== "duxel-windmill") return;
    const runtime = frame.contentWindow.duxel;
    const firstFrame = () => {
        if (runtime.stats.frames < 1) {
            if (!frame.contentDocument.querySelector("#status").hidden && !frame.contentDocument.querySelector("progress")) return;
            requestAnimationFrame(firstFrame);
            return;
        }
        $("#backend").textContent = runtime.stats.renderer.backend === "webgpu" ? "WebGPU" : "WebGL 2";
        for (const control of document.querySelectorAll(".controls :disabled")) control.disabled = false;
        $("#scene").classList.add("ready");
        $("#scene canvas")?.remove();
        update();
    };
    firstFrame();
});
const url = new URL($(".cta").href);
url.searchParams.set("demo", "windmill");
frame.src = url.href;
