// Shared with VulkanRendererBackend.BackdropFilters. Four header vectors followed
// by up to 32 program-specific vec4s, in logical units with a top-left origin.
export const filterBytes = 36 * 16;
// Backdrop scratch dimensions are multiples of 64, so the first six
// reductions always address complete 2x2 texels. See UiBackdropFilterDraw.
export const filterLevels = 7;

export function backdropRegion(s,x,y,w,h,margin) {
    const px = (x-s.x)*s.sx, py = (y-s.y)*s.sy;
    const l = Math.max(0,Math.floor(px-margin*s.sx));
    const t = Math.max(0,Math.floor(py-margin*s.sy));
    const r = Math.min(s.width,Math.ceil(px+(w+margin)*s.sx));
    const b = Math.min(s.height,Math.ceil(py+(h+margin)*s.sy));
    return l<r && t<b ? {px,py,w,h,l,t,width:r-l,height:b-t} : null;
}

export function backdropFields(target,s,r,opacity,scratch,params) {
    target.set([s.width,s.height,s.sx,s.sy, r.px,r.py,r.w,r.h,
        opacity,scratch.width,scratch.height,scratch.lastLevel, r.l,r.t,r.width,r.height]);
    target.set(params,16);
    target.fill(0,16+params.length);
}
