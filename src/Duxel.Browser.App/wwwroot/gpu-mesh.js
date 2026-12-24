// Memory order matches UiMeshVertex, UiMeshInstance and UiMeshView.
// Column matrices read the row-major System.Numerics transforms transposed, once.
function attributes(start, formats) {
    return formats.map(([offset,format],i) => ({shaderLocation:start+i,offset,format}));
}
export const meshVertexBuffers = [
    {arrayStride:56, attributes:attributes(0,[[0,"float32x3"],[12,"float32x3"],[24,"float32x2"],
        [32,"unorm8x4"],[36,"uint8x4"],[40,"float32x4"]])},
    {arrayStride:96, stepMode:"instance",attributes:attributes(6,[[0,"float32x4"],[16,"float32x4"],
        [32,"float32x4"],[48,"float32x4"],[64,"float32x4"],[80,"float32x4"]])}
];
export const meshShader = /* wgsl */ `
struct Scene {
    camera: mat4x4f, eyeAmbient: vec4f, sun: vec4f, lightFog: vec4f,
    haze: vec4f, pointRange: vec4f, pointColor: vec4f, light: mat4x4f,
    shadow: vec3f, opacity: f32, mapping: vec4f, firstBone: u32,
}
@group(0) @binding(0) var<uniform> scene: Scene;
@group(0) @binding(1) var<storage,read> bones: array<mat4x4f>;
@group(0) @binding(2) var linear: sampler;
@group(0) @binding(3) var atlas: texture_depth_2d;
@group(1) @binding(0) var image: texture_2d<f32>;

struct Vertex {
    @location(0) p: vec3f, @location(1) face: vec3f, @location(2) uv: vec2f,
    @location(3) color: vec4f, @location(4) joint: vec4u, @location(5) weight: vec4f,
    @location(6) a: vec4f, @location(7) b: vec4f, @location(8) c: vec4f, @location(9) d: vec4f,
    // material.w holds the mode and four times the first bone of the batch.
    @location(10) tint: vec4f, @location(11) material: vec4f,
}
struct Sample {
    // Pipelines with different fragment stages draw the same surface and compare its depth.
    @builtin(position) @invariant pos: vec4f, @location(0) uv: vec2f, @location(1) world: vec3f,
    @location(2) normal: vec3f, @location(3) color: vec4f,
    @location(4) @interpolate(flat) surface: vec3f, @location(5) @interpolate(flat) mode: u32,
}
@vertex fn mesh(v: Vertex) -> Sample {
    let mode = u32(v.material.w)&3u;
    var model = mat4x4f(v.a,v.b,v.c,v.d);
    if dot(v.weight,vec4f(1))>0 {
        let first = scene.firstBone+(u32(v.material.w)>>2u);
        var skin: mat4x4f;
        for(var i=0u; i<4u; i++) {
            if v.weight[i]>0 { skin += v.weight[i]*bones[first+v.joint[i]]; }
        }
        model = model*skin;
    }
    let world = model*vec4f(v.p,1);
    let q = scene.camera*world;
    let pos = vec4f(q.xy*scene.mapping.xy+scene.mapping.zw*q.w,q.zw);
    var n = vec3f(0,1,0);
    if mode==0u || mode==2u {
        let x = model[0].xyz;
        let y = model[1].xyz;
        let z = model[2].xyz;
        let cofactors = mat3x3f(cross(y,z),cross(z,x),cross(x,y));
        let face = cofactors*v.face;
        if dot(face,face)>1e-18 { n = normalize(face)*select(1.0,-1.0,dot(x,cofactors[0])<0); }
    }
    let color = select(v.tint*v.color,v.tint,mode==3u);
    return Sample(pos,v.uv,world.xyz,n,color,v.material.xyz,mode);
}

// Only surfaces with holes need this stage. The depth test writes the shadow map.
@fragment fn caster(q: Sample) {
    if q.mode==3u || textureSampleLevel(image,linear,q.uv,0).a*q.color.a<q.surface.z { discard; }
}

fn visibility(p: vec3f, normal: vec3f) -> f32 {
    if scene.shadow.x<=0 { return 1; }
    let point = scene.light*vec4f(p+normal*scene.shadow.z,1);
    if point.w<=0 { return 1; }
    let ndc = point.xyz/point.w;
    let edge = max(abs(ndc.x),abs(ndc.y));
    if edge>=1 || ndc.z<0 || ndc.z>1 { return 1; }
    let size = vec2i(textureDimensions(atlas));
    let uv = (ndc.xy*vec2f(.5,-.5)+.5)*vec2f(size);
    let subpixel = fract(uv)-.5;
    var blocked = 0.0;
    var total = 0.0;
    for (var i = -1; i<=1; i++) {
        for (var j = -1; j<=1; j++) {
            let offset = vec2i(i,j);
            let tap = clamp(vec2i(uv)+offset,vec2i(0),size-1);
            let tent = 1.5-abs(vec2f(offset)-subpixel);
            let weight = tent.x*tent.y;
            blocked += select(0.0,weight,ndc.z-scene.shadow.y>textureLoad(atlas,tap,0));
            total += weight;
        }
    }
    return 1.0-blocked*scene.shadow.x*(1.0-smoothstep(.9,1.0,edge))/total;
}
// Reconstruct the tangent frame from UV derivatives, including mirrored islands.
// Keep this path out of ordinary, unmapped draws.
@group(1) @binding(1) var normalMap: texture_2d<f32>;
@group(1) @binding(2) var armMap: texture_2d<f32>;
fn materialNormal(q: Sample, n: vec3f, xy: vec2f) -> vec3f {
    let dx = dpdx(q.world);
    let dy = dpdy(q.world);
    let sx = dpdx(q.uv);
    let sy = dpdy(q.uv);
    let tangent = dx*sy.y-dy*sx.y;
    let b = dy*sx.x-dx*sy.x;
    let det = sx.x*sy.y-sy.x*sx.y;
    let t = tangent-n*dot(n,tangent);
    if abs(det)<1e-16 || dot(t,t)<1e-20 { return n; }
    let u = normalize(t)*sign(det);
    let v = cross(n,u);
    let z = sqrt(max(0.0,1.0-dot(xy,xy)));
    let mapped = u*xy.x+v*(xy.y*sign(dot(v,b)*det))+n*z;
    if dot(mapped,mapped)>1e-12 { return normalize(mapped); }
    return n;
}
fn geometricNormal(q: Sample) -> vec3f {
    if dot(q.normal,q.normal)<1e-12 { return vec3f(0,1,0); }
    return normalize(q.normal);
}
struct Surface { normal: vec3f, arm: vec3f, texel: vec4f }
fn plain(q: Sample) -> Surface {
    return Surface(geometricNormal(q),vec3f(1),textureSampleLevel(image,linear,q.uv,0));
}
fn mapped(q: Sample) -> Surface {
    let xy = textureSampleLevel(normalMap,linear,q.uv,0).rg*2.0-1.0;
    let arm = textureSampleLevel(armMap,linear,q.uv,0).rgb;
    return Surface(materialNormal(q,geometricNormal(q),xy),arm,textureSampleLevel(image,linear,q.uv,0));
}
// TSNC v2. The CPU packs the same input-major vec4 rows used by the Vulkan shaders.
struct Decoder {
    groups: u32, activation: u32, reserved: vec2u,
    weights: array<vec4f>
}
@group(1) @binding(3) var latent3: texture_2d<f32>;
@group(1) @binding(4) var<storage, read> net: Decoder;
fn activate(x: vec4f) -> vec4f {
    if net.activation==0u { return max(x,vec4f(0)); }
    if net.activation==1u { return x/(1.0+exp(-x)); }
    return .5*x*(1.0+x*inverseSqrt(.544790+x*x));
}
fn paired(q: Sample) -> Surface {
    let rg = textureSampleLevel(image,linear,q.uv,0).rg;
    let xy = textureSampleLevel(normalMap,linear,q.uv,0).rg*2.0-1.0;
    let factors = textureSampleLevel(armMap,linear,q.uv,0).rg;
    let pair = textureSampleLevel(latent3,linear,q.uv,0).rg;
    return Surface(materialNormal(q,geometricNormal(q),xy),vec3f(factors,pair.y),vec4f(rg,pair.x,1));
}
fn neural(q: Sample) -> Surface {
    let a = textureSampleLevel(image,linear,q.uv,0).rgb;
    let b = textureSampleLevel(normalMap,linear,q.uv,0).rgb;
    let c = textureSampleLevel(armMap,linear,q.uv,0).rgb;
    let d = textureSampleLevel(latent3,linear,q.uv,0).rgb;
    let latent = array<vec4f,3>(vec4f(a,b.x),vec4f(b.yz,c.xy),vec4f(c.z,d));
    let groups = net.groups;
    let width = groups*4u;
    var h0: array<vec4f,8>;
    var h1: array<vec4f,8>;
    for (var g=0u;g<groups;g++) {
        var sum = net.weights[12u*groups+g];
        for (var i=0u;i<12u;i++) {
            sum = fma(net.weights[i*groups+g],vec4f(latent[i/4u][i%4u]),sum);
        }
        h0[g] = activate(sum);
    }
    let second = 13u*groups;
    for (var g=0u;g<groups;g++) {
        var sum = net.weights[second+width*groups+g];
        for (var i=0u;i<width;i++) {
            sum = fma(net.weights[second+i*groups+g],vec4f(h0[i/4u][i%4u]),sum);
        }
        h1[g] = activate(sum);
    }
    let last = (14u+width)*groups;
    var result: array<vec4f,3>;
    for (var g=0u;g<3u;g++) {
        var sum = net.weights[last+width*3u+g];
        for (var i=0u;i<width;i++) {
            sum = fma(net.weights[last+i*3u+g],vec4f(h1[i/4u][i%4u]),sum);
        }
        result[g] = saturate(sum);
    }
    let xy = vec2f(result[0].w,result[1].x)*2.0-1.0;
    let arm = vec3f(result[1].zw,result[2].x);
    return Surface(materialNormal(q,geometricNormal(q),xy),arm,vec4f(result[0].xyz,1));
}
fn shade(q: Sample, s: Surface) -> vec3f {
    let n = s.normal;
    let factors = q.surface.xy*s.arm.gb;
    var base = select(q.color.rgb*s.texel.rgb,q.color.rgb,q.mode==3u);
    let ray = scene.eyeAmbient.xyz-q.world;
    let dist = length(ray);
    if q.mode==0u {
        let l = normalize(scene.sun.xyz);
        let diffuse = max(0.0,dot(n,l));
        var sun = vec3f(0);
        // Skip the highlight and the shadow map on the side that faces away from the sun.
        if diffuse*scene.sun.w>0 {
            let h = ray/max(dist,.00001)+l;
            let spec = pow(max(0.0,dot(n,h/max(length(h),.00001))),mix(96.0,4.0,factors.x));
            let f0 = mix(vec3f(.1),base,factors.y);
            let direct = (base*(1.0-.5*factors.y)+f0*spec*(1.0-factors.x))*diffuse;
            sun = direct*scene.lightFog.xyz*scene.sun.w*visibility(q.world,n);
        }
        var lit = base*(scene.eyeAmbient.w*s.arm.r)*(.84+.16*n.y)+sun;
        if scene.pointColor.w>0 {
            let toLight = scene.pointRange.xyz-q.world;
            let d2 = dot(toLight,toLight);
            let incidence = max(0.0,dot(n,toLight)*inverseSqrt(max(1e-8,d2)));
            let falloff = max(0.0,1.0-d2/max(1e-8,scene.pointRange.w*scene.pointRange.w));
            lit += base*scene.pointColor.xyz*(scene.pointColor.w*incidence*falloff*falloff);
        }
        base = lit;
    } else if q.mode==2u { base = n*.5+.5; }
    let fog = max(dist-scene.haze.w,0.0)*scene.lightFog.w;
    return mix(scene.haze.rgb,base,exp2(-fog*fog));
}
fn cutout(q: Sample, s: Surface) -> vec4f {
    let alpha = scene.opacity*select(1.0,q.color.a,q.mode==3u);
    if alpha<=0 || s.texel.a*q.color.a<q.surface.z { discard; }
    return vec4f(shade(q,s)*alpha,alpha);
}
` + ["plain","mapped","paired","neural"].map(name => `
@fragment fn ${name}Cutout(q: Sample) -> @location(0) vec4f { return cutout(q,${name}(q)); }
@fragment fn ${name}Solid(q: Sample) -> @location(0) vec4f { return vec4f(shade(q,${name}(q)),1); }
`).join("");

// Fills the depth buffer in the middle of a pass, which can clear it only when it begins.
export const depthShader = /* wgsl */ `
@vertex fn far(@builtin(vertex_index) i: u32) -> @builtin(position) vec4f {
    return vec4f(f32((i<<1u)&2u)*2-1,1-f32(i&2u)*2,1,1);
}
@fragment fn nothing() {}
`;

const fullscreen = /* wgsl */ `
struct Corner { @builtin(position) pos: vec4f, @location(0) uv: vec2f }
@vertex fn screen(@builtin(vertex_index) i: u32) -> Corner {
    let uv = vec2f(f32((i<<1u)&2u),f32(i&2u));
    let p = uv*vec2f(2,-2)+vec2f(-1,1);
    return Corner(vec4f(p,0,1),uv);
}
`;

export const compositeShader = fullscreen + /* wgsl */ `
struct Post { factors: vec4f, bounds: vec4f, scale: f32 }
@group(0) @binding(0) var<uniform> post: Post;
@group(0) @binding(1) var layer: texture_2d<f32>;
@group(0) @binding(2) var linear: sampler;
const luma = vec3f(.2126,.7152,.0722);
fn highlight(uv: vec2f) -> vec3f {
    let c = textureSampleLevel(layer,linear,uv,0).rgb;
    return c*smoothstep(.65,1.0,dot(c,luma));
}
fn reconstruct(p: vec2f, c: vec4f) -> vec4f {
    if post.scale>=1 { return c; }
    let stepUV = 1.0/vec2f(textureDimensions(layer));
    let a = textureSampleLevel(layer,linear,p+vec2f(stepUV.x,0),0);
    let b = textureSampleLevel(layer,linear,p-vec2f(stepUV.x,0),0);
    let d = textureSampleLevel(layer,linear,p+vec2f(0,stepUV.y),0);
    let e = textureSampleLevel(layer,linear,p-vec2f(0,stepUV.y),0);
    let lo = min(min(a,b),min(d,e));
    let hi = max(max(a,b),max(d,e));
    let contrast = max(dot(hi.rgb-lo.rgb,luma),hi.a-lo.a);
    let strength = (1.0-post.scale)*(1.4-smoothstep(.12,.65,contrast));
    let value = clamp(c+strength*(c-.25*(a+b+d+e)),min(lo,c),max(hi,c));
    return vec4f(min(value.rgb,vec3f(value.a)),value.a);
}
@fragment fn composite(q: Corner) -> @location(0) vec4f {
    let uv = (q.pos.xy-post.bounds.xy)/post.bounds.zw;
    let t = reconstruct(uv, textureSampleLevel(layer,linear,uv,0));
    let fx = post.factors;
    var color = mix(vec3f(dot(t.rgb,luma)),t.rgb,1.0+fx.y);
    color = clamp(color*exp2(fx.x),vec3f(0),vec3f(t.a));
    if fx.w>0 {
        let texel = 1.0/vec2f(textureDimensions(layer));
        var glow = vec3f(0);
        for (var i=0; i<4; i++) {
            let off = texel*vec2f(select(1.0,-1.0,(i&1)!=0),select(1.0,-1.0,(i&2)!=0));
            glow += highlight(uv+off*1.5)+highlight(uv+off*3.5)*.5;
        }
        color += glow*(fx.w/6.0);
    }
    let center = uv*2.0-1.0;
    return vec4f(color*(1.0-fx.z*smoothstep(.18,1.75,dot(center,center))),t.a);
}
`;

export const brushShader = body => fullscreen + /* wgsl */ `
struct Paint {
    first: vec4f, second: vec4f, third: vec4f, basis: vec4f, camera: vec4f, offset: vec4f,
}
@group(0) @binding(0) var<uniform> brush: Paint;
fn shade(point: vec2f, first: vec4f, second: vec4f, third: vec4f) -> vec4f {
    ${body}
}
@fragment fn brushColor(q: Corner) -> @location(0) vec4f {
    let p = (q.pos.xy+brush.offset.zw)*brush.camera.xy/brush.camera.zw;
    let at = mat2x2f(brush.basis.xy,brush.basis.zw)*p+brush.offset.xy;
    return saturate(shade(at,brush.first,brush.second,brush.third));
}
`;
