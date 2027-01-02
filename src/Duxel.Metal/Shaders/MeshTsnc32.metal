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
    spvUnsafeArray<float4, 3> _288 = spvUnsafeArray<float4, 3>({ float4(base.xyz, l1.x), float4(l1.yz, l2.xy), float4(l2.z, l3) });
    spvUnsafeArray<float4, 3> latent = _288;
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
    bool _109 = abs(determinant) < 1.000000016862383526387164645044e-16;
    bool _118;
    if (!_109)
    {
        _118 = dot(t, t) < 9.9999996826552253889678874634872e-21;
    }
    else
    {
        _118 = _109;
    }
    if (_118)
    {
        return n;
    }
    t = fast::normalize(t) * sign(determinant);
    float3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b) * determinant);
    float z = sqrt(fast::max(0.0, 1.0 - dot(xy, xy)));
    float3 mapped = ((t * xy.x) + (bitangent * xy.y)) + (n * z);
    float3 _168;
    if (dot(mapped, mapped) > 9.9999999600419720025001879548654e-13)
    {
        _168 = fast::normalize(mapped);
    }
    else
    {
        _168 = n;
    }
    return _168;
}

static inline __attribute__((always_inline))
float sunlightVisibility(constant MeshPush& pc, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, thread float4& shadowClip)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _498 = strengthBias.x <= 0.0;
    bool _508;
    if (!_498)
    {
        _508 = shadowClip.w <= 0.0;
    }
    else
    {
        _508 = _498;
    }
    if (_508)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _528 = edge >= 1.0;
    bool _535;
    if (!_528)
    {
        _535 = ndc.z < 0.0;
    }
    else
    {
        _535 = _528;
    }
    bool _542;
    if (!_535)
    {
        _542 = ndc.z > 1.0;
    }
    else
    {
        _542 = _535;
    }
    if (_542)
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
float2 waterHit(thread const float2& metres, thread const float& phase, thread const float& scale, thread const float3& v)
{
    float2 p = fract(metres / float2(32.0));
    float3 a = (((float3(5.0, -8.0, 3.0) * p.x) + (float3(2.0, 3.0, 9.0) * p.y)) + (float3(-15.0, 19.0, -20.0) * fract(phase))) * 6.283185482025146484375;
    float height = dot(cos(a), float3(0.039999999105930328369140625, -0.02500000037252902984619140625, -0.014999999664723873138427734375)) * scale;
    return metres + (v.xz * (height / fast::max(v.y, 0.319999992847442626953125)));
}

static inline __attribute__((always_inline))
float3 waterWave(thread const float2& metres, thread float& phase, thread const float4& weight, thread const float& micro, thread float2& swell)
{
    float2 p = fract(metres / float2(32.0));
    phase = fract(phase);
    float3 ax = float3(5.0, -8.0, 3.0);
    float3 az = float3(2.0, 3.0, 9.0);
    float3 bx = float3(15.0, 21.0, 12.0);
    float3 bz = float3(-4.0, 6.0, 16.0);
    float3 cx = float3(33.0, -39.0, 23.0);
    float3 cz = float3(3.0, 13.0, -22.0);
    float3 dx = float3(53.0, 60.0, 85.0);
    float3 dz = float3(-7.0, 20.0, -26.0);
    float3 ex = float3(153.0, 205.0, -243.0);
    float3 ez = float3(49.0, -86.0, 33.0);
    float3 a = (((ax * p.x) + (az * p.y)) + (float3(-15.0, 19.0, -20.0) * phase)) * 6.283185482025146484375;
    float3 b = (((bx * p.x) + (bz * p.y)) + (float3(-27.0, -31.0, -30.0) * phase)) * 6.283185482025146484375;
    float3 c = (((cx * p.x) + (cz * p.y)) + (float3(-38.0, 43.0, -38.0) * phase)) * 6.283185482025146484375;
    float3 d = (((dx * p.x) + (dz * p.y)) + (float3(-50.0, -55.0, -65.0) * phase)) * 6.283185482025146484375;
    float3 e = (((ex * p.x) + (ez * p.y)) + (float3(-86.0, -103.0, 110.0) * phase)) * 6.283185482025146484375;
    b += (sin(a.zxy) * 1.10000002384185791015625);
    c += (sin(a.yzx) * 1.5);
    d += (sin(b.yzx) * 1.2999999523162841796875);
    e += ((sin(c.zxy) * 1.7999999523162841796875) + (sin(b.yzx) * 1.39999997615814208984375));
    float3 aa = float3(0.039999999105930328369140625, -0.02500000037252902984619140625, -0.014999999664723873138427734375) * weight.x;
    float3 ab = float3(0.02199999988079071044921875, -0.013500000350177288055419921875, 0.0089999996125698089599609375) * weight.y;
    float3 ac = float3(0.007000000216066837310791015625, 0.006000000052154064178466796875, -0.004999999888241291046142578125) * weight.z;
    float3 ad = float3(0.00370000000111758708953857421875, -0.00289999996311962604522705078125, 0.00179999996908009052276611328125) * weight.w;
    float3 ae = float3(0.001049999962560832500457763671875, -0.0008200000156648457050323486328125, 0.0005600000149570405483245849609375) * micro;
    float height = (((dot(cos(a), aa) + dot(cos(b), ab)) + dot(cos(c), ac)) + dot(cos(d), ad)) + dot(cos(e), ae);
    float3 sa = sin(a) * aa;
    float3 sb = sin(b) * ab;
    float3 sc = sin(c) * ac;
    float3 sd = sin(d) * ad;
    float3 se = sin(e) * ae;
    float3 broad = sa + (cos(a) * (sb.yzx * 1.10000002384185791015625));
    swell = float2(dot(broad, ax) + dot(sb, bx), dot(broad, az) + dot(sb, bz)) * 0.19634954631328582763671875;
    sc += ((cos(c) * 1.7999999523162841796875) * se.yzx);
    sb += (cos(b) * ((sd.zxy * 1.2999999523162841796875) + (se.zxy * 1.39999997615814208984375)));
    sa += (cos(a) * ((sb.yzx * 1.10000002384185791015625) + (sc.zxy * 1.5)));
    return float3(float2((((dot(sa, ax) + dot(sb, bx)) + dot(sc, cx)) + dot(sd, dx)) + dot(se, ex), (((dot(sa, az) + dot(sb, bz)) + dot(sc, cz)) + dot(sd, dz)) + dot(se, ez)) * 0.19634954631328582763671875, height);
}

fragment main0_out main0(main0_in in [[stage_in]], constant MeshPush& pc [[buffer(0)]], array<texture2d<float>, 5> textures [[texture(0)]], array<sampler, 5> texturesSmplr [[sampler(0)]])
{
    main0_out out = {};
    uint _1071 = pc.textureIndex & 536870911u;
    float4 texel = textures[_1071].sample(texturesSmplr[_1071], in.uv);
    bool _1080 = (pc.textureIndex & 1073741824u) != 0u;
    bool _1086;
    if (_1080)
    {
        _1086 = texel.w > 0.0;
    }
    else
    {
        _1086 = _1080;
    }
    if (_1086)
    {
        float _1090 = texel.w;
        float4 _1091 = texel;
        float3 _1094 = _1091.xyz / float3(_1090);
        texel.x = _1094.x;
        texel.y = _1094.y;
        texel.z = _1094.z;
    }
    float3 _1107;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _1107 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _1107 = fast::normalize(in.normal);
    }
    float3 n = _1107;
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
    float _1157;
    if (in.mode >= 5u)
    {
        _1157 = 1.0;
    }
    else
    {
        _1157 = texel.w;
    }
    float coverage = fast::clamp(in.color.w * _1157, 0.0, 1.0);
    float _1171;
    if (in.mode >= 3u)
    {
        _1171 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _1171 = 1.0;
    }
    float alpha = in.surface.w * _1171;
    bool _1193;
    if (cutout)
    {
        bool _1184 = alpha <= 0.0;
        bool _1192;
        if (!_1184)
        {
            _1192 = coverage < in.surface.z;
        }
        else
        {
            _1192 = _1184;
        }
        _1193 = _1192;
    }
    else
    {
        _1193 = cutout;
    }
    if (_1193)
    {
        discard_fragment();
    }
    float3 _1200;
    if (in.mode >= 3u)
    {
        _1200 = in.color.xyz;
    }
    else
    {
        _1200 = in.color.xyz * texel.xyz;
    }
    float3 base = _1200;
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
        else
        {
            bool _1400 = in.mode >= 4u;
            bool _1406;
            if (_1400)
            {
                _1406 = ray.y > 0.0;
            }
            else
            {
                _1406 = _1400;
            }
            if (_1406)
            {
                float3 v = ray / float3(fast::max(distanceToEye, 9.9999997473787516355514526367188e-06));
                float3 light = fast::normalize(pc.view->sunlight.xyz);
                float flash = 0.0;
                float2 offset = float2(0.0);
                float rim = 1.0 - fast::min(v.y, 1.0);
                float3 wave = float3(0.0);
                float2 ripples = float2(0.0);
                float3 normalWave = float3(0.0, 1.0, 0.0);
                float _1437;
                if (in.mode == 6u)
                {
                    _1437 = fast::clamp(in.uv.y, 0.0, 1.0);
                }
                else
                {
                    _1437 = 1.0;
                }
                float amplitude = _1437;
                float energy = in.surface.x * amplitude;
                bool _1451 = energy > 0.0;
                bool _1457;
                if (!_1451)
                {
                    _1457 = in.mode >= 6u;
                }
                else
                {
                    _1457 = _1451;
                }
                if (_1457)
                {
                    float footprint = distanceToEye / fast::max(v.y, 0.07999999821186065673828125);
                    float4 bands = (float4(1.0) - smoothstep(float4(510.0, 260.0, 150.0, 50.0), float4(1200.0, 820.0, 510.0, 205.0), float4(footprint))) * (1.0 - smoothstep(82.0, 150.0, distanceToEye));
                    float scale = (1.13999998569488525390625 * sqrt(in.surface.x)) * amplitude;
                    bool _1496 = in.mode == 4u;
                    bool _1503;
                    if (!_1496)
                    {
                        _1503 = in.mode == 7u;
                    }
                    else
                    {
                        _1503 = _1496;
                    }
                    float2 _1504;
                    if (_1503)
                    {
                        _1504 = in.uv;
                    }
                    else
                    {
                        _1504 = in.position.xz;
                    }
                    float2 metres = _1504;
                    float micro = 1.0 - smoothstep(9.0, 56.0, footprint);
                    if ((bands.x > 0.0) && (scale > 0.0))
                    {
                        if (in.mode != 6u)
                        {
                            float2 param_5 = metres;
                            float param_6 = in.surface.y;
                            float param_7 = bands.x * scale;
                            float3 param_8 = v;
                            metres = waterHit(param_5, param_6, param_7, param_8);
                        }
                        float2 param_9 = metres;
                        float param_10 = in.surface.y;
                        float4 param_11 = bands * scale;
                        float param_12 = micro * scale;
                        float2 param_13;
                        float3 _1557 = waterWave(param_9, param_10, param_11, param_12, param_13);
                        float2 swell = param_13;
                        wave = _1557;
                        ripples = wave.xy - swell;
                    }
                    bool _1564 = in.mode >= 6u;
                    bool _1572;
                    if (_1564)
                    {
                        _1572 = abs(n.y) > 9.9999997473787516355514526367188e-05;
                    }
                    else
                    {
                        _1572 = _1564;
                    }
                    if (_1572)
                    {
                        float3 _1581 = wave;
                        float2 _1583 = _1581.xy + (n.xz / float2(n.y));
                        wave.x = _1583.x;
                        wave.y = _1583.y;
                        energy = fast::max(energy, fast::min(1.0, 64.0 * dot(n.xz, n.xz)));
                    }
                    normalWave = fast::normalize(float3(wave.x, 1.0, wave.y));
                    rim = mix(rim, 1.0 - fast::clamp(dot(v, normalWave), 0.0, 1.0), 0.810000002384185791015625);
                    if (in.mode == 5u)
                    {
                        offset = (wave.xy * 0.05200000107288360595703125) + (v.xz * (wave.z * 0.014999999664723873138427734375));
                    }
                    float3 h_1 = v + light;
                    float2 aim = h_1.xz / float2(fast::max(h_1.y, 9.9999997473787516355514526367188e-05));
                    bool _1642 = light.y > 0.0;
                    bool _1650;
                    if (_1642)
                    {
                        _1650 = pc.view->sunlight.w > 0.0;
                    }
                    else
                    {
                        _1650 = _1642;
                    }
                    bool _1658;
                    if (_1650)
                    {
                        _1658 = dot(aim, aim) < 0.36000001430511474609375;
                    }
                    else
                    {
                        _1658 = _1650;
                    }
                    if (_1658)
                    {
                        float2 delta = aim - wave.xy;
                        float error2 = dot(delta, delta) + ((2.099999904632568359375 * delta.y) * delta.y);
                        float variance = in.surface.x * dot(float4(1.0) - (bands * bands), float4(0.002799999900162220001220703125, 0.0057999999262392520904541015625, 0.0041000000201165676116943359375, 0.00310000008903443813323974609375));
                        variance += ((in.surface.x * 0.00150000001303851604461669921875) * (1.0 - (micro * micro)));
                        float width = 1.0 / (0.00028000000747852027416229248046875 + variance);
                        float glow = 1.0 / (0.01400000043213367462158203125 + variance);
                        flash = ((0.0044800001196563243865966796875 * width) * exp2((-width) * error2)) + ((0.009100000374019145965576171875 * glow) * exp2((-glow) * error2));
                        flash *= ((energy * (0.7799999713897705078125 + ((3.599999904632568359375 * rim) * rim))) * fast::min(pc.view->sunlight.w, 1.39999997615814208984375));
                    }
                }
                float _1759;
                if (any(pc.view->haze.xyz != float3(0.0)))
                {
                    _1759 = ((((0.62000000476837158203125 * rim) * rim) * rim) * rim) * rim;
                }
                else
                {
                    _1759 = 0.0;
                }
                float sky = _1759;
                float exposure = 1.0;
                bool _1778 = in.mode != 6u;
                bool _1788;
                if (_1778)
                {
                    _1788 = any(pc.view->haze.xyz != float3(0.0));
                }
                else
                {
                    _1788 = _1778;
                }
                float _1789;
                if (_1788)
                {
                    _1789 = 1.0 - smoothstep(9.0, 30.0, distanceToEye);
                }
                else
                {
                    _1789 = 0.0;
                }
                float nearby = _1789;
                float relief = 0.0;
                bool _1800 = in.mode == 7u;
                bool _1806;
                if (_1800)
                {
                    _1806 = light.y > 0.0;
                }
                else
                {
                    _1806 = _1800;
                }
                bool _1814;
                if (_1806)
                {
                    _1814 = pc.view->sunlight.w > 0.0;
                }
                else
                {
                    _1814 = _1806;
                }
                if (_1814)
                {
                    float3 _1821;
                    if (n.y < 0.0)
                    {
                        _1821 = -n;
                    }
                    else
                    {
                        _1821 = n;
                    }
                    float3 tilt = _1821 - float3(0.0, 1.0, 0.0);
                    float incidence_1 = dot(tilt, light - (v * 0.5));
                    float steep = dot(n.xz, n.xz);
                    relief = (((0.3400000035762786865234375 * incidence_1) * rsqrt(0.039999999105930328369140625 + (incidence_1 * incidence_1))) + ((0.14000000059604644775390625 * steep) / (0.0599999986588954925537109375 + steep))) * fast::min(1.0, pc.view->sunlight.w * 2.0);
                }
                if (sky > 0.001000000047497451305389404296875)
                {
                    base = mix(base, pc.view->haze.xyz, float3(sky));
                }
                if (in.mode == 5u)
                {
                    uint _1888 = pc.textureIndex & 536870911u;
                    float4 reflection = textures[_1888].sample(texturesSmplr[_1888], fast::clamp(in.uv + offset, float2(0.0), float2(1.0)), level(0.0));
                    base += ((reflection.xyz - (base * reflection.w)) * (0.4199999868869781494140625 + (0.4799999892711639404296875 * rim)));
                }
                bool _1914 = exposure > 0.0;
                bool _1925;
                if (_1914)
                {
                    _1925 = ((flash > 0.001000000047497451305389404296875) || (nearby > 0.0)) || (relief != 0.0);
                }
                else
                {
                    _1925 = _1914;
                }
                if (_1925)
                {
                    exposure *= sunlightVisibility(pc, textures, texturesSmplr, in.shadowClip);
                }
                if (nearby > 0.0)
                {
                    float facing = ((2.0 * v.y) * light.y) - dot(v, light);
                    float direct_1 = (smoothstep(0.119999997317790985107421875, 0.37999999523162841796875, pc.view->sunlight.w) * smoothstep(0.36000001430511474609375, 0.7400000095367431640625, facing)) * exposure;
                    float day = smoothstep(0.20000000298023223876953125, 0.4799999892711639404296875, dot(pc.view->haze.xyz, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
                    float2 slope = wave.xy - (ripples * (0.20000000298023223876953125 * day));
                    float3 skyNormal = fast::normalize(float3(slope.x, 1.0, slope.y));
                    float shape = (v.y - dot(v, skyNormal)) + (0.579999983310699462890625 * wave.z);
                    float change = (((0.25 * nearby) * (1.0 - direct_1)) * shape) * rsqrt(0.0168999992311000823974609375 + (shape * shape));
                    base = fast::max(float3(0.0), base + (mix(base, pc.view->haze.xyz, float3(0.4199999868869781494140625)) * change));
                }
                if ((relief != 0.0) && (exposure > 0.0))
                {
                    float3 scatter = pc.view->lightFog.xyz * float3(0.550000011920928955078125, 0.87999999523162841796875, 0.930000007152557373046875);
                    base += (((scatter * fast::max(0.0, relief)) + (base * (1.7000000476837158203125 * fast::min(0.0, relief)))) * exposure);
                }
                if ((flash > 0.001000000047497451305389404296875) && (exposure > 0.0))
                {
                    float highlight = 2.0 * (1.0 - exp2((-0.819999992847442626953125) * flash));
                    base += (pc.view->lightFog.xyz * (highlight * exposure));
                }
                bool _2088 = in.mode == 6u;
                bool _2094;
                if (_2088)
                {
                    _2094 = in.uv.x > 0.0;
                }
                else
                {
                    _2094 = _2088;
                }
                bool _2100;
                if (_2094)
                {
                    _2100 = in.color.w < 1.0;
                }
                else
                {
                    _2100 = _2094;
                }
                if (_2100)
                {
                    float3 through = refract(-v, normalWave, 0.75);
                    float travel = fast::max(in.uv.x + wave.z, 0.0) / fast::max(-through.y, 0.100000001490116119384765625);
                    float4 hit = pc.view->camera * float4(in.position + (through * travel), 1.0);
                    bool _2139 = hit.w > 0.0;
                    bool _2151;
                    if (_2139)
                    {
                        _2151 = all(abs(hit.xy) <= float2(hit.w));
                    }
                    else
                    {
                        _2151 = _2139;
                    }
                    if (_2151)
                    {
                        float2 sampleUV = ((hit.xy / float2(hit.w)) * float2(0.5, -0.5)) + float2(0.5);
                        uint _2169 = pc.textureIndex & 536870911u;
                        float4 bed = textures[_2169].sample(texturesSmplr[_2169], sampleUV, level(0.0));
                        bed *= smoothstep(0.0, 0.125, 1.0 - (fast::max(abs(hit.x), abs(hit.y)) / hit.w));
                        float cover = mix(bed.w, 1.0, in.color.w);
                        base = mix(bed.xyz, base, float3(in.color.w)) / float3(fast::max(cover, 9.9999997473787516355514526367188e-06));
                        alpha = in.surface.w * cover;
                    }
                }
            }
        }
    }
    float4 haze = pc.view->haze;
    float fog = fast::max(distanceToEye - haze.w, 0.0) * pc.view->lightFog.w;
    base = mix(haze.xyz, base, float3(exp2((-fog) * fog)));
    out.result = float4(base * alpha, alpha);
    return out;
}
