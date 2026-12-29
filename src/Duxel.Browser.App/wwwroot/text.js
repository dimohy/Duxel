// Some 32-bit ICO writers omit the legacy AND mask when the bitmap has its
// own alpha channel. WebKit still expects padded mask rows after the pixels.
function iconBytes(bytes) {
    if (bytes.length < 62) return bytes;
    const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
    if (view.getUint32(0, true) !== 0x00010000 || view.getUint16(4, true) !== 1) return bytes;
    const frame = view.getUint32(18, true);
    const size = view.getUint32(14, true);
    if (frame < 22 || frame + size !== bytes.length || size < 40 || view.getUint32(frame, true) !== 40 ||
        view.getUint16(frame + 14, true) !== 32 || view.getUint32(frame + 16, true) !== 0) return bytes;
    const width = bytes[6] || 256, height = bytes[7] || 256;
    if (view.getInt32(frame + 4, true) !== width || view.getInt32(frame + 8, true) !== height * 2 ||
        size !== 40 + width * height * 4) return bytes;

    const mask = Math.ceil(width / 32) * 4 * height;
    const padded = new Uint8Array(bytes.length + mask);
    padded.set(bytes);
    new DataView(padded.buffer).setUint32(14, size + mask, true);
    return padded;
}

// Only embedded images and fonts are decoded. Rendering never fetches an arbitrary file name.
export function createTextServices(defaultFamily) {
    const surface = document.createElement("canvas");
    const ctx = surface.getContext("2d", { willReadFrequently: true });
    const fonts = new Map(), images = new Map();
    const graphemes = new Intl.Segmenter(undefined, { granularity: "grapheme" });
    const measures = new Map();
    let face = "", style = "";

    async function loadAsset(path, bytes) {
        if (/\.(otf|ttf|woff2)$/i.test(path)) {
            const family = "DuxelFont" + fonts.size;
            // The asset loader registers several fonts concurrently. Reserve the family
            // in manifest order before yielding, including regular and filled icons.
            fonts.set(path, family);
            const font = await new FontFace(family, bytes.slice()).load();
            document.fonts.add(font);
            return;
        }
        const image = new Image();
        const extension = path.slice(path.lastIndexOf(".") + 1).toLowerCase();
        const mime = extension === "ico" ? "image/x-icon" : "image/" + (extension === "jpg" ? "jpeg" : extension);
        const uri = URL.createObjectURL(new Blob([extension === "ico" ? iconBytes(bytes) : bytes], { type: mime }));
        try {
            image.src = uri;
            await image.decode();
            images.set(path, image);
        } catch (error) {
            throw new Error("Failed to decode " + path + ": " + error.message, { cause: error });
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
            defaultFamily || 'system-ui, "Segoe UI", "Malgun Gothic", GalleryCJK, sans-serif');
        const fallback = Array.from(fonts.values()).join(",");
        face = italic + weight + " " + size + "px " + family + (fallback ? "," + fallback : "");
        ctx.font = face;
        ctx.textAlign = "left";
        ctx.textBaseline = "alphabetic";
        ctx.direction = rtl ? "rtl" : "ltr";
        ctx.letterSpacing = spacing + "px";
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

    // Both renderers take only alpha from the mask and tint it at draw time.
    const maskTones = ["#000", "#242424", "#494949", "#6d6d6d", "#929292", "#b6b6b6", "#dbdbdb", "#fff"];
    function coverage(font, size, text, spacing, rtl, w, h, baseline, offset, tone = 7) {
        resize(w, h);
        configure(font, size, spacing, rtl);
        ctx.fillStyle = maskTones[tone];
        ctx.clearRect(0, 0, w, h);
        ctx.fillText(text, offset, baseline);
        return new Uint8Array(ctx.getImageData(0, 0, w, h).data.buffer);
    }

    // Retain UTF-16 boundaries. Avoid measuring every prefix of a long source line.
    function advances(font, size, text, spacing, rtl, hinted) {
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
        const factor = sum > 0 && !/[\r\n]/.test(text) ? ctx.measureText(text).width / sum : 1;
        // Static paragraphs snap the glyph advance on desktop. Keep tracking
        // and the shaping adjustment fractional, including kerning.
        for (let i = 0; i < result.length; ++i) {
            const width = result[i];
            if (width === 0) continue;
            const natural = width - spacing;
            const delta = hinted ? Math.round(natural) - natural : 0;
            result[i] = Math.max(0, width * factor + delta);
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
