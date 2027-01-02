// The volumes of the light grids for WebGPU, the counterpart of light-grids.js. BrowserRenderer.LightGrid.cs writes them.
// Each part of a cell has a volume for the near and one for the far level.
import { resourceUsage } from "./resource-usage.js";
const parts = [["rgba16float",8],["rgba8snorm",4],["r16float",2]];

export function lightGrids(device,programs,runtime,stats) {
    const {TEXTURE_BINDING,COPY_DST} = GPUTextureUsage;
    const grids = new Map();
    const usage = resourceUsage(stats,"lightGridUsage",grids);

    function create(id,...sizes) {
        const volumes = [];
        for (const [format] of parts) {
            for (let level=0;level<2;level++) {
                const size = sizes.slice(level*3,level*3+3);
                // A binding needs a texture, even if the grid has no far level.
                volumes.push(size[0] ? device.createTexture({size,dimension:"3d",format,usage:TEXTURE_BINDING|COPY_DST}) : volumes.at(-1));
            }
        }
        const {volumeLayout,repeating} = programs.lights();
        const resources = [repeating,...volumes.map(volume => volume.createView())];
        grids.set(id,{volumes,group:device.createBindGroup({layout:volumeLayout,entries:resources.map((resource,binding) => ({binding,resource}))})});
        usage.grid(grids.get(id),sizes);
    }
    // The parts of all cells lie one after another.
    function write(id,level,x,y,z,width,height,depth,pointer) {
        const {volumes} = grids.get(id), heap = runtime.localHeapViewU8();
        let at = pointer>>>0;
        parts.forEach(([,cellBytes],i) => {
            const length = width*height*depth*cellBytes;
            device.queue.writeTexture({texture:volumes[2*i+level],origin:[x,y,z]},heap.subarray(at,at+length),
                {bytesPerRow:width*cellBytes,rowsPerImage:height},[width,height,depth]);
            at += length;
            stats.uploaded += length;
            usage.upload(length);
        });
    }
    function drop(id) {
        for (const volume of new Set(grids.get(id).volumes)) volume.destroy();
        grids.delete(id);
    }
    return {create,write,drop,group:id => grids.get(id).group,dispose() { for (const id of [...grids.keys()]) drop(id); }};
}
