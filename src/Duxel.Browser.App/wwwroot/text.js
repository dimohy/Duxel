// Only embedded images and fonts are decoded. Rendering never fetches an arbitrary file name.
export function createTextServices() {
    const surface = document.createElement("canvas");
    const ctx = surface.getContext("2d", { willReadFrequently: true });
    const fonts = new Map(), images = new Map();
    const graphemes = new Intl.Segmenter(undefined, { granularity: "grapheme" });
    const measures = new Map();
    let face = "", style = "";

    async function loadAsset(path, bytes) {
        if (/\.(otf|ttf|woff2)$/i.test(path)) {
            const family = "DuxelFont" + fonts.size;
            const font = await new FontFace(family, bytes.slice()).load();
            document.fonts.add(font);
            fonts.set(path, family);
            return;
        }
        const image = new Image();
        const uri = URL.createObjectURL(new Blob([bytes.slice()]));
        try {
            image.src = uri;
            await image.decode();
            images.set(path, image);
        } finally {
            URL.revokeObjectURL(uri);
        }
    }

    function resize(w, h) {
        if (surface.width >= w && surface.height >= h) return;
        surface.width = Math.max(w, surface.width);
        surface.height = Math.max(h, surface.height);
        face = style = "";
    }

    function configure(font, size, spacing, rtl) {
        const key = [font, size, spacing, rtl].join("|");
        if (key === style) return;
        style = key;
        const [path, ...variants] = font.split(":");
        const weight = variants.findLast(v => /^\d+$/.test(v)) || 400;
        const italic = variants.includes("italic") ? "italic " : "";
        const family = fonts.get(path) ?? (path === "mono" ? 'Consolas, "Cascadia Mono", monospace, GalleryCJK' :
            'system-ui, "Segoe UI", "Malgun Gothic", GalleryCJK, sans-serif');
        const fallback = Array.from(fonts.values()).join(",");
        face = italic + weight + " " + size + "px " + family + (fallback ? "," + fallback : "");
        ctx.font = face;
        ctx.textAlign = "left";
        ctx.textBaseline = "alphabetic";
        ctx.direction = rtl ? "rtl" : "ltr";
        ctx.letterSpacing = spacing + "px";
        ctx.fillStyle = "#fff";
    }

    function metrics(font, size, text, spacing, rtl) {
        configure(font, size, spacing, rtl);
        const m = ctx.measureText(text);
        const ascent = Math.ceil(m.fontBoundingBoxAscent || size);
        const descent = Math.ceil(m.fontBoundingBoxDescent || size * .25);
        const baseline = Math.max(ascent, Math.ceil(m.actualBoundingBoxAscent));
        const x = Math.min(0, Math.floor(-m.actualBoundingBoxLeft));
        const width = Math.max(1, Math.ceil(Math.max(m.width, m.actualBoundingBoxRight)) - x);
        const height = baseline + Math.max(descent, Math.ceil(m.actualBoundingBoxDescent));
        return [width, height, baseline, ascent, m.width, x, descent];
    }

    function coverage(font, size, text, spacing, rtl, w, h, baseline, offset) {
        resize(w, h);
        configure(font, size, spacing, rtl);
        ctx.clearRect(0, 0, w, h);
        ctx.fillText(text, offset, baseline);
        return new Uint8Array(ctx.getImageData(0, 0, w, h).data.buffer);
    }

    // Retain UTF-16 boundaries. Avoid measuring every prefix of a long source line.
    function advances(font, size, text, spacing, rtl) {
        configure(font, size, spacing, rtl);
        const result = new Array(text.length).fill(0);
        let sum = 0;
        for (const {segment, index} of graphemes.segment(text)) {
            if (segment.includes("\n") || segment.includes("\r")) continue;
            const key = style + "|" + segment;
            let width = measures.get(key);
            if (width === undefined) {
                width = ctx.measureText(segment).width;
                if (measures.size >= 8192) measures.clear();
                measures.set(key, width);
            }
            result[index + segment.length - 1] = Math.max(0, width);
            sum += Math.max(0, width);
        }
        if (sum > 0 && !/[\r\n]/.test(text)) {
            const factor = ctx.measureText(text).width / sum;
            for (let i = 0; i < result.length; ++i) result[i] *= factor;
        }
        return result;
    }

    function imagePixels(path) {
        const image = images.get(path);
        const w = image.naturalWidth, h = image.naturalHeight;
        resize(w, h);
        ctx.clearRect(0, 0, w, h);
        ctx.drawImage(image, 0, 0);
        return new Uint8Array(ctx.getImageData(0, 0, w, h).data.buffer);
    }
    return { loadAsset, imagePixels, imageDimension: (path, height) =>
        images.get(path)?.[height ? "naturalHeight" : "naturalWidth"] ?? 0,
        text: { metrics, coverage, advances } };
}
