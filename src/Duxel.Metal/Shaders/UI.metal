// These layouts follow UiDrawVertex (20 bytes) and the original Duxel command streams.
struct Draw {
    float4x4 transform;
    float4 viewport;
    float4 shift;
    float4 mapping;
    uint4 range;
};
struct Point { packed_float2 p, uv; uint color; };
struct Triangle {
    float4 pos [[position]];
    float2 at, uv;
    float4 color;
};
struct Quad {
    float4 pos [[position]];
    float2 at, uv, local;
    float4 box [[flat]];
    float4 fill [[flat]];
    float4 border [[flat]];
    float4 data [[flat]];
    uint4 options [[flat]];
};
float4 project(float2 p, constant Draw &draw) {
    float2 xy = 2*(p+draw.shift.xy-draw.viewport.xy)/draw.viewport.zw-1;
    float4 q = draw.transform * float4(xy,0,1);
    return float4(float2(q.x,-q.y)*draw.mapping.xy+draw.mapping.zw*q.w,q.zw);
}
vertex Triangle triangle(uint index [[vertex_id]], constant Draw &draw [[buffer(0)]],
                         device const Point *v [[buffer(1)]]) {
    Point p = v[index];
    return { project(p.p,draw), p.p, p.uv, rgba(p.color) };
}

vertex Quad shapeVertex(uint vi [[vertex_id]], uint instance [[instance_id]], constant Draw &draw [[buffer(0)]],
                 device const uint4 *fields [[buffer(2)]], device const uint *circles [[buffer(3)]]) {
    uint place = ((instance+(vi>>2)) & 1) ? 3-(vi&3) : (vi&3);
    uint mode = draw.range.x, start = draw.range.y;
    float2 corner(place & 1, place >> 1);
    if (mode==13) corner.x = 1-corner.x;
    float4 rect;
    float2 shape;
    Quad q = {};
    if (mode==14) {
        uint i = (start+instance)*5;
        float3 c = as_type<float3>(uint3(circles[i],circles[i+1],circles[i+2]));
        q.fill = rgba(circles[i+3]);
        shape = float2(c.z,0);
        rect = float4(c.xy-c.z,float2(2*c.z));
    } else {
        uint i = start*2+instance*draw.range.z;
        rect = values(fields,i);
        uint4 param = fields[i+1];
        q.fill = rgba(param.x);
        q.border = rgba(param.w);
        shape = as_type<float2>(param.yz);
        if (draw.range.z>=4) {
            q.data = values(fields,i+2);
            q.options = fields[i+3];
        }
    }
    float2 size = rect.zw*.5f;
    float expand = (mode==8 || mode==9) ? 2*max(shape.y,as_type<float>(q.options.y))+length(q.data) : 0;
    q.local = (corner*2-1)*(size+expand);
    q.at = rect.xy+size+q.local;
    q.uv = corner;
    if (mode==3) {
        q.uv = q.data.xy+corner.x*q.data.zw+corner.y*as_type<float2>(q.options.yz);
        float2 extent = as_type<float2>(q.options.xw);
        if (min(extent.x,extent.y)>0) {
            q.local = (q.uv-.5f)*extent;
            size = extent*.5f;
        }
    }
    if (mode==13) {
        float2 d = as_type<float2>(q.options.yz);
        q.at = mix(mix(rect.xy,shape,corner.x),mix(d,rect.zw,corner.x),corner.y);
        q.uv = mix(q.data.xy,q.data.zw,corner);
    }
    q.box = float4(size,abs(shape.x),shape.y);
    q.pos = project(q.at,draw);
    return q;
}

vertex float4 cover(uint i [[vertex_id]]) {
    return float4(i == 2 ? 3.0 : -1.0, i == 1 ? 3.0 : -1.0, 0, 1);
}

fragment float4 highlight(float4 pos [[position]], constant float4 *areas [[buffer(0)]], constant int &count [[buffer(1)]]) {
    for (int i=0; i<count; i++) {
        float2 p = pos.xy - areas[i].xy;
        float2 edge = min(p, areas[i].zw-p);
        if (all(edge>=0) && any(edge<2)) return float4(0.12,0.94,0.42,1);
    }
    discard_fragment();
    return 0;
}

constexpr sampler linearSampler(coord::normalized,address::clamp_to_edge,filter::linear);
constexpr sampler nearestSampler(coord::normalized,address::clamp_to_edge,filter::nearest);
float4 sampleInk(float2 uv,float4 color,uint flags,texture2d<float> image,texture2d<float> secondary) {
    float4 t = (flags & 64) ? image.sample(nearestSampler,uv,level(0)) : image.sample(linearSampler,uv,level(0));
    if (flags & 32) t.a = 1;
    if (flags & 8) {
        float3 coverage = saturate(1-secondary.sample(linearSampler,uv,level(0)).rgb+t.rgb);
        if (any(abs(coverage-t.aaa)>(1.1f/255))) {
            t.rgb = saturate(t.rgb/max(coverage,1.f/255));
            t.a = dot(coverage,float3(1.f/3));
        } else t.rgb /= max(t.a,1e-8f);
    } else if (flags & 1) t = float4(1,1,1,t.r);
    else if (flags & 2) t.rgb = 1;
    else if ((flags & 20) && t.a>0) t.rgb /= t.a;
    return color*t;
}
float4 ink(float4 c,float coverage) {
    float a = c.a*coverage;
    if (a<.001f) discard_fragment();
    return float4(c.rgb*a,a);
}
fragment float4 triangleInk(Triangle q [[stage_in]],constant Draw &draw [[buffer(0)]],
        device const uint4 *f [[buffer(2)]],texture2d<float> image [[texture(0)]],texture2d<float> secondary [[texture(1)]]) {
    return ink(sampleInk(q.uv,q.color,uint(draw.shift.w),image,secondary),
        draw.shift.z*maskCoverage(f,int(draw.range.w)-1,q.at));
}
float rounded(float2 p,float4 box) {
    float2 d = abs(p)-box.xy+box.z;
    return min(max(d.x,d.y),0.f)+length(max(d,0.f))-box.z;
}
float maskAlpha(Quad q,device const uint4 *f,uint first,uint flags,texture2d<float> image,texture2d<float> secondary) {
    float4 mask = values(f,first+4), bounds = values(f,first+6);
    float2 pos = q.at-mask.xy;
    pos.x -= pos.y*values(f,first+5).y;
    pos /= mask.zw;
    if (min(pos.x,pos.y)<0 || max(pos.x,pos.y)>1) return 0;
    return q.box.w*sampleInk(mix(bounds.xy,bounds.zw,pos),float4(1),flags,image,secondary).a;
}

fragment float4 quadInk(Quad q [[stage_in]],constant Draw &draw [[buffer(0)]],
        device const uint4 *f [[buffer(2)]],texture2d<float> image [[texture(0)]],texture2d<float> secondary [[texture(1)]]) {
    uint mode = draw.range.x, first = draw.range.y*2, flags = uint(draw.shift.w);
    float coverage = draw.shift.z*maskCoverage(f,int(draw.range.w)-1,q.at);
    if (mode==13) return ink(sampleInk(q.uv,q.fill,flags,image,secondary),coverage);
    float d = rounded(q.local,q.box);
    float aa = max(fwidth(d),.0001f);
    float inside = mode==0 && q.box.z==0 ? 1 : saturate(.5f-d/aa);
    if (mode==8 || mode==9) {
        float a = q.fill.a*(1-smoothstep(-q.box.w,max(.001f,q.box.w),rounded(q.local-q.data.xy,q.box)));
        float r = as_type<float>(q.options.y);
        float b = q.border.a*(1-a)*(1-smoothstep(-r,max(.001f,r),rounded(q.local-q.data.zw,q.box)));
        return float4(a*q.fill.rgb+b*q.border.rgb,a+b)*(1-inside)*coverage;
    }
    float4 c = q.fill;
    if (mode==3) {
        if (any(q.uv<0) || any(q.uv>1)) discard_fragment();
        c = sampleInk(q.uv,c,flags,image,secondary);
    } else if (mode==2 || mode==4 || mode==5 || mode==6 || mode==11) {
        bool stops = mode==6 || mode==11;
        float t = coordinate(q.at-q.data.xy,q.data.zw,stops ? q.options.w : mode);
        c = gradient(f,t,as_type<float>(q.options.z),first+(mode==11 ? 8 : 4),stops ? q.options.x : 0,
            q.fill,rgba(q.options.x),q.border,as_type<float>(q.options.y));
        if (mode==11) c.a *= maskAlpha(q,f,first,flags,image,secondary);
    } else if (mode==7) c = brushStack(f,q.local+q.box.xy,first);
    else if (mode==10) return patterned(q.local+q.box.xy,q.data.xy,q.box,q.data.zw,c)*coverage;
    else if (mode==12) {
        float2 uv = as_type<float2>(q.options.yz)+(q.at-q.data.xy)*q.data.zw;
        return secondary.sample(linearSampler,uv,level(0))*(maskAlpha(q,f,first,flags,image,secondary)*coverage);
    } else if (q.box.w>0) {
        // The two regions share a pixel, not an alpha value. Blend premultiplied contributions.
        float inner = saturate(.5f-(d+q.box.w)/aa);
        float fillAlpha = c.a*inner;
        float edgeAlpha = q.border.a*max(inside-inner,0.f);
        float alpha = (fillAlpha+edgeAlpha)*coverage;
        if (alpha<.001f) discard_fragment();
        return float4((c.rgb*fillAlpha+q.border.rgb*edgeAlpha)*coverage,alpha);
    }
    return ink(c,coverage*inside);
}
