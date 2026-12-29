#include <metal_stdlib>
using namespace metal;

// Masks and gradients share UiRectFilledPrimitive storage. Each slot is two uint4s.
inline float4 values(device const uint4 *fields, uint i) { return as_type<float4>(fields[i]); }
inline float4 rgba(uint value) { return unpack_unorm4x8_to_float(value); }

float cornerDistance(float2 p, float2 extent, float4 corners, bool cut) {
    bool inside = all(p >= 0) && all(p <= extent);
    float nearest = 1e30f;
    for (int i = 0; i < 4; ++i) {
        float r = corners.x;
        float2 side(p.x - clamp(p.x, r, max(r, extent.x - corners.y)), p.y);
        nearest = min(nearest, dot(side,side));
        if (cut) {
            float x = clamp((p.x - p.y + r) * .5f, 0.f, r);
            float2 delta = p - float2(x,r-x);
            nearest = min(nearest, dot(delta,delta));
            inside = inside && p.x+p.y >= r;
        } else if (max(p.x,p.y) < r) {
            float d = length(p-r)-r;
            nearest = min(nearest,d*d);
            inside = inside && d <= 0;
        }
        p = float2(p.y,extent.x-p.x);
        extent = extent.yx;
        corners = corners.yzwx;
    }
    return (inside ? -1 : 1) * sqrt(nearest);
}

float polygon(device const uint4 *f, uint start, uint count, float2 p, float2 size, bool compound) {
    bool inside = false;
    float nearest = 1e30f;
    float2 a(0);
    for (uint i = 0; i < count; ++i) {
        float4 record = values(f,start+2*i);
        if (i == 0 || (compound && record.z > 0)) {
            uint end = compound && record.z > 0 ? uint(record.z) : count;
            a = values(f,start+2*(end-1)).xy * size;
        }
        float2 b = record.xy * size, ab = b-a, ap = p-a;
        if ((a.y > p.y) != (b.y > p.y) && ap.x < ab.x*ap.y/ab.y) inside = !inside;
        float2 d = ap-ab*saturate(dot(ap,ab)/max(1e-30f,dot(ab,ab)));
        nearest = min(nearest,dot(d,d));
        a = b;
    }
    return (inside ? -1 : 1) * sqrt(nearest) + values(f,start).w;
}

float maskCoverage(device const uint4 *f, int index, float2 at) {
    float coverage = 1;
    while (index >= 0) {
        uint slot = uint(index)*2;
        float4 rect = values(f,slot);
        uint4 head = f[slot+1];
        int kind = int(-as_type<float>(head.z));
        float2 point = at;
        uint start = slot+2;
        if ((kind >= 3 && kind <= 5) || kind == 7 || kind == 9 || kind == 11) {
            float4 basis = values(f,start);
            point = float2x2(basis.xy,basis.zw)*point + values(f,start+1).yz;
            start += 2;
        }
        float2 p = point - rect.xy;
        if (kind == 3) {
            if (any(p < 0) || any(p >= rect.zw)) coverage = 0;
        } else {
            float d, stroke = 0;
            if (kind >= 6) {
                if (kind == 8 || kind == 9)
                    d = cornerDistance(p,rect.zw,values(f,start),head.y!=0) + values(f,start+1).y;
                else d = polygon(f,start,uint(as_type<float>(head.y)),p,rect.zw,kind>=10);
                stroke = as_type<float>(head.w);
            } else if (kind == 1 || kind == 4) {
                float r = as_type<float>(head.y);
                float2 q = abs(p-rect.zw*.5f)-rect.zw*.5f+r;
                d = length(max(q,0.f))+min(max(q.x,q.y),0.f)-r;
            } else d = rect.z-length(p);
            float aa = max(fwidth(d),.0001f);
            coverage = min(coverage,saturate(.5f-d/aa));
            if (stroke > 0) coverage = min(coverage,saturate(.5f+(d+stroke)/aa));
        }
        int parent = as_type<int>(head.x);
        if (parent >= 0 || parent < -index || kind <= 0) break;
        index += parent;
    }
    return coverage;
}
