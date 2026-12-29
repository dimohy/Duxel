import { paintClips } from "./clip.js";

// WebGL consumes UiDrawVertex and UiRectFilledPrimitive as-is. There is no CPU expansion into quads.
const projection = `uniform vec4 viewport;
uniform mat4 transform;
uniform vec2 move;
vec4 project(vec2 p) {
    vec2 clip = 2.0 * (p + move - viewport.xy) / viewport.zw - 1.0;
    vec4 q = transform * vec4(clip, 0.0, 1.0);
    return vec4(q.x, -q.y, 2.0 * q.z - q.w, q.w);
}
`;

const packing = `vec4 unpackColor(uint c) {
    return vec4((uvec4(c) >> uvec4(0u, 8u, 16u, 24u)) & uvec4(255u)) / 255.0;
}
`;

export const vertex = projection + `layout(location=0) in vec2 pos;
layout(location=1) in vec2 uv;
layout(location=2) in vec4 color;
out vec2 texcoord;
out vec2 at;
out vec4 tint;
void main() {
    at = pos;
    gl_Position = project(pos);
    tint = color;
    texcoord = uv;
}
`;

const texturePaint = paintClips + `uniform sampler2D image;
uniform sampler2D secondary;
uniform int flags;
uniform float opacity;
vec4 sampleInk(vec2 uv, vec4 color) {
    if ((flags & 4) != 0) uv.y = 1.0 - uv.y;
    vec4 t = texture(image, uv);
    if ((flags & 8) != 0) {
        vec3 coverage = clamp(1.0 - texture(secondary, uv).rgb + t.rgb, 0.0, 1.0);
        if (any(greaterThan(abs(coverage - t.aaa), vec3(1.1 / 255.0)))) {
            t.rgb = clamp(t.rgb / max(coverage, vec3(1.0 / 255.0)), 0.0, 1.0);
            t.a = dot(coverage, vec3(1.0 / 3.0));
        } else t.rgb /= max(t.a, 1e-8);
        return t * color;
    }
    if ((flags & 1) != 0) t = vec4(1.0,1.0,1.0,t.r);
    if ((flags & 2) != 0) t.rgb = vec3(1.0);
    else if ((flags & 20) != 0 && t.a > 0.0) t.rgb /= t.a;
    return t * color;
}
vec4 paint(vec4 c, float coverage) {
    c.a *= coverage;
    if (c.a < 0.001) discard;
    return vec4(c.rgb * c.a, c.a);
}
`;

export const fragment = texturePaint + `in vec2 texcoord;
in vec4 tint;
out vec4 pixel;
void main() { pixel = paint(sampleInk(texcoord, tint), opacity * clipOpacity()); }
`;

export const shapes = projection + packing + `layout(location=0) in vec2 place;
layout(location=1) in uvec4 rect;
layout(location=2) in uvec4 params;
layout(location=3) in uvec4 extra;
layout(location=4) in uvec4 field;
uniform int mode;
out vec2 uv;
out vec2 at;
out vec2 local;
flat out vec4 box;
flat out vec4 fill;
flat out vec4 border;
flat out vec4 data;
flat out uvec4 options;
void main() {
    // The other order of the triangles for every second rectangle. See draw() in webgl.js.
    vec2 corner = (gl_InstanceID & 1) == 1 ? 1.0 - place : place;
    // Indexed surfaces join the first and third corner. So do sprite quads. The others join the second and fourth.
    if (mode != 13) corner.x = 1.0 - corner.x;
    vec4 r = uintBitsToFloat(rect);
    fill = unpackColor(params.x);
    border = unpackColor(params.w);
    vec2 shape = uintBitsToFloat(params.yz);
    data = uintBitsToFloat(extra);
    options = field;
    if (mode == 14) {
        fill = unpackColor(rect.w);
        border = vec4(0.0);
        shape = vec2(r.z, 0.0);
        r = vec4(r.xy - r.z, 2.0 * r.z, 2.0 * r.z);
    }
    vec2 halfSize = r.zw * 0.5;
    float expand = 0.0;
    if (mode == 8 || mode == 9)
        expand = 2.0 * max(shape.y, uintBitsToFloat(field.y)) + length(data);
    local = (corner * 2.0 - 1.0) * (halfSize + expand);
    at = r.xy + halfSize + local;
    uv = corner;
    if (mode == 3) {
        uv = data.xy + corner.x * data.zw + corner.y * uintBitsToFloat(field.yz);
        vec2 size = uintBitsToFloat(field.xw);
        if (min(size.x, size.y) > 0.0) {
            local = (uv - 0.5) * size;
            halfSize = size * 0.5;
        }
    }
    if (mode == 13) {
        vec2 b = uintBitsToFloat(params.yz);
        vec2 d = uintBitsToFloat(field.yz);
        at = mix(mix(r.xy, b, corner.x), mix(d, r.zw, corner.x), corner.y);
        uv = mix(data.xy, data.zw, corner);
    }
    box = vec4(halfSize, abs(shape.x), shape.y);
    gl_Position = project(at);
}
`;

export const shapePaint = texturePaint + packing + `in vec2 uv;
in vec2 local;
flat in vec4 box;
flat in vec4 fill;
flat in vec4 border;
flat in vec4 data;
flat in uvec4 options;
#ifndef DUXEL_CLIP
in vec2 at;
#endif
uniform int mode;
uniform int first;
out vec4 pixel;

float rounded(vec2 p) {
    vec2 d = abs(p) - box.xy + box.z;
    return min(max(d.x, d.y), 0.0) + length(max(d, 0.0)) - box.z;
}

float coordinate(vec2 p, vec2 axis, int kind) {
    return kind == 2 ? dot(p,axis)/dot(axis,axis) : kind == 4 ? length(p)/axis.x : fract(atan(p.y,p.x)/6.2831853+1.0);
}
vec4 gradient(float t, float tile, int start, int count, vec4 a, vec4 b, vec4 c, float mid) {
    if (tile == 1.0) t = fract(t);
    if (tile == 2.0) t = 1.0 - abs(mod(t, 2.0) - 1.0);
    // A discard in a value-returning helper can leave a missing return in ANGLE's D3D11 translation.
    if (tile == 3.0 && (t < 0.0 || t > 1.0)) return vec4(0.0);
    t = clamp(t, 0.0, 1.0);
    if (count > 0) {
        vec4 previous = vec4(0.0);
        float prev = 0.0;
        for (int i = 0; i < count; i++) {
            int index = start + (i / 2) * 2;
            float pos = uintBitsToFloat(recordAt(index)[i % 2]);
            vec4 c = unpackColor(recordAt(index + 1)[(i % 2) * 3]);
            if (t <= pos) return i == 0 ? c : mix(previous, c, clamp((t-prev)/max(pos-prev, .00001),0.0,1.0));
            previous = c;
            prev = pos;
        }
        return previous;
    }
    return t < mid ? mix(a, b, t / mid) : mix(b, c, (t-mid)/(1.0-mid));
}

vec4 brushLayers() {
    int layers = int(recordAt(first+1).w);
    int slot = first+2;
    vec4 sum = vec4(0);
    for(int j=0; j<layers; ++j) {
        uvec4 info = recordAt(slot+1);
        vec4 field = uintBitsToFloat(recordAt(slot));
        uvec4 config = recordAt(slot+2);
        uvec4 colors = recordAt(slot+3);
        vec4 color = unpackColor(info.x);
        if (info.w != 0u) {
            float t = coordinate(local + box.xy - field.xy,field.zw,int(info.w));
            color = gradient(t,uintBitsToFloat(info.z),slot+4,int(config.x),color,
                unpackColor(colors.x),unpackColor(colors.w),uintBitsToFloat(info.y));
        }
        sum = BrushBlend(uint(uintBitsToFloat(config.y)),vec4(color.rgb*color.a,color.a),sum);
        slot += 4+2*((int(config.x)+1)/2);
    }
    return sum.a>0.0 ? vec4(clamp(sum.rgb/sum.a,0.0,1.0),min(sum.a,1.0)) : vec4(0.0);
}
float maskAlpha() {
    vec4 mask = uintBitsToFloat(recordAt(first + 4));
    vec4 range = uintBitsToFloat(recordAt(first + 6));
    vec2 pos = at - mask.xy;
    pos.x -= pos.y*uintBitsToFloat(recordAt(first + 5).y);
    pos /= mask.zw;
    if (min(pos.x,pos.y) < 0.0 || max(pos.x,pos.y) > 1.0) return 0.0;
    return box.w * sampleInk(mix(range.xy, range.zw, pos), vec4(1.0)).a;
}

void main() {
    float coverage = opacity * clipOpacity();
    if (mode == 13) { pixel = paint(sampleInk(uv, fill), coverage); return; }
    float d = rounded(local);
    float aa = max(fwidth(d), 0.0001);
    // A solid square-cornered quad already has rasterizer coverage. Fading its
    // shared edges a second time shows the background between adjacent tiles.
    float inside = mode == 0 && box.z == 0.0 ? 1.0 : clamp(0.5 - d / aa, 0.0, 1.0);
    if (mode == 8 || mode == 9) {
        float a = fill.a * (1.0 - smoothstep(-box.w, max(.001, box.w), rounded(local - data.xy)));
        float radius = uintBitsToFloat(options.y);
        float b = border.a * (1.0 - a) * (1.0 - smoothstep(-radius, max(.001, radius), rounded(local - data.zw)));
        pixel = vec4(a * fill.rgb + b * border.rgb, a+b) * (1.0 - inside) * coverage;
        return;
    }
    vec4 c = fill;
    if (mode == 3) {
        if (min(uv.x, uv.y) < 0.0 || max(uv.x, uv.y) > 1.0) discard;
        c = sampleInk(uv, fill);
    } else if (mode == 2 || mode == 4 || mode == 5 || mode == 6 || mode == 11) {
        bool stops = mode == 6 || mode == 11;
        int kind = stops ? int(options.w) : mode;
        float t = coordinate(at-data.xy,data.zw,kind);
        c = gradient(t, uintBitsToFloat(options.z),first+(mode==11 ? 8 : 4),stops ? int(options.x) : 0,
            fill,unpackColor(options.x),border,uintBitsToFloat(options.y));
        if (mode == 11) c.a *= maskAlpha();
    } else if (mode == 7) {
        c = brushLayers();
    } else if (mode == 10) {
        pixel = PatternedRippleColor(local + box.xy, data.xy, box.xy, box.z, box.w, data.zw, fill) * coverage;
        return;
    } else if (mode == 12) {
        c = texture(secondary, uintBitsToFloat(options.yz) + (at - data.xy) * data.zw);
        pixel = c * (maskAlpha() * coverage);
        return;
    } else if (box.w > 0.0) {
        // Accumulate the two subpixel areas in premultiplied space, including translucent borders.
        float inner = clamp(0.5 - (d + box.w) / aa, 0.0, 1.0);
        float fillAlpha = fill.a * inner;
        float edgeAlpha = border.a * max(inside - inner, 0.0);
        float alpha = (fillAlpha + edgeAlpha) * coverage;
        if (alpha < 0.001) discard;
        pixel = vec4((fill.rgb * fillAlpha + border.rgb * edgeAlpha) * coverage, alpha);
        return;
    }
    c.a *= inside;
    pixel = paint(c, coverage);
}
`;
