// UiBrushBlendMode. Layer colors are premultiplied except during the artistic blend.
export const paint = /* wgsl */ `
fn hard(s: vec3f, d: vec3f) -> vec3f {
    return select(2.0*s*d, 1.0 - 2.0*(1.0-s)*(1.0-d), s > vec3f(.5));
}
fn dodge(s: vec3f, d: vec3f) -> vec3f {
    return select(min(vec3f(1), d / max(1.0-s,vec3f(1e-10))), vec3f(0), d == vec3f(0));
}
fn lum(c: vec3f) -> f32 { return dot(c, vec3f(.3,.59,.11)); }
fn low(c: vec3f) -> f32 { return min(c.x, min(c.y,c.z)); }
fn high(c: vec3f) -> f32 { return max(c.x, max(c.y,c.z)); }
fn saturation(a: vec3f, b: vec3f) -> vec3f {
    return (a-low(a))*((high(b)-low(b))/max(high(a)-low(a),.000001));
}
fn luminance(c: vec3f, d: vec3f) -> vec3f {
    let l = lum(d);
    var z = c + (l-lum(c));
    let a = low(z);
    let b = high(z);
    if a < 0.0 { z = l + (z-l) * (l / (l-a)); }
    if b > 1.0 { z = l + (z-l) * ((1.0-l) / (b-l)); }
    return saturate(z);
}
fn artistic(mode: u32, s: vec3f, d: vec3f) -> vec3f {
    switch mode {
        case 14u: { return s+d-s*d; }
        case 15u: { return hard(d,s); }
        case 16u: { return min(s,d); }
        case 17u: { return max(s,d); }
        case 18u: { return dodge(s,d); }
        case 19u: { return 1.0-dodge(1.0-s,1.0-d); }
        case 20u: { return hard(s,d); }
        case 21u: {
            let curve = select(sqrt(d), ((16.0*d-12.0)*d+4.0)*d, d<=vec3f(.25));
            return select(d-(1.0-2.0*s)*d*(1.0-d), d+(2.0*s-1.0)*(curve-d), s>vec3f(.5));
        }
        case 22u: { return abs(d-s); }
        case 23u: { return s+d-2.0*s*d; }
        case 24u: { return s*d; }
        case 25u: { return luminance(saturation(s,d),d); }
        case 26u: { return luminance(saturation(d,s),d); }
        case 27u: { return luminance(s,d); }
        default: { return luminance(d,s); }
    }
}
fn blend(mode: u32, s: vec4f, d: vec4f) -> vec4f {
    let sa = s.a;
    let da = d.a;
    switch mode {
        case 0u: { return s+d*(1.0-sa); }
        case 1u: { return vec4f(0); }
        case 2u: { return s; }
        case 3u: { return d; }
        case 4u: { return d+s*(1.0-da); }
        case 5u: { return s*da; }
        case 6u: { return d*sa; }
        case 7u: { return s*(1.0-da); }
        case 8u: { return d*(1.0-sa); }
        case 9u: { return s*da+d*(1.0-sa); }
        case 10u: { return d*sa+s*(1.0-da); }
        case 11u: { return s*(1.0-da)+d*(1.0-sa); }
        case 12u: { return saturate(s+d); }
        case 13u: { return s*d; }
        default: {
            if sa == 0.0 { return d; }
            if da == 0.0 { return s; }
            let overlap = artistic(mode, saturate(s.rgb/sa), saturate(d.rgb/da));
            return vec4f(s.rgb*(1.0-da)+d.rgb*(1.0-sa)+overlap*(sa*da), sa+da*(1.0-sa));
        }
    }
}
`;

// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2021 The Android Open Source Project
// WGSL port of Duxel's adaptation of Android's RippleShader.
export const ripple = /* wgsl */ `
fn wave(d: f32, r: f32, blur: f32) -> f32 {
    if r <= 0 { return 0; }
    return 1.0-smoothstep(1.0-blur*.5,1.0+blur*.5,d/r);
}
fn grid(p: vec2f, center: vec2f, angle: f32, stepSize: f32) -> f32 {
    let q = center-p;
    let a = vec2f(cos(angle),sin(angle));
    let cell = fract((center+vec2f(dot(a,q),dot(a,vec2f(q.y,-q.x))))/stepSize);
    return wave(length(cell-.5)*stepSize,stepSize*.325,stepSize*.325*62.5);
}
fn sparkles(p: vec2f, size: vec2f, phase: vec2f) -> f32 {
    let pi = 3.14159265359;
    let pitch = 2.1/phase.y;
    let cell = floor(p/pitch)*pitch/size;
    var seed = fract(cell*vec2f(5.3987,5.4421));
    seed = seed+dot(seed.yx,seed+vec2f(21.5351,14.3137));
    let product = seed.x*seed.y;
    let noise = fract(product*95.4307)+fract(product*75.04961)-1.0;
    var light = 0.0;
    for (var i=0; i<4; i++) {
        let v = noise+sin(pi*(phase.x*.001+.35*f32(i)))-.1*f32(i);
        light += step(0.0,v)-step(.05,v);
    }
    if light <= 0 { return 0; }
    let pt = p/size*.8;
    let rot = phase.x*pi/128.0;
    let a = grid(pt,.75+phase.x*.01*vec2f(cos(.825),sin(.825)),rot+1.7*pi,.17);
    let b = grid(pt,.3-phase.x*.0066*vec2f(cos(.675),sin(.675)),-rot,.2);
    let c = grid(pt,1.5-phase.x*.0066*vec2f(cos(.525),sin(.525)),rot+2.75*pi,.275);
    return min(light,1.0)*(141.0/255.0)*saturate(.45+.4*(a*a+b-c));
}
fn patterned(p: vec2f, origin: vec2f, box: vec4f, phase: vec2f, ink: vec4f) -> vec4f {
    let progress = box.w;
    let fade = min(progress/.13,1.0);
    let d = length(p-mix(origin,box.xy,min(progress*2.0,1.0)));
    let r = box.z*progress;
    let alpha = wave(d,r,1.0)*min(fade,saturate((1.0-progress)/.6))*ink.a;
    let main = vec4f(ink.rgb*alpha,alpha);
    if progress >= .5 { return main; }
    let w = box.z*.05;
    let ring = wave(d,r+w,1.0)-wave(d,r-w,1.0);
    var light = ring*min(fade,saturate((.5-progress)*10.0));
    if light > 0 { light *= sparkles(p,box.xy*2.0,phase); }
    return mix(main,vec4f(141.0/255.0),light);
}
`;
