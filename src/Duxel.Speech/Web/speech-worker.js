// The model comes from the same origin as the game. The SHA-256 digest is
// pinned by Duxel.Speech, not supplied by the downloaded file.
let runtime;

async function model({ url, size, digest }) {
    for (const cache of ["force-cache", "reload"]) {
        const response = await fetch(url, { cache, credentials: "omit", redirect: "error", referrerPolicy: "no-referrer" });
        if (!response.ok) throw new Error("Speech model request failed (" + response.status + ")");
        const reader = response.body.getReader();
        const bytes = new Uint8Array(size);
        let pos = 0;
        for (;;) {
            const { done, value } = await reader.read();
            if (done) break;
            if (pos + value.length > size) { await reader.cancel(); break; }
            bytes.set(value, pos);
            pos += value.length;
        }
        if (pos !== size) continue;
        const hash = new Uint8Array(await crypto.subtle.digest("SHA-256", bytes));
        if (Array.from(hash, v => v.toString(16).padStart(2, "0")).join("") === digest) return bytes;
    }
    throw new Error("The speech model is incomplete or has the wrong version.");
}

async function prepare(request) {
    const bytes = await model(request);
    const header = new Uint32Array(bytes.buffer, 0, 4);
    const vocabulary = new TextDecoder("utf-8", { fatal: true }).decode(bytes.subarray(16, 16 + header[2]));
    const weights = bytes.subarray(header[1]);
    if (header[0] !== 0x31534d44 || weights.length !== header[3]) throw new Error("Invalid DMS1 pack.");
    if (navigator.gpu) {
        try {
            const adapter = await navigator.gpu.requestAdapter({ powerPreference: "high-performance" });
            if (adapter && !adapter.info?.isFallbackAdapter) runtime = await webgpu(adapter, weights);
        } catch (error) {
            console.warn("Duxel.Speech could not prepare WebGPU. Using the local SIMD worker.", error);
        }
    }
    runtime ??= await wasm(weights);
    return runtime.name + "\n" + vocabulary;
}

function input(bytes) {
    const pcm = new Int16Array(bytes.buffer);
    const data = new Float32Array(16 + pcm.length + 1);
    data[0] = 1;
    for (let i = 0; i < pcm.length; ++i) data[16+i] = pcm[i] / 32768;
    pcm.fill(0);
    return data;
}

async function webgpu(adapter, weights) {
    const { entries, shader } = await import("./moonshine.js");
    const device = await adapter.requestDevice();
    try {
        const usage = GPUBufferUsage;
        const module = device.createShaderModule({ code: shader });
        const bindings = device.createBindGroupLayout({ entries: [
            { binding: 0, visibility: GPUShaderStage.COMPUTE, buffer: { type: "read-only-storage" } },
            { binding: 1, visibility: GPUShaderStage.COMPUTE, buffer: { type: "storage" } },
            { binding: 2, visibility: GPUShaderStage.COMPUTE, buffer: { type: "uniform", hasDynamicOffset: true, minBindingSize: 64 } }
        ] });
        const layout = device.createPipelineLayout({ bindGroupLayouts: [bindings] });
        const pipelines = await Promise.all(entries.map(entryPoint =>
            device.createComputePipelineAsync({ layout, compute: { module, entryPoint } })));
        const packed = device.createBuffer({ size: weights.byteLength, usage: usage.STORAGE | usage.COPY_DST });
        device.queue.writeBuffer(packed, 0, weights);
        const result = device.createBuffer({ size: 12, usage: usage.MAP_READ | usage.COPY_DST });
        const next = new Float32Array(3);
        let lost = false;
        device.lost.then(() => { lost = true; });
        function dispatch(commands, code, offset, group) {
            const pass = commands.beginComputePass();
            let pipeline = -1;
            for (let i = 0; i < code.length; i += 16) {
                if (pipeline !== code[i]) pass.setPipeline(pipelines[pipeline = code[i]]);
                pass.setBindGroup(0, group, [offset]);
                pass.dispatchWorkgroups(code[i+1], code[i+2]);
                offset += 256;
            }
            pass.end();
        }
        return {
            name: "webgpu",
            async run({ memoryWords, limit, encoder, decoder, samples }) {
                if (lost) throw new Error("Speech GPU device was lost");
                const parameters = new Uint32Array((encoder.length + decoder.length) * 4);
                let at = 0;
                for (const code of [encoder, decoder]) {
                    for (let i = 0; i < code.length; i += 16) {
                        parameters.set(code.subarray(i, i+16), at);
                        at += 64;
                    }
                }
                const heap = device.createBuffer({ size: memoryWords * 4, usage: usage.STORAGE | usage.COPY_DST | usage.COPY_SRC });
                const constants = device.createBuffer({ size: parameters.byteLength, usage: usage.UNIFORM | usage.COPY_DST });
                device.pushErrorScope("validation");
                try {
                    const group = device.createBindGroup({ layout: bindings, entries: [
                        { binding: 0, resource: { buffer: packed } }, { binding: 1, resource: { buffer: heap } },
                        { binding: 2, resource: { buffer: constants, size: 64 } }
                    ] });
                    const audio = input(samples);
                    device.queue.writeBuffer(heap, 0, audio);
                    audio.fill(0);
                    device.queue.writeBuffer(constants, 0, parameters);
                    const pairs = [];
                    for (let i = 0; i < limit; i++) {
                        const commands = device.createCommandEncoder();
                        if (!i) dispatch(commands, encoder, 0, group);
                        dispatch(commands, decoder, encoder.length * 16, group);
                        commands.copyBufferToBuffer(heap, 0, result, 0, 12);
                        device.queue.submit([commands.finish()]);
                        await result.mapAsync(GPUMapMode.READ);
                        next.set(new Float32Array(result.getMappedRange()));
                        result.unmap();
                        if (next[1] !== i+1) throw new Error("Invalid GPU decoder state");
                        pairs.push(next[0], next[2]);
                        if (next[0] === 2) break;
                    }
                    return pairs;
                } finally {
                    heap.destroy();
                    constants.destroy();
                    const error = await device.popErrorScope();
                    if (error) throw new Error(error.message);
                }
            }
        };
    } catch (error) {
        device.destroy();
        throw error;
    }
}

async function wasm(weights) {
    const response = await fetch(new URL("./speech.wasm", import.meta.url));
    if (!response.ok) throw new Error("Cannot load local speech kernels.");
    const { instance } = await WebAssembly.instantiate(await response.arrayBuffer(), { math: Math });
    const { memory, run, __heap_base } = instance.exports;
    function grow(bytes) {
        if (memory.buffer.byteLength < bytes) memory.grow(Math.ceil((bytes - memory.buffer.byteLength) / 65536));
    }
    const base = (__heap_base.value + 15) & ~15;
    const data = base + weights.length;
    grow(data);
    new Uint8Array(memory.buffer, base, weights.length).set(weights);
    return {
        name: "wasm",
        run({ memoryWords, limit, encoder, decoder, samples }) {
            const code = data + memoryWords * 4;
            const decode = code + encoder.byteLength;
            grow(decode + decoder.byteLength);
            const heap = new Float32Array(memory.buffer, data, memoryWords);
            const audio = input(samples);
            heap.set(audio);
            audio.fill(0);
            new Uint32Array(memory.buffer, code, encoder.length).set(encoder);
            new Uint32Array(memory.buffer, decode, decoder.length).set(decoder);
            const pairs = [];
            try {
                run(base, data, code, encoder.length);
                for (let i = 0; i < limit; i++) {
                    run(base, data, decode, decoder.length);
                    pairs.push(heap[0], heap[2]);
                    if (heap[0] === 2) break;
                }
                return pairs;
            } finally { heap.fill(0); }
        }
    };
}

self.onmessage = async ({ data }) => {
    try {
        const result = data.url ? await prepare(data) : JSON.stringify(await runtime.run(data));
        self.postMessage({ result });
    } catch (error) { self.postMessage({ error: error.message || "Speech recognition failed" }); }
};
