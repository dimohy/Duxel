// The models of a renderer share a few vertex and index buffers, because selecting other buffers costs
// more than a draw. A page is one pair of them. create and destroy belong to the graphics API.
// A large model draws for longer than that and would leave a large hole, so it gets a page of its own size.
export const vertexBytes = 56; // UiMeshVertex
export const rigidVertexBytes = 36; // Position, normal, UV and color, up to UiMeshVertex.Joints
const smallest = 4096, largest = 16384, alone = 4096, indicesPerVertex = 2;

// Free ranges are sorted by their start and never touch each other.
function take(free, size) {
    const i = free.findIndex(range => range.size >= size);
    if (i < 0) return -1;
    const range = free[i], start = range.start;
    range.start += size;
    range.size -= size;
    if (range.size === 0) free.splice(i, 1);
    return start;
}
function give(free, start, size) {
    let i = free.findIndex(range => range.start > start);
    if (i < 0) i = free.length;
    const before = free[i-1], after = free[i];
    const joinsBefore = before && before.start + before.size === start;
    const joinsAfter = after && start + size === after.start;
    if (joinsBefore) before.size += size + (joinsAfter ? after.size : 0);
    else if (joinsAfter) {
        after.start = start;
        after.size += size;
    } else free.splice(i, 0, { start, size });
    if (joinsBefore && joinsAfter) free.splice(i, 1);
}

export function geometryPages({ create, destroy, write, stats }) {
    const pages = [];
    // The id of a model is its index here. Zero is never used.
    const models = [null], unusedIds = [];
    let nextPage = 0, uploadedBytes = 0, reuploadedBytes = 0;

    // Read on demand, never on every frame. Totals include retired pages. Do not expose
    // handles or live allocator records to a profiler retaining earlier samples.
    function snapshot() {
        const totals = { reservedBytes: 0, usedBytes: 0, uploadedBytes, reuploadedBytes, pages: [] };
        for (const { id, shared, stride, models, reservedBytes, usedBytes, uploadedBytes, reuploadedBytes } of pages) {
            totals.reservedBytes += reservedBytes;
            totals.usedBytes += usedBytes;
            totals.pages.push({ id, shared, stride, models, reservedBytes, usedBytes, uploadedBytes, reuploadedBytes });
        }
        return totals;
    }
    if (stats) Object.defineProperty(stats, "geometry", { enumerable: true, configurable: true, get: snapshot });

    function place(page, vertices, indices) {
        const base = take(page.vertices, vertices);
        if (base < 0) return null;
        const first = take(page.indices, indices);
        if (first >= 0) return { page, base, first, vertices, count: indices };
        give(page.vertices, base, vertices);
        return null;
    }
    // Returns the id. The caller uploads the vertices at model.base and the indices at model.first.
    function add(vertices, indices, rigid = false) {
        const stride = rigid ? rigidVertexBytes : vertexBytes;
        let model = null;
        const shared = vertices < alone;
        let matching = 0;
        if (shared) for (const page of pages) {
            if (!page.shared || page.stride !== stride) continue;
            matching++;
            model = place(page, vertices, indices);
            if (model) break;
        }
        if (!model) {
            // One small model should not take megabytes, and many models should not need many pages.
            // The next models probably need about as many indices for a vertex as this one.
            const size = shared ? Math.min(largest, smallest * 2 ** matching) : vertices;
            const indexCount = shared ? Math.max(indices, Math.ceil(size * Math.max(indicesPerVertex, Math.min(6, indices / vertices)))) : indices;
            const page = Object.assign(create(size, indexCount, stride), {
                id: ++nextPage, stride, reservedBytes: size * stride + indexCount * 4,
                usedBytes: 0, uploadedBytes: 0, reuploadedBytes: 0,
                shared, models: 0, vertices: [{ start: 0, size }], indices: [{ start: 0, size: indexCount }]
            });
            pages.push(page);
            model = place(page, vertices, indices);
        }
        model.page.models++;
        model.page.usedBytes += vertices * stride + indices * 4;
        const id = unusedIds.pop() ?? models.length;
        models[id] = model;
        if (stats) stats.models = modelCount();
        return id;
    }
    // A model id can be reused for unrelated geometry. Only the owner knows whether
    // this is a second upload of the same mesh after eviction or renderer recovery.
    function upload(vertexPtr, vertices, indexPtr, indices, reupload, rigid = false) {
        const id = add(vertices, indices, rigid);
        const model = models[id];
        try {
            write(model, vertexPtr, indexPtr);
        } catch (error) {
            remove(id);
            throw error;
        }
        const bytes = vertices * model.page.stride + indices * 4;
        model.page.uploadedBytes += bytes;
        uploadedBytes += bytes;
        if (reupload) {
            model.page.reuploadedBytes += bytes;
            reuploadedBytes += bytes;
        }
        stats.uploaded += bytes;
        stats.modelCreates++;
        return id;
    }
    // The ranges can be written again at once, so no pass that is still being recorded may draw the model.
    function remove(id) {
        const { page, base, first, vertices, count } = models[id];
        models[id] = null;
        unusedIds.push(id);
        if (stats) stats.models = modelCount();
        page.usedBytes -= vertices * page.stride + count * 4;
        if (--page.models === 0) {
            pages.splice(pages.indexOf(page), 1);
            destroy(page);
            return;
        }
        give(page.vertices, base, vertices);
        give(page.indices, first, count);
    }
    function dispose() {
        for (const page of pages) destroy(page);
        pages.length = 0;
        models.length = 1;
        unusedIds.length = 0;
        if (stats) stats.models = 0;
    }
    function modelCount() { return models.length - 1 - unusedIds.length; }
    return { models, add, upload, remove, dispose, get count() { return modelCount(); } };
}
