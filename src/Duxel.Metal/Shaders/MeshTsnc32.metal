// Generated from mesh.frag by scripts/Build-MetalShaders.ps1.
#pragma clang diagnostic ignored "-Wmissing-prototypes"
#pragma clang diagnostic ignored "-Wmissing-braces"

#include <metal_stdlib>
#include <simd/simd.h>

using namespace metal;

template<typename T, size_t Num>
struct spvUnsafeArray
{
    T elements[Num ? Num : 1];

    thread T& operator [] (size_t pos) thread
    {
        return elements[pos];
    }
    constexpr const thread T& operator [] (size_t pos) const thread
    {
        return elements[pos];
    }

    device T& operator [] (size_t pos) device
    {
        return elements[pos];
    }
    constexpr const device T& operator [] (size_t pos) const device
    {
        return elements[pos];
    }

    constexpr const constant T& operator [] (size_t pos) const constant
    {
        return elements[pos];
    }

    threadgroup T& operator [] (size_t pos) threadgroup
    {
        return elements[pos];
    }
    constexpr const threadgroup T& operator [] (size_t pos) const threadgroup
    {
        return elements[pos];
    }
};

// Implementation of signed integer mod accurate to SPIR-V specification
template<typename Tx, typename Ty>
inline Tx spvSMod(Tx x, Ty y)
{
    Tx remainder = x - y * (x / y);
    return select(Tx(remainder + y), remainder, remainder == 0 || (x >= 0) == (y >= 0));
}

struct View;
struct Model;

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

struct Model
{
    float4 weights[1];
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
float4 activate(thread const float4& x, constant MeshPush& pc)
{
    if (pc.maps.w == 0u)
    {
        return fast::max(x, float4(0.0));
    }
    if (pc.maps.w == 1u)
    {
        return x / (float4(1.0) + exp(-x));
    }
    return (x * 0.5) * (float4(1.0) + (x * rsqrt(float4(0.5447900295257568359375) + (x * x))));
}

static inline __attribute__((always_inline))
void decodeMaterial(thread float4& base, thread float2& normalXY, thread float3& arm, thread float2& uv, constant MeshPush& pc, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr)
{
    float3 l1 = textures[pc.maps.x].sample(texturesSmplr[pc.maps.x], uv).xyz;
    float3 l2 = textures[pc.maps.y].sample(texturesSmplr[pc.maps.y], uv).xyz;
    float3 l3 = textures[pc.maps.z].sample(texturesSmplr[pc.maps.z], uv).xyz;
    spvUnsafeArray<float4, 3> _273 = spvUnsafeArray<float4, 3>({ float4(base.xyz, l1.x), float4(l1.yz, l2.xy), float4(l2.z, l3) });
    spvUnsafeArray<float4, 3> latent = _273;
    const device Model* model = reinterpret_cast<const device Model*>(as_type<ulong>(pc.model));
    spvUnsafeArray<float4, 8> h0;
    for (int g = 0; g < 8; g++)
    {
        float4 sum = model->weights[96 + g];
        for (int i = 0; i < 12; i++)
        {
            sum = fma(model->weights[(i * 8) + g], float4(latent[i / 4][spvSMod(i, 4)]), sum);
        }
        float4 param = sum;
        h0[g] = activate(param, pc);
    }
    spvUnsafeArray<float4, 8> h1;
    for (int g_1 = 0; g_1 < 8; g_1++)
    {
        float4 sum_1 = model->weights[360 + g_1];
        for (int i_1 = 0; i_1 < 32; i_1++)
        {
            sum_1 = fma(model->weights[(104 + (i_1 * 8)) + g_1], float4(h0[i_1 / 4][spvSMod(i_1, 4)]), sum_1);
        }
        float4 param_1 = sum_1;
        h1[g_1] = activate(param_1, pc);
    }
    spvUnsafeArray<float4, 3> result;
    for (int g_2 = 0; g_2 < 3; g_2++)
    {
        float4 sum_2 = model->weights[464 + g_2];
        for (int i_2 = 0; i_2 < 32; i_2++)
        {
            sum_2 = fma(model->weights[(368 + (i_2 * 3)) + g_2], float4(h1[i_2 / 4][spvSMod(i_2, 4)]), sum_2);
        }
        result[g_2] = fast::clamp(sum_2, float4(0.0), float4(1.0));
    }
    base = float4(result[0].xyz, 1.0);
    normalXY = float2(result[0].w, result[1].x);
    arm = float3(result[1].zw, result[2].x);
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
    bool _94 = abs(determinant) < 1.000000016862383526387164645044e-16;
    bool _103;
    if (!_94)
    {
        _103 = dot(t, t) < 9.9999996826552253889678874634872e-21;
    }
    else
    {
        _103 = _94;
    }
    if (_103)
    {
        return n;
    }
    t = fast::normalize(t) * sign(determinant);
    float3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b) * determinant);
    float z = sqrt(fast::max(0.0, 1.0 - dot(xy, xy)));
    float3 mapped = ((t * xy.x) + (bitangent * xy.y)) + (n * z);
    float3 _153;
    if (dot(mapped, mapped) > 9.9999999600419720025001879548654e-13)
    {
        _153 = fast::normalize(mapped);
    }
    else
    {
        _153 = n;
    }
    return _153;
}

static inline __attribute__((always_inline))
float sunlightVisibility(constant MeshPush& pc, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, thread float4& shadowClip)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _483 = strengthBias.x <= 0.0;
    bool _493;
    if (!_483)
    {
        _493 = shadowClip.w <= 0.0;
    }
    else
    {
        _493 = _483;
    }
    if (_493)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _513 = edge >= 1.0;
    bool _520;
    if (!_513)
    {
        _520 = ndc.z < 0.0;
    }
    else
    {
        _520 = _513;
    }
    bool _527;
    if (!_520)
    {
        _527 = ndc.z > 1.0;
    }
    else
    {
        _527 = _520;
    }
    if (_527)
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
    uint _649 = pc.textureIndex & 536870911u;
    float4 texel = textures[_649].sample(texturesSmplr[_649], in.uv);
    bool _658 = (pc.textureIndex & 1073741824u) != 0u;
    bool _664;
    if (_658)
    {
        _664 = texel.w > 0.0;
    }
    else
    {
        _664 = _658;
    }
    if (_664)
    {
        float _668 = texel.w;
        float4 _669 = texel;
        float3 _672 = _669.xyz / float3(_668);
        texel.x = _672.x;
        texel.y = _672.y;
        texel.z = _672.z;
    }
    float3 _685;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _685 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _685 = fast::normalize(in.normal);
    }
    float3 n = _685;
    float4 param = texel;
    float2 param_1;
    float3 param_2;
    decodeMaterial(param, param_1, param_2, in.uv, pc, textures, texturesSmplr);
    texel = param;
    float2 normalXY = param_1;
    float3 arm = param_2;
    float3 param_3 = n;
    float2 param_4 = (normalXY * 2.0) - float2(1.0);
    n = materialNormal(param_3, param_4, in.position, in.uv);
    float2 factors = in.surface.xy * arm.yz;
    float ambient = pc.view->eyeAmbient.w * arm.x;
    float coverage = fast::clamp(in.color.w * texel.w, 0.0, 1.0);
    float _743;
    if (in.mode == 3u)
    {
        _743 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _743 = 1.0;
    }
    float alpha = in.surface.w * _743;
    bool _765;
    if (cutout)
    {
        bool _756 = alpha <= 0.0;
        bool _764;
        if (!_756)
        {
            _764 = coverage < in.surface.z;
        }
        else
        {
            _764 = _756;
        }
        _765 = _764;
    }
    else
    {
        _765 = cutout;
    }
    if (_765)
    {
        discard_fragment();
    }
    float3 _772;
    if (in.mode == 3u)
    {
        _772 = in.color.xyz;
    }
    else
    {
        _772 = in.color.xyz * texel.xyz;
    }
    float3 base = _772;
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
            visibility = sunlightVisibility(pc, textures, texturesSmplr, in.shadowClip);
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
