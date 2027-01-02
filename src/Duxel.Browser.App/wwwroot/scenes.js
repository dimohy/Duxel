import { geometryPages, rigidVertexBytes } from "./geometry-pages.js";
import { meshVertex, meshFragment } from "./mesh-shaders.js";
import { lightGrids } from "./light-grids.js";

// One RGBA32F texture for the records of a frame, 256 in each row. Scenes append to it, because the earlier
// draws of a frame may still read the first rows.
function recordTexture(gl, unit, texels, newTexture, limit, allocates) {
    const width = texels * 256;
    let rows = 0, used = 0;
    gl.activeTexture(unit);
    const id = newTexture(gl.NEAREST);
    function resize(height) {
        rows = height;
        used = 0;
        allocates();
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA32F, width, rows, 0, gl.RGBA, gl.FLOAT, null);
    }
    resize(1);
    gl.activeTexture(gl.TEXTURE0);
    // Returns the index of the first record.
    function append(values, start, count) {
        const full = count >> 8, tail = count & 255, needed = full + (tail ? 1 : 0);
        if (needed > limit) throw new RangeError("A mesh scene has too many instances or joints for WebGL.");
        gl.activeTexture(unit);
        if (used + needed > rows) resize(Math.min(limit, 2 * rows + needed));
        if (full) gl.texSubImage2D(gl.TEXTURE_2D, 0, 0, used, width, full, gl.RGBA, gl.FLOAT, values, start);
        if (tail) gl.texSubImage2D(gl.TEXTURE_2D, 0, 0, used + full, tail * texels, 1, gl.RGBA, gl.FLOAT, values, start + full * width * 4);
        gl.activeTexture(gl.TEXTURE0);
        const first = used * 256;
        used += needed;
        return first;
    }
    return { append, endFrame() { used = 0; }, forget() { rows = used = 0; }, dispose() { gl.deleteTexture(id); } };
}

// The WebGL 2 counterpart of gpu-scenes.js. A scene is a run of mesh batches that BrowserRenderer.DrawScene packs
// into one call. The shadow map and the camera draw ranges of the same instances from shared buffers.
export function meshScenes(gl, { link, ready, finished, attrib, newTexture, limit, runtime, textures, white, statistics, allocates, nvidia }) {
    const general = link(meshVertex, meshFragment);
    const solid = link(meshVertex, "#define SOLID\n" + meshFragment);
    const solidCaster = link(meshVertex, "void main() {}\n");
    const decoders = new Map();
    const grids = lightGrids(gl, { runtime, allocates, statistics });
    // The programs for scenes with a light grid. Only apps that have one compile them.
    let lit;
    const geometry = geometryPages({
        stats: statistics, write: writeModel,
        create(vertices, indices, stride) {
            const page = { vao: gl.createVertexArray(), vertexBuffer: gl.createBuffer(), indexBuffer: gl.createBuffer() };
            allocates();
            gl.bindVertexArray(page.vao);
            gl.bindBuffer(gl.ARRAY_BUFFER, page.vertexBuffer);
            gl.bufferData(gl.ARRAY_BUFFER, vertices * stride, gl.STATIC_DRAW);
            gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, page.indexBuffer);
            gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, indices * 4, gl.STATIC_DRAW);
            attrib(0, 3, gl.FLOAT, stride, 0);
            attrib(1, 3, gl.FLOAT, stride, 12);
            attrib(2, 2, gl.FLOAT, stride, 24);
            attrib(3, 4, gl.UNSIGNED_BYTE, stride, 32);
            if (stride === rigidVertexBytes) {
                // Disabled attributes use context-wide constants. The default weight.w is one.
                gl.vertexAttribI4ui(4, 0, 0, 0, 0);
                gl.vertexAttrib4f(5, 0, 0, 0, 0);
            } else {
                attrib(4, 4, gl.UNSIGNED_BYTE, stride, 36, 0, true);
                attrib(5, 4, gl.FLOAT, stride, 40);
            }
            return page;
        },
        destroy(page) {
            gl.deleteVertexArray(page.vao);
            gl.deleteBuffer(page.vertexBuffer);
            gl.deleteBuffer(page.indexBuffer);
        }
    });
    const bones = recordTexture(gl, gl.TEXTURE2, 4, newTexture, limit, allocates);
    const instances = recordTexture(gl, gl.TEXTURE11, 6, newTexture, limit, allocates);
    const bytes = (p, length) => runtime.localHeapViewU8().subarray(p >>> 0, (p >>> 0) + length);
    const lights = ["eyeAmbient", "sunlight", "lightFog", "haze", "pointRange", "pointColor"];
    // The .NET memory of the current scene. It is only read before meshes() returns.
    let view, words, values, firstInstance, firstBone, grid;
    let pass = 0, boundNormal, boundArm, boundFourth;

    function prepareLightGrids() {
        const reader = "#define LIGHT_GRID\n";
        lit ??= {
            general: link(meshVertex, reader + meshFragment, grids.connect),
            solid: link(meshVertex, reader + "#define SOLID\n" + meshFragment, grids.connect)
        };
        return lit;
    }
    function decoder(width, isSolid, isLit) {
        const key = width * 4 + (isSolid ? 2 : 0) + (isLit ? 1 : 0);
        let p = decoders.get(key);
        if (!p) {
            const defines = "#define TSNC_WIDTH " + width + "\n" + (isSolid ? "#define SOLID\n" : "") + (isLit ? "#define LIGHT_GRID\n" : "");
            p = link(meshVertex, defines + meshFragment, p => {
                gl.uniformBlockBinding(p.id, gl.getUniformBlockIndex(p.id, "TsncCoefficients"), 0);
                if (isLit) grids.connect(p);
            });
            decoders.set(key, p);
        }
        return p;
    }
    // Uploads leave the vertex array of a page bound.
    function writeModel({ page, base, first, vertices, count }, vertexPtr, indexPtr) {
        gl.bindVertexArray(page.vao);
        gl.bindBuffer(gl.ARRAY_BUFFER, page.vertexBuffer);
        gl.bufferSubData(gl.ARRAY_BUFFER, base * page.stride, bytes(vertexPtr, vertices * page.stride));
        const indices = runtime.localHeapViewU32().slice(indexPtr >>> 2, (indexPtr >>> 2) + count);
        if (base) for (let i = 0; i < count; i++) indices[i] += base;
        gl.bufferSubData(gl.ELEMENT_ARRAY_BUFFER, first * 4, indices);
    }
    function load(viewPtr, recordPtr, count, instancePtr, instanceCount, jointPtr, jointCount, lightGrid) {
        const floats = runtime.localHeapViewF32();
        grid = lightGrid;
        // The constants of a light grid start at the number 68.
        view = floats.subarray(viewPtr >>> 2, (viewPtr >>> 2) + (grid ? 116 : 59));
        values = floats.subarray(recordPtr >>> 2, (recordPtr >>> 2) + count * 16);
        words = runtime.localHeapViewU32().subarray(recordPtr >>> 2, (recordPtr >>> 2) + count * 16);
        firstInstance = instances.append(floats, instancePtr >>> 2, instanceCount);
        firstBone = jointCount ? bones.append(floats, jointPtr >>> 2, jointCount) : 0;
        statistics.uploaded += instanceCount * 96 + jointCount * 64;
        statistics.modelHits += count;
    }
    function setView(p, casting, shadowed, mapping, opacity) {
        p.pass = pass;
        p.layerOpacity = opacity;
        gl.uniformMatrix4fv(p.camera, false, view, casting ? 40 : 0, 16);
        gl.uniform4fv(p.projectionMap, mapping);
        gl.uniform1i(p.firstBone, firstBone);
        if (p === solidCaster) return;
        gl.uniform1f(p.opacity, opacity);
        gl.uniform1i(p.casting, Number(casting));
        if (casting) return;
        gl.uniformMatrix4fv(p.lightCamera, false, view, 40, 16);
        gl.uniform3f(p.shadow, shadowed ? view[56] : 0, view[57], view[58]);
        for (let i = 0; i < lights.length; i++) gl.uniform4fv(p[lights[i]], view, 16 + i * 4, 4);
        if (grid) gl.uniform4fv(p["grid[0]"], view, 68, 48);
    }
    function bindMaps(normal, arm, fourth) {
        if (boundNormal === normal && boundArm === arm && boundFourth === fourth) return;
        gl.activeTexture(gl.TEXTURE8);
        gl.bindTexture(gl.TEXTURE_2D, boundNormal = normal);
        gl.activeTexture(gl.TEXTURE9);
        gl.bindTexture(gl.TEXTURE_2D, boundArm = arm);
        gl.activeTexture(gl.TEXTURE10);
        gl.bindTexture(gl.TEXTURE_2D, boundFourth = fourth);
        gl.activeTexture(gl.TEXTURE0);
    }
    function useNetwork(p, source, at) {
        if (!source.network) {
            const size = words[at+12];
            allocates();
            source.network = gl.createBuffer();
            gl.bindBuffer(gl.UNIFORM_BUFFER, source.network);
            gl.bufferData(gl.UNIFORM_BUFFER, bytes(words[at+11], size), gl.STATIC_DRAW);
            statistics.uploaded += size;
        }
        gl.bindBufferBase(gl.UNIFORM_BUFFER, 0, source.network);
        gl.uniform1i(p.activationType, words[at+14]);
    }
    // casting fills the shadow map. mapping places the projection in the viewport of its layer.
    // The caller restores blending, the program and the vertex array.
    function draw(casting, shadowed, mapping) {
        let current = null, page = null, image = null, blending = null;
        pass++;
        // Samplers without a map still need a complete texture.
        bindMaps(white.id, white.id, white.id);
        const isLit = !casting && grid > 0;
        if (isLit) grids.bind(grid);
        const surfaces = isLit ? prepareLightGrids() : { general, solid: casting ? solidCaster : solid };
        for (let at = 0; at < words.length; at += 16) {
            // See MeshRecord in BrowserRenderer.Meshes.cs. The camera draws the first instances, the light the last ones.
            const start = casting ? words[at+6] : 0;
            const count = (casting ? words[at+7] : words[at+5]) - start;
            if (count <= 0) continue;
            // Texture ids are signed.
            const id = words[at+1] | 0, normal = casting ? 0 : words[at+8] | 0, fourth = words[at+10] | 0;
            const source = textures.get(id) ?? white;
            if (source === white && id > 2) statistics.missing++;
            const opacity = casting ? 1 : values[at+2];
            // Material pairs and TSNC contain no alpha.
            const isSolid = opacity === 1 && words[at+3] > (source.opaque || fourth ? 0 : 1);
            const neural = normal && fourth && words[at+13];
            // The general program gives the same picture while a faster one is still being compiled.
            let p = surfaces.general;
            if (neural) p = decoder(neural, isSolid, isLit);
            else if (isSolid && finished(surfaces.solid)) p = surfaces.solid;
            if (current !== p) {
                current = ready(p);
                gl.useProgram(p.id);
            }
            if (p.pass !== pass || p.layerOpacity !== opacity) setView(p, casting, shadowed, mapping, opacity);
            // With NVIDIA drivers, pixels along the seams of triangles change when blending is off.
            const blends = !casting && (!isSolid || nvidia);
            if (blending !== blends) {
                blending = blends;
                if (blends) gl.enable(gl.BLEND);
                else gl.disable(gl.BLEND);
            }
            if (p !== solidCaster && image !== source.id) gl.bindTexture(gl.TEXTURE_2D, image = source.id);
            if (normal) bindMaps(textures.get(normal).id, textures.get(words[at+9] | 0).id, fourth ? textures.get(fourth).id : white.id);
            const mapped = !normal ? 0 : fourth ? 2 : 1;
            if (neural) useNetwork(p, source, at);
            else if (p.mapping !== mapped) gl.uniform1i(p.mapped, p.mapping = mapped);
            const m = geometry.models[words[at]];
            if (page !== m.page) gl.bindVertexArray((page = m.page).vao);
            gl.uniform1i(p.firstInstance, firstInstance + words[at+4] + start);
            gl.drawElementsInstanced(gl.TRIANGLES, m.count, gl.UNSIGNED_INT, m.first * 4, count);
            statistics.draws++;
            if (casting) {
                statistics.shadowDraws++;
                continue;
            }
            const triangles = m.count / 3 * count;
            statistics.meshDraws++;
            statistics.meshes += count;
            statistics.meshTriangles += triangles;
            statistics.triangles += triangles;
        }
    }
    function endFrame() {
        instances.endFrame();
        bones.endFrame();
    }
    // An upload that failed can leave a texture without storage.
    function forget() {
        instances.forget();
        bones.forget();
    }
    function dispose() {
        instances.dispose();
        bones.dispose();
        geometry.dispose();
        grids.dispose();
    }
    return { model: geometry.upload, dropModel: geometry.remove, prepareLightGrids, createLightGrid: grids.create, writeLightGrid: grids.write,
        dropLightGrid: grids.drop, load, draw, endFrame, forget, dispose };
}
