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
float sunlightVisibility(constant MeshPush& pc, thread float4& shadowClip, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _45 = strengthBias.x <= 0.0;
    bool _56;
    if (!_45)
    {
        _56 = shadowClip.w <= 0.0;
    }
    else
    {
        _56 = _45;
    }
    if (_56)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _80 = edge >= 1.0;
    bool _88;
    if (!_80)
    {
        _88 = ndc.z < 0.0;
    }
    else
    {
        _88 = _80;
    }
    bool _95;
    if (!_88)
    {
        _95 = ndc.z > 1.0;
    }
    else
    {
        _95 = _88;
    }
    if (_95)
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

fragment main0_out main0(main0_in in [[stage_in]], constant MeshPush& pc [[buffer(0)]], array<texture2d<float>, 5> textures [[texture(0)]], array<sampler, 5> texturesSmplr [[sampler(0)]])
{
    main0_out out = {};
    uint _229 = pc.textureIndex & 536870911u;
    float4 texel = textures[_229].sample(texturesSmplr[_229], in.uv);
    bool _240 = (pc.textureIndex & 1073741824u) != 0u;
    bool _246;
    if (_240)
    {
        _246 = texel.w > 0.0;
    }
    else
    {
        _246 = _240;
    }
    if (_246)
    {
        float _250 = texel.w;
        float4 _251 = texel;
        float3 _254 = _251.xyz / float3(_250);
        texel.x = _254.x;
        texel.y = _254.y;
        texel.z = _254.z;
    }
    float coverage = fast::clamp(in.color.w * texel.w, 0.0, 1.0);
    float _277;
    if (in.mode == 3u)
    {
        _277 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _277 = 1.0;
    }
    float alpha = in.surface.w * _277;
    bool _299;
    if (cutout)
    {
        bool _290 = alpha <= 0.0;
        bool _298;
        if (!_290)
        {
            _298 = coverage < in.surface.z;
        }
        else
        {
            _298 = _290;
        }
        _299 = _298;
    }
    else
    {
        _299 = cutout;
    }
    if (_299)
    {
        discard_fragment();
    }
    float3 _306;
    if (in.mode == 3u)
    {
        _306 = in.color.xyz;
    }
    else
    {
        _306 = in.color.xyz * texel.xyz;
    }
    float3 base = _306;
    float3 ray = pc.view->eyeAmbient.xyz - in.position;
    float distanceToEye = length(ray);
    float3 _338;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _338 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _338 = fast::normalize(in.normal);
    }
    float3 n = _338;
    if (in.mode == 0u)
    {
        float4 sunlight = pc.view->sunlight;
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
        float3 lit = ((base * pc.view->eyeAmbient.w) * (0.839999973773956298828125 + (0.1599999964237213134765625 * n.y))) + (((direct * pc.view->lightFog.xyz) * sunlight.w) * visibility);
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
