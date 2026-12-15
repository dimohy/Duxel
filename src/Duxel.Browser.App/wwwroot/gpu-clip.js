// Masks share the rectangle storage buffer. A negative relative offset links a mask to its parent.
export const clipping = /* wgsl */ `
fn f4(i: u32) -> vec4f { return bitcast<vec4f>(fields[i]); }
fn cornerDistance(p: vec2f, extent: vec2f, corners: vec4f, cut: bool) -> f32 {
    var q = p;
    var size = extent;
    var radii = corners;
    var inside = all(p >= vec2f(0)) && all(p <= size);
    var nearest = 1e30;
    for (var i = 0; i < 4; i++) {
        let r = radii.x;
        let side = vec2f(q.x-clamp(q.x,r,max(r,size.x-radii.y)),q.y);
        nearest = min(nearest,dot(side,side));
        if cut {
            let x = clamp((q.x-q.y+r)*.5,0.0,r);
            let delta = q-vec2f(x,r-x);
            nearest = min(nearest,dot(delta,delta));
            inside = inside && q.x+q.y >= r;
        } else if max(q.x,q.y)<r {
            let d = length(q-r)-r;
            nearest = min(nearest,d*d);
            inside = inside && d<=0.0;
        }
        q = vec2f(q.y,size.x-q.x);
        size = size.yx;
        radii = radii.yzwx;
    }
    return select(1.0,-1.0,inside)*sqrt(nearest);
}

fn polygon(start: u32, count: u32, p: vec2f, size: vec2f, compound: bool) -> f32 {
    var inside = false;
    var nearest = 1e30;
    var a = vec2f(0);
    for(var i=0u; i<count; i++) {
        let record = f4(start+i*2u);
        if i == 0u || (compound && record.z>0) {
            let end = select(count,u32(record.z),compound && record.z>0);
            a = f4(start+2u*(end-1u)).xy*size;
        }
        let b = record.xy*size;
        let ab = b-a;
        let ap = p-a;
        if (a.y>p.y)!=(b.y>p.y) && ap.x < ab.x*ap.y/ab.y { inside = !inside; }
        let d = ap-ab*saturate(dot(ap,ab)/max(1e-30,dot(ab,ab)));
        nearest = min(nearest,dot(d,d));
        a = b;
    }
    return select(1.0,-1.0,inside)*sqrt(nearest)+f4(start).w;
}
fn clipOpacity(at: vec2f) -> f32 {
    var coverage = 1.0;
    var idx = i32(draw.range.w)-1;
    while idx >= 0 {
        let slot = u32(idx)*2u;
        let rect = f4(slot);
        let head = fields[slot+1u];
        let kind = i32(-bitcast<f32>(head.z));
        var point = at;
        var start = slot+2u;
        if (kind>=3 && kind<=5) || kind==7 || kind==9 || kind==11 {
            let basis = f4(start);
            point = mat2x2f(basis.xy,basis.zw)*point+f4(start+1u).yz;
            start += 2u;
        }
        let p = point-rect.xy;
        if kind==3 {
            if any(p<vec2f(0)) || any(p>=rect.zw) { coverage = 0; }
        } else {
            var d: f32;
            var stroke = 0.0;
            if kind>=6 {
                if kind==8 || kind==9 {
                    d = cornerDistance(p,rect.zw,f4(start),head.y!=0u)+f4(start+1u).y;
                } else {
                    d = polygon(start,u32(bitcast<f32>(head.y)),p,rect.zw,kind>=10);
                }
                stroke = bitcast<f32>(head.w);
            } else if kind==1 || kind==4 {
                let r = bitcast<f32>(head.y);
                let q = abs(p-rect.zw*.5)-rect.zw*.5+r;
                d = length(max(q,vec2f(0)))+min(max(q.x,q.y),0.0)-r;
            } else {
                d = rect.z-length(p);
            }
            let aa = max(fwidth(d),.0001);
            coverage = min(coverage,saturate(.5-d/aa));
            if stroke>0 { coverage = min(coverage,saturate(.5+(d+stroke)/aa)); }
        }
        let parent = bitcast<i32>(head.x);
        if parent>=0 || parent < -idx || kind<=0 { break; }
        idx += parent;
    }
    return coverage;
}
`;
