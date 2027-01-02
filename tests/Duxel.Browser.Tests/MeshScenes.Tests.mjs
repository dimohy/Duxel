// node --test tests/Duxel.Browser.Tests/MeshScenes.Tests.mjs
// Both renderers must draw the ranges that BrowserRenderer.DrawScene packs, each instance with its own model,
// joints, textures, light and light grid, and in the right order with the 2D content.
import assert from "node:assert/strict";
import { test } from "node:test";
import { isDeepStrictEqual } from "node:util";
import { webGlScreen } from "./SimulatedWebGl.mjs";
import { webGpuScreen } from "./SimulatedWebGpu.mjs";

const root = process.env.DUXEL_BROWSER_SCRIPTS ? new URL(process.env.DUXEL_BROWSER_SCRIPTS) : new URL("../../src/Duxel.Browser.App/wwwroot/",import.meta.url);
const { geometryPages } = await import(new URL("geometry-pages.js",root));

function random(seed) {
    let state = seed*7919;
    return n => (state = (state*1103515245+12345)&0x7fffffff)%65521%n;
}

// Report the first draw that differs. A description of whole pictures would take minutes.
function compare(actual,expected) {
    if (isDeepStrictEqual(actual,expected)) return;
    if (expected?.volumes) expected.volumes.forEach((cells,i) => assert(isDeepStrictEqual(actual.volumes?.[i],cells),"The volume "+i+" has every cell"));
    if (Array.isArray(actual) && Array.isArray(expected)) {
        expected.forEach((draw,i) => { if (i<actual.length) compare(actual[i],draw); });
        assert.equal(actual.length,expected.length,"The picture has every draw");
    }
    for (const part of ["shadow","post","light"]) if (actual?.[part] && expected?.[part]) compare(actual[part],expected[part]);
    assert.deepEqual(actual,expected);
}

async function meshScreen(api,vendor = "intel") {
    const webGl = api === "webgl2";
    const s = webGl ? webGlScreen(undefined,"ANGLE ("+vendor.toUpperCase()+")") : await webGpuScreen(800,600,["texture-compression-bc"],vendor);
    const {renderer,heap,device} = s;
    const identity = heap.put(new Float32Array([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1])), shapes = heap.put(new Uint8Array(4096));
    // .NET packs every scene and every model into the same memory. A renderer that keeps a view of it draws wrong numbers.
    const block = heap.put(new Uint8Array(2*1024*1024)), pixels = heap.put(new Uint8Array(4));
    const textures = new Map([[0,{picture:"image 255",opaque:true}]]), models = new Map();
    let nextModel = 0, nextGrid = 0, expected = null, counts, depthScope, written;

    function rectangle(first,texture = 0,width = 800,secondary = 0) {
        renderer.upload(2,shapes,4096,0,0,0);
        renderer.layer(identity,0,0,800,600,false,0);
        renderer.state(0,0,width,600,0,0,1,texture,secondary,false,0,false);
        renderer.draw(1,0,first,1,1);
        expected.push({first,source:textures.get(texture).picture});
    }
    function model(vertices,indices,skinned,reupload = false,rigid = !skinned) {
        const size = rigid ? 9 : 14;
        const tag = ++nextModel, numbers = heap.localHeapViewF32().subarray(block/4,block/4+vertices*size).fill(0);
        const at = block+vertices*size*4, order = heap.localHeapViewU32().subarray(at/4,at/4+indices);
        for (let i=0;i<vertices;i++) numbers.set([tag,i],i*size);
        if (skinned) for (let i=0;i<vertices;i++) numbers[i*14+10] = 1;
        for (let i=0;i<indices;i++) order[i] = (i*7+tag)%vertices;
        const item = {tag,skinned,shape:[...order].map(i => tag+"/"+i).join(" "),triangles:indices/3};
        item.id = rigid ? renderer.model(block,vertices,at,indices,reupload,true)
            : renderer.model(block,vertices,at,indices,reupload);
        models.set(tag,item);
        return item;
    }
    function drop(item) {
        renderer.dropModel(item.id);
        models.delete(item.tag);
    }
    function texture(id,value,opaque) {
        heap.localHeapViewU8()[pixels] = value;
        renderer.texture(id,0,0,1,1,0,0,1,1,pixels,4,false,false,opaque);
        textures.set(id,{picture:"image "+value,opaque});
    }
    // The cells of a light grid as BrowserRenderer.LightGrid.cs sends them. The reference keeps its own copy.
    function lightGrid(near,far = null) {
        const id = ++nextGrid, levels = far ? [near,far] : [near];
        renderer.createLightGrid(id,...near,...far ?? [0,0,0]);
        const own = [8,4,2].flatMap(bytes => levels.map(([w,h,d]) => new Uint8Array(w*h*d*bytes)));
        // Without a far level, both levels read the same volumes.
        const cells = far ? own : own.flatMap(x => [x,x]);
        return {id,levels,cells};
    }
    function light(grid,level,[x,y,z],[w,h,d],value) {
        const [width,height] = grid.levels[level], count = w*h*d, bytes = heap.localHeapViewU8();
        let at = block;
        [8,4,2].forEach((size,part) => {
            const target = grid.cells[2*part+level];
            for (let i=0;i<count*size;i++) bytes[at+i] = value(part,i);
            for (let i=0;i<count;i++) {
                const cell = ((z+Math.floor(i/(w*h)))*height+y+Math.floor(i/w)%h)*width+x+i%w;
                target.set(bytes.subarray(at+i*size,at+(i+1)*size),cell*size);
            }
            at += count*size;
        });
        renderer.writeLightGrid(grid.id,level,x,y,z,w,h,d,block);
        bytes.fill(255,block,at);
    }
    // Pack a scene as DrawScene does. Returns the draws that the target must receive.
    function scene({view,light,strength,resolution,effects = null,scope,batches,grid}) {
        const floats = heap.localHeapViewF32(), words = heap.localHeapViewU32();
        const instanceCount = batches.reduce((sum,b) => sum+b.instances.length,0), jointCount = batches.reduce((sum,b) => sum+b.joints.length,0);
        const records = block+464, instances = records+batches.length*64, joints = instances+instanceCount*96, weights = joints+jointCount*64;
        floats.fill(NaN,block/4,block/4+116);
        floats[block/4] = view;
        floats[block/4+40] = light;
        floats[block/4+56] = strength;
        if (effects) floats.set(effects,block/4+60);
        const constants = Array.from({length:48},(_,i) => view*100+i);
        if (grid) floats.set(constants,block/4+68);
        let instance = 0, joint = 0;
        batches.forEach((b,i) => {
            const at = (records+i*64)/4;
            words.set([b.model.id,b.texture ?? 0,0,b.solid,instance,b.camera,b.shadow,b.instances.length,...b.maps ?? [0,0],0],at);
            words[at+10] = b.maps?.[2] ?? 0;
            floats[at+2] = b.opacity ?? 1;
            words.set(b.network ? [weights+i*16,16,b.network[0],b.network[1]] : [0,0,0,0],at+11);
            if (b.network) floats[(weights+i*16)/4] = b.network[2];
            b.instances.forEach(({tag,mode},n) => {
                const start = (instances+(instance+n)*96)/4;
                floats.fill(0,start,start+24);
                floats[start+16] = tag;
                floats[start+23] = mode+8*joint;
            });
            b.joints.forEach((tag,n) => floats[(joints+(joint+n)*64)/4] = tag);
            instance += b.instances.length;
            joint += b.joints.length;
        });
        const nextScope = scope ?? ++counts.scope;
        if (depthScope !== nextScope) written = 0;
        renderer.layer(identity,0,0,800,600,true,depthScope = nextScope);
        // Each draw compares its depth with the ones before it in the same buffer.
        const draws = (casting,buffer) => batches.flatMap(b => {
            const image = textures.get(b.texture ?? 0), solid = b.solid===2 || b.solid===1 && (image.opaque || !!b.maps?.[2]);
            const opacity = b.opacity ?? 1, blended = !(solid && opacity===1) || vendor==="nvidia";
            const range = b.instances.slice(...casting ? [b.shadow] : [0,b.camera]), depth = buffer.written;
            if (range.length) {
                counts.draws++;
                buffer.written++;
                if (casting) counts.shadowDraws++;
                else {
                    counts.meshes += range.length;
                    counts.triangles += range.length*b.model.triangles;
                }
            }
            return range.map(({tag,mode}) => ({shape:b.model.shape,instance:tag,mode,bone:b.model.skinned ? b.joints[0] : null,depth,
                camera:casting ? light : view, image:casting && solid ? null : image.picture,
                ...casting ? {} : {opacity,blended,mapping:[1,1,0,0],maps:(b.maps ?? []).filter(Boolean).map(id => textures.get(id).picture),network:b.network ?? null}}));
        });
        const shadow = resolution ? draws(true,{written:0}) : null, buffer = {written:effects ? 0 : written};
        const colors = draws(false,buffer).map(x => ({...x,shadow,light:grid ? {constants,volumes:grid.cells} : null}));
        if (!effects) written = buffer.written;
        expected.push(...effects ? [{post:colors,effects}] : colors);
        renderer.meshes(0,0,800,600,block,resolution,!!effects,1,records,batches.length,instances,instanceCount,joints,jointCount,grid?.id ?? 0);
        // The call has ended, and .NET can write its next scene.
        floats.fill(-1,block/4,(weights+batches.length*16)/4);
    }
    // DrawParticles in BrowserRenderer.Particles.cs.
    function particles(system,collisions,visible = true) {
        heap.localHeapViewF32()[block/4] = system.id;
        renderer.layer(identity,0,0,800,600,false,0);
        renderer.state(0,0,visible ? 800 : 0,600,0,0,1,0,0,false,0,false);
        renderer.particleFrame(system.id,system.steps ? 0 : block,system.steps ? 64 : 0,64,0,0,800,600,.01,1,1,5,5,1,collisions,1);
        system.steps = (system.steps ?? 0)+collisions+1;
        if (visible) expected.push({system:system.id,steps:system.steps});
    }
    function group(id,content,onePass) {
        renderer.target(id,0,0,800,600,800,600,0,0,onePass);
        const outer = expected;
        expected = [];
        depthScope = undefined;
        content();
        textures.set(id,{picture:expected,opaque:false});
        expected = outer;
    }
    // onePass is what StaysOpen in BrowserRenderer.cs finds out before the frame.
    function frame(update,content,onePass) {
        counts = {draws:0,shadowDraws:0,meshes:0,triangles:0,scope:0};
        renderer.begin(0,false);
        update?.();
        renderer.target(0,0,0,800,600,0,0,0,0,onePass);
        expected = [];
        depthScope = undefined;
        content();
        const result = renderer.end();
        compare(webGl ? device.canvas.picture : s.picture,expected);
        assert.deepEqual([result[3],result[4],result[6]],[counts.meshes,counts.triangles,counts.shadowDraws]);
    }
    return {renderer,device,heap,model,drop,models,texture,rectangle,scene,lightGrid,light,particles,group,frame};
}
const both = (name,run) => {
    for (const api of ["webgpu","webgl2"]) test(name+" ("+api+")",async t => {
        t.mock.timers.enable({apis:["setTimeout"]});
        await run(await meshScreen(api),api,t);
    });
};
const instances = (first,count,mode = 0) => Array.from({length:count},(_,i) => ({tag:first+i,mode}));
const batch = (model,first,count,more) => ({model,solid:1,camera:count,shadow:0,instances:instances(first,count),joints:[],...more});

both("the light and the camera draw their own ranges of the same instances",async s => {
    const box = s.model(8,36), figure = s.model(30,60,true);
    const scene = {view:1,light:2,strength:.5,resolution:1024,batches:[
        batch(box,100,6,{camera:4,shadow:2}),
        batch(figure,200,3,{joints:[70,71]}),
        batch(figure,300,2,{joints:[80,81],solid:0}),
        batch(box,400,5,{camera:0}),
        batch(box,500,5,{shadow:5,solid:2})
    ]};
    for (let i=0;i<3;i++) s.frame(null,() => s.scene(scene));
});

both("water mode survives odd joint offsets without moving later skeletons",async s => {
    const skin=s.model(28,54,true), sheet=s.model(4,6);
    const scene={view:2,light:3,strength:.5,resolution:0,batches:[
        batch(skin,40,1,{joints:[52]}),
        batch(sheet,41,2,{solid:0,opacity:Math.fround(.54),instances:instances(41,2,4)}),
        batch(skin,43,1,{joints:[64,65]}),
        batch(sheet,44,1,{solid:0,opacity:Math.fround(.27),instances:instances(44,1,3)})
    ]};
    s.frame(null,()=>s.scene(scene));
});

both("scenes, isolated surfaces, paint groups and 2D content keep their order",async s => {
    const box = s.model(8,36), hill = s.model(5000,300);
    const world = (view,more) => ({view,light:view+100,strength:.5,resolution:1024,batches:[batch(box,view*10,3),batch(hill,view*10+5,1)],...more});
    for (let i=0;i<3;i++) s.frame(() => {
        s.group(9,() => { s.rectangle(1); s.scene(world(1)); s.rectangle(2); });
        s.group(10,() => { s.scene(world(2,{effects:[.5,.25,0,0]})); s.scene(world(3,{effects:[.5,0,0,1]})); });
    },() => {
        s.rectangle(3,9);
        s.scene(world(4,{resolution:0}));
        s.scene(world(5));
        s.rectangle(4,10);
        s.scene(world(6));
        s.scene(world(7,{effects:[0,0,1,0]}));
        s.scene(world(8,{resolution:0,effects:[0,1,1,0]}));
        // The next frame draws into the group that is a second image and a material map here.
        s.rectangle(5,10,800,9);
        s.scene({view:9,light:9,strength:.5,resolution:512,batches:[batch(box,90,3,{texture:9,camera:2}),batch(box,95,1,{maps:[9,10]})]});
    });
});

both("materials and transparency choose the program",async s => {
    // .NET sends large ids as negative numbers.
    const box = s.model(8,36), far = 2_300_000_001|0;
    s.frame(() => {
        for (const id of [21,22,23]) s.texture(id,id,false);
        s.texture(far,24,false);
        s.texture(25,25,true);
    },() => s.scene({view:1,light:2,strength:.5,resolution:1024,batches:[
        batch(box,10,2),
        batch(box,20,2,{opacity:.5}),
        batch(box,30,2,{texture:21}),
        batch(box,40,2,{texture:21,solid:2}),
        batch(box,50,2,{texture:25}),
        batch(box,60,2,{texture:25,solid:0}),
        batch(box,70,2,{texture:25,maps:[21,22]}),
        batch(box,80,2,{texture:21,maps:[22,23]}),
        batch(box,90,2,{texture:21,maps:[22,23,far]}),
        batch(box,100,2),
        batch(box,110,2,{texture:22,maps:[21,23,far],network:[16,1,.25]}),
        batch(box,120,2,{texture:23,maps:[21,23,far],network:[8,2,.75],opacity:.5}),
        batch(box,130,2,{texture:22,maps:[21,23,far],network:[16,1,.25],opacity:.75}),
        batch(box,140,2,{texture:far,maps:[far,far]})
    ]}));
});

test("a scene without its own passes keeps the pass open, and later shadow maps interrupt it",async t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = await meshScreen("webgpu"), box = s.model(8,36);
    const world = {view:1,light:2,strength:.5,resolution:1024,batches:[batch(box,10,2)]};
    const passes = content => {
        s.frame(null,content);
        return s.device.passes.map(({color}) => color?.loadOp ?? "shadow").join();
    };
    assert.equal(passes(() => { s.rectangle(1); s.scene(world); s.rectangle(2); }),"shadow,clear");
    assert.equal(passes(() => { s.rectangle(1); s.scene({...world,effects:[1,0,0,0]}); s.rectangle(2); }),"shadow,clear,clear");
    // Both scenes are in one layer with one depth buffer.
    world.scope = 1;
    assert.equal(passes(() => { s.scene({...world,resolution:0}); s.scene(world); }),"shadow,clear");
    assert.equal(passes(() => { s.scene(world); s.scene(world); }),"shadow,clear,shadow,load");
});

// The passes of a frame, with what they load and store: colors and depth.
const summary = ({passes}) => passes.map(({steps,color,depth}) => steps ? "steps" : !color ? "shadow"
    : [color.loadOp,color.storeOp,depth.depthLoadOp,depth.depthStoreOp].join(" "));

test("one pass draws a whole target and drops its samples",async t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = await meshScreen("webgpu"), box = s.model(8,36), snow = {id:3};
    const world = (view,resolution) => ({view,light:2,strength:.5,resolution,batches:[batch(box,view*10,2),batch(box,view*10+5,1)]});
    for (const [onePass,samples] of [[true,"clear discard clear discard"],[false,"clear store clear store"],[true,"clear discard clear discard"]]) {
        s.frame(() => s.group(9,() => {
            s.scene(world(1,0));
            s.scene(world(2,0));
        },onePass),() => {
            s.rectangle(1,9);
            s.scene(world(3,0));
            s.particles(snow,1);
            s.scene(world(4,1024));
            s.particles(snow,2);
            s.rectangle(2,0,100);
            s.scene(world(5,0));
            s.scene(world(6,0));
        },onePass);
        assert.deepEqual(summary(s.device),[samples,"steps","shadow","steps",samples]);
        assert.equal(s.device.depthClears,1+3);
    }
});

test("an interrupted pass keeps its samples, and an isolated surface never does",async t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = await meshScreen("webgpu"), box = s.model(8,36);
    const world = {view:1,light:2,strength:.5,resolution:1024,batches:[batch(box,10,2)]}, kept = "store clear store", dropped = "clear discard clear discard";
    s.frame(null,() => { s.scene({...world,resolution:0}); s.scene(world); s.scene(world); });
    assert.deepEqual(summary(s.device),["shadow","clear "+kept,"shadow","load store load store"]);
    assert.equal(s.device.depthClears,2);
    s.frame(null,() => { s.scene({...world,effects:[1,0,0,0]}); s.scene({...world,effects:[0,1,0,0]}); });
    assert.deepEqual(summary(s.device),["shadow",dropped,"clear "+kept,"shadow",dropped,"load store load store"]);
    s.frame(null,() => s.scene({...world,effects:[1,0,0,0]}),true);
    assert.deepEqual(summary(s.device),["shadow",dropped,dropped]);
});

test("particles take their steps before the pass, also twice in a frame",async t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = await meshScreen("webgpu"), a = {id:1}, b = {id:2};
    for (const collisions of [0,1,2,3,0,1,0,2]) {
        s.frame(() => s.group(9,() => s.particles(a,collisions),true),() => {
            s.rectangle(1,9);
            s.particles(a,collisions);
            s.particles(b,collisions,false);
            s.particles(a,collisions);
            s.particles(b,collisions);
            s.particles(a,collisions);
        },true);
        assert.deepEqual(summary(s.device).filter(x => x!=="steps"),Array(2).fill("clear discard clear discard"));
    }
    const step = () => s.frame(null,() => s.particles(a,1),true);
    step();
    const {size} = s.device.buffers;
    for (let i=0;i<5;i++) step();
    assert.equal(s.device.buffers.size,size,"Two buffers are enough for one draw in each frame");
});

test("attachments that keep no samples need no memory",async t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    GPUTextureUsage.TRANSIENT_ATTACHMENT = 32;
    t.after(() => delete GPUTextureUsage.TRANSIENT_ATTACHMENT);
    const s = await meshScreen("webgpu"), box = s.model(8,36);
    const world = {view:1,light:2,strength:.5,resolution:1024,batches:[batch(box,10,2)]};
    const draw = onePass => {
        s.frame(null,() => s.scene(world),onePass);
        return [...s.device.textures].filter(x => x.sampleCount===4).map(({usage}) => Boolean(usage&32));
    };
    assert.deepEqual(draw(false),[false,false]);
    for (let i=0;i<3;i++) {
        // Do not allocate again for a short change.
        for (let f=1;f<60;f++) assert.deepEqual(draw(true),[false,false]);
        for (let f=0;f<5;f++) assert.deepEqual(draw(true),[true,true]);
        for (let f=0;f<=i;f++) assert.deepEqual(draw(false),[false,false]);
    }
    const {created} = s.device;
    for (let f=0;f<100;f++) draw(f%2===0);
    assert.equal(s.device.created,created);
    // Two groups of one size share an attachment only when it suits both.
    for (let f=0;f<3;f++) s.frame(() => {
        for (const id of [11,12,13]) s.group(id,() => {
            s.scene(world);
            if (id===12) s.scene(world);
        },id!==12);
    },() => { for (const id of [11,12,13]) s.rectangle(id,id); },true);
});

both("NVIDIA GPUs blend solid surfaces too",async (_,api) => {
    const s = await meshScreen(api,"nvidia"), box = s.model(8,36);
    s.frame(null,() => s.scene({view:1,light:2,strength:.5,resolution:1024,batches:[batch(box,10,2),batch(box,20,2,{opacity:.5}),batch(box,30,2,{solid:0})]}));
});

// Every program that a renderer has asked for. A light grid adds some, but only for apps that have one.
const programCount = (s,api) => api==="webgpu" ? s.device.pipelines.length : s.device.calls.linkProgram;

both("the camera reads the light grid of its scene",async (s,api) => {
    const box = s.model(8,36), figure = s.model(30,60,true), before = programCount(s,api), next = random(5);
    await new Promise(setImmediate); // Finish preparing the joint inputs started by the first skinned model.
    for (const id of [21,22,23]) s.frame(() => s.texture(id,id,false),() => {});
    const scene = (view,grid,more) => ({view,light:view+100,strength:.5,resolution:1024,grid,batches:[
        batch(box,view*100,4,{camera:3,shadow:1}),
        batch(figure,view*100+10,2,{joints:[7,8],solid:0}),
        batch(box,view*100+20,2,{texture:21,maps:[22,23]}),
        batch(box,view*100+30,2,{texture:21,maps:[22,23,21],opacity:.5}),
        batch(box,view*100+40,2,{texture:22,maps:[21,23,22],network:[16,1,.25]}),
        batch(box,view*100+50,2,{texture:22,maps:[21,23,22],network:[16,1,.25],opacity:.5}),
        batch(box,view*100+60,2,{opacity:.5})
    ],...more});
    s.frame(null,() => s.scene(scene(1)));
    const links = programCount(s,api);
    s.renderer.prepareLightGrids();
    const prepared = programCount(s,api);
    assert.equal(prepared-links,api==="webgpu" ? 16 : 2,"Both vertex layouts use the light grid");
    await new Promise(setImmediate); // WebGPU has compiled its pipelines.
    const wide = s.lightGrid([12,8,6],[8,4,8]), single = s.lightGrid([5,7,4]);
    for (let i=0;i<20;i++) {
        // Boxes of every size, as UiLightGrid.Collect returns them.
        for (const grid of [wide,single]) grid.levels.forEach((size,level) => {
            if (i>0 && next(3)===0) return;
            const from = size.map(n => i===0 ? 0 : next(n)), box = size.map((n,axis) => i===0 ? n : 1+next(n-from[axis]));
            const seed = next(251);
            s.light(grid,level,from,box,(part,k) => (k*7+part*31+seed)%251);
        });
        s.frame(() => s.group(9,() => s.scene(scene(2,wide,{resolution:0}))),() => {
            s.rectangle(1,9);
            s.scene(scene(3,wide));
            s.scene(scene(4));
            s.scene(scene(5,single,{effects:[.5,0,0,1]}));
            s.scene(scene(6,wide,{resolution:0}));
        });
        // WebGL links the programs with a decoder once a scene needs them.
        assert.equal(programCount(s,api)-prepared,api==="webgpu" ? 0 : 2,"Further scenes need no further programs");
    }
    assert.equal(links-before,api==="webgpu" ? 0 : 2);
    const volumes = () => [...s.device.textures].filter(texture => texture.volume).length;
    assert.equal(volumes(),6+3);
    s.renderer.dropLightGrid(single.id);
    assert.equal(volumes(),6);
    // The other grid still draws, and a new one takes the place of the old one.
    const again = s.lightGrid([4,4,4],[4,4,4]);
    s.light(again,1,[0,0,0],[4,4,4],(_,k) => k%200);
    s.frame(null,() => { s.scene(scene(7,wide)); s.scene(scene(8,again)); });
    s.renderer.dispose();
    assert.equal(volumes(),0,"Every volume is freed");
});

test("a scene with a light grid never appears without it while programs are being compiled",async t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const world = (model,grid) => ({view:1,light:2,strength:.5,resolution:1024,grid,batches:[batch(model,10,2),batch(model,20,2,{solid:0})]});
    const gpu = await meshScreen("webgpu"), box = gpu.model(8,36);
    let finish;
    gpu.device.compiling = new Promise(resolve => finish = resolve);
    const before = gpu.device.pipelines.length;
    gpu.renderer.prepareLightGrids();
    assert.equal(gpu.device.pipelines.length-before,8,"A rigid-only scene prepares one set of pipelines");
    const grid = gpu.lightGrid([4,4,4]), started = gpu.device.pipelines.length;
    for (let i=0;i<2;i++) gpu.frame(null,() => gpu.scene(world(box,grid)));
    assert.deepEqual(gpu.device.pipelines.slice(started),["Now Solid light scene","Now Light scene"],"Only the first draw waits for a pipeline");
    finish();
    await gpu.device.compiling;
    gpu.frame(null,() => gpu.scene(world(box,grid)));

    const gl = await meshScreen("webgl2"), cube = gl.model(8,36), volumes = gl.lightGrid([4,4,4]);
    gl.renderer.prepareLightGrids();
    gl.device.compiled = false;
    // The shadow map has no light, and its general program draws the same shadows.
    gl.frame(null,() => gl.scene({...world(cube,volumes),resolution:0}));
    gl.device.compiled = true;
    gl.frame(null,() => gl.scene(world(cube,volumes)));
});

test("meshes are drawn while a faster program is still being compiled",async t => {
    t.mock.timers.enable({apis:["setTimeout"]});
    const s = await meshScreen("webgl2"), box = s.model(8,36);
    s.device.compiled = false;
    const world = {view:1,light:2,strength:.5,resolution:1024,batches:[batch(box,10,2),batch(box,20,2,{solid:0})]};
    // The simulated context reports the texture that the general program reads.
    const programs = () => {
        const used = new Set(), {useProgram} = s.device.context;
        s.device.context.useProgram = program => { used.add(program); useProgram(program); };
        try { s.frame(null,() => s.scene(world)); }
        catch (error) { if (s.device.compiled) throw error; }
        s.device.context.useProgram = useProgram;
        return used.size;
    };
    assert.equal(programs(),1);
    s.device.compiled = true;
    assert.equal(programs(),3);
});

both("random frames draw every instance with its own data",async (s,api) => {
    const next = random(api.length), pool = [];
    for (let id=20;id<26;id++) s.frame(() => s.texture(id,id,id%2===0),() => {});
    for (let f=0;f<60;f++) {
        const scenes = Array.from({length:next(4)},(_,i) => {
            const batches = Array.from({length:next(7)},(_,b) => {
                if (pool.length<3 || next(4)===0) pool.push(s.model(3+next(next(5) ? 200 : 9000),3+3*next(100),next(2)===0));
                const count = 1+next(next(4) ? 12 : 600), camera = next(count+1), model = pool[next(pool.length)];
                return batch(model,f*1e5+i*1e4+b*1000,count,{camera,shadow:next(camera+1),solid:next(3),texture:[0,20+next(6)][next(2)],opacity:[1,1,1,.5][next(4)],
                    joints:model.skinned ? Array.from({length:1+next(300)},(_,j) => f*1e5+i*1e4+b*1000+j+.5) : []});
            });
            return batches.length ? {view:f*10+i+1,light:f*10+i+.5,strength:.5,resolution:[0,512,1024][next(3)],effects:[null,[.5,.5,0,0]][next(2)],batches} : null;
        }).filter(Boolean);
        const staysOpen = scenes => scenes.filter(({resolution,effects}) => resolution || effects).length<=1;
        const grouped = scenes.length>2 ? [scenes.pop()] : [];
        s.frame(() => { if (grouped.length) s.group(9,() => s.scene(grouped[0]),staysOpen(grouped)); },() => {
            for (const scene of scenes) {
                s.scene(scene);
                s.rectangle(next(9));
            }
        },staysOpen(scenes));
        while (pool.length>next(20)+1) s.drop(pool.splice(next(pool.length),1)[0]);
        assert.equal(s.renderer.statistics.models>=s.models.size,true);
    }
    s.renderer.dispose();
    if (api==="webgl2") assert.equal(s.device.live.size,0,"Every buffer is deleted");
});

// Any upload before the error can have failed. BrowserRenderer.Recover releases the models.
both("an error creates the tables, models and light grids of a scene again",async (s,api,t) => {
    let old = [], now = 0;
    // WebGL checks the frames of the next ten seconds itself.
    t.mock.method(performance,"now",() => now += 20000);
    for (let i=0;i<3;i++) {
        const figure = s.model(8,36,true), grid = s.lightGrid([6,4,8],[4,4,4]);
        const world = {view:1,light:2,strength:.5,resolution:1024,grid,batches:[batch(figure,10,300,{joints:[5]})]};
        grid.levels.forEach((size,level) => s.light(grid,level,[0,0,0],size,(_,k) => (k*3+i)%256));
        s.frame(null,() => s.scene(world));
        assert(old.every(buffer => buffer.destroyed));
        if (api==="webgpu") {
            const {VERTEX,INDEX,STORAGE,COPY_DST} = GPUBufferUsage;
            old = [...s.device.buffers].filter(({usage}) => [VERTEX,INDEX,STORAGE].includes(usage-COPY_DST));
            assert(old.length>=4*(i+1));
            assert.throws(() => s.device.fail("Out of memory"),/Out of memory/);
        } else {
            for (const table of s.device.tables) table.data = new Float32Array(0);
            s.device.error = 0x505;
            assert.throws(() => s.renderer.checkErrors(),/0x505/);
        }
        s.drop(figure);
        s.renderer.dropLightGrid(grid.id);
    }
    assert.equal([...s.device.textures].filter(texture => texture.volume).length,0);
});

both("ten scene visits distinguish shared, uploaded, pending and released resources",async (s,api) => {
    const r = s.renderer, stats = r.statistics;
    const shared = s.model(8,36), base = stats.geometry;
    const pixels = s.heap.put(new Uint8Array(16*16*4).fill(255));
    const material = (id,kind,w,h) => r.texture(id,kind,0,16,16,0,0,w,h,pixels,w*h*4,false,false,true);
    const picture = (model,grid) => s.frame(null,() => s.scene({
        view:1,light:2,strength:.5,resolution:0,grid,
        batches:[batch(shared,1,2),batch(model,4,1),batch(model,5,2)]
    }));
    for (let i=0;i<10;i++) {
        const outside = s.model(30,60,false,i>0), home = s.model(18,30,false,i>0);
        const garden = s.lightGrid([8,8,8],[4,4,4]), room = s.lightGrid([8,8,8]);
        s.light(garden,0,[0,0,0],[8,8,8],()=>1);
        s.light(garden,1,[0,0,0],[4,4,4],()=>2);
        s.light(room,0,[0,0,0],[8,8,8],()=>3);
        material(72,0,16,16);
        material(73,0,16,16);
        material(72,1,3,4);
        const before = stats.geometry, images = stats.textureUsage, grids = stats.lightGridUsage;
        assert.equal(before.usedBytes,base.usedBytes+48*36+90*4);
        assert.equal(before.reuploadedBytes,i*(48*36+90*4));
        assert.deepEqual(images,{count:2,usedBytes:2048,uploadedBytes:(i+1)*(2048+48),pendingReleaseBytes:0});
        assert.deepEqual(grids,{count:2,usedBytes:1088*14,uploadedBytes:(i+1)*1088*14,pendingReleaseBytes:0});
        picture(outside,garden);
        picture(home,room);
        picture(outside,garden);
        assert.deepEqual(stats.geometry,before);
        assert.deepEqual(stats.textureUsage,images);
        assert.deepEqual(stats.lightGridUsage,grids);
        s.drop(home);
        s.drop(outside);
        r.dropLightGrid(garden.id);
        r.dropLightGrid(room.id);
        material(72,2,0,0);
        material(73,2,0,0);
        assert.equal(stats.textureUsage.pendingReleaseBytes,api==="webgpu" ? 2048 : 0);
        picture(shared,null);
        assert.equal(stats.textureUsage.pendingReleaseBytes,0);
        assert.equal(stats.textureUsage.usedBytes+stats.lightGridUsage.usedBytes,0);
        assert.equal(stats.geometry.usedBytes,base.usedBytes);
        assert.equal(stats.geometry.reservedBytes,base.reservedBytes);
        assert.equal(images.usedBytes,2048);
        assert.equal(grids.count,2);
    }
});

both("mesh bytes follow the geometry owner, not a recycled model id",async s => {
    const stats = s.renderer.statistics, bytes = 1024*36+1536*4;
    const first = s.model(1024,1536), second = s.model(1024,1536);
    const before = stats.geometry;
    assert.equal(before.usedBytes,2*bytes);
    assert.equal(before.reservedBytes,180224);
    s.drop(first);
    const third = s.model(1024,1536);
    assert.equal(third.id,first.id);
    assert.equal(stats.geometry.reuploadedBytes,0);
    s.drop(second);
    s.drop(third);
    assert.equal(stats.models,0);
    assert.equal(stats.geometry.reservedBytes,0);
    const repeat = s.model(1024,1536,false,true);
    const current = stats.geometry;
    assert.equal(current.pages.length,1);
    assert.notEqual(current.pages[0].id,before.pages[0].id);
    assert.equal(current.pages[0].uploadedBytes,bytes);
    assert.equal(current.pages[0].reuploadedBytes,bytes);
    assert.equal(current.uploadedBytes,4*bytes);
    assert.equal(current.reuploadedBytes,bytes);
    assert.equal(before.pages[0].models,2);
    current.pages[0].usedBytes = 0;
    assert.equal(stats.geometry.pages[0].usedBytes,bytes);
    s.drop(repeat);
    assert.deepEqual(stats.geometry,{reservedBytes:0,usedBytes:0,uploadedBytes:4*bytes,reuploadedBytes:bytes,pages:[]});
});

both("rigid and full vertices have separate pages, even after id reuse",async (s,api) => {
    const stats = s.renderer.statistics, grid = s.lightGrid([4,4,4]);
    const before = programCount(s,api);
    const a = s.model(8,36), b = s.model(8,36);
    assert.equal(programCount(s,api),before);
    const full = s.model(8,36,false,false,false); // Old callers upload all attributes without a format flag.
    const actor = s.model(8,36,true);
    const compact = 8*36+36*4, original = 8*56+36*4;
    const view = stats.geometry;
    const indexBytes = 36/8*4; // This shape reserves 4.5 indices per vertex.
    assert.deepEqual(view.pages.map(p => [p.stride,p.models,p.reservedBytes,p.usedBytes]),
        [[36,2,4096*(36+indexBytes),2*compact],[56,2,4096*(56+indexBytes),2*original]]);
    const draw = model => s.frame(null,() => s.scene({view:7,light:9,strength:.5,resolution:512,grid,batches:[
        batch(b,11,1),batch(actor,12,2,{joints:[3],solid:0}),batch(model,14,1),batch(full,15,1),batch(b,16,1)
    ]}));
    draw(a);
    s.drop(a);
    const other = s.model(8,36,true);
    assert.equal(other.id,a.id);
    assert.equal(stats.geometry.reuploadedBytes,0);
    assert.equal(stats.geometry.usedBytes,compact+3*original);
    s.drop(other);
    const again = s.model(8,36,false,true);
    assert.equal(again.id,a.id);
    const prepared = programCount(s,api);
    draw(again);
    assert.equal(programCount(s,api),prepared);
    for (const model of [b,full,actor,again]) s.drop(model);
    assert.deepEqual(stats.geometry,{reservedBytes:0,usedBytes:0,uploadedBytes:3*(original+compact),
        reuploadedBytes:compact,pages:[]});
});

test("geometry page usage under sparse retention and continuous turnover",() => {
    const stats = {uploaded:0,modelCreates:0};
    let allocated = 0, destroyed = 0, fail = false;
    const pool = geometryPages({stats,
        create(v,i) { allocated += v*56+i*4; return {}; },
        destroy(p) { destroyed += p.reservedBytes; },
        write() { if (fail) throw Error("upload failed"); }
    });
    const add = q => pool.upload(0,q*4,0,q*6,false);
    const check = (pages,reserved,used) => {
        const view = stats.geometry;
        assert.equal(view.pages.length,pages);
        assert.equal(view.reservedBytes,reserved);
        assert.equal(view.reservedBytes,allocated-destroyed);
        assert.equal(view.usedBytes,used);
        assert.equal(view.reuploadedBytes,0);
        assert.equal(view.pages.reduce((sum,page) => sum+page.models,0),pool.count);
        assert(view.pages.every(p => p.usedBytes>0 && p.usedBytes<=p.reservedBytes));
    };
    const ids = Array.from({length:150},() => add(256));
    check(11,10223616,9523200);
    const kept = new Map();
    for (const id of ids) {
        const page = pool.models[id].page;
        if (kept.has(page)) pool.remove(id);
        else kept.set(page,id);
    }
    check(11,10223616,698368);
    for (const id of kept.values()) pool.remove(id);
    check(0,0,0);
    let state = 101;
    const insert = () => add(64+(((state = (Math.imul(state,1664525)+1013904223)>>>0)>>>8)%896));
    const active = Array.from({length:150},insert);
    for (let step=0;step<120;step++) {
        active.push(...Array.from({length:6},insert));
        active.splice(0,6).forEach(pool.remove);
    }
    check(24,23855104,21059168);
    fail = true;
    const before = stats.geometry;
    assert.throws(() => add(1024),/upload failed/);
    assert.throws(() => add(8),/upload failed/);
    assert.deepEqual(stats.geometry,before);
    assert.equal(stats.modelCreates,1020);
    assert.equal(stats.uploaded,before.uploadedBytes);
    pool.dispose();
    check(0,0,0);
    assert.equal(stats.models,0);
});

test("models share pages without overlapping",() => {
    for (let seed=1;seed<=20;seed++) {
        const next = random(seed), pages = new Set(), held = new Map();
        const geometry = geometryPages({
            create(vertices,indices) {
                const page = {vertexBuffer:new Int32Array(vertices),indexBuffer:new Int32Array(indices)};
                pages.add(page);
                return page;
            },
            destroy(page) { assert(pages.delete(page),"A page is destroyed once"); }
        });
        const own = ({page,base,first,vertices,count}) => [page.vertexBuffer.subarray(base,base+vertices),page.indexBuffer.subarray(first,first+count)];
        for (let i=0;i<600;i++) {
            if (next(5)<3) {
                const vertices = 1+next(next(20) ? 900 : 60000)*(next(50) ? 1 : 2), indices = 3*(1+next(vertices*2));
                const id = geometry.add(vertices,indices);
                assert(id>0 && !held.has(id));
                const [a,b] = own(geometry.models[id]);
                assert.deepEqual([a.length,b.length],[vertices,indices]);
                assert(a.every(x => x===0) && b.every(x => x===0),"The range is free");
                a.fill(id);
                b.fill(id);
                held.set(id,[a,b]);
            } else if (held.size) {
                const id = [...held.keys()][next(held.size)];
                for (const part of held.get(id)) {
                    assert(part.every(x => x===id),"No other model has written here");
                    part.fill(0);
                }
                held.delete(id);
                geometry.remove(id);
            }
            assert.equal(geometry.count,held.size);
            // The free ranges are all that the models have left.
            const sizes = new Map([...pages].map(page => [page,[page.vertexBuffer.length,page.indexBuffer.length]]));
            for (const id of held.keys()) {
                const {page,vertices,count} = geometry.models[id];
                sizes.get(page)[0] -= vertices;
                sizes.get(page)[1] -= count;
            }
            for (const [page,left] of sizes)
                assert.deepEqual([page.vertices,page.indices].map(free => free.reduce((sum,range) => sum+range.size,0)),left);
        }
        for (const id of held.keys()) geometry.remove(id);
        assert.equal(pages.size,0,"An empty page is destroyed");
        geometry.add(3,3);
        geometry.dispose();
        assert.equal(pages.size,0);
    }
});

test("shared buffers are little larger than the models in them",() => {
    const next = random(3);
    // Blocks have six indices for four corners. A closed smooth shape has about six for each vertex.
    const blocks = () => { const quads = 100+next(next(4) ? 600 : 2500); return [quads*4,quads*6]; };
    const smooth = () => { const vertices = 200+next(next(4) ? 2000 : 8000); return [vertices,vertices*6-36]; };
    for (const make of [blocks,smooth,() => next(2) ? blocks() : smooth()]) {
        let size = 0, used = 0, pages = 0, sum = 0, most = 0;
        const geometry = geometryPages({
            create(vertices,indices) { const bytes = vertices*56+indices*4; size += bytes; pages++; return {bytes}; },
            destroy(page) { size -= page.bytes; pages--; }
        });
        const add = () => { const [vertices,indices] = make(), bytes = vertices*56+indices*4; used += bytes; return {id:geometry.add(vertices,indices),bytes}; };
        const remove = ({id,bytes}) => { geometry.remove(id); used -= bytes; };
        const places = [];
        for (let step=0;step<60;step++) {
            // Walk to another place and replace a third of its models. The last three places stay.
            places.push(Array.from({length:60+next(60)},add));
            for (let i=0;i<30;i++) {
                const at = next(places.at(-1).length);
                remove(places.at(-1)[at]);
                places.at(-1)[at] = add();
            }
            if (places.length>3) places.shift().forEach(remove);
            if (step<5) continue;
            sum += size/used/55;
            most = Math.max(most,pages/geometry.count);
        }
        assert(sum<1.4,"The buffers take "+sum.toFixed(2)+" times the size of the models");
        assert(most<.6,"Most models share a page");
    }
    // One small model does not take megabytes.
    let bytes = 0;
    geometryPages({create(vertices,indices) { bytes = vertices*56+indices*4; return {}; },destroy() {}}).add(24,36);
    assert(bytes<300000);
});
