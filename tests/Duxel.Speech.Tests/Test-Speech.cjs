// Run after Duxel.Speech.Tests has emitted a command stream per clip.
// Supply playwright-core via NODE_PATH. All requests stay on the loopback server.
const fs = require('node:fs'), http = require('node:http'), path = require('node:path');
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const { chromium } = require('playwright-core');
const [root, recordings, plans, backend, lang, ...names] = process.argv.slice(2);
if (!names.length || !['wasm','webgpu'].includes(backend)) throw Error('Missing clips or backend.');
const web = path.resolve(__dirname, '../../src/Duxel.Speech/Web');
const pack = fs.readFileSync(path.join(root,lang,'tiny.dat'));
const hash = crypto.createHash('sha256').update(pack).digest('hex');
let downloads=0;
const server = http.createServer((req, res) => {
    assert.equal(req.method,'GET');
    res.setHeader('Cache-Control','no-store');
    if (req.url === '/') { res.setHeader('Content-Type','text/html'); return res.end('<title>Duxel.Speech test</title>'); }
    if (req.url === '/tiny.dat') { ++downloads; return res.end(pack); }
    if (req.url === '/favicon.ico') { res.writeHead(204); return res.end(); }
    if (!/^\/(speech|speech-worker|moonshine)\.js$|^\/speech\.wasm$/.test(req.url)) { res.writeHead(404); return res.end(); }
    res.setHeader('Content-Type',req.url.endsWith('js') ? 'text/javascript' : 'application/wasm');
    // Exercise the no-adapter branch without changing any inference kernel.
    if (backend === 'wasm' && req.url === '/speech-worker.js')
        res.write("Object.defineProperty(navigator,'gpu',{value:undefined});\n");
    res.end(fs.readFileSync(path.join(web,req.url)));
});

async function check(browser) {
    const origin = 'http://127.0.0.1:' + server.address().port;
    const page = await browser.newPage();
    page.on('console', m => console.error(m.text()));
    const external = [];
    await page.route('**/*', route => {
        if (route.request().url().startsWith(origin + '/')) return route.continue();
        external.push(route.request().url());
        return route.abort();
    });
    await page.goto(origin);
    const info = await page.evaluate(async ({ bytes, hash }) => {
        const api = await import('./speech.js'), id = api.create(), started = performance.now();
        const result = await api.open(id, './tiny.dat', bytes, hash);
        const split = result.indexOf('\n');
        globalThis.session = {api,id};
        return {backend:result.slice(0,split), vocab:result.slice(split+1).split('\0').length,initMs:performance.now()-started};
    }, {bytes:pack.length,hash});
    console.log(JSON.stringify(info));
    assert.equal(info.backend, backend);
    assert.equal(info.vocab, 32000);
    for (const clip of names) {
        const plan = JSON.parse(fs.readFileSync(path.join(plans,clip+'.json'),'utf8'));
        const audio = fs.readFileSync(path.join(recordings,clip+'.f32'));
        const pcm = new Int16Array(audio.length/4);
        for (let i=0; i<pcm.length; i++) pcm[i] = Math.max(-32768,Math.min(32767,Math.round(audio.readFloatLE(4*i)*32768)));
        const run = plan => page.evaluate(async ({plan,raw}) => {
            const bytes = Uint8Array.from(atob(raw), c=>c.charCodeAt(0));
            const {api,id} = globalThis.session;
            const start=performance.now();
            const result=await api.transcribe(id,plan.MemoryWords,plan.Limit,plan.Encoder,plan.Decoder,bytes);
            return { elapsedMs:performance.now()-start,pairs:JSON.parse(result) };
        },{plan,raw:Buffer.from(pcm.buffer).toString('base64')});
        const value = await run(plan);
        assert(value.pairs.every(Number.isFinite));
        const equal = value.pairs.length === plan.pairs.length &&
            value.pairs.every((v,i)=> i%2 || v === plan.pairs[i]);
        console.log(JSON.stringify({clip,equal,...value}));
        if (plan.scoring) {
            const {pairs} = await run(plan.scoring);
            assert.equal(pairs.length, 2 * plan.scoring.Limit);
            assert.equal(pairs.length, plan.scoring.scores.length);
            assert(pairs.every(Number.isFinite));
            const maxError = Math.max(...pairs.map((v,i)=>Math.abs(v-plan.scoring.scores[i])));
            console.log(JSON.stringify({clip,steps:pairs.length/2,maxError}));
            assert(maxError < .025, 'Reading scores differ from Vulkan');
        }
    }
    assert.equal(page.workers().length, 1);
    await Promise.all([
        page.workers()[0].waitForEvent('close', { timeout: 5000 }),
        page.evaluate(()=>session.api.close(session.id))
    ]);
    assert.deepEqual(external,[]);
    assert.equal(page.workers().length,0);
    const reopen=bad=>page.evaluate(async ({bad,bytes,hash})=>{
        const cache=await caches.open('duxel-speech-v1');
        const keys=await cache.keys();
        if(keys.length!==1 || !keys[0].url.endsWith('/tiny.dat')) throw Error('Expected just the model in storage');
        if(bad) await cache.put(keys[0],new Response('corrupt'));
        const api=await import('./speech.js'),id=api.create();
        try { return (await api.open(id,'./tiny.dat',bytes,hash)).split('\n')[0]; }
        finally { api.close(id); }
    },{bad,bytes:pack.length,hash});
    assert.equal(downloads,1);
    assert.equal(await reopen(false),backend);
    assert.equal(downloads,1,'Repeated warm download');
    assert.equal(await reopen(true),backend);
    assert.equal(downloads,2,'Did not replace a corrupt cache entry');
    assert.equal(await reopen(false),backend);
    assert.equal(downloads,2);
    assert.deepEqual(external,[]);
    console.error('PASS cached reopen, corrupt model recovery and reuse');
}

server.listen(0,'127.0.0.1',async ()=>{
    let browser;
    try {
        browser = await chromium.launch({channel:process.env.DUXEL_BROWSER || 'msedge',headless:true});
        await check(browser);
    } catch(error) { console.error(error);process.exitCode=1; }
    finally { await browser?.close();server.closeAllConnections();server.close(); }
});
