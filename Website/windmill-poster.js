// Static, responsive first frame of WindmillScene at 17:00. No animation or game loop.
// Test-GalleryWebsite compares this poster with the actual C# frame before publication.
function paint(canvas, frame) {
    const width = frame.clientWidth, height = frame.clientHeight;
    if (!width || !height) return;
    const ratio = window.devicePixelRatio || 1;
    canvas.width = Math.round(width * ratio);
    canvas.height = Math.round(height * ratio);
    const ctx = canvas.getContext("2d", { alpha: false });
    if (!ctx) return;
    const scale = Math.max(184, Math.min(332, width * .31)) * ratio / 112;
    const w = width * ratio / scale;
    const snap = x => Math.round(x * scale);

    // Round the two edges, never the width. Adjacent blocks then share a physical pixel boundary.
    function box(x, y, b, h, fill) {
        ctx.fillStyle = fill;
        ctx.fillRect(snap(x), snap(y), snap(x + b) - snap(x), snap(y + h) - snap(y));
    }
    function disc(x, y, r, fill) {
        ctx.fillStyle = fill;
        ctx.beginPath();
        ctx.arc(x * scale, y * scale, r * scale, 0, Math.PI * 2);
        ctx.fill();
    }
    function fade(y, bottom, topColor, bottomColor) {
        const gradient = ctx.createLinearGradient(0, y * scale, 0, bottom * scale);
        gradient.addColorStop(0, topColor);
        gradient.addColorStop(1, bottomColor);
        ctx.fillStyle = gradient;
        ctx.fillRect(0, snap(y), canvas.width, canvas.height - snap(y));
    }
    const light = "#fff6b9", sun = .298 * w;
    fade(0, 62, "#6f7fcd", "#f8d094");
    disc(sun, 33.25, 18, "#ffe3961b");
    disc(sun, 33.25, 14, "#fff4bf2e");
    disc(sun, 33.25, 10, light);
    for (let i = 0; i < 6; i++) {
        const x = w * (.08 + .21 * i) % (w + 68) - 34, y = 10 + i * 17 % 33;
        const b = i % 2 ? 43 : 28, cloud = "#ffe2c9";
        box(x, y + 5, b, 3, "#e7aca2");
        box(x + 2, y + 2, b - 6, 4, cloud);
        box(x + 8, y - 1, b * .43, 4, cloud);
        box(x + b * .44, y - 4, 9, 8, cloud);
        box(x + b + 3, y + 6, 5, 1, cloud);
    }
    ctx.save();
    ctx.scale(scale, scale);
    ctx.strokeStyle = "#684965";
    ctx.lineWidth = .8;
    for (let i = 0; i < 3; i++) {
        const x = .42 * w + i * 8, y = 20 + i % 2 * 5 - i * 3, wing = 1.5 * Math.sin(i) + 1;
        ctx.beginPath();
        ctx.moveTo(x - 3, y - wing);
        ctx.lineTo(x, y);
        ctx.lineTo(x + 3, y - wing);
        ctx.stroke();
    }
    ctx.restore();
    for (let x = 0; x < w; x += 3) {
        const m = Math.round(53 + 6 * Math.sin(x * .053) + 3 * Math.sin(x * .166) + 1.3 * Math.sin(x * .279));
        const v = Math.round(62 + 4 * Math.cos(x * .091) - 3 * Math.sin(x * .018));
        box(x, m, 3, 73 - m, "#a8849a");
        box(x, v, 3, 74 - v, "#716e89");
        box(x, 68 + x * 7 % 4, 3, 7, "#3a6b6e");
    }
    fade(73, 112, "#59a9ae", "#226d83");
    const ripple = "#f4e0b2";
    for (let i = 0; i < 58; i++) box(i * 77.3 % w, 75 + i * 17 % 36, 2 + i % 8, .55, ripple);
    for (let i = 0; i < 12; i++) box(sun - 5 + Math.sin(i) * 3, 75 + i * 2, 10 - i * .57, .9, light);

    const soil = "#814140", turf = "#5c8e48", pine = "#255b4e", leaf = "#34775c", wood = "#603437";
    const roof = "#cc3e36", tile = "#fe6b3e", wall = "#ffdea3", side = "#cd855e", lamp = "#ffd353";
    const mill = w * .676;
    for (let x = 0; x < w; x += 2) {
        if (x > w * .235 && x < w * .445) continue;
        let y = 90 + Math.round(3 * Math.cos(x * .035) + 2 * Math.sin(x * .09));
        if (x < w * .235) y -= 4;
        if (x > w * .45) box(x, 70, 2, y - 78, turf);
        if (x > w * .445 && x < w * .5) y -= 6;
        box(x, y - 14, 2, 14, turf);
        box(x, y - 4, 2, 6, soil);
        box(x, y - 10, 2, 6, "#c6b249");
        box(x, y - 5, 2, 3, turf);
    }
    function fir(x, y, size) {
        box(x - size, y - 9 * size, 2 * size, 9 * size, wood);
        for (let k = 0; k < 3; k++) {
            const b = (6 - k) * size, top = y - (5 + k * 5) * size;
            box(x - b, top - 4 * size, b * 2, 5 * size, pine);
            box(x - b + 2 * size, top - 6 * size, b * 2 - 4 * size, 3 * size, pine);
            box(x - b, top - 4 * size, b - 1, 4 * size, leaf);
        }
        box(x - size, y - 23 * size, 2 * size, 4 * size, leaf);
    }
    function cottage(x, y) {
        box(x, y - 12, 25, 12, side);
        box(x, y - 12, 15, 12, wall);
        box(x + 17, y - 24, 4, 9, wood);
        box(x - 2, y - 14, 29, 3, wood);
        for (let i = 0; i < 4; i++) box(x + i * 1.6 - 2, y - 15 - i * 2, 29 - i * 3.2, 2, i === 3 ? tile : roof);
        box(x + 5, y - 7, 5, 7, wood);
        box(x + 18, y - 8, 4, 5, wood);
        box(x + 18, y - 8, 3, 4, lamp);
    }
    fir(mill + 53, 76, 1.4);
    fir(mill + 68, 79, 1.8);
    fir(mill - 54, 77, 1.2);
    fir(mill - 44, 76, .9);
    if (w > 208) {
        fir(5, 74, 1.6);
        fir(17, 75, 1.1);
        cottage(w * .11, 76);
        fir(w * .21, 78, .78);
        cottage(mill + 26, 78);
    }

    const boat = w * .313;
    box(boat - 11, 93, 22, 2, wood);
    box(boat - 9, 95, 18, 2, roof);
    box(boat, 74, 1, 19, wood);
    ctx.save();
    ctx.scale(scale, scale);
    for (const [edge, tip, base, fill] of [[-1, 76, -10, wall], [2, 79, 9, tile]]) {
        ctx.fillStyle = fill;
        ctx.beginPath();
        ctx.moveTo(boat + edge, tip);
        ctx.lineTo(boat + edge, 91);
        ctx.lineTo(boat + base, 91);
        ctx.fill();
    }
    ctx.restore();
    box(boat + 1, 73, 5, 2, tile);
    box(boat - 14, 98, 22, 1, ripple);

    box(mill - 20, 73, 42, 6, soil);
    for (let i = 0; i < 5; i++) {
        const y = 68 - i * 8;
        box(mill - 18 + i, y, 36 - i * 2, 8, wall);
        box(mill + 8, y, 10 - i, 8, side);
        box(mill - 18 + i, y, 2, 8, side);
        box(mill - 13 + i * 3, y + 3, 3, 1, side);
    }
    box(mill - 19, 55, 38, 3, wood);
    box(mill - 17, 52, 34, 1, wood);
    for (let i = -4; i <= 4; i++) box(mill + i * 4, 51, 1, 5, wood);
    box(mill - 19, 34, 38, 3, wood);
    for (let i = 0; i < 8; i++) {
        box(mill - 20 + i * 2, 32 - i * 2, 40 - i * 4, 2, roof);
        box(mill - 20 + i * 2, 32 - i * 2, 11 - i, 2, tile);
        box(mill + 10 - i, 32 - i * 2, 10 - i, 2, soil);
    }
    box(mill - 1, 9, 2, 10, wood);
    box(mill + 1, 9, 9, 5, tile);
    box(mill + 8, 10, 6, 3, roof);
    box(mill - 5, 64, 10, 12, wood);
    box(mill - 3, 62, 6, 3, wood);
    box(mill - 3, 65, 6, 10, soil);
    box(mill + 1, 70, 1, 1, light);
    for (const x of [mill - 11, mill + 11]) {
        box(x - 3, 61, 6, 8, wood);
        box(x - 2, 62, 4, 6, lamp);
        box(x - 3, 64, 6, 1, wood);
        box(x, 61, 1, 7, wood);
    }
    ctx.save();
    ctx.scale(scale, scale);
    ctx.translate(mill, 43);
    ctx.rotate(.65);
    for (let i = 0; i < 4; i++) {
        ctx.fillStyle = wood;
        ctx.fillRect(0, -1.4, 40, 2.8);
        ctx.fillRect(12, 1, 27, 9);
        ctx.fillStyle = wall;
        ctx.fillRect(13, 1, 25, 8);
        ctx.fillStyle = side;
        ctx.fillRect(14, 1, 23, 1);
        for (let j = 1; j <= 4; j++) ctx.fillRect(12 + 5 * j, 1, 1, 8);
        ctx.fillStyle = tile;
        ctx.fillRect(36, 1, 2, 8);
        ctx.rotate(Math.PI / 2);
    }
    ctx.restore();
    disc(mill, 43, 5, wood);
    disc(mill, 43, 3, tile);
    disc(mill, 43, 1.4, light);
    for (const x of [mill - 58, mill + 18]) {
        box(x, 79, 36, 2, side);
        for (let i = 0; i <= 4; i++) {
            box(x + i * 9, 76, 2, 7, wood);
            box(x + i * 9, 76, 2, 1, wall);
        }
    }
    for (let x = 0; x < w; x += 2) {
        const y = 104 + Math.round(7 * Math.sin(3.6 * x / w));
        box(x, y, 2, 112 - y, pine);
        box(x, y - 1, 2, 3, turf);
        if (x % 6) continue;
        const h = x * 17 % 7 + 2;
        box(x, y - h, 1, h, leaf);
        box(x - 1, y - h, 3, 2, x % 4 ? light : tile);
    }
    fir(0, 107, 2.2);
    fir(13, 106, 1.3);
    fir(w - 18, 100, 1.5);
    fir(w - 3, 103, 2.4);
    if (w > 165) {
        // WindmillScene leaves four pixels between the clock and the sun.
        const compact = (sun - 10) * scale / ratio < 16 + 106 + 4;
        ctx.scale(ratio, ratio);
        ctx.fillStyle = "#102530dc";
        ctx.beginPath();
        ctx.roundRect(compact ? 8 : 16, 16, compact ? 52 : 106, 34, 9);
        ctx.fill();
        if (!compact) {
            ctx.fillStyle = light;
            ctx.beginPath();
            ctx.arc(34, 33, 6, 0, Math.PI * 2);
            ctx.fill();
        }
        ctx.fillStyle = "#fffff0";
        ctx.textAlign = "center";
        ctx.textBaseline = "middle";
        ctx.font = "16px Arial, sans-serif";
        ctx.fillText("17:00", compact ? 34 : 78, 34);
    }
}

const canvas = document.querySelector("#scene canvas");
const frame = document.querySelector("#scene iframe");
const observer = new ResizeObserver(() => {
    if (canvas.isConnected) paint(canvas, frame);
    else observer.disconnect();
});
observer.observe(canvas);
