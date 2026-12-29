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
    bool _90 = abs(determinant) < 1.000000016862383526387164645044e-16;
    bool _99;
    if (!_90)
    {
        _99 = dot(t, t) < 9.9999996826552253889678874634872e-21;
    }
    else
    {
        _99 = _90;
    }
    if (_99)
    {
        return n;
    }
    t = fast::normalize(t) * sign(determinant);
    float3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b) * determinant);
    float z = sqrt(fast::max(0.0, 1.0 - dot(xy, xy)));
    float3 mapped = ((t * xy.x) + (bitangent * xy.y)) + (n * z);
    float3 _149;
    if (dot(mapped, mapped) > 9.9999999600419720025001879548654e-13)
    {
        _149 = fast::normalize(mapped);
    }
    else
    {
        _149 = n;
    }
    return _149;
}

static inline __attribute__((always_inline))
float sunlightVisibility(thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, constant MeshPush& pc, thread float4& shadowClip)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _232 = strengthBias.x <= 0.0;
    bool _242;
    if (!_232)
    {
        _242 = shadowClip.w <= 0.0;
    }
    else
    {
        _242 = _232;
    }
    if (_242)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _262 = edge >= 1.0;
    bool _269;
    if (!_262)
    {
        _269 = ndc.z < 0.0;
    }
    else
    {
        _269 = _262;
    }
    bool _276;
    if (!_269)
    {
        _276 = ndc.z > 1.0;
    }
    else
    {
        _276 = _269;
    }
    if (_276)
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
    uint _401 = pc.textureIndex & 536870911u;
    float4 texel = textures[_401].sample(texturesSmplr[_401], in.uv);
    bool _410 = (pc.textureIndex & 1073741824u) != 0u;
    bool _416;
    if (_410)
    {
        _416 = texel.w > 0.0;
    }
    else
    {
        _416 = _410;
    }
    if (_416)
    {
        float _420 = texel.w;
        float4 _421 = texel;
        float3 _424 = _421.xyz / float3(_420);
        texel.x = _424.x;
        texel.y = _424.y;
        texel.z = _424.z;
    }
    float3 _437;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _437 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _437 = fast::normalize(in.normal);
    }
    float3 n = _437;
    float4 param = texel;
    float2 param_1;
    float3 param_2;
    decodeMaterial(param, param_1, param_2, in.uv, textures, texturesSmplr, pc);
    texel = param;
    float2 normalXY = param_1;
    float3 arm = param_2;
    float3 param_3 = n;
    float2 param_4 = (normalXY * 2.0) - float2(1.0);
    n = materialNormal(param_3, param_4, in.position, in.uv);
    float2 factors = in.surface.xy * arm.yz;
    float ambient = pc.view->eyeAmbient.w * arm.x;
    float coverage = fast::clamp(in.color.w * texel.w, 0.0, 1.0);
    float _495;
    if (in.mode == 3u)
    {
        _495 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _495 = 1.0;
    }
    float alpha = in.surface.w * _495;
    bool _517;
    if (cutout)
    {
        bool _508 = alpha <= 0.0;
        bool _516;
        if (!_508)
        {
            _516 = coverage < in.surface.z;
        }
        else
        {
            _516 = _508;
        }
        _517 = _516;
    }
    else
    {
        _517 = cutout;
    }
    if (_517)
    {
        discard_fragment();
    }
    float3 _524;
    if (in.mode == 3u)
    {
        _524 = in.color.xyz;
    }
    else
    {
        _524 = in.color.xyz * texel.xyz;
    }
    float3 base = _524;
    float3 ray = pc.view->eyeAmbient.xyz - in.position;
    float distanceToEye = length(ray);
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
            float specular = powr(fast::max(0.0, dot(n, h / float3(fast::max(length(h), 9.9999997473787516355514526367188e-06)))), mix(96.0, 4.0, factors.x));
            float3 f0 = mix(float3(0.100000001490116119384765625), base, float3(factors.y));
            direct = ((base * (1.0 - (0.5 * factors.y))) + ((f0 * specular) * (1.0 - factors.x))) * diffuse;
            visibility = sunlightVisibility(textures, texturesSmplr, pc, in.shadowClip);
        }
        float3 lit = ((base * ambient) * (0.839999973773956298828125 + (0.1599999964237213134765625 * n.y))) + (((direct * pc.view->lightFog.xyz) * sunlight.w) * visibility);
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
