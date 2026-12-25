// The models of a renderer share a few vertex and index buffers, because selecting other buffers costs
// more than a draw. A page is one pair of them. create and destroy belong to the graphics API.
// A large model draws for longer than that and would leave a large hole, so it gets a page of its own size.
export const vertexBytes = 56; // UiMeshVertex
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

export function geometryPages({ create, destroy }) {
    const pages = [];
    // The id of a model is its index here. Zero is never used.
    const models = [null], unusedIds = [];

    function place(page, vertices, indices) {
        const base = take(page.vertices, vertices);
        if (base < 0) return null;
        const first = take(page.indices, indices);
        if (first >= 0) return { page, base, first, vertices, count: indices };
        give(page.vertices, base, vertices);
        return null;
    }
    // Returns the id. The caller uploads the vertices at model.base and the indices at model.first.
    function add(vertices, indices) {
        let model = null;
        const shared = vertices < alone;
        if (shared) for (let i = 0; i < pages.length && !model; i++) model = place(pages[i], vertices, indices);
        if (!model) {
            // One small model should not take megabytes, and many models should not need many pages.
            // The next models probably need about as many indices for a vertex as this one.
            const size = shared ? Math.min(largest, smallest * 2 ** pages.filter(page => page.shared).length) : vertices;
            const indexCount = shared ? Math.max(indices, Math.ceil(size * Math.max(indicesPerVertex, Math.min(6, indices / vertices)))) : indices;
            const page = Object.assign(create(size, indexCount), {
                shared, models: 0, vertices: [{ start: 0, size }], indices: [{ start: 0, size: indexCount }]
            });
            pages.push(page);
            model = place(page, vertices, indices);
        }
        model.page.models++;
        const id = unusedIds.pop() ?? models.length;
        models[id] = model;
        return id;
    }
    // The ranges can be written again at once, so no pass that is still being recorded may draw the model.
    function remove(id) {
        const { page, base, first, vertices, count } = models[id];
        models[id] = null;
        unusedIds.push(id);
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
    }
    return { models, add, remove, dispose, get count() { return models.length - 1 - unusedIds.length; } };
}
