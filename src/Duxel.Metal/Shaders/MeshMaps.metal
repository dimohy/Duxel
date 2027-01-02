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
    bool _105 = abs(determinant) < 1.000000016862383526387164645044e-16;
    bool _114;
    if (!_105)
    {
        _114 = dot(t, t) < 9.9999996826552253889678874634872e-21;
    }
    else
    {
        _114 = _105;
    }
    if (_114)
    {
        return n;
    }
    t = fast::normalize(t) * sign(determinant);
    float3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b) * determinant);
    float z = sqrt(fast::max(0.0, 1.0 - dot(xy, xy)));
    float3 mapped = ((t * xy.x) + (bitangent * xy.y)) + (n * z);
    float3 _164;
    if (dot(mapped, mapped) > 9.9999999600419720025001879548654e-13)
    {
        _164 = fast::normalize(mapped);
    }
    else
    {
        _164 = n;
    }
    return _164;
}

static inline __attribute__((always_inline))
float sunlightVisibility(thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, constant MeshPush& pc, thread float4& shadowClip)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _247 = strengthBias.x <= 0.0;
    bool _257;
    if (!_247)
    {
        _257 = shadowClip.w <= 0.0;
    }
    else
    {
        _257 = _247;
    }
    if (_257)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _277 = edge >= 1.0;
    bool _284;
    if (!_277)
    {
        _284 = ndc.z < 0.0;
    }
    else
    {
        _284 = _277;
    }
    bool _291;
    if (!_284)
    {
        _291 = ndc.z > 1.0;
    }
    else
    {
        _291 = _284;
    }
    if (_291)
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
    uint _823 = pc.textureIndex & 536870911u;
    float4 texel = textures[_823].sample(texturesSmplr[_823], in.uv);
    bool _832 = (pc.textureIndex & 1073741824u) != 0u;
    bool _838;
    if (_832)
    {
        _838 = texel.w > 0.0;
    }
    else
    {
        _838 = _832;
    }
    if (_838)
    {
        float _842 = texel.w;
        float4 _843 = texel;
        float3 _846 = _843.xyz / float3(_842);
        texel.x = _846.x;
        texel.y = _846.y;
        texel.z = _846.z;
    }
    float3 _859;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _859 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _859 = fast::normalize(in.normal);
    }
    float3 n = _859;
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
    float _909;
    if (in.mode >= 5u)
    {
        _909 = 1.0;
    }
    else
    {
        _909 = texel.w;
    }
    float coverage = fast::clamp(in.color.w * _909, 0.0, 1.0);
    float _923;
    if (in.mode >= 3u)
    {
        _923 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _923 = 1.0;
    }
    float alpha = in.surface.w * _923;
    bool _945;
    if (cutout)
    {
        bool _936 = alpha <= 0.0;
        bool _944;
        if (!_936)
        {
            _944 = coverage < in.surface.z;
        }
        else
        {
            _944 = _936;
        }
        _945 = _944;
    }
    else
    {
        _945 = cutout;
    }
    if (_945)
    {
        discard_fragment();
    }
    float3 _952;
    if (in.mode >= 3u)
    {
        _952 = in.color.xyz;
    }
    else
    {
        _952 = in.color.xyz * texel.xyz;
    }
    float3 base = _952;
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
        else
        {
            bool _1154 = in.mode >= 4u;
            bool _1160;
            if (_1154)
            {
                _1160 = ray.y > 0.0;
            }
            else
            {
                _1160 = _1154;
            }
            if (_1160)
            {
                float3 v = ray / float3(fast::max(distanceToEye, 9.9999997473787516355514526367188e-06));
                float3 light = fast::normalize(pc.view->sunlight.xyz);
                float flash = 0.0;
                float2 offset = float2(0.0);
                float rim = 1.0 - fast::min(v.y, 1.0);
                float3 wave = float3(0.0);
                float2 ripples = float2(0.0);
                float3 normalWave = float3(0.0, 1.0, 0.0);
                float _1191;
                if (in.mode == 6u)
                {
                    _1191 = fast::clamp(in.uv.y, 0.0, 1.0);
                }
                else
                {
                    _1191 = 1.0;
                }
                float amplitude = _1191;
                float energy = in.surface.x * amplitude;
                bool _1205 = energy > 0.0;
                bool _1211;
                if (!_1205)
                {
                    _1211 = in.mode >= 6u;
                }
                else
                {
                    _1211 = _1205;
                }
                if (_1211)
                {
                    float footprint = distanceToEye / fast::max(v.y, 0.07999999821186065673828125);
                    float4 bands = (float4(1.0) - smoothstep(float4(510.0, 260.0, 150.0, 50.0), float4(1200.0, 820.0, 510.0, 205.0), float4(footprint))) * (1.0 - smoothstep(82.0, 150.0, distanceToEye));
                    float scale = (1.13999998569488525390625 * sqrt(in.surface.x)) * amplitude;
                    bool _1250 = in.mode == 4u;
                    bool _1257;
                    if (!_1250)
                    {
                        _1257 = in.mode == 7u;
                    }
                    else
                    {
                        _1257 = _1250;
                    }
                    float2 _1258;
                    if (_1257)
                    {
                        _1258 = in.uv;
                    }
                    else
                    {
                        _1258 = in.position.xz;
                    }
                    float2 metres = _1258;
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
                        float3 _1311 = waterWave(param_9, param_10, param_11, param_12, param_13);
                        float2 swell = param_13;
                        wave = _1311;
                        ripples = wave.xy - swell;
                    }
                    bool _1318 = in.mode >= 6u;
                    bool _1326;
                    if (_1318)
                    {
                        _1326 = abs(n.y) > 9.9999997473787516355514526367188e-05;
                    }
                    else
                    {
                        _1326 = _1318;
                    }
                    if (_1326)
                    {
                        float3 _1335 = wave;
                        float2 _1337 = _1335.xy + (n.xz / float2(n.y));
                        wave.x = _1337.x;
                        wave.y = _1337.y;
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
                    bool _1396 = light.y > 0.0;
                    bool _1404;
                    if (_1396)
                    {
                        _1404 = pc.view->sunlight.w > 0.0;
                    }
                    else
                    {
                        _1404 = _1396;
                    }
                    bool _1412;
                    if (_1404)
                    {
                        _1412 = dot(aim, aim) < 0.36000001430511474609375;
                    }
                    else
                    {
                        _1412 = _1404;
                    }
                    if (_1412)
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
                float _1513;
                if (any(pc.view->haze.xyz != float3(0.0)))
                {
                    _1513 = ((((0.62000000476837158203125 * rim) * rim) * rim) * rim) * rim;
                }
                else
                {
                    _1513 = 0.0;
                }
                float sky = _1513;
                float exposure = 1.0;
                bool _1532 = in.mode != 6u;
                bool _1542;
                if (_1532)
                {
                    _1542 = any(pc.view->haze.xyz != float3(0.0));
                }
                else
                {
                    _1542 = _1532;
                }
                float _1543;
                if (_1542)
                {
                    _1543 = 1.0 - smoothstep(9.0, 30.0, distanceToEye);
                }
                else
                {
                    _1543 = 0.0;
                }
                float nearby = _1543;
                float relief = 0.0;
                bool _1554 = in.mode == 7u;
                bool _1560;
                if (_1554)
                {
                    _1560 = light.y > 0.0;
                }
                else
                {
                    _1560 = _1554;
                }
                bool _1568;
                if (_1560)
                {
                    _1568 = pc.view->sunlight.w > 0.0;
                }
                else
                {
                    _1568 = _1560;
                }
                if (_1568)
                {
                    float3 _1575;
                    if (n.y < 0.0)
                    {
                        _1575 = -n;
                    }
                    else
                    {
                        _1575 = n;
                    }
                    float3 tilt = _1575 - float3(0.0, 1.0, 0.0);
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
                    uint _1642 = pc.textureIndex & 536870911u;
                    float4 reflection = textures[_1642].sample(texturesSmplr[_1642], fast::clamp(in.uv + offset, float2(0.0), float2(1.0)), level(0.0));
                    base += ((reflection.xyz - (base * reflection.w)) * (0.4199999868869781494140625 + (0.4799999892711639404296875 * rim)));
                }
                bool _1668 = exposure > 0.0;
                bool _1679;
                if (_1668)
                {
                    _1679 = ((flash > 0.001000000047497451305389404296875) || (nearby > 0.0)) || (relief != 0.0);
                }
                else
                {
                    _1679 = _1668;
                }
                if (_1679)
                {
                    exposure *= sunlightVisibility(textures, texturesSmplr, pc, in.shadowClip);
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
                bool _1842 = in.mode == 6u;
                bool _1848;
                if (_1842)
                {
                    _1848 = in.uv.x > 0.0;
                }
                else
                {
                    _1848 = _1842;
                }
                bool _1854;
                if (_1848)
                {
                    _1854 = in.color.w < 1.0;
                }
                else
                {
                    _1854 = _1848;
                }
                if (_1854)
                {
                    float3 through = refract(-v, normalWave, 0.75);
                    float travel = fast::max(in.uv.x + wave.z, 0.0) / fast::max(-through.y, 0.100000001490116119384765625);
                    float4 hit = pc.view->camera * float4(in.position + (through * travel), 1.0);
                    bool _1893 = hit.w > 0.0;
                    bool _1905;
                    if (_1893)
                    {
                        _1905 = all(abs(hit.xy) <= float2(hit.w));
                    }
                    else
                    {
                        _1905 = _1893;
                    }
                    if (_1905)
                    {
                        float2 sampleUV = ((hit.xy / float2(hit.w)) * float2(0.5, -0.5)) + float2(0.5);
                        uint _1923 = pc.textureIndex & 536870911u;
                        float4 bed = textures[_1923].sample(texturesSmplr[_1923], sampleUV, level(0.0));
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
