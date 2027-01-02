// The volumes of the light grids for WebGL 2, the counterpart of gpu-light-grids.js. BrowserRenderer.LightGrid.cs writes them.
// Each part of a cell has a volume for the near and one for the far level.
import { resourceUsage } from "./resource-usage.js";
const samplers = ["nearLight", "farLight", "nearSides", "farSides", "nearSteady", "farSteady"];
// The mesh programs have no other sampler on these units.
const units = ["TEXTURE3", "TEXTURE4", "TEXTURE5", "TEXTURE12", "TEXTURE13", "TEXTURE14"];

export function lightGrids(gl, { runtime, allocates, statistics }) {
    const parts = [
        { storage: gl.RGBA16F, format: gl.RGBA, type: gl.HALF_FLOAT, Numbers: Uint16Array, count: 4 },
        { storage: gl.RGBA8_SNORM, format: gl.RGBA, type: gl.BYTE, Numbers: Int8Array, count: 4 },
        { storage: gl.R16F, format: gl.RED, type: gl.HALF_FLOAT, Numbers: Uint16Array, count: 1 }
    ];
    const grids = new Map();
    const usage = resourceUsage(statistics,"lightGridUsage",grids);
    let bound = 0;

    function create(id, ...sizes) {
        const volumes = [];
        allocates();
        for (const { storage } of parts) {
            for (let level = 0; level < 2; level++) {
                const [width, height, depth] = sizes.slice(level * 3, level * 3 + 3);
                // A sampler needs a complete texture, even if the grid has no far level.
                if (!width) {
                    volumes.push(volumes.at(-1));
                    continue;
                }
                // Volumes repeat by default, and the cells lie at their world position modulo the size.
                const volume = gl.createTexture();
                gl.bindTexture(gl.TEXTURE_3D, volume);
                gl.texParameteri(gl.TEXTURE_3D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
                gl.texParameteri(gl.TEXTURE_3D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
                gl.texStorage3D(gl.TEXTURE_3D, 1, storage, width, height, depth);
                volumes.push(volume);
            }
        }
        usage.grid(volumes,sizes);
        grids.set(id, volumes);
    }
    // The parts of all cells lie one after another.
    function write(id, level, x, y, z, width, height, depth, pointer) {
        const volumes = grids.get(id), heap = runtime.localHeapViewU8(), cells = width * height * depth;
        let at = heap.byteOffset + (pointer >>> 0);
        parts.forEach(({ format, type, Numbers, count }, i) => {
            const values = new Numbers(heap.buffer, at, cells * count);
            gl.bindTexture(gl.TEXTURE_3D, volumes[2 * i + level]);
            gl.texSubImage3D(gl.TEXTURE_3D, 0, x, y, z, width, height, depth, format, type, values);
            at += values.byteLength;
            statistics.uploaded += values.byteLength;
            usage.upload(values.byteLength);
        });
    }
    function drop(id) {
        for (const volume of new Set(grids.get(id))) gl.deleteTexture(volume);
        grids.delete(id);
        if (bound === id) bound = 0;
    }
    function bind(id) {
        if (bound === id) return;
        bound = id;
        grids.get(id).forEach((volume, i) => {
            gl.activeTexture(gl[units[i]]);
            gl.bindTexture(gl.TEXTURE_3D, volume);
        });
        gl.activeTexture(gl.TEXTURE0);
    }
    function dispose() {
        for (const id of [...grids.keys()]) drop(id);
    }
    // The setup of a program that reads the volumes.
    const connect = p => samplers.forEach((name, i) => gl.uniform1i(p[name], Number(units[i].slice(7))));
    return { create, write, drop, bind, connect, dispose };
}
