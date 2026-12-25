import { bindGroups, frameBuffers, sceneBytes, sceneStream } from "./gpu-pipelines.js";
import { geometryPages, vertexBytes } from "./geometry-pages.js";
import { lightGrids } from "./gpu-light-grids.js";

// A scene is a run of mesh batches that BrowserRenderer.DrawScene packs into one call. Its instances and joints
// are uploaded once. The shadow map and the camera then draw ranges of them from shared buffers.
export function meshScenes(device,programs,runtime,{textures,white,linear,empty,neutralDepth,retire,stats}) {
    const {VERTEX,INDEX,STORAGE,COPY_DST} = GPUBufferUsage;
    const buffer = (size,usage) => device.createBuffer({size,usage:usage|COPY_DST});
    const geometry = geometryPages({
        create:(vertices,indices) => ({vertexBuffer:buffer(vertices*vertexBytes,VERTEX),indexBuffer:buffer(indices*4,INDEX)}),
        destroy(page) {
            page.vertexBuffer.destroy();
            page.indexBuffer.destroy();
        }
    });
    const views = frameBuffers(device,sceneBytes,64);
    const instances = sceneStream(device,VERTEX,retire), joints = sceneStream(device,STORAGE,retire);
    const groups = bindGroups(device);
    const grids = lightGrids(device,programs,runtime,stats);
    const viewOffset = new Uint32Array(1);
    const bytes = (ptr,n) => runtime.localHeapViewU8().subarray(ptr>>>0,(ptr>>>0)+n);
    // The .NET memory of the current scene. It is only read before meshes() returns.
    let view, words, values, instanceBuffer, instanceOffset, bones, firstBone, grid, gridView;

    function model(vertexPtr,vertexCount,indexPtr,indexCount) {
        const id = geometry.add(vertexCount,indexCount);
        const {page,base,first} = geometry.models[id];
        device.queue.writeBuffer(page.vertexBuffer,base*vertexBytes,bytes(vertexPtr,vertexCount*vertexBytes));
        device.queue.writeBuffer(page.indexBuffer,first*4,bytes(indexPtr,indexCount*4));
        stats.uploaded += vertexCount*vertexBytes+indexCount*4;
        stats.modelCreates++;
        return id;
    }
    function load(viewPtr,recordPtr,count,instancePtr,instanceCount,jointPtr,jointCount,lightGrid) {
        const floats = runtime.localHeapViewF32();
        view = floats.subarray(viewPtr>>>2,(viewPtr>>>2)+59);
        // The constants of a light grid follow the Scene in gpu-mesh.js at the same place.
        grid = lightGrid;
        gridView = floats.subarray((viewPtr>>>2)+68,(viewPtr>>>2)+116);
        values = floats.subarray(recordPtr>>>2,(recordPtr>>>2)+count*16);
        words = runtime.localHeapViewU32().subarray(recordPtr>>>2,(recordPtr>>>2)+count*16);
        ({gpu:instanceBuffer,offset:instanceOffset} = instances.append(bytes(instancePtr,instanceCount*96)));
        bones = empty;
        firstBone = 0;
        if (jointCount) {
            const {gpu,offset} = joints.append(bytes(jointPtr,jointCount*64));
            bones = gpu;
            firstBone = offset/64;
        }
        stats.uploaded += instanceCount*96+jointCount*64;
        stats.modelHits += count;
    }
    function selectView(pass,casting,shadowMap,mapping,opacity) {
        const u = views.constants();
        u.floats.set(view);
        if (casting) u.floats.copyWithin(0,40,56);
        if (!shadowMap) u.floats[56] = 0;
        u.floats[59] = opacity;
        u.floats.set(mapping,60);
        u.words[64] = firstBone;
        if (grid) u.floats.set(gridView,68);
        viewOffset[0] = u.offset;
        pass.setBindGroup(0,groups(programs.scene,u.binding,bones,linear,shadowMap ?? neutralDepth),viewOffset,0,1);
    }
    function materialGroup(layout,source,at) {
        if (layout===programs.plain[0].layout) return source.meshGroup ??= groups(layout,source.view);
        const maps = [source.view,textures.get(words[at+8]|0).view,textures.get(words[at+9]|0).view];
        const fourth = words[at+10]|0, width = words[at+13];
        if (fourth) maps.push(textures.get(fourth).view);
        if (width) {
            if (!source.network) {
                const size = words[at+12];
                const gpu = device.createBuffer({size:size+16,usage:STORAGE,mappedAtCreation:true});
                const network = gpu.getMappedRange();
                new Uint32Array(network,0,2).set([width/4,words[at+14]]);
                new Uint8Array(network,16).set(bytes(words[at+11],size));
                gpu.unmap();
                source.network = gpu;
                stats.uploaded += size+16;
            }
            maps.push(source.network);
        }
        return groups(layout,...maps);
    }
    // casting fills the shadow map. shadowMap is null when the colour pass has none. mapping places the
    // projection in the viewport of its layer.
    function draw(pass,casting,shadowMap,mapping) {
        let opacity = -1, pipeline, material, page;
        const colors = !casting && grid ? programs.lights() : programs;
        pass.setVertexBuffer(1,instanceBuffer,instanceOffset);
        if (colors!==programs) pass.setBindGroup(2,grids.group(grid));
        for (let at=0;at<words.length;at+=16) {
            // See MeshRecord in BrowserRenderer.Meshes.cs. The camera draws the first instances, the light the last ones.
            const start = casting ? words[at+6] : 0;
            const count = (casting ? words[at+7] : words[at+5])-start;
            if (count<=0) continue;
            // Texture ids are signed.
            const id = words[at+1]|0, fourth = words[at+10]|0;
            const source = textures.get(id) ?? white;
            if (source===white && id>2) stats.missing++;
            const layerOpacity = casting ? 1 : values[at+2];
            if (opacity!==layerOpacity) selectView(pass,casting,shadowMap,mapping,opacity = layerOpacity);
            // Material pairs and TSNC contain no alpha.
            const solid = opacity===1 && words[at+3]>(source.opaque || fourth ? 0 : 1);
            const kind = casting ? programs.shadow : !words[at+8] ? colors.plain
                : !fourth ? colors.mapped : words[at+13] ? colors.neural : colors.paired;
            const shader = kind[solid ? 1 : 0];
            if (pipeline!==shader.pipeline) pass.setPipeline(pipeline = shader.pipeline);
            if (shader.layout) {
                const group = materialGroup(shader.layout,source,at);
                if (material!==group) pass.setBindGroup(1,material = group);
            }
            const m = geometry.models[words[at]];
            if (page!==m.page) {
                page = m.page;
                pass.setVertexBuffer(0,page.vertexBuffer);
                pass.setIndexBuffer(page.indexBuffer,"uint32");
            }
            pass.drawIndexed(m.count,count,m.first,m.base,words[at+4]+start);
            stats.draws++;
            if (casting) {
                stats.shadowDraws++;
                continue;
            }
            stats.meshDraws++;
            stats.meshes += count;
            stats.meshTriangles += m.count*count/3;
            stats.triangles += m.count*count/3;
        }
    }
    function endFrame() {
        views.flush();
        instances.endFrame();
        joints.endFrame();
        stats.models = geometry.count;
    }
    // An allocation that failed leaves an invalid buffer behind.
    function forget() {
        instances.clear();
        joints.clear();
    }
    function dispose() {
        forget();
        views.dispose();
        geometry.dispose();
        grids.dispose();
    }
    return {model,dropModel:geometry.remove,createLightGrid:grids.create,writeLightGrid:grids.write,dropLightGrid:grids.drop,
        load,draw,endFrame,forget,dispose};
}
