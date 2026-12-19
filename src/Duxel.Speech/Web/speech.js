// One local worker per live model. No interval, input polling or audio uplink.
const sessions = new Map();
let next = 1;

function stop(id, error) {
    const item = sessions.get(id);
    if (!item) return;
    sessions.delete(id);
    item.worker.terminate();
    item.pending?.reject(error);
}

export function close(id) {
    stop(id, new Error("Speech session closed"));
}

function suspend() {
    if (document.hidden) for (const id of sessions.keys()) close(id);
}
document.addEventListener("visibilitychange", suspend);
window.addEventListener("pagehide", () => { for (const id of sessions.keys()) close(id); });

export function create() {
    if (document.hidden) throw new Error("Cannot start speech recognition in a hidden document.");
    const worker = new Worker(new URL("./speech-worker.js", import.meta.url), {
        type: "module", name: "Duxel.Speech"
    });
    const id = next++;
    const item = { worker, pending: null };
    sessions.set(id, item);
    worker.onmessage = event => {
        if (event.data.error) { stop(id, new Error(event.data.error)); return; }
        const call = item.pending;
        item.pending = null;
        call?.resolve(event.data.result);
    };
    worker.onerror = event => stop(id, new Error(event.message || "Speech worker failed"));
    worker.onmessageerror = () => stop(id, new Error("Invalid speech reply"));
    return id;
}

function send(id, request, transfer = []) {
    return new Promise((resolve, reject) => {
        const item = sessions.get(id);
        if (!item || item.pending) throw new Error("Speech worker closed or busy");
        item.pending = { resolve, reject };
        try { item.worker.postMessage(request, transfer); }
        catch (error) { stop(id, error); }
    });
}

export function open(id, uri, size, digest) {
    const url = new URL(uri, document.baseURI);
    if (url.origin !== location.origin) throw new Error("The speech model must be served by this application.");
    return send(id, { url: url.href, size, digest });
}

export function transcribe(id, memoryWords, limit, enc, dec, pcm) {
    // JS interop supplies private copies of the arrays. Only the worker
    // receives the samples, and ownership moves with the transfer.
    const encoder = new Uint32Array(enc), decoder = new Uint32Array(dec);
    const samples = new Uint8Array(pcm);
    return send(id, { memoryWords, limit, encoder, decoder, samples },
        [encoder.buffer, decoder.buffer, samples.buffer]);
}
