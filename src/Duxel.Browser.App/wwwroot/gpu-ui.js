import { clipping } from "./gpu-clip.js";
import { paint, ripple } from "./gpu-paint.js";

// UiDrawVertex, UiRectFilledPrimitive and UiCircleFilledPrimitive keep their original .NET layouts.
export const uiVertexBuffers = [{ arrayStride: 20, attributes: [
    { shaderLocation: 0, format: "float32x2", offset: 0 },
    { shaderLocation: 1, format: "float32x2", offset: 8 },
    { shaderLocation: 2, format: "unorm8x4", offset: 16 }
] }];

export const uiShader = /* wgsl */ `
diagnostic(off, derivative_uniformity);
struct Draw {
    transform: mat4x4f,
    viewport: vec4f,
    shift: vec4f,     // pixel offset, opacity, image flags
    mapping: vec4f,  // viewport -> render target NDC
    range: vec4u,    // mode, first primitive, stride, clip index + 1
}
@group(0) @binding(0) var<uniform> draw: Draw;
@group(0) @binding(1) var<storage,read> fields: array<vec4u>;
@group(0) @binding(2) var<storage,read> circles: array<u32>;
@group(0) @binding(3) var linear: sampler;
@group(0) @binding(4) var image: texture_2d<f32>;
@group(0) @binding(5) var secondary: texture_2d<f32>;

fn project(p: vec2f) -> vec4f {
    let xy = 2.0*(p+draw.shift.xy-draw.viewport.xy)/draw.viewport.zw-1.0;
    let q = draw.transform * vec4f(xy,0,1);
    return vec4f(vec2f(q.x,-q.y)*draw.mapping.xy+draw.mapping.zw*q.w,q.zw);
}
struct Triangle {
    @builtin(position) pos: vec4f,
    @location(0) at: vec2f,
    @location(1) uv: vec2f,
    @location(2) color: vec4f,
}
@vertex fn triangle(@location(0) p: vec2f, @location(1) uv: vec2f, @location(2) c: vec4f) -> Triangle {
    return Triangle(project(p), p, uv, c);
}
struct Quad {
    @builtin(position) pos: vec4f,
    @location(0) at: vec2f,
    @location(1) uv: vec2f,
    @location(2) local: vec2f,
    @location(3) @interpolate(flat) box: vec4f,
    @location(4) @interpolate(flat) fill: vec4f,
    @location(5) @interpolate(flat) border: vec4f,
    @location(6) @interpolate(flat) data: vec4f,
    @location(7) @interpolate(flat) options: vec4u,
}

@vertex fn quad(@builtin(vertex_index) vi: u32, @builtin(instance_index) instance: u32) -> Quad {
    // The other order of the triangles for every second rectangle. See draw() in webgpu.js.
    let place = select(vi&3u,3u-(vi&3u),(((vi>>2u)+instance)&1u)==1u);
    let mode = draw.range.x;
    var corner = vec2f(f32(place & 1u), f32(place >> 1u));
    // Indexed surfaces join the first and third corner. So do sprite quads. The others join the second and fourth.
    if mode==13u { corner.x = 1.0-corner.x; }
    let start = draw.range.y;
    var rect: vec4f;
    var shape: vec2f;
    var q: Quad;
    if mode == 14u {
        let i = (start+instance)*5u;
        let c = bitcast<vec3f>(vec3u(circles[i],circles[i+1u],circles[i+2u]));
        q.fill = unpack4x8unorm(circles[i+3u]);
        shape = vec2f(c.z,0);
        rect = vec4f(c.xy-c.z,vec2f(2.0*c.z));
    } else {
        let i = start*2u+instance*draw.range.z;
        rect = f4(i);
        let param = fields[i+1u];
        q.fill = unpack4x8unorm(param.x);
        q.border = unpack4x8unorm(param.w);
        shape = bitcast<vec2f>(param.yz);
        if draw.range.z>=4u {
            q.data = f4(i+2u);
            q.options = fields[i+3u];
        }
    }
    var size = rect.zw*.5;
    var expand = 0.0;
    if mode==8u || mode==9u { expand = 2.0*max(shape.y,bitcast<f32>(q.options.y))+length(q.data); }
    q.local = (corner*2.0-1.0)*(size+expand);
    q.at = rect.xy+size+q.local;
    q.uv = corner;
    if mode==3u {
        q.uv = q.data.xy+corner.x*q.data.zw+corner.y*bitcast<vec2f>(q.options.yz);
        let extent = bitcast<vec2f>(q.options.xw);
        if min(extent.x,extent.y)>0 {
            q.local = (q.uv-.5)*extent;
            size = extent*.5;
        }
    }
    if mode==13u {
        let d = bitcast<vec2f>(q.options.yz);
        q.at = mix(mix(rect.xy,shape,corner.x),mix(d,rect.zw,corner.x),corner.y);
        q.uv = mix(q.data.xy,q.data.zw,corner);
    }
    q.box = vec4f(size,abs(shape.x),shape.y);
    q.pos = project(q.at);
    return q;
}
` + clipping + paint + ripple + /* wgsl */ `
fn sampleInk(uv: vec2f, color: vec4f) -> vec4f {
    let flags = u32(draw.shift.w);
    var t = textureSampleLevel(image,linear,uv,0);
    if (flags & 32u)!=0u { t.a = 1; }
    if (flags & 8u)!=0u {
        let coverage = saturate(1.0-textureSampleLevel(secondary,linear,uv,0).rgb+t.rgb);
        if any(abs(coverage-t.aaa)>vec3f(1.1/255.0)) {
            return color*vec4f(saturate(t.rgb/max(coverage,vec3f(1.0/255.0))),dot(coverage,vec3f(1.0/3.0)));
        }
        return color*vec4f(t.rgb/max(t.a,1e-8),t.a);
    }
    if (flags & 1u)!=0u { return color*vec4f(1,1,1,t.r); }
    if (flags & 2u)!=0u { return color*vec4f(1,1,1,t.a); }
    if (flags & 20u)!=0u && t.a>0 { return color*vec4f(t.rgb/t.a,t.a); }
    return color*t;
}
fn ink(c: vec4f, coverage: f32) -> vec4f {
    let a = c.a*coverage;
    if a<.001 { discard; }
    return vec4f(c.rgb*a,a);
}
@fragment fn triangleInk(q: Triangle) -> @location(0) vec4f {
    return ink(sampleInk(q.uv,q.color),draw.shift.z*clipOpacity(q.at));
}
fn rounded(p: vec2f, box: vec4f) -> f32 {
    let d = abs(p)-box.xy+box.z;
    return min(max(d.x,d.y),0.0)+length(max(d,vec2f(0)))-box.z;
}
fn coordinate(p: vec2f, axis: vec2f, kind: u32) -> f32 {
    if kind==2u { return dot(p,axis)/dot(axis,axis); }
    if kind==4u { return length(p)/axis.x; }
    return fract(atan2(p.y,p.x)/6.2831853+1.0);
}
fn gradient(t0: f32, tile: f32, start: u32, count: u32, a: vec4f, b: vec4f, c: vec4f, mid: f32) -> vec4f {
    var t = t0;
    if tile==1 { t = fract(t); }
    if tile==2 { t = 1.0-abs(fract(t*.5)*2.0-1.0); }
    if tile==3 && (t<0 || t>1) { return vec4f(0); }
    t = saturate(t);
    if count>0u {
        var previous = vec4f(0);
        var prev = 0.0;
        for(var i=0u;i<count;i++) {
            let slot = start+(i/2u)*2u;
            let pos = f4(slot)[i%2u];
            let color = unpack4x8unorm(fields[slot+1u][i%2u*3u]);
            if t<=pos {
                if i==0u { return color; }
                return mix(previous,color,saturate((t-prev)/max(pos-prev,.00001)));
            }
            previous = color;
            prev = pos;
        }
        return previous;
    }
    if t<mid { return mix(a,b,t/mid); }
    return mix(b,c,(t-mid)/max(.00001,1.0-mid));
}
fn stack(p: vec2f, first: u32) -> vec4f {
    let layers = fields[first+1u].w;
    var slot = first+2u;
    var sum = vec4f(0);
    for (var j=0u;j<layers;j++) {
        let info = fields[slot+1u];
        let field = f4(slot);
        let config = fields[slot+2u];
        let colors = fields[slot+3u];
        var color = unpack4x8unorm(info.x);
        if info.w!=0u {
            color = gradient(coordinate(p-field.xy,field.zw,info.w),bitcast<f32>(info.z),
                slot+4u,config.x,color,unpack4x8unorm(colors.x),unpack4x8unorm(colors.w),bitcast<f32>(info.y));
        }
        sum = blend(u32(bitcast<f32>(config.y)),vec4f(color.rgb*color.a,color.a),sum);
        slot += 4u+2u*((config.x+1u)/2u);
    }
    return vec4f(saturate(sum.rgb/max(sum.a,1e-8)),min(sum.a,1.0));
}
fn maskAlpha(q: Quad, first: u32) -> f32 {
    let mask = f4(first+4u);
    let bounds = f4(first+6u);
    var pos = q.at-mask.xy;
    pos.x -= pos.y*f4(first+5u).y;
    pos /= mask.zw;
    if min(pos.x,pos.y)<0 || max(pos.x,pos.y)>1 { return 0; }
    return q.box.w*sampleInk(mix(bounds.xy,bounds.zw,pos),vec4f(1)).a;
}
@fragment fn quadInk(q: Quad) -> @location(0) vec4f {
    let mode = draw.range.x;
    let first = draw.range.y*2u;
    let coverage = draw.shift.z*clipOpacity(q.at);
    if mode==13u { return ink(sampleInk(q.uv,q.fill),coverage); }
    let d = rounded(q.local,q.box);
    let aa = max(fwidth(d),.0001);
    // MSAA covers the straight edges of solid quads. Only apply the SDF
    // coverage to shapes that need it, or shared edges turn translucent.
    let inside = select(saturate(.5-d/aa), 1.0, mode==0u && q.box.z==0.0);
    if mode==8u || mode==9u {
        let a = q.fill.a*(1.0-smoothstep(-q.box.w,max(.001,q.box.w),rounded(q.local-q.data.xy,q.box)));
        let r = bitcast<f32>(q.options.y);
        let b = q.border.a*(1.0-a)*(1.0-smoothstep(-r,max(.001,r),rounded(q.local-q.data.zw,q.box)));
        return vec4f(a*q.fill.rgb+b*q.border.rgb,a+b)*(1.0-inside)*coverage;
    }
    var c = q.fill;
    if mode==3u {
        if min(q.uv.x,q.uv.y)<0 || max(q.uv.x,q.uv.y)>1 { discard; }
        c = sampleInk(q.uv,c);
    } else if mode==2u || mode==4u || mode==5u || mode==6u || mode==11u {
        let stops = mode==6u || mode==11u;
        let t = coordinate(q.at-q.data.xy,q.data.zw,select(mode,q.options.w,stops));
        c = gradient(t,bitcast<f32>(q.options.z),first+select(4u,8u,mode==11u),
            select(0u,q.options.x,stops),q.fill,unpack4x8unorm(q.options.x),q.border,bitcast<f32>(q.options.y));
        if mode==11u { c.a *= maskAlpha(q,first); }
    } else if mode==7u { c = stack(q.local+q.box.xy,first); }
    else if mode==10u { return patterned(q.local+q.box.xy,q.data.xy,q.box,q.data.zw,c)*coverage; }
    else if mode==12u {
        let uv = bitcast<vec2f>(q.options.yz)+(q.at-q.data.xy)*q.data.zw;
        return textureSampleLevel(secondary,linear,uv,0)*(maskAlpha(q,first)*coverage);
    } else if q.box.w>0 {
        // Accumulate the two subpixel areas in premultiplied space, including translucent borders.
        let inner = saturate(.5-(d+q.box.w)/aa);
        let fillAlpha = c.a*inner;
        let edgeAlpha = q.border.a*max(inside-inner,0.0);
        let alpha = (fillAlpha+edgeAlpha)*coverage;
        if alpha<.001 { discard; }
        return vec4f((c.rgb*fillAlpha+q.border.rgb*edgeAlpha)*coverage,alpha);
    }
    return ink(c,coverage*inside);
}
`;
