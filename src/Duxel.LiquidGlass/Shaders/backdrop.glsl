// Optical model adapted from Bilal Abdullah Gürşen's Liquid Glass, MIT.
// See ThirdParty/LiquidGlass-LICENSE.txt. All distances use Duxel layout units.
#if defined(DUXEL_VK)
#extension GL_EXT_buffer_reference : require
#extension GL_EXT_buffer_reference_uvec2 : require
#extension GL_EXT_nonuniform_qualifier : require
layout(set=0, binding=0) uniform sampler2D textures[];
layout(location=0) flat in uvec3 inputData;
layout(buffer_reference, std430, buffer_reference_align=16) readonly buffer Filter {
    vec4 params[36];
};
#define P(i) Filter(inputData.xy).params[i]
// The filter is one triangle and its slot is a push constant, so the index is dynamically uniform.
#define PIXEL(uv,level) textureLod(textures[inputData.z],uv,level).rgb
#elif defined(DUXEL_WGSL)
layout(set=0, binding=0, std140) uniform Filter { vec4 params[36]; };
layout(set=0, binding=1) uniform texture2D sheet;
layout(set=0, binding=2) uniform sampler linearClamp;
#define P(i) params[i]
#define PIXEL(uv,level) textureLod(sampler2D(sheet,linearClamp),uv,level).rgb
#else
uniform vec4 params[36];
uniform highp sampler2D backdrop;
#define P(i) params[i]
#define PIXEL(uv,level) textureLod(backdrop,uv,level).rgb
#endif
layout(location=0) out vec4 outputColor;

// Use complete 2x2 reductions only. The allocation can be larger than the
// current copy, and the final row or column of an odd-sized copy is partial.
// Constrain both contributors to a trilinear lookup to the captured footprint.
vec2 pageCoordinate(vec2 point, float level) {
    vec2 uv = P(1).xy + (point + P(4).xy) * P(0).zw - P(3).xy;
#ifdef GL_ES
    uv.y = P(3).w - uv.y;
#endif
    float cell = exp2(ceil(level));
    return clamp(uv,vec2(cell*0.5),(floor(P(3).zw/cell)-0.5)*cell)/P(2).yz;
}

vec3 readPage(vec2 point) {
    return PIXEL(pageCoordinate(point,0.0),0.0);
}

vec3 frostTap(vec2 point, float level) {
    return PIXEL(pageCoordinate(point,level),level);
}

// A screen-space Gaussian approximated by nine bilinear samples close together
// in the filtered image. Sparse taps in the sharp image would repeat text.
vec3 frost(vec2 at, float sigma) {
    if (sigma<0.26) return readPage(at);
    float pixels = sigma * min(P(0).z,P(0).w);
    float level = clamp(log2(max(1.0,pixels*0.88)),0.0,P(2).w);
    vec2 x = vec2(1.22*sigma,0.0);
    vec2 y = x.yx;
    vec3 middle = frostTap(at,level);
    vec3 axis = frostTap(at+x,level)+frostTap(at-x,level)
              + frostTap(at+y,level)+frostTap(at-y,level);
    vec3 corner = frostTap(at+x+y,level)+frostTap(at-x-y,level)
                + frostTap(at+x-y,level)+frostTap(at-x+y,level);
    return 0.16*middle+0.12*axis+0.09*corner;
}
