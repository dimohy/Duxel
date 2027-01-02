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

#include "mesh_water.glsl"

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
    float coverage = clamp(color.a * (mode >= 5u ? 1.0 : texel.a), 0.0, 1.0);
    float alpha = surface.w * (mode >= 3u ? clamp(color.a, 0.0, 1.0) : 1.0);
    if (cutout && (alpha <= 0.0 || coverage < surface.z)) discard;
    vec3 base = mode >= 3u ? color.rgb : color.rgb * texel.rgb;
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
        sunlight.w *= sunExposure(side.a);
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
    else if (mode >= 4u && ray.y > 0.0)
    {
        vec3 v = ray / max(distanceToEye, 1e-5);
        vec3 light = normalize(pc.view.sunlight.xyz);
        float flash = 0.0;
        vec2 offset = vec2(0.0);
        float rim = 1.0 - min(v.y, 1.0);
        vec3 wave = vec3(0.0);
        vec2 ripples = vec2(0.0);
        vec3 normalWave = vec3(0,1,0);
        float amplitude = mode == 6u ? clamp(uv.y,0.0,1.0) : 1.0;
        float energy = surface.x * amplitude;
        if (energy > 0.0 || mode >= 6u)
        {
            // Fade only unresolved wavelengths. Keep their slope variance in the sun lobe.
            float footprint = distanceToEye / max(v.y, 0.08);
            vec4 bands = (1.0 - smoothstep(vec4(510,260,150,50),vec4(1200,820,510,205),vec4(footprint)))
                * (1.0 - smoothstep(82.0,150.0,distanceToEye));
            float scale = 1.14*sqrt(surface.x)*amplitude;
            vec2 metres = mode == 4u || mode == 7u ? uv : position.xz;
            float micro = 1.0 - smoothstep(9.0,56.0,footprint);
            if (bands.x > 0.0 && scale > 0.0)
            {
                if (mode != 6u) metres = waterHit(metres, surface.y, bands.x*scale, v);
                vec2 swell;
                wave = waterWave(metres, surface.y, bands*scale, micro*scale, swell);
                ripples = wave.xy - swell;
            }
            if (mode >= 6u && abs(n.y) > .0001)
            {
                wave.xy += n.xz / n.y;
                energy = max(energy,min(1.0,64.0*dot(n.xz,n.xz)));
            }
            normalWave = normalize(vec3(wave.x,1.0,wave.y));
            rim = mix(rim,1.0 - clamp(dot(v,normalWave),0.0,1.0),0.81);
            if (mode == 5u) offset = wave.xy*0.052 + v.xz * (wave.z*0.015);
            vec3 h = v + light;
            vec2 aim = h.xz / max(h.y, 1e-4);
            if (light.y > 0.0 && pc.view.sunlight.w > 0.0 && dot(aim,aim) < 0.36)
            {
                vec2 delta = aim - wave.xy;
                float error2 = dot(delta,delta) + 2.1*delta.y*delta.y;
                float variance = surface.x * dot(vec4(1.0)-bands*bands,vec4(.0028,.0058,.0041,.0031));
                variance += surface.x * .0015 * (1.0 - micro*micro);
                float width = 1.0 / (.00028 + variance);
                float glow = 1.0 / (.014 + variance);
                flash = (16.0*.00028*width)*exp2(-width*error2) + (0.65*.014*glow)*exp2(-glow*error2);
                flash *= energy * (0.78 + 3.6*rim*rim) * min(pc.view.sunlight.w,1.4);
            }
        }
        float sky = any(notEqual(pc.view.haze.rgb, vec3(0.0))) ? 0.62*rim*rim*rim*rim*rim : 0.0;
        float exposure = 1.0;
        float nearby = mode != 6u && any(notEqual(pc.view.haze.rgb,vec3(0.0)))
            ? 1.0 - smoothstep(9.0,30.0,distanceToEye) : 0.0;
        float relief = 0.0;
        if (mode == 7u && light.y > 0.0 && pc.view.sunlight.w > 0.0)
        {
            vec3 tilt = (n.y < 0.0 ? -n : n) - vec3(0,1,0);
            float incidence = dot(tilt,light - 0.5*v);
            float steep = dot(n.xz,n.xz);
            relief = (.34*incidence*inversesqrt(.04 + incidence*incidence)
                + .14*steep/(.06+steep)) * min(1.0,pc.view.sunlight.w*2.0);
        }
#ifdef DUXEL_LIGHT_GRID
        if (flash > 0.001 || sky > 0.001 || nearby > 0.0 || relief != 0.0)
        {
            vec4 stored, side;
            readLightGrid(position, vec3(0, 1, 0), stored, side);
            exposure = sunExposure(side.a);
            sky *= clamp(side.a, 0.0, 1.0);
            nearby *= smoothstep(.03,.4,side.a);
        }
#endif
        if (sky > 0.001) base = mix(base, pc.view.haze.rgb, sky);
        if (mode == 5u)
        {
            vec4 reflection = textureLod(textures[pc.textureIndex & 0x1fffffffu], clamp(uv + offset, 0.0, 1.0), 0.0);
            base += (reflection.rgb - base*reflection.a) * (0.42 + 0.48*rim);
        }
        if (exposure > 0.0 && (flash > 0.001 || nearby > 0.0 || relief != 0.0))
            exposure *= sunlightVisibility();
        if (nearby > 0.0)
        {
            float facing = 2.0*v.y*light.y - dot(v,light);
            float direct = smoothstep(.12,.38,pc.view.sunlight.w) * smoothstep(.36,.74,facing) * exposure;
            // Soften only the daytime sky response. Keep the sun, swell and wake intact.
            float day = smoothstep(.20,.48,dot(pc.view.haze.rgb,vec3(.2126,.7152,.0722)));
            vec2 slope = wave.xy - (.20*day)*ripples;
            vec3 skyNormal = normalize(vec3(slope.x,1.0,slope.y));
            float shape = v.y - dot(v,skyNormal) + .58*wave.z;
            float change = .25*nearby*(1.0-direct)*shape*inversesqrt(.0169 + shape*shape);
            base = max(vec3(0),base + mix(base,pc.view.haze.rgb,.42)*change);
        }
        if (relief != 0.0 && exposure > 0.0)
        {
            vec3 scatter = pc.view.lightFog.xyz * vec3(.55,.88,.93);
            base += (scatter * max(0.0,relief) + base * (1.7*min(0.0,relief))) * exposure;
        }
        if (flash > 0.001 && exposure > 0.0)
        {
            float highlight = 2.0*(1.0 - exp2(-0.82*flash));
            base += pc.view.lightFog.xyz * (highlight * exposure);
        }
        if (mode == 6u && uv.x > 0.0 && color.a < 1.0)
        {
            // Snell's law for air to water. The source sees the same submerged
            // scene from this camera. Never feed back the current attachment.
            vec3 through = refract(-v,normalWave,0.75);
            float travel = max(uv.x + wave.z,0.0) / max(-through.y,0.1);
            vec4 hit = pc.view.camera * vec4(position + through*travel,1.0);
            if (hit.w > 0.0 && all(lessThanEqual(abs(hit.xy),vec2(hit.w))))
            {
                vec2 sampleUV = hit.xy / hit.w * vec2(0.5,-0.5) + 0.5;
                vec4 bed = textureLod(textures[pc.textureIndex & 0x1fffffffu], sampleUV, 0.0);
                bed *= smoothstep(0.0,0.125,1.0 - max(abs(hit.x),abs(hit.y)) / hit.w);
                float cover = mix(bed.a,1.0,color.a);
                base = mix(bed.rgb,base,color.a) / max(cover,1e-5);
                alpha = surface.w * cover;
            }
        }
    }
    vec4 haze = pc.view.haze;
    float fog = max(distanceToEye - haze.w, 0.0) * pc.view.lightFog.w;
    base = mix(haze.rgb, base, exp2(-fog * fog));
    result = vec4(base * alpha, alpha);
}
