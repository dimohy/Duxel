// Masks live in the same UiRectFilledPrimitive stream as paint records. A signed
// link points back to the parent, so nested affine clips compose without a stencil pass.
export const paintClips = `
uniform highp usampler2D fields;

uvec4 recordAt(int n) {
    return texelFetch(fields, ivec2(n % 256, n / 256), 0);
}
vec4 readFloats(int n) { return uintBitsToFloat(recordAt(n)); }

#ifndef DUXEL_CLIP
float clipOpacity() { return 1.0; }
#else
uniform ivec2 clipInfo;
in vec2 at;

void polygonEdge(int start, int i, int count, vec2 p, vec2 size, bool compound,
                 inout vec2 a, inout bool inside, inout float nearest) {
    vec3 record = readFloats(start + i * 2).xyz;
    if (i == 0 || (compound && record.z > 0.0)) {
        int end = compound && record.z > 0.0 ? int(record.z) : count;
        a = readFloats(start + 2 * (end - 1)).xy * size;
    }
    vec2 b = record.xy * size;
    vec2 ab = b - a, ap = p - a;
    if ((a.y > p.y) != (b.y > p.y) && ap.x < ab.x * ap.y / ab.y) inside = !inside;
    vec2 d = ap - ab * clamp(dot(ap, ab) / max(1e-30, dot(ab, ab)), 0.0, 1.0);
    nearest = min(nearest, dot(d, d));
    a = b;
}

float cornerDistance(vec2 point, vec2 size, vec4 radii, bool cut) {
    bool inside = all(greaterThanEqual(point, vec2(0))) && all(lessThanEqual(point, size));
    float nearest = 1e30;
    // Rotate the coordinates by a quarter turn each time. Test all four edges
    // even when an asymmetric radius extends beyond the center of the shape.
    for (int i = 0; i < 4; ++i) {
        float radius = radii.x;
        vec2 side = vec2(point.x - clamp(point.x, radius, max(radius, size.x - radii.y)), point.y);
        nearest = min(nearest, dot(side, side));
        if (cut) {
            float x = clamp((point.x - point.y + radius) * 0.5, 0.0, radius);
            vec2 delta = point - vec2(x, radius - x);
            nearest = min(nearest, dot(delta, delta));
            inside = inside && point.x + point.y >= radius;
        } else if (max(point.x, point.y) < radius) {
            float d = length(point - radius) - radius;
            nearest = min(nearest, d * d);
            inside = inside && d <= 0.0;
        }
        point = vec2(point.y, size.x - point.x);
        size = size.yx;
        radii = radii.yzwx;
    }
    return sqrt(nearest) * (inside ? -1.0 : 1.0);
}

float clipOpacity() {
    float coverage = 1.0;
    // Walk one edge or simple mask per step. Keeping the bound uniform avoids
    // a dynamic polygon loop nested inside a second data-dependent loop on ANGLE.
    int index = clipInfo.x, edge = 0;
    vec2 a = vec2(0.0);
    bool inside = false;
    float nearest = 1e30;
    for (int step = 0; step < clipInfo.y; ++step) {
        vec4 rect = readFloats(index);
        // Raw C# layout is Color (relative parent), CornerRadius, BorderThickness (kind), BorderColor.
        uvec4 header = recordAt(index + 1);
        int kind = -int(uintBitsToFloat(header.z));
        vec2 point = at;
        int start = index + 2;
        if ((kind >= 3 && kind <= 5) || kind == 7 || kind == 9 || kind == 11) {
            vec4 basis = readFloats(start);
            point = mat2(basis.xy, basis.zw) * point + readFloats(start + 1).yz;
            start += 2;
        }
        vec2 local = point - rect.xy;
        if (kind == 3) {
            if (any(lessThan(local, vec2(0))) || any(greaterThanEqual(local, rect.zw))) coverage = 0.0;
        } else {
            float d, stroke = 0.0;
            if (kind >= 6) {
                if (kind == 8 || kind == 9) {
                    d = cornerDistance(local, rect.zw, readFloats(start), header.y != 0u);
                    d += readFloats(start + 1).y;
                } else {
                    int count = int(uintBitsToFloat(header.y));
                    polygonEdge(start, edge, count, local, rect.zw, kind >= 10, a, inside, nearest);
                    if (++edge < count) continue;
                    d = sqrt(nearest) * (inside ? -1.0 : 1.0) + readFloats(start).w;
                    edge = 0;
                    inside = false;
                    nearest = 1e30;
                }
                stroke = uintBitsToFloat(header.w);
            } else if (kind == 1 || kind == 4) {
                float r = uintBitsToFloat(header.y);
                vec2 halfSize = rect.zw * .5;
                vec2 q = abs(local - halfSize) - halfSize + r;
                d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            } else {
                d = rect.z - length(local);
            }
            float aa = max(fwidth(d), .0001);
            coverage = min(coverage, clamp(.5 - d / aa, 0.0, 1.0));
            if (stroke > 0.0) coverage = min(coverage, clamp(.5 + (d + stroke) / aa, 0.0, 1.0));
        }
        index += 2 * int(header.x);
    }
    return coverage;
}
#endif
`;
