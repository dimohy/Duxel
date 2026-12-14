// WebGL 2 has no compute dispatch. Keep live bodies in two pairs of integer textures,
// simulating one body per fragment. Immutable shape/color parameters live in the seed texture.
const readState = `uniform highp usampler2D locations;
uniform highp usampler2D motions;
uniform highp usampler2D seeds;
uniform int pitch;
uniform float radius;
ivec2 cell(int id) { return ivec2(id % pitch, id / pitch); }
uvec4 seed(ivec2 xy, int field) { return texelFetch(seeds,ivec2(xy.x*3+field,xy.y),0); }
vec4 location(ivec2 xy) { return uintBitsToFloat(texelFetch(locations,xy,0)); }
vec4 motion(ivec2 xy) { return uintBitsToFloat(texelFetch(motions,xy,0)); }
`;

const stepVertex = `void main() {
    gl_Position = vec4(gl_VertexID==1 ? 3.0 : -1.0, gl_VertexID==2 ? 3.0 : -1.0, 0.0, 1.0);
}
`;

const stepFragment = readState + `uniform int count;
uniform int preserve;
uniform vec4 bounds;
uniform float delta;
uniform float speed;
uniform float maxAngular;
uniform int solve;
uniform float maximumRadius;
layout(location=0) out uvec4 nextPosition;
layout(location=1) out uvec4 nextMotion;
void main() {
    ivec2 xy = ivec2(gl_FragCoord.xy);
    int id = xy.x + xy.y * pitch;
    if (id >= count) discard;
    vec4 a = id < preserve ? location(xy) : uintBitsToFloat(seed(xy,0));
    vec4 b = id < preserve ? motion(xy) : uintBitsToFloat(seed(xy,1));
    float r = radius * uintBitsToFloat(seed(xy,2).x);
    if (solve == 0) {
        b.z = max(0.0,b.z - delta*2.4);
        a.xy += a.zw * (speed * b.w * delta);
        b.y *= max(0.0,1.0-delta*.7);
        b.x += b.y * delta;
    } else {
        vec2 correction = vec2(0.0), change = vec2(0.0);
        float spin = 0.0;
        for(int j=0; j<count; j++) {
            if (j == id) continue;
            ivec2 p = cell(j);
            vec4 other = location(p);
            vec2 d = other.xy - a.xy;
            if (max(abs(d.x),abs(d.y)) >= r+maximumRadius) continue;
            float distance2 = dot(d,d);
            float minimum = r + radius*uintBitsToFloat(seed(p,2).x);
            if (distance2 >= minimum*minimum) continue;
            float dist = sqrt(distance2);
            vec2 normal;
            if (dist < .00001) {
                uint key = uint(min(id,j))*1664525u+uint(max(id,j))*1013904223u;
                float angle = float(key & 65535u)*.000095873799;
                normal = vec2(cos(angle),sin(angle))*(id<j ? 1.0 : -1.0);
            } else normal = d / dist;
            correction -= normal*((minimum-dist)*.5);
            float impulse = dot(other.zw-a.zw, normal);
            float scale = max(minimum,max(max(abs(a.x),abs(a.y)),max(abs(other.x),abs(other.y))));
            if (impulse<0.0 && dist < minimum-scale*.0000004768371582) {
                change += normal * impulse;
                float tangent = dot(other.zw-a.zw,vec2(-normal.y,normal.x));
                spin += (id<j ? -1.15 : 1.15)*clamp(tangent,impulse,-impulse);
            }
            b.z = 1.0;
        }
        a.xy += correction;
        vec2 direction = a.zw + change;
        a.zw = dot(direction,direction)<.000001 ? vec2(1,0) : normalize(direction);
        b.y = clamp(b.y+spin,-maxAngular,maxAngular);
    }
    vec2 low = bounds.xy + r, high = bounds.xy + bounds.zw - r;
    if (a.x<low.x) a.z = abs(a.z);
    if (a.x>high.x) a.z = -abs(a.z);
    if (a.y<low.y) a.w = abs(a.w);
    if (a.y>high.y) a.w = -abs(a.w);
    a.xy = clamp(a.xy,low,high);
    nextPosition = floatBitsToUint(a);
    nextMotion = floatBitsToUint(b);
}
`;

const drawVertex = readState + `uniform vec4 viewport;
uniform vec2 move;
uniform int sides;
uniform mat4 transform;
flat out vec4 tint;
void main() {
    ivec2 xy = cell(gl_InstanceID);
    uvec4 shape = seed(xy,2);
    vec4 a = location(xy), b = motion(xy);
    int edges = max(sides+int(shape.y),3);
    float angle = b.x + 6.28318530718*float(gl_VertexID < edges ? gl_VertexID : 0)/float(edges);
    vec2 p = a.xy + radius*uintBitsToFloat(shape.x)*(1.0-b.z*.22)*vec2(cos(angle),sin(angle));
    vec4 v = transform * vec4(2.0*(p+move-viewport.xy)/viewport.zw-1.0,0.0,1.0);
    gl_Position = vec4(v.x,-v.y,2.0*v.z-v.w,v.w);
    tint = vec4((uvec4(shape.z)>>uvec4(0u,8u,16u,24u)) & uvec4(255u)) / 255.0;
    if (b.z > .0001) {
        float t = clamp(b.z*.28,0.0,1.0);
        tint.rgb = vec3(mix(tint.b,1.0,t*.45),tint.g*(1.0-t*.22),tint.r*(1.0-t*.35));
    }
}
`;
const drawFragment = `uniform float opacity;
flat in vec4 tint;
out vec4 pixel;
void main() {
    float a = tint.a * opacity;
    pixel = vec4(tint.rgb * a,a);
}
`;

export function particleRenderer(gl, program, newTexture, runtime) {
    const step = program(stepVertex,stepFragment), draw = program(drawVertex,drawFragment);
    const pitch = 256;
    for (const p of [step,draw]) {
        gl.useProgram(p.id);
        gl.uniform1i(p.locations,3);
        gl.uniform1i(p.motions,4);
        gl.uniform1i(p.seeds,5);
        gl.uniform1i(p.pitch,pitch);
    }
    const systems = new Map();
    function storage(w,h) {
        const tex = newTexture(gl.NEAREST);
        gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA32UI,w,h);
        return tex;
    }
    function pair(h) {
        const framebuffer = gl.createFramebuffer();
        gl.bindFramebuffer(gl.FRAMEBUFFER,framebuffer);
        const locations = storage(pitch,h), motions = storage(pitch,h);
        gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,locations,0);
        gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT1,gl.TEXTURE_2D,motions,0);
        gl.drawBuffers([gl.COLOR_ATTACHMENT0,gl.COLOR_ATTACHMENT1]);
        if (gl.checkFramebufferStatus(gl.FRAMEBUFFER)!==gl.FRAMEBUFFER_COMPLETE)
            throw new Error("Particle simulation requires two RGBA32UI attachments.");
        return {framebuffer,locations,motions};
    }
    function bind(pair) {
        gl.activeTexture(gl.TEXTURE3);
        gl.bindTexture(gl.TEXTURE_2D,pair.locations);
        gl.activeTexture(gl.TEXTURE4);
        gl.bindTexture(gl.TEXTURE_2D,pair.motions);
    }
    function release(s) {
        for (const item of [s.front,s.back]) {
            gl.deleteFramebuffer(item.framebuffer);
            gl.deleteTexture(item.locations);
            gl.deleteTexture(item.motions);
        }
        gl.deleteTexture(s.seeds);
    }

    function render(id,ptr,preserve,count,x,y,w,h,dt,radius,speed,sides,maxSides,maxSpin,collisions,maxRadius,rebind) {
        let system = systems.get(id);
        let previous;
        const rows = Math.ceil(count/pitch);
        gl.activeTexture(gl.TEXTURE5);
        if (!system || system.rows < rows) {
            previous = system;
            system = {front:pair(rows),back:pair(rows),seeds:storage(pitch*3,rows),rows};
            systems.set(id,system);
            if (!previous) preserve = 0;
        }
        gl.bindTexture(gl.TEXTURE_2D,system.seeds);
        if (ptr) {
            const view = runtime.localHeapViewU32();
            const offset = ptr >>> 2, full = Math.floor(count/pitch), tail = count%pitch;
            if (full) gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,pitch*3,full,gl.RGBA_INTEGER,gl.UNSIGNED_INT,view,offset);
            if (tail) gl.texSubImage2D(gl.TEXTURE_2D,0,0,full,tail*3,1,gl.RGBA_INTEGER,gl.UNSIGNED_INT,view,offset+full*pitch*12);
        }
        gl.disable(gl.BLEND);
        gl.disable(gl.DEPTH_TEST);
        gl.disable(gl.SCISSOR_TEST);
        gl.useProgram(step.id);
        gl.bindVertexArray(step.vao);
        gl.viewport(0,0,pitch,rows);
        gl.uniform1i(step.count,count);
        gl.uniform4f(step.bounds,x,y,w,h);
        gl.uniform1f(step.delta,dt);
        gl.uniform1f(step.radius,radius);
        gl.uniform1f(step.speed,speed);
        gl.uniform1f(step.maximumRadius,maxRadius);
        gl.uniform1f(step.maxAngular,maxSpin);
        for(let pass=0; pass<=collisions; ++pass) {
            bind(pass===0 && previous ? previous.front : system.front);
            gl.bindFramebuffer(gl.FRAMEBUFFER,system.back.framebuffer);
            gl.uniform1i(step.solve,pass);
            gl.uniform1i(step.preserve,pass ? count : preserve);
            gl.drawArrays(gl.TRIANGLES,0,3);
            [system.front,system.back] = [system.back,system.front];
        }
        if (previous) release(previous);
        bind(system.front);
        gl.activeTexture(gl.TEXTURE0);
        gl.enable(gl.BLEND);
        gl.enable(gl.SCISSOR_TEST);
        rebind(draw);
        gl.uniform1i(draw.sides,sides);
        gl.uniform1f(draw.radius,radius);
        gl.drawArraysInstanced(gl.TRIANGLE_FAN,0,maxSides,count);
    }
    function drop(id) {
        const s = systems.get(id);
        if (s) release(s);
        systems.delete(id);
    }
    function dispose() {
        for (const s of systems.values()) release(s);
        for (const p of [draw,step]) gl.deleteVertexArray(p.vao);
    }
    return {render,drop,dispose};
}
