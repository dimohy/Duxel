// Local preview only. Leave the .NET runtime and the normal HTTP loader unchanged.
globalThis.duxelPreview = (async () => {
    const source = document.querySelector("#duxel-files");
    const files = JSON.parse(source.textContent);
    source.remove();
    const urls = new Map();
    const decoder = new TextDecoder();
    async function unpack(name) {
        const encoded = files[name];
        if (!encoded) throw new Error("Missing WebAssembly asset: " + name);
        const gzip = Uint8Array.fromBase64 ? Uint8Array.fromBase64(encoded) : Uint8Array.from(atob(encoded), c => c.charCodeAt(0));
        const stream = new Blob([gzip]).stream().pipeThrough(new DecompressionStream("gzip"));
        files[name] = await new Response(stream).arrayBuffer();
    }
    await Promise.all(Object.keys(files).map(unpack));
    function asset(path) {
        const name = path.replace(/^\.\//, "");
        if (urls.has(name)) return urls.get(name);
        let bytes = files[name];
        if (!bytes) throw new Error("Unknown WebAssembly asset: " + name);
        const js = name.endsWith(".js");
        // Blob modules have no relative base. Resolve Duxel's static imports before creating each module.
        if (js && !name.startsWith("_framework/")) {
            bytes = decoder.decode(bytes).replace(/(\bfrom\s+["'])(\.[^"']+)/g, (_, from, relative) =>
                from + asset(new URL(relative, "https://preview.invalid/" + name).pathname.slice(1)));
        }
        const type = js ? "text/javascript" : name.endsWith(".wasm") ? "application/wasm" : "application/octet-stream";
        const url = URL.createObjectURL(new Blob([bytes], { type }));
        urls.set(name, url);
        delete files[name];
        return url;
    }
    const { dotnet } = await import(asset("_framework/dotnet.js"));
    dotnet.withModuleConfig({
        onConfigLoaded(config) {
            for (const group of Object.values(config.resources)) {
                if (!Array.isArray(group)) continue;
                for (const file of group) file.resolvedUrl = asset("_framework/" + file.name);
            }
        }
    });
    return asset;
})();
