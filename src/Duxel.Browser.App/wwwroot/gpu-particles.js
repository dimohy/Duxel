// Each compute pass reads the previous state, then writes the other buffer.
// The vertex shader reads the final buffer directly, without a GPU -> JS round trip.
export const particleShader = /* wgsl */ `
struct Params {
    transform: mat4x4f, viewport: vec4f, shift: vec4f, mapping: vec4f,
    bounds: vec4f, stepInfo: vec4f, limits: vec4u, spin: f32,
}
struct Body { p: vec4f, motion: vec4f }
struct Seed { initial: Body, shape: vec4u }
@group(0) @binding(0) var<uniform> params: Params;
@group(0) @binding(1) var<storage,read> seeds: array<Seed>;
@group(0) @binding(2) var<storage,read> current: array<Body>;
@group(0) @binding(3) var<storage,read_write> next: array<Body>;
fn radius(i: u32) -> f32 { return params.stepInfo.y*bitcast<f32>(seeds[i].shape.x); }

@compute @workgroup_size(64)
fn simulate(@builtin(global_invocation_id) thread: vec3u) {
    let id = thread.x;
    if id>=params.limits.x { return; }
    var state = seeds[id].initial;
    if id<params.limits.y { state = current[id]; }
    var a = state.p;
    var b = state.motion;
    let r = radius(id);
    if params.limits.z==0u {
        let dt = params.stepInfo.x;
        b.z = max(0.0,b.z-dt*2.4);
        a = vec4f(a.xy+a.zw*(params.stepInfo.z*b.w*dt),a.zw);
        b.y *= max(0.0,1.0-dt*.7);
        b.x += b.y*dt;
    } else {
        var correction = vec2f(0);
        var change = vec2f(0);
        var spin = 0.0;
        for(var j=0u; j<params.limits.x; j++) {
            if j==id { continue; }
            let other = current[j].p;
            let d = other.xy-a.xy;
            if max(abs(d.x),abs(d.y))>=r+params.stepInfo.w { continue; }
            let d2 = dot(d,d);
            let minimum = r+radius(j);
            if d2>=minimum*minimum { continue; }
            let dist = sqrt(d2);
            var n: vec2f;
            if dist<.00001 {
                let key = min(id,j)*1664525u+max(id,j)*1013904223u;
                let angle = f32(key&65535u)*.000095873799;
                n = vec2f(cos(angle),sin(angle))*select(-1.0,1.0,id<j);
            } else { n = d/dist; }
            correction -= n*((minimum-dist)*.5);
            let diff = other.zw-a.zw;
            let impulse = dot(diff,n);
            let scale = max(minimum,max(max(abs(a.x),abs(a.y)),max(abs(other.x),abs(other.y))));
            if impulse<0 && dist<minimum-scale*.0000004768371582 {
                change += n*impulse;
                let tangent = dot(diff,vec2f(-n.y,n.x));
                spin += select(1.15,-1.15,id<j)*clamp(tangent,impulse,-impulse);
            }
            b.z = 1;
        }
        let direction = a.zw+change;
        a = vec4f(a.xy+correction,select(normalize(direction),vec2f(1,0),dot(direction,direction)<.000001));
        b.y = clamp(b.y+spin,-params.spin,params.spin);
    }
    let low = params.bounds.xy+r;
    let high = params.bounds.xy+params.bounds.zw-r;
    if a.x<low.x { a.z = abs(a.z); }
    if a.x>high.x { a.z = -abs(a.z); }
    if a.y<low.y { a.w = abs(a.w); }
    if a.y>high.y { a.w = -abs(a.w); }
    next[id] = Body(vec4f(clamp(a.xy,low,high),a.zw),b);
}

struct Polygon { @builtin(position) pos: vec4f, @location(0) @interpolate(flat) ink: vec4f }
@vertex fn polygon(@builtin(instance_index) id: u32, @builtin(vertex_index) vi: u32) -> Polygon {
    let shape = seeds[id].shape;
    let body = current[id];
    let b = body.motion;
    let edges = max(i32(params.limits.w)+bitcast<i32>(shape.y),3);
    let corner = select(vi/3u+vi%3u,0u,vi%3u==0u);
    let angle = b.x+6.28318530718*f32(select(corner,0u,corner>=u32(edges)))/f32(edges);
    let p = body.p.xy+radius(id)*(1.0-b.z*.22)*vec2f(cos(angle),sin(angle));
    let xy = 2.0*(p+params.shift.xy-params.viewport.xy)/params.viewport.zw-1.0;
    let q = params.transform*vec4f(xy,0,1);
    var c = unpack4x8unorm(shape.z);
    if b.z>.0001 {
        let t = saturate(b.z*.28);
        c = vec4f(mix(c.b,1.0,t*.45),c.g*(1.0-t*.22),c.r*(1.0-t*.35),c.a);
    }
    let pos = vec4f(vec2f(q.x,-q.y)*params.mapping.xy+params.mapping.zw*q.w,q.zw);
    return Polygon(pos,c);
}
@fragment fn tint(p: Polygon) -> @location(0) vec4f {
    let a = p.ink.a*params.shift.z;
    return vec4f(p.ink.rgb*a,a);
}
`;

export function particleSystems(device, retire) {
    const systems = new Map(), shown = new Set();
    const buffer = size => device.createBuffer({ size, usage: GPUBufferUsage.STORAGE | GPUBufferUsage.COPY_DST });
    function drop(id) {
        const old = systems.get(id);
        if (!old) return;
        retire(old.seeds, old.front, old.back);
        systems.delete(id);
    }
    function prepare(id, seeds, count, preserve) {
        let system = systems.get(id);
        const previous = system?.front;
        if (!system || count > system.capacity) {
            drop(id);
            const capacity = 2 ** Math.ceil(Math.log2(count));
            system = { capacity, seeds:buffer(capacity*48),front:buffer(capacity*32),back:buffer(capacity*32) };
            systems.set(id,system);
        }
        if (seeds) device.queue.writeBuffer(system.seeds,0,seeds);
        return { system, input:previous || system.front, preserve:previous ? preserve : 0 };
    }
    // The steps run before all draws of their target, so they must not write positions that an earlier draw shows.
    function writable(system) {
        if (shown.has(system.back)) {
            retire(system.back);
            system.back = buffer(system.capacity*32);
        }
        return system.back;
    }
    function show(system) {
        shown.add(system.front);
        return system.front;
    }
    return { drop, prepare, writable, show, endFrame:() => shown.clear(), dispose() { for (const id of systems.keys()) drop(id); } };
}
