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
    uint4 maps;
    uint2 model;
    uint2 offsets;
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
void decodeMaterial(thread float4& base, thread float2& normalXY, thread float3& arm, thread float2& uv, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, constant MeshPush& pc)
{
    normalXY = textures[pc.maps.x].sample(texturesSmplr[pc.maps.x], uv).xy;
    arm = textures[pc.maps.y].sample(texturesSmplr[pc.maps.y], uv).xyz;
    if (pc.maps.w != 0u)
    {
        float2 pair = textures[pc.maps.z].sample(texturesSmplr[pc.maps.z], uv).xy;
        base.z = pair.x;
        arm.z = pair.y;
    }
}

static inline __attribute__((always_inline))
float3 materialNormal(thread const float3& n, thread const float2& xy, thread float3& position, thread float2& uv)
{
    float3 dx = dfdx(position);
    float3 dy = dfdy(position);
    float2 sx = dfdx(uv);
    float2 sy = dfdy(uv);
    float3 t = (dx * sy.y) - (dy * sx.y);
    float3 b = (dy * sx.x) - (dx * sy.x);
    float determinant = (sx.x * sy.y) - (sy.x * sx.y);
    t -= (n * dot(n, t));
    bool _114 = abs(determinant) < 1.000000016862383526387164645044e-16;
    bool _123;
    if (!_114)
    {
        _123 = dot(t, t) < 9.9999996826552253889678874634872e-21;
    }
    else
    {
        _123 = _114;
    }
    if (_123)
    {
        return n;
    }
    t = fast::normalize(t) * sign(determinant);
    float3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b) * determinant);
    float z = sqrt(fast::max(0.0, 1.0 - dot(xy, xy)));
    float3 mapped = ((t * xy.x) + (bitangent * xy.y)) + (n * z);
    float3 _173;
    if (dot(mapped, mapped) > 9.9999999600419720025001879548654e-13)
    {
        _173 = fast::normalize(mapped);
    }
    else
    {
        _173 = n;
    }
    return _173;
}

static inline __attribute__((always_inline))
void readLightGrid(thread const float3& position, thread const float3& face, thread float4& light, thread float4& side, constant MeshPush& pc, thread const array<texture3d<float>, 6>& volumes, thread const array<sampler, 6>& volumesSmplr)
{
    float4 limits = pc.view->limits;
    float2 fade = float2(pc.view->room.w, limits.w);
    bool steady = pc.view->openSky.w != pc.view->indoor.w;
    light = float4(0.0);
    side = float4(0.0);
    float rest = 1.0;
    uint4 _373;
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
            _373 = pc.view->nearSlots;
        }
        else
        {
            _373 = pc.view->farSlots;
        }
        uint4 slots = _373;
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
        float4 _456 = light;
        float3 _458 = _456.xyz + (value.xyz * share);
        light.x = _458.x;
        light.y = _458.y;
        light.z = _458.z;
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
float sunlightVisibility(thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, constant MeshPush& pc, thread float4& shadowClip)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _694 = strengthBias.x <= 0.0;
    bool _704;
    if (!_694)
    {
        _704 = shadowClip.w <= 0.0;
    }
    else
    {
        _704 = _694;
    }
    if (_704)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _724 = edge >= 1.0;
    bool _731;
    if (!_724)
    {
        _731 = ndc.z < 0.0;
    }
    else
    {
        _731 = _724;
    }
    bool _738;
    if (!_731)
    {
        _738 = ndc.z > 1.0;
    }
    else
    {
        _738 = _731;
    }
    if (_738)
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
    uint _860 = pc.textureIndex & 536870911u;
    float4 texel = textures[_860].sample(texturesSmplr[_860], in.uv);
    bool _869 = (pc.textureIndex & 1073741824u) != 0u;
    bool _875;
    if (_869)
    {
        _875 = texel.w > 0.0;
    }
    else
    {
        _875 = _869;
    }
    if (_875)
    {
        float _879 = texel.w;
        float4 _880 = texel;
        float3 _883 = _880.xyz / float3(_879);
        texel.x = _883.x;
        texel.y = _883.y;
        texel.z = _883.z;
    }
    float3 _896;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _896 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _896 = fast::normalize(in.normal);
    }
    float3 n = _896;
    float4 param = texel;
    float2 param_1;
    float3 param_2;
    decodeMaterial(param, param_1, param_2, in.uv, textures, texturesSmplr, pc);
    texel = param;
    float2 normalXY = param_1;
    float3 arm = param_2;
    float3 face = n;
    float3 param_3 = n;
    float2 param_4 = (normalXY * 2.0) - float2(1.0);
    n = materialNormal(param_3, param_4, in.position, in.uv);
    float2 factors = in.surface.xy * arm.yz;
    float ambient = pc.view->eyeAmbient.w * arm.x;
    float coverage = fast::clamp(in.color.w * texel.w, 0.0, 1.0);
    float _955;
    if (in.mode == 3u)
    {
        _955 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _955 = 1.0;
    }
    float alpha = in.surface.w * _955;
    bool _977;
    if (cutout)
    {
        bool _968 = alpha <= 0.0;
        bool _976;
        if (!_968)
        {
            _976 = coverage < in.surface.z;
        }
        else
        {
            _976 = _968;
        }
        _977 = _976;
    }
    else
    {
        _977 = cutout;
    }
    if (_977)
    {
        discard_fragment();
    }
    float3 _984;
    if (in.mode == 3u)
    {
        _984 = in.color.xyz;
    }
    else
    {
        _984 = in.color.xyz * texel.xyz;
    }
    float3 base = _984;
    float3 ray = pc.view->eyeAmbient.xyz - in.position;
    float distanceToEye = length(ray);
    if (in.mode == 0u)
    {
        float4 sunlight = pc.view->sunlight;
        float3 param_5 = in.position;
        float3 param_6 = (dot(face, ray) < 0.0) ? float3(0.0, 1.0, 0.0) : face;
        float4 param_7;
        float4 param_8;
        readLightGrid(param_5, param_6, param_7, param_8, pc, volumes, volumesSmplr);
        float4 stored = param_7;
        float4 side = param_8;
        sunlight.w *= fast::clamp((side.w - 0.0625) * 5.333333492279052734375, 0.0, 1.0);
        float3 l = fast::normalize(sunlight.xyz);
        float diffuse = fast::max(0.0, dot(n, l));
        float3 direct = float3(0.0);
        float visibility = 0.0;
        if ((diffuse * sunlight.w) > 0.0)
        {
            float3 h = (ray / float3(fast::max(distanceToEye, 9.9999997473787516355514526367188e-06))) + l;
            float specular = powr(fast::max(0.0, dot(n, h / float3(fast::max(length(h), 9.9999997473787516355514526367188e-06)))), mix(96.0, 4.0, factors.x));
            float3 f0 = mix(float3(0.100000001490116119384765625), base, float3(factors.y));
            direct = ((base * (1.0 - (0.5 * factors.y))) + ((f0 * specular) * (1.0 - factors.x))) * diffuse;
            visibility = sunlightVisibility(textures, texturesSmplr, pc, in.shadowClip);
        }
        float3 sun = pc.view->lightFog.xyz * (sunlight.w * visibility);
        float3 param_9 = base;
        float3 param_10 = direct * sun;
        float3 param_11 = sun * diffuse;
        float3 param_12 = n;
        float param_13 = arm.x;
        float4 param_14 = stored;
        float4 param_15 = side;
        float3 lit = combineLight(param_9, param_10, param_11, param_12, param_13, param_14, param_15, pc);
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
