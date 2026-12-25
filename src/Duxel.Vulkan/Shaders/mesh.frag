#version 460
#extension GL_EXT_nonuniform_qualifier : require
#extension GL_GOOGLE_include_directive : require
#include "mesh_view.glsl"
#ifdef DUXEL_MATERIAL
#ifdef TSNC_WIDTH
#extension GL_EXT_buffer_reference_uvec2 : require
#extension GL_EXT_control_flow_attributes : require
#ifdef TSNC_COOPERATIVE
#extension GL_EXT_shader_explicit_arithmetic_types_float16 : require
#extension GL_NV_cooperative_vector : require
#endif
#endif
#endif

// One bindless slot per view, uniform across every instance of the draw.
layout(set = 0, binding = 0) uniform sampler2D textures[];
#ifdef DUXEL_MATERIAL
layout(push_constant) uniform MeshPush
{
    layout(offset = 40) uint textureIndex;
    layout(offset = 48) uvec4 maps;
    layout(offset = 64) uvec2 model;
    layout(offset = 72) uvec2 offsets;
    layout(offset = 80) View view;
} pc;
#else
layout(push_constant) uniform MeshPush
{
    layout(offset = 40) uint textureIndex;
    layout(offset = 80) View view;
} pc;
#endif
// A solid surface leaves out the test below, so that the GPU can reject hidden samples before shading.
layout(constant_id = 0) const bool cutout = true;
layout(location = 0) in vec2 uv;
layout(location = 1) in vec4 color;
layout(location = 2) in vec3 position;
layout(location = 3) in vec3 normal;
layout(location = 4) flat in vec4 surface;
layout(location = 5) flat in uint mode;
layout(location = 6) in vec4 shadowClip;
#ifdef DUXEL_MATERIAL
#include "mesh_material.glsl"
#endif
#ifdef DUXEL_LIGHT_GRID
#include "mesh_light.glsl"
#endif
layout(location = 0) out vec4 result;

// A 3x3 percentage-closer filter. Texel fetches compare unfiltered light depths.
// Fade out over the outer 10% so the edge of the moving sun camera is invisible.
float sunlightVisibility()
{
    vec2 strengthBias = pc.view.shadow.xy;
    uint shadowSlot = pc.view.shadowSlot;
    if (strengthBias.x <= 0.0 || shadowClip.w <= 0.0) return 1.0;
    vec3 ndc = shadowClip.xyz / shadowClip.w;
    float edge = max(abs(ndc.x), abs(ndc.y));
    if (edge >= 1.0 || ndc.z < 0.0 || ndc.z > 1.0) return 1.0;
    ivec2 extent = textureSize(textures[shadowSlot], 0);
    vec2 sampleAt = (ndc.xy * 0.5 + 0.5) * vec2(extent);
    ivec2 pixel = ivec2(sampleAt);
    vec2 subpixel = fract(sampleAt) - 0.5;
    float occluded = 0.0;
    float weight = 0.0;
    for (int i = -1; i <= 1; ++i)
    for (int j = -1; j <= 1; ++j)
    {
        ivec2 p = clamp(pixel + ivec2(i, j), ivec2(0), extent - 1);
        float depth = texelFetch(textures[shadowSlot], p, 0).r;
        vec2 tent = 1.5 - abs(vec2(i, j) - subpixel);
        float tap = tent.x * tent.y;
        occluded += tap * float(ndc.z - strengthBias.y > depth);
        weight += tap;
    }
    return 1.0 - occluded * (strengthBias.x / weight) * (1.0 - smoothstep(0.9, 1.0, edge));
}

void main()
{
    vec4 texel = texture(textures[pc.textureIndex & 0x1fffffffu], uv);
    if ((pc.textureIndex & 0x40000000u) != 0u && texel.a > 0.0) texel.rgb /= texel.a;
#ifdef DUXEL_MATERIAL
    vec3 n = dot(normal, normal) < 1e-12 ? vec3(0, 1, 0) : normalize(normal);
    vec2 normalXY;
    vec3 arm;
    decodeMaterial(texel, normalXY, arm);
#ifdef DUXEL_LIGHT_GRID
    vec3 face = n;
#define occlusion arm.r
#endif
    n = materialNormal(n, normalXY * 2.0 - 1.0);
    vec2 factors = surface.xy * arm.gb;
    float ambient = pc.view.eyeAmbient.w * arm.r;
#else
#define factors surface
#define ambient pc.view.eyeAmbient.w
#define face n
#define occlusion 1.0
#endif
    float coverage = clamp(color.a * texel.a, 0.0, 1.0);
    float alpha = surface.w * (mode == 3u ? clamp(color.a, 0.0, 1.0) : 1.0);
    if (cutout && (alpha <= 0.0 || coverage < surface.z)) discard;
    vec3 base = mode == 3u ? color.rgb : color.rgb * texel.rgb;
    vec3 ray = pc.view.eyeAmbient.xyz - position;
    float distanceToEye = length(ray);
#ifndef DUXEL_MATERIAL
    vec3 n = dot(normal, normal) < 1e-12 ? vec3(0, 1, 0) : normalize(normal);
#endif
    if (mode == 0u)
    {
        vec4 sunlight = pc.view.sunlight;
#ifdef DUXEL_LIGHT_GRID
        vec4 stored, side;
        // The back of a leaf reads above itself, because a wall may stand behind it.
        readLightGrid(position, dot(face, ray) < 0.0 ? vec3(0, 1, 0) : face, stored, side);
        // Without a view of the sky there is no sun, whatever the shadow map says. Thin walls let a sixteenth pass.
        sunlight.w *= clamp((side.a - 0.0625) * (16.0 / 3.0), 0.0, 1.0);
#endif
        vec3 l = normalize(sunlight.xyz);
        float diffuse = max(0.0, dot(n, l));
        vec3 direct = vec3(0.0);
        float visibility = 0.0;
        // Skip the highlight and the shadow map on the side that faces away from the sun.
        if (diffuse * sunlight.w > 0.0)
        {
            vec3 h = ray / max(distanceToEye, 1e-5) + l;
            float specular = pow(max(0.0, dot(n, h / max(length(h), 1e-5))), mix(96.0, 4.0, factors.x));
            vec3 f0 = mix(vec3(0.10), base, factors.y);
            direct = (base * (1.0 - 0.5 * factors.y) + f0 * specular * (1.0 - factors.x)) * diffuse;
            visibility = sunlightVisibility();
        }
#ifdef DUXEL_LIGHT_GRID
        vec3 sun = pc.view.lightFog.xyz * (sunlight.w * visibility);
        vec3 lit = combineLight(base, direct * sun, diffuse * sun, n, occlusion, stored, side);
#else
        vec3 lit = base * ambient * (0.84 + 0.16 * n.y) + direct * pc.view.lightFog.xyz * sunlight.w * visibility;
#endif
        vec4 pointColor = pc.view.pointColor;
        if (pointColor.w > 0.0)
        {
            vec4 pointRange = pc.view.pointRange;
            vec3 toPoint = pointRange.xyz - position;
            float d2 = dot(toPoint, toPoint);
            float incidence = max(0.0, dot(n, toPoint) * inversesqrt(max(1e-8, d2)));
            float falloff = max(0.0, 1.0 - d2 / max(1e-8, pointRange.w * pointRange.w));
            lit += base * pointColor.xyz * (pointColor.w * incidence * falloff * falloff);
        }
        base = lit;
    }
    else if (mode == 2u) base = n * 0.5 + 0.5;
    vec4 haze = pc.view.haze;
    float fog = max(distanceToEye - haze.w, 0.0) * pc.view.lightFog.w;
    base = mix(haze.rgb, base, exp2(-fog * fog));
    result = vec4(base * alpha, alpha);
}
