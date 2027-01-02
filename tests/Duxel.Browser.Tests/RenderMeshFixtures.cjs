// DUXEL_MESH_REPLAY=1 exports pictures during the native graphics tests.
// node tests/Duxel.Browser.Tests/RenderMeshFixtures.cjs <capture folders...>
// Run the same draws through the actual browser renderers. No deployed app or network server is needed.
const fs = require("node:fs");
const path = require("node:path");
const assert = require("node:assert/strict");
const { chromium } = require("playwright-core");

async function replay({ api, fixtures }) {
    const canvas = document.createElement("canvas"), copy = document.createElement("canvas");
    const ctx = copy.getContext("2d",{ willReadFrequently:true });
    const bytes = new Uint8Array(16*1024*1024);
    const words = new Uint32Array(bytes.buffer), floats = new Float32Array(bytes.buffer);
    const runtime = { localHeapViewU8:()=>bytes, localHeapViewU32:()=>words, localHeapViewF32:()=>floats };
    const errors = [], report = e => errors.push(e.message);
    const renderer = api === "webgl2" ? (await import("/webgl.js")).createRenderer(canvas,runtime,report) :
        await (await import("/webgpu.js")).createWebGpu(canvas,Promise.resolve(runtime),report,report);
    const results = [];
    // A few lit channels can round differently even on identical submissions.
    // Compare the observed ranges at every channel, never a frame-wide average.
    function compareSamples(a, b) {
        let changed = 0, peak = 0, drift = 0, gap = 0, stable = 0;
        for (let i=0;i<a[0].length;i++) {
            const x = a[0][i], u = b[0][i];
            let low = x, high = x, min = u, max = u;
            for (let j=1;j<a.length;j++) {
                low = Math.min(low,a[j][i]);
                high = Math.max(high,a[j][i]);
                min = Math.min(min,b[j][i]);
                max = Math.max(max,b[j][i]);
            }
            if (x!==u) {
                changed++;
                peak = Math.max(peak,Math.abs(x-u));
                if (high===low && max===min) stable++;
            }
            drift = Math.max(drift,high-low,max-min);
            gap = Math.max(gap,low-max,min-high);
        }
        return {changed,peak,drift,gap,stable};
    }
    let resident;
    try {
        for (const { name, width, height, step, samples, lowerLeft, shape, cells, header, models, background,
            resolution, image, imageWidth, imageHeight } of fixtures) {
            canvas.width = copy.width = width;
            canvas.height = copy.height = height;
            let end = 64;
            function put(data) {
                const start = end;
                bytes.set(data,start);
                end += Math.ceil(data.length/16)*16;
                return start;
            }
            const decode = value => Uint8Array.from(atob(value),c=>c.charCodeAt(0));
            const matrix = put(new Uint8Array(new Float32Array([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]).buffer));
            const scene = put(decode(header));
            const records = put(new Uint8Array(models.length*64));
            const ids = [], rigidModels = [];
            let savedBytes = 0, fullBytes = 0;
            let count = 0, jointCount = 0;
            renderer.begin(background,false);
            const before = renderer.statistics.lightGridUsage.uploadedBytes;
            const reuse = shape && resident && resident.cells===cells && resident.size===shape.join();
            if (resident && !reuse) {
                renderer.dropLightGrid(1);
                resident = undefined;
            }
            if (image) {
                const pixels = decode(image);
                renderer.texture(2,0,0,imageWidth,imageHeight,0,0,imageWidth,imageHeight,put(pixels),pixels.length,false,false,false);
            }
            if (shape && !reuse) {
                renderer.prepareLightGrids();
                renderer.createLightGrid(1,...shape,0,0,0);
                renderer.writeLightGrid(1,0,0,0,0,...shape,put(decode(cells)));
                resident = { cells, size:shape.join() };
            }
            for (const model of models) {
                const v = decode(model.vertices), ix = decode(model.indices);
                const vertex = put(v), index = put(ix), size = v.length/56;
                const id = renderer.model(vertex,size,index,ix.length/4,false);
                fullBytes += v.length+ix.length;
                // Check all four weights on every vertex. Packed joint numbers alone do not imply skinning.
                const values = new Float32Array(v.buffer);
                if (!values.some((value,i) => i%14>=10 && value!==0)) {
                    rigidModels.push({slot:ids.length,vertex,size,index,indices:ix.length/4});
                    savedBytes += size*20;
                }
                const at = records/4 + ids.length*16;
                model.instances = decode(model.instances);
                const n = model.instances.length/96;
                words.set([id,model.textured ? 2 : 0,0,model.solid,count,model.camera,model.shadow,n],at);
                floats[at+2] = 1;
                ids.push(id);
                count += n;
            }
            const instances = end;
            for (const model of models) put(model.instances);
            const joints = end;
            for (const model of models) {
                const data = decode(model.joints);
                jointCount += data.length/64;
                put(data);
            }
            function render(start,length) {
                renderer.target(0,0,0,width,height,0,0,0,0,false);
                renderer.layer(matrix,0,0,width,height,true,1);
                renderer.meshes(0,0,width,height,scene,resolution,false,1,start,length,instances,count,joints,jointCount,shape ? 1 : 0);
                const metrics = renderer.end();
                ctx.drawImage(canvas,0,0);
                return { metrics, actual:ctx.getImageData(0,0,width,height).data };
            }
            function drawAgain(start=records,length=models.length) {
                renderer.begin(background,false);
                return render(start,length);
            }
            const full = render(records,models.length);
            const fullDraws = full.metrics[5], fullShadows = full.metrics[6];
            let { metrics, actual } = full;
            if (renderer.statistics.geometry.usedBytes!==fullBytes) throw new Error(name+" wrong full vertex size");
            let layout;
            if (rigidModels.length) {
                const ordinary = [actual], compact = [];
                const original = ids.slice();
                const select = models => {
                    for (const {slot} of rigidModels) words[records/4+slot*16] = models[slot];
                };
                renderer.begin(background,false);
                let residentBytes = fullBytes;
                for (const {slot,vertex,size,index,indices} of rigidModels) {
                    for (let i=1;i<size;i++)
                        bytes.copyWithin(vertex+i*36,vertex+i*56,vertex+i*56+36);
                    ids[slot] = renderer.model(vertex,size,index,indices,false,true);
                    residentBytes += size*36+indices*4;
                }
                select(ids);
                ({ metrics, actual } = render(records,models.length));
                compact.push(actual);
                if (renderer.statistics.geometry.usedBytes!==residentBytes ||
                    metrics[5]!==fullDraws || metrics[6]!==fullShadows)
                    throw new Error(name+" wrong compact size or draw count");
                // Interleave both layouts so that the same variation in shading can
                // occur in either one. No tolerance for a repeatable difference.
                for (let i=1;i<5;i++) {
                    select(original);
                    ordinary.push(drawAgain().actual);
                    select(ids);
                    compact.push(drawAgain().actual);
                }
                layout = compareSamples(ordinary,compact);
                if (layout.gap>3 || layout.stable)
                    errors.push(api+" "+name+" stable compact vertex mismatch "+JSON.stringify(layout));
                for (const {slot} of rigidModels) renderer.dropModel(original[slot]);
                if (renderer.statistics.geometry.usedBytes!==fullBytes-savedBytes)
                    throw new Error(name+" wrong compact resident size");
            }
            const native = decode(samples);
            const reference = api === "webgl2" && lowerLeft ? decode(lowerLeft) : native;
            if (jointCount > 0 && count > models.length) {
                const split = put(new Uint8Array(count*64));
                let n = 0;
                for (let i=0;i<models.length;i++) {
                    const at = records/4+i*16;
                    for (let j=0;j<words[at+7];j++,n++) {
                        const to = split/4+n*16;
                        words.set(words.subarray(at,at+16),to);
                        words.set([n,Number(j<words[at+5]),Number(j<words[at+6]),1],to+4);
                    }
                }
                const separate = drawAgain(split,n);
                if (n!==count || separate.metrics[5]!==count || (resolution && separate.metrics[6]!==count))
                    throw new Error("Unexpected pose draw count "+name);
                const packed = [actual], individual = [separate.actual];
                for (let i=0;i<2;i++) {
                    packed.push(drawAgain(records,models.length).actual);
                    individual.push(drawAgain(split,n).actual);
                }
                const { drift, gap, changed } = compareSamples(packed,individual);
                if (gap > 3) errors.push(api+" "+name+" stable color mismatch "+gap);
                // A flat ID per instance isolates silhouette and depth from lighting and interpolated colors.
                // Saturate positive vertex colors in one or two channels on this opaque fixture.
                for (let i=0;i<count;i++) {
                    const mode = instances/4+i*24+23;
                    floats[mode] = (floats[mode] & ~7) | 1;
                    const id = i===0 ? 0 : 1+(i-1)%6;
                    floats.set([(id&1)*64,(id&2)*32,(id&4)*16],mode-7);
                }
                const solid = drawAgain(records,models.length).actual;
                const unbatched = drawAgain(split,n).actual;
                let shapeChanges = 0;
                for (let i=0;i<solid.length;i++) if (solid[i]!==unbatched[i]) shapeChanges++;
                if (shapeChanges) errors.push(api+" "+name+" coverage changes "+shapeChanges);
                results.push({ name:name+"-split", changed, drift, gap, shapeChanges, draws:separate.metrics[5], shadows:separate.metrics[6] });
            }
            await renderer.workDone?.();
            if (api === "webgl2") {
                const error = canvas.getContext("webgl2").getError();
                if (error) throw new Error(name+" WebGL error "+error);
            }
            let cursor = 0, wrong = 0, peak = 0, total = 0, upperLeftWrong = 0;
            for (let y=step/2;y<height;y+=step) for (let x=step/2;x<width;x+=step) {
                const at = (y*width+x)*4;
                let diff = 0, upper = 0;
                for (let c=0;c<3;c++) {
                    upper = Math.max(upper,Math.abs(actual[at+c]-native[cursor]));
                    diff = Math.max(diff,Math.abs(actual[at+c]-reference[cursor++]));
                }
                if (upper > 3) upperLeftWrong++;
                if (diff > 3) wrong++;
                peak = Math.max(peak,diff);
                total += diff;
            }
            if (cursor !== reference.length || !cursor) throw new Error("Incomplete picture "+name);
            const stats = renderer.statistics;
            const gridBytes = stats.lightGridUsage.uploadedBytes - before;
            if (shape && stats.lightGridUsage.usedBytes!==shape[0]*shape[1]*shape[2]*14)
                throw new Error(name+" missing resident grid");
            if (name==="doorway-dim" && (!reuse || gridBytes!==0))
                throw new Error("Brightness must change while retaining the closed room's cells");
            if (image && stats.textureUsage.usedBytes!==imageWidth*imageHeight*4)
                throw new Error(name+" wrong reflection texture size");
            results.push({ name, samples:cursor/3, wrong, upperLeftWrong, peak, mean:total/(cursor/3),
                draws:metrics[5], shadows:metrics[6], gridBytes, rigid:rigidModels.length, fullBytes, savedBytes, layout });
            if (image) renderer.texture(2,2,0,imageWidth,imageHeight,0,0,0,0,0,0,false,false,false);
            for (const id of ids) renderer.dropModel(id);
            if (stats.textureUsage.usedBytes || stats.geometry.usedBytes)
                throw new Error(name+" still owns a texture or mesh");
        }
        if (resident) renderer.dropLightGrid(1);
        if (renderer.statistics.lightGridUsage.usedBytes) throw new Error("Still owns a light grid");
        return { results, errors, adapter:renderer.statistics.adapter };
    } finally { renderer.dispose(); }
}

async function main() {
    const root = path.resolve(__dirname,"../../src/Duxel.Browser.App/wwwroot");
    const fixtures = process.argv.slice(2).flatMap(dir => {
        const files = fs.readdirSync(dir).filter(f=>f.endsWith(".replay.json")).sort();
        assert(files.length, "No mesh fixtures in "+dir);
        return files.map(f => JSON.parse(fs.readFileSync(path.join(dir,f),"utf8")));
    });
    assert(fixtures.length,"Supply a native capture folder");
    const browser = await chromium.launch({ channel:process.env.DUXEL_BROWSER || "msedge", headless:true });
    try {
        const page = await browser.newPage(), failures = [];
        page.on("pageerror",e=>failures.push(e.message));
        await page.route("**/*",route=>{
            const url = new URL(route.request().url());
            if (url.origin==="http://127.0.0.1") {
                if (url.pathname==="/") return route.fulfill({ contentType:"text/html",body:"<!doctype html><title>Mesh replay</title>" });
                if (/^\/[a-z0-9-]+\.js$/.test(url.pathname))
                    return route.fulfill({ path:path.join(root,url.pathname.slice(1)),contentType:"text/javascript" });
            }
            return route.abort();
        });
        await page.goto("http://127.0.0.1/");
        console.log("Chromium",browser.version());
        for (const api of ["webgl2","webgpu"]) {
            const { results, errors, adapter } = await page.evaluate(replay,{api,fixtures});
            console.log(api,adapter,JSON.stringify(results));
            failures.push(...errors);
            for (const r of results) if (!r.draws || (r.samples && (r.wrong > r.samples*.005 || r.mean > 1)))
                failures.push(api+" "+r.name+" differs from the reference");
        }
        assert.deepEqual(failures,[]);
        console.log("PASS",fixtures.length,"native fixtures in WebGL 2 and WebGPU");
    } finally { await browser.close(); }
}
main().catch(e=>{console.error(e);process.exitCode=1;});
