// Only the script codes consumed by MaterialLineBreaks are needed here.
const scripts = [
    ["Arabic", 2], ["Armenian", 3], ["Kannada", 21], ["Latin", 25],
    ["Malayalam", 26], ["Tamil", 35], ["Telugu", 36], ["Canadian_Aboriginal", 40]
].map(([name, id]) => [new RegExp("\\p{Script=" + name + "}", "u"), id]);
const bidi = document.createElement("bdi");
bidi.dir = "auto";

export const unicode = {
    property(rune, property) {
        const char = String.fromCodePoint(rune);
        switch (property) {
        case 0x1000: {
            // dir=auto observes the first strong character. Opposite sentinels distinguish
            // a neutral (including digits and combining marks) from an L or R character.
            bidi.textContent = char + "\u200f";
            if (bidi.matches(":dir(ltr)")) return 0;
            bidi.textContent = char + "\u200e";
            if (bidi.matches(":dir(rtl)")) return /\p{Script=Arabic}/u.test(char) ? 13 : 1;
            return 10;
        }
        case 0x100a: return scripts.find(([test]) => test.test(char))?.[1] ?? 0;
        case 0x1007:
            if (rune === 0x0640 || rune === 0x200d) return 1;
            if (rune === 0x200c) return 0;
            if (/[\p{Mn}\p{Me}\p{Cf}]/u.test(char)) return 5;
            if (/[\u0622-\u0625\u0627\u0629\u062f-\u0632\u0648\u0671-\u0673\u0675-\u0677\u0688-\u0699\u06c0\u06c3-\u06cb\u06cd\u06cf\u06d2\u06d3]/u.test(char)) return 4;
            return /\p{Script=Arabic}/u.test(char) && /\p{Letter}/u.test(char) && rune !== 0x0621 ? 2 : 0;
        default: throw new RangeError("Unsupported paragraph property " + property);
        }
    },
    script(locale) { return new Intl.Locale(locale.replaceAll("_","-") || "und").maximize().script ?? ""; },
    breaks(text, locale) {
        if (text.length === 0) return [];
        const [language, settings = ""] = locale.split("@");
        const box = document.createElement("div");
        box.lang = language.replaceAll("_","-");
        box.style.cssText = "position:fixed;left:0;top:0;visibility:hidden;white-space:pre-wrap;width:1px;font:12px/16px sans-serif;pointer-events:none";
        box.style.lineBreak = settings.match(/lb=(strict|normal|loose)/)?.[1] || "auto";
        if (settings.includes("lw=phrase"))
            box.style.wordBreak = box.lang.startsWith("ko") ? "keep-all" : "auto-phrase";
        const source = document.createTextNode(text);
        box.append(source);
        document.body.append(box);
        try {
            const range = document.createRange();
            const breaks = [];
            let last = null;
            for (const { index, segment } of new Intl.Segmenter(box.lang || undefined, {granularity: "grapheme"}).segment(text)) {
                range.setStart(source,index);
                range.setEnd(source,index+segment.length);
                const top = range.getBoundingClientRect().top;
                if (last !== null && last !== top) breaks.push(index);
                last = top;
            }
            breaks.push(text.length);
            return breaks;
        } finally { box.remove(); }
    }
};
