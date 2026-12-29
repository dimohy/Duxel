// UiBrushBlendMode uses premultiplied colors outside the artistic blend.
float3 hardLight(float3 s,float3 d) { return select(2*s*d,1-2*(1-s)*(1-d),s>.5f); }
float3 dodge(float3 s,float3 d) { return select(min(float3(1),d/max(1-s,.000001f)),float3(0),d<=0); }
float luminance(float3 c) { return dot(c,float3(.3f,.59f,.11f)); }
float3 withSaturation(float3 a,float3 b) {
    return (a-min3(a.x,a.y,a.z))*((max3(b.x,b.y,b.z)-min3(b.x,b.y,b.z))/max(max3(a.x,a.y,a.z)-min3(a.x,a.y,a.z),.000001f));
}
float3 withLuminance(float3 c,float3 d) {
    float l = luminance(d);
    float3 z = c+(l-luminance(c));
    float a = min3(z.x,z.y,z.z), b = max3(z.x,z.y,z.z);
    if (a<0) z = l+(z-l)*(l/(l-a));
    if (b>1) z = l+(z-l)*((1-l)/(b-l));
    return saturate(z);
}
float3 artistic(uint mode,float3 s,float3 d) {
    switch(mode) {
        case 14: return s+d-s*d;
        case 15: return hardLight(d,s);
        case 16: return min(s,d);
        case 17: return max(s,d);
        case 18: return dodge(s,d);
        case 19: return 1-dodge(1-s,1-d);
        case 20: return hardLight(s,d);
        case 21: {
            float3 curve = select(sqrt(d),((16*d-12)*d+4)*d,d<=.25f);
            return select(d-(1-2*s)*d*(1-d),d+(2*s-1)*(curve-d),s>.5f);
        }
        case 22: return abs(d-s);
        case 23: return s+d-2*s*d;
        case 24: return s*d;
        case 25: return withLuminance(withSaturation(s,d),d);
        case 26: return withLuminance(withSaturation(d,s),d);
        case 27: return withLuminance(s,d);
        default: return withLuminance(d,s);
    }
}
float4 blendBrush(uint mode,float4 s,float4 d) {
    float a = s.a, b = d.a;
    switch(mode) {
        case 0: return s+d*(1-a);
        case 1: return 0;
        case 2: return s;
        case 3: return d;
        case 4: return d+s*(1-b);
        case 5: return s*b;
        case 6: return d*a;
        case 7: return s*(1-b);
        case 8: return d*(1-a);
        case 9: return s*b+d*(1-a);
        case 10: return d*a+s*(1-b);
        case 11: return s*(1-b)+d*(1-a);
        case 12: return saturate(s+d);
        case 13: return s*d;
        default:
            if (a == 0) return d;
            if (b == 0) return s;
            return float4(s.rgb*(1-b)+d.rgb*(1-a)+artistic(mode,saturate(s.rgb/a),saturate(d.rgb/b))*(a*b),a+b-a*b);
    }
}
float coordinate(float2 p,float2 axis,uint kind) {
    if (kind==2) return dot(p,axis)/dot(axis,axis);
    if (kind==4) return length(p)/axis.x;
    return fract(atan2(p.y,p.x)/(2*M_PI_F)+1);
}
float4 gradient(device const uint4 *f,float t,float tile,uint start,uint count,float4 a,float4 b,float4 c,float mid) {
    if (tile==1) t = fract(t);
    if (tile==2) t = 1-abs(fract(t*.5f)*2-1);
    if (tile==3 && (t<0 || t>1)) return 0;
    t = saturate(t);
    if (count>0) {
        float4 previous(0);
        float prev = 0;
        for (uint i=0;i<count;i++) {
            uint slot = start+(i/2)*2;
            float pos = values(f,slot)[i%2];
            float4 color = rgba(f[slot+1][i%2*3]);
            if (t<=pos) return i==0 ? color : mix(previous,color,saturate((t-prev)/max(pos-prev,.00001f)));
            previous = color;
            prev = pos;
        }
        return previous;
    }
    return t<mid ? mix(a,b,t/mid) : mix(b,c,(t-mid)/max(.00001f,1-mid));
}
float4 brushStack(device const uint4 *f,float2 p,uint first) {
    uint layers = f[first+1].w, slot = first+2;
    float4 sum(0);
    for (uint i=0;i<layers;i++) {
        uint4 info = f[slot+1], config = f[slot+2], colors = f[slot+3];
        float4 field = values(f,slot), color = rgba(info.x);
        if (info.w) color = gradient(f,coordinate(p-field.xy,field.zw,info.w),as_type<float>(info.z),
            slot+4,config.x,color,rgba(colors.x),rgba(colors.w),as_type<float>(info.y));
        sum = blendBrush(uint(as_type<float>(config.y)),float4(color.rgb*color.a,color.a),sum);
        slot += 4+2*((config.x+1)/2);
    }
    return float4(saturate(sum.rgb/max(sum.a,1e-8f)),min(sum.a,1.f));
}

// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2021 The Android Open Source Project
// Metal port of Duxel's adaptation of Android's RippleShader.
float wave(float d,float r,float blur) {
    if (r<=0) return 0;
    return 1-smoothstep(1-blur*.5f,1+blur*.5f,d/r);
}
float grid(float2 p,float2 center,float angle,float pitch) {
    float2 q = center-p, a = float2(cos(angle),sin(angle));
    float2 cell = fract((center+float2(dot(a,q),dot(a,float2(q.y,-q.x))))/pitch);
    return wave(length(cell-.5f)*pitch,pitch*.325f,pitch*.325f*62.5f);
}
float sparkles(float2 p,float2 size,float2 phase) {
    float pitch = 2.1f/phase.y;
    float2 cell = floor(p/pitch)*pitch/size;
    float2 seed = fract(cell*float2(5.3987f,5.4421f));
    seed += dot(seed.yx,seed+float2(21.5351f,14.3137f));
    float product = seed.x*seed.y;
    float noise = fract(product*95.4307f)+fract(product*75.04961f)-1;
    float light = 0;
    for (int i=0;i<4;i++) {
        float v = noise+sin(M_PI_F*(phase.x*.001f+.35f*i))-.1f*i;
        light += step(0.f,v)-step(.05f,v);
    }
    if (light<=0) return 0;
    float2 pt = p/size*.8f;
    float rot = phase.x*M_PI_F/128;
    float a = grid(pt,.75f+phase.x*.01f*float2(cos(.825f),sin(.825f)),rot+1.7f*M_PI_F,.17f);
    float b = grid(pt,.3f-phase.x*.0066f*float2(cos(.675f),sin(.675f)),-rot,.2f);
    float c = grid(pt,1.5f-phase.x*.0066f*float2(cos(.525f),sin(.525f)),rot+2.75f*M_PI_F,.275f);
    return min(light,1.f)*(141.f/255.f)*saturate(.45f+.4f*(a*a+b-c));
}
float4 patterned(float2 p,float2 origin,float4 box,float2 phase,float4 ink) {
    float progress = box.w, fade = min(progress/.13f,1.f);
    float d = length(p-mix(origin,box.xy,min(progress*2,1.f)));
    float r = box.z*progress;
    float a = wave(d,r,1)*min(fade,saturate((1-progress)/.6f))*ink.a;
    float w = box.z*.05f, ring = wave(d,r+w,1)-wave(d,r-w,1);
    float light = ring*min(fade,saturate((.5f-progress)*10));
    if (light>0) light *= sparkles(p,box.xy*2,phase);
    return mix(float4(ink.rgb*a,a),float4(141.f/255.f),light);
}
