// Generated from mesh.frag by scripts/Build-MetalShaders.ps1.
#pragma clang diagnostic ignored "-Wmissing-prototypes"

#include <metal_stdlib>
#include <simd/simd.h>

using namespace metal;

struct View;

struct MeshPush
{
    char _m0_pad[40];
    uint textureIndex;
    char _m1_pad[32];
    const device View* view;
};

struct View
{
    float4x4 camera;
    float4 eyeAmbient;
    float4 sunlight;
    float4 lightFog;
    float4 haze;
    float4 pointRange;
    float4 pointColor;
    float4x4 sun;
    float4 shadow;
    float4 effects;
    float renderScale;
    uint reserved;
    uint shadowSlot;
    uint postSlot;
    float4 cells[8];
    float4 openSky;
    float4 indoor;
    float4 room;
    float4 limits;
    uint4 nearSlots;
    uint4 farSlots;
};

constant bool cutout_tmp [[function_constant(0)]];
constant bool cutout = is_function_constant_defined(cutout_tmp) ? cutout_tmp : true;

struct main0_out
{
    float4 result [[color(0)]];
};

struct main0_in
{
    float2 uv [[user(locn0)]];
    float4 color [[user(locn1)]];
    float3 position [[user(locn2)]];
    float3 normal [[user(locn3)]];
    float4 surface [[user(locn4), flat]];
    uint mode [[user(locn5)]];
    float4 shadowClip [[user(locn6)]];
};

static inline __attribute__((always_inline))
void readLightGrid(thread const float3& position, thread const float3& face, thread float4& light, thread float4& side, constant MeshPush& pc, thread const array<texture3d<float>, 6>& volumes, thread const array<sampler, 6>& volumesSmplr)
{
    float4 limits = pc.view->limits;
    float2 fade = float2(pc.view->room.w, limits.w);
    bool steady = pc.view->openSky.w != pc.view->indoor.w;
    light = float4(0.0);
    side = float4(0.0);
    float rest = 1.0;
    uint4 _195;
    for (int level0 = 0; (level0 < 2) && (rest > 0.0); level0++)
    {
        float4 offset = pc.view->cells[level0 * 4];
        float4 _inverse = pc.view->cells[(level0 * 4) + 1];
        float4 wrap = pc.view->cells[(level0 * 4) + 2];
        float4 middle = pc.view->cells[(level0 * 4) + 3];
        float3 cell = (position * offset.w) + offset.xyz;
        float3 front = cell + (face * limits.y);
        float3 edge = (float3(_inverse.w, wrap.w, middle.w) - abs(front - middle.xyz)) * fade[level0];
        float weight = rest * fast::clamp(fast::min(edge.x, fast::min(edge.y, edge.z)), 0.0, 1.0);
        if (weight <= 0.0)
        {
            continue;
        }
        if (level0 == 0)
        {
            _195 = pc.view->nearSlots;
        }
        else
        {
            _195 = pc.view->farSlots;
        }
        uint4 slots = _195;
        float3 at = (front * _inverse.xyz) + wrap.xyz;
        float4 value = volumes[slots.x].sample(volumesSmplr[slots.x], at, level(0.0));
        if (value.w <= 0.00390625)
        {
            at = fast::clamp(cell * _inverse.xyz, _inverse.xyz * 0.5, float3(1.0) - (_inverse.xyz * 0.5)) + wrap.xyz;
            value = volumes[slots.x].sample(volumesSmplr[slots.x], at, level(0.0));
            if (value.w <= 0.00390625)
            {
                continue;
            }
        }
        float share = weight / value.w;
        float4 _278 = light;
        float3 _280 = _278.xyz + (value.xyz * share);
        light.x = _280.x;
        light.y = _280.y;
        light.z = _280.z;
        side += (volumes[slots.y].sample(volumesSmplr[slots.y], at, level(0.0)) * share);
        if (steady)
        {
            light.w += (share * volumes[slots.z].sample(volumesSmplr[slots.z], at, level(0.0)).x);
        }
        rest -= weight;
    }
    side.w += rest;
}

static inline __attribute__((always_inline))
float sunlightVisibility(constant MeshPush& pc, thread float4& shadowClip, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _516 = strengthBias.x <= 0.0;
    bool _526;
    if (!_516)
    {
        _526 = shadowClip.w <= 0.0;
    }
    else
    {
        _526 = _516;
    }
    if (_526)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _546 = edge >= 1.0;
    bool _553;
    if (!_546)
    {
        _553 = ndc.z < 0.0;
    }
    else
    {
        _553 = _546;
    }
    bool _560;
    if (!_553)
    {
        _560 = ndc.z > 1.0;
    }
    else
    {
        _560 = _553;
    }
    if (_560)
    {
        return 1.0;
    }
    int2 extent = int2(textures[shadowSlot].get_width(), textures[shadowSlot].get_height());
    float2 sampleAt = ((ndc.xy * 0.5) + float2(0.5)) * float2(extent);
    int2 pixel = int2(sampleAt);
    float2 subpixel = fract(sampleAt) - float2(0.5);
    float occluded = 0.0;
    float weight = 0.0;
    for (int i = -1; i <= 1; i++)
    {
        for (int j = -1; j <= 1; j++)
        {
            int2 p = clamp(pixel + int2(i, j), int2(0), extent - int2(1));
            float depth = textures[shadowSlot].read(uint2(p), 0).x;
            float2 tent = float2(1.5) - abs(float2(float(i), float(j)) - subpixel);
            float tap = tent.x * tent.y;
            occluded += (tap * float((ndc.z - strengthBias.y) > depth));
            weight += tap;
        }
    }
    return 1.0 - ((occluded * (strengthBias.x / weight)) * (1.0 - smoothstep(0.89999997615814208984375, 1.0, edge)));
}

static inline __attribute__((always_inline))
float brightest(thread const float3& level0)
{
    return fast::max(level0.x, fast::max(level0.y, level0.z));
}

static inline __attribute__((always_inline))
float headroom(thread const float3& level0, constant MeshPush& pc)
{
    float3 param = level0;
    return fast::clamp((pc.view->room.x - brightest(param)) * pc.view->room.y, 0.0, 1.0);
}

static inline __attribute__((always_inline))
float3 combineLight(thread const float3& base, thread const float3& sunlit, thread const float3& sun, thread const float3& n, thread const float& occlusion, thread const float4& stored, thread const float4& side, constant MeshPush& pc)
{
    float4 openSky = pc.view->openSky;
    float4 indoor = pc.view->indoor;
    float3 shade = mix(indoor.xyz, openSky.xyz * pc.view->eyeAmbient.w, float3(fast::clamp(side.w, 0.0, 1.0))) * (occlusion * (0.839999973773956298828125 + (0.1599999964237213134765625 * n.y)));
    float3 lit = (base * shade) + sunlit;
    float3 param = stored.xyz;
    float steady = fast::clamp(stored.w / fast::max(brightest(param), 9.9999999747524270787835121154785e-07), 0.0, 1.0);
    float facing = 1.0 - (pc.view->limits.x * (fast::min(1.0, length(side.xyz)) - fast::max(0.0, dot(n, side.xyz))));
    float3 lamp = stored.xyz * (facing * mix(openSky.w, indoor.w, steady));
    float3 param_1 = lamp;
    float peak = brightest(param_1) * pc.view->room.y;
    if (peak <= 0.0)
    {
        return lit;
    }
    if (peak > 0.607842981815338134765625)
    {
        float soft = 1.0 - (0.3921569883823394775390625 * exp((0.607842981815338134765625 - peak) * 2.5499999523162841796875));
        lamp *= (soft / peak);
        peak = soft;
    }
    float3 own = shade + sun;
    float3 param_2 = own;
    float keep = 1.0 - ((pc.view->room.z * fast::min(1.0, 1.27499997615814208984375 * peak)) * headroom(param_2, pc));
    float3 param_3 = own * keep;
    return (lit * keep) + ((base * lamp) * (occlusion * headroom(param_3, pc)));
}

fragment main0_out main0(main0_in in [[stage_in]], constant MeshPush& pc [[buffer(0)]], array<texture2d<float>, 5> textures [[texture(0)]], array<texture3d<float>, 6> volumes [[texture(5)]], array<sampler, 5> texturesSmplr [[sampler(0)]], array<sampler, 6> volumesSmplr [[sampler(5)]])
{
    main0_out out = {};
    uint _690 = pc.textureIndex & 536870911u;
    float4 texel = textures[_690].sample(texturesSmplr[_690], in.uv);
    bool _701 = (pc.textureIndex & 1073741824u) != 0u;
    bool _707;
    if (_701)
    {
        _707 = texel.w > 0.0;
    }
    else
    {
        _707 = _701;
    }
    if (_707)
    {
        float _711 = texel.w;
        float4 _712 = texel;
        float3 _715 = _712.xyz / float3(_711);
        texel.x = _715.x;
        texel.y = _715.y;
        texel.z = _715.z;
    }
    float coverage = fast::clamp(in.color.w * texel.w, 0.0, 1.0);
    float _738;
    if (in.mode == 3u)
    {
        _738 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _738 = 1.0;
    }
    float alpha = in.surface.w * _738;
    bool _760;
    if (cutout)
    {
        bool _751 = alpha <= 0.0;
        bool _759;
        if (!_751)
        {
            _759 = coverage < in.surface.z;
        }
        else
        {
            _759 = _751;
        }
        _760 = _759;
    }
    else
    {
        _760 = cutout;
    }
    if (_760)
    {
        discard_fragment();
    }
    float3 _767;
    if (in.mode == 3u)
    {
        _767 = in.color.xyz;
    }
    else
    {
        _767 = in.color.xyz * texel.xyz;
    }
    float3 base = _767;
    float3 ray = pc.view->eyeAmbient.xyz - in.position;
    float distanceToEye = length(ray);
    float3 _799;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _799 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _799 = fast::normalize(in.normal);
    }
    float3 n = _799;
    if (in.mode == 0u)
    {
        float4 sunlight = pc.view->sunlight;
        float3 param = in.position;
        float3 param_1 = (dot(n, ray) < 0.0) ? float3(0.0, 1.0, 0.0) : n;
        float4 param_2;
        float4 param_3;
        readLightGrid(param, param_1, param_2, param_3, pc, volumes, volumesSmplr);
        float4 stored = param_2;
        float4 side = param_3;
        sunlight.w *= fast::clamp((side.w - 0.0625) * 5.333333492279052734375, 0.0, 1.0);
        float3 l = fast::normalize(sunlight.xyz);
        float diffuse = fast::max(0.0, dot(n, l));
        float3 direct = float3(0.0);
        float visibility = 0.0;
        if ((diffuse * sunlight.w) > 0.0)
        {
            float3 h = (ray / float3(fast::max(distanceToEye, 9.9999997473787516355514526367188e-06))) + l;
            float specular = powr(fast::max(0.0, dot(n, h / float3(fast::max(length(h), 9.9999997473787516355514526367188e-06)))), mix(96.0, 4.0, in.surface.x));
            float3 f0 = mix(float3(0.100000001490116119384765625), base, float3(in.surface.y));
            direct = ((base * (1.0 - (0.5 * in.surface.y))) + ((f0 * specular) * (1.0 - in.surface.x))) * diffuse;
            visibility = sunlightVisibility(pc, in.shadowClip, textures, texturesSmplr);
        }
        float3 sun = pc.view->lightFog.xyz * (sunlight.w * visibility);
        float3 param_4 = base;
        float3 param_5 = direct * sun;
        float3 param_6 = sun * diffuse;
        float3 param_7 = n;
        float param_8 = 1.0;
        float4 param_9 = stored;
        float4 param_10 = side;
        float3 lit = combineLight(param_4, param_5, param_6, param_7, param_8, param_9, param_10, pc);
        float4 pointColor = pc.view->pointColor;
        if (pointColor.w > 0.0)
        {
            float4 pointRange = pc.view->pointRange;
            float3 toPoint = pointRange.xyz - in.position;
            float d2 = dot(toPoint, toPoint);
            float incidence = fast::max(0.0, dot(n, toPoint) * rsqrt(fast::max(9.9999999392252902907785028219223e-09, d2)));
            float falloff = fast::max(0.0, 1.0 - (d2 / fast::max(9.9999999392252902907785028219223e-09, pointRange.w * pointRange.w)));
            lit += ((base * pointColor.xyz) * (((pointColor.w * incidence) * falloff) * falloff));
        }
        base = lit;
    }
    else
    {
        if (in.mode == 2u)
        {
            base = (n * 0.5) + float3(0.5);
        }
    }
    float4 haze = pc.view->haze;
    float fog = fast::max(distanceToEye - haze.w, 0.0) * pc.view->lightFog.w;
    base = mix(haze.xyz, base, float3(exp2((-fog) * fog)));
    out.result = float4(base * alpha, alpha);
    return out;
}
