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
    uint4 _214;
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
            _214 = pc.view->nearSlots;
        }
        else
        {
            _214 = pc.view->farSlots;
        }
        uint4 slots = _214;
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
        float4 _297 = light;
        float3 _299 = _297.xyz + (value.xyz * share);
        light.x = _299.x;
        light.y = _299.y;
        light.z = _299.z;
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
float sunExposure(thread const float& sky)
{
    return fast::clamp((sky - 0.0629921257495880126953125) / 0.1870078742504119873046875, 0.0, 1.0);
}

static inline __attribute__((always_inline))
float sunlightVisibility(constant MeshPush& pc, thread float4& shadowClip, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr)
{
    float2 strengthBias = pc.view->shadow.xy;
    uint shadowSlot = pc.view->shadowSlot;
    bool _543 = strengthBias.x <= 0.0;
    bool _553;
    if (!_543)
    {
        _553 = shadowClip.w <= 0.0;
    }
    else
    {
        _553 = _543;
    }
    if (_553)
    {
        return 1.0;
    }
    float3 ndc = shadowClip.xyz / float3(shadowClip.w);
    float edge = fast::max(abs(ndc.x), abs(ndc.y));
    bool _573 = edge >= 1.0;
    bool _580;
    if (!_573)
    {
        _580 = ndc.z < 0.0;
    }
    else
    {
        _580 = _573;
    }
    bool _587;
    if (!_580)
    {
        _587 = ndc.z > 1.0;
    }
    else
    {
        _587 = _580;
    }
    if (_587)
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

fragment main0_out main0(main0_in in [[stage_in]], constant MeshPush& pc [[buffer(0)]], array<texture2d<float>, 5> textures [[texture(0)]], array<texture3d<float>, 6> volumes [[texture(5)]], array<sampler, 5> texturesSmplr [[sampler(0)]], array<sampler, 6> volumesSmplr [[sampler(5)]])
{
    main0_out out = {};
    uint _1124 = pc.textureIndex & 536870911u;
    float4 texel = textures[_1124].sample(texturesSmplr[_1124], in.uv);
    bool _1135 = (pc.textureIndex & 1073741824u) != 0u;
    bool _1141;
    if (_1135)
    {
        _1141 = texel.w > 0.0;
    }
    else
    {
        _1141 = _1135;
    }
    if (_1141)
    {
        float _1145 = texel.w;
        float4 _1146 = texel;
        float3 _1149 = _1146.xyz / float3(_1145);
        texel.x = _1149.x;
        texel.y = _1149.y;
        texel.z = _1149.z;
    }
    float _1164;
    if (in.mode >= 5u)
    {
        _1164 = 1.0;
    }
    else
    {
        _1164 = texel.w;
    }
    float coverage = fast::clamp(in.color.w * _1164, 0.0, 1.0);
    float _1179;
    if (in.mode >= 3u)
    {
        _1179 = fast::clamp(in.color.w, 0.0, 1.0);
    }
    else
    {
        _1179 = 1.0;
    }
    float alpha = in.surface.w * _1179;
    bool _1201;
    if (cutout)
    {
        bool _1192 = alpha <= 0.0;
        bool _1200;
        if (!_1192)
        {
            _1200 = coverage < in.surface.z;
        }
        else
        {
            _1200 = _1192;
        }
        _1201 = _1200;
    }
    else
    {
        _1201 = cutout;
    }
    if (_1201)
    {
        discard_fragment();
    }
    float3 _1208;
    if (in.mode >= 3u)
    {
        _1208 = in.color.xyz;
    }
    else
    {
        _1208 = in.color.xyz * texel.xyz;
    }
    float3 base = _1208;
    float3 ray = pc.view->eyeAmbient.xyz - in.position;
    float distanceToEye = length(ray);
    float3 _1240;
    if (dot(in.normal, in.normal) < 9.9999999600419720025001879548654e-13)
    {
        _1240 = float3(0.0, 1.0, 0.0);
    }
    else
    {
        _1240 = fast::normalize(in.normal);
    }
    float3 n = _1240;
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
        float param_4 = side.w;
        sunlight.w *= sunExposure(param_4);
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
        float3 param_5 = base;
        float3 param_6 = direct * sun;
        float3 param_7 = sun * diffuse;
        float3 param_8 = n;
        float param_9 = 1.0;
        float4 param_10 = stored;
        float4 param_11 = side;
        float3 lit = combineLight(param_5, param_6, param_7, param_8, param_9, param_10, param_11, pc);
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
            bool _1455 = in.mode >= 4u;
            bool _1461;
            if (_1455)
            {
                _1461 = ray.y > 0.0;
            }
            else
            {
                _1461 = _1455;
            }
            if (_1461)
            {
                float3 v = ray / float3(fast::max(distanceToEye, 9.9999997473787516355514526367188e-06));
                float3 light = fast::normalize(pc.view->sunlight.xyz);
                float flash = 0.0;
                float2 offset = float2(0.0);
                float rim = 1.0 - fast::min(v.y, 1.0);
                float3 wave = float3(0.0);
                float2 ripples = float2(0.0);
                float3 normalWave = float3(0.0, 1.0, 0.0);
                float _1491;
                if (in.mode == 6u)
                {
                    _1491 = fast::clamp(in.uv.y, 0.0, 1.0);
                }
                else
                {
                    _1491 = 1.0;
                }
                float amplitude = _1491;
                float energy = in.surface.x * amplitude;
                bool _1505 = energy > 0.0;
                bool _1511;
                if (!_1505)
                {
                    _1511 = in.mode >= 6u;
                }
                else
                {
                    _1511 = _1505;
                }
                if (_1511)
                {
                    float footprint = distanceToEye / fast::max(v.y, 0.07999999821186065673828125);
                    float4 bands = (float4(1.0) - smoothstep(float4(510.0, 260.0, 150.0, 50.0), float4(1200.0, 820.0, 510.0, 205.0), float4(footprint))) * (1.0 - smoothstep(82.0, 150.0, distanceToEye));
                    float scale = (1.13999998569488525390625 * sqrt(in.surface.x)) * amplitude;
                    bool _1550 = in.mode == 4u;
                    bool _1557;
                    if (!_1550)
                    {
                        _1557 = in.mode == 7u;
                    }
                    else
                    {
                        _1557 = _1550;
                    }
                    float2 _1558;
                    if (_1557)
                    {
                        _1558 = in.uv;
                    }
                    else
                    {
                        _1558 = in.position.xz;
                    }
                    float2 metres = _1558;
                    float micro = 1.0 - smoothstep(9.0, 56.0, footprint);
                    if ((bands.x > 0.0) && (scale > 0.0))
                    {
                        if (in.mode != 6u)
                        {
                            float2 param_12 = metres;
                            float param_13 = in.surface.y;
                            float param_14 = bands.x * scale;
                            float3 param_15 = v;
                            metres = waterHit(param_12, param_13, param_14, param_15);
                        }
                        float2 param_16 = metres;
                        float param_17 = in.surface.y;
                        float4 param_18 = bands * scale;
                        float param_19 = micro * scale;
                        float2 param_20;
                        float3 _1611 = waterWave(param_16, param_17, param_18, param_19, param_20);
                        float2 swell = param_20;
                        wave = _1611;
                        ripples = wave.xy - swell;
                    }
                    bool _1618 = in.mode >= 6u;
                    bool _1626;
                    if (_1618)
                    {
                        _1626 = abs(n.y) > 9.9999997473787516355514526367188e-05;
                    }
                    else
                    {
                        _1626 = _1618;
                    }
                    if (_1626)
                    {
                        float3 _1635 = wave;
                        float2 _1637 = _1635.xy + (n.xz / float2(n.y));
                        wave.x = _1637.x;
                        wave.y = _1637.y;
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
                    bool _1696 = light.y > 0.0;
                    bool _1704;
                    if (_1696)
                    {
                        _1704 = pc.view->sunlight.w > 0.0;
                    }
                    else
                    {
                        _1704 = _1696;
                    }
                    bool _1712;
                    if (_1704)
                    {
                        _1712 = dot(aim, aim) < 0.36000001430511474609375;
                    }
                    else
                    {
                        _1712 = _1704;
                    }
                    if (_1712)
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
                float _1813;
                if (any(pc.view->haze.xyz != float3(0.0)))
                {
                    _1813 = ((((0.62000000476837158203125 * rim) * rim) * rim) * rim) * rim;
                }
                else
                {
                    _1813 = 0.0;
                }
                float sky = _1813;
                float exposure = 1.0;
                bool _1832 = in.mode != 6u;
                bool _1842;
                if (_1832)
                {
                    _1842 = any(pc.view->haze.xyz != float3(0.0));
                }
                else
                {
                    _1842 = _1832;
                }
                float _1843;
                if (_1842)
                {
                    _1843 = 1.0 - smoothstep(9.0, 30.0, distanceToEye);
                }
                else
                {
                    _1843 = 0.0;
                }
                float nearby = _1843;
                float relief = 0.0;
                bool _1854 = in.mode == 7u;
                bool _1860;
                if (_1854)
                {
                    _1860 = light.y > 0.0;
                }
                else
                {
                    _1860 = _1854;
                }
                bool _1868;
                if (_1860)
                {
                    _1868 = pc.view->sunlight.w > 0.0;
                }
                else
                {
                    _1868 = _1860;
                }
                if (_1868)
                {
                    float3 _1875;
                    if (n.y < 0.0)
                    {
                        _1875 = -n;
                    }
                    else
                    {
                        _1875 = n;
                    }
                    float3 tilt = _1875 - float3(0.0, 1.0, 0.0);
                    float incidence_1 = dot(tilt, light - (v * 0.5));
                    float steep = dot(n.xz, n.xz);
                    relief = (((0.3400000035762786865234375 * incidence_1) * rsqrt(0.039999999105930328369140625 + (incidence_1 * incidence_1))) + ((0.14000000059604644775390625 * steep) / (0.0599999986588954925537109375 + steep))) * fast::min(1.0, pc.view->sunlight.w * 2.0);
                }
                if ((((flash > 0.001000000047497451305389404296875) || (sky > 0.001000000047497451305389404296875)) || (nearby > 0.0)) || (relief != 0.0))
                {
                    float3 param_21 = in.position;
                    float3 param_22 = float3(0.0, 1.0, 0.0);
                    float4 param_23;
                    float4 param_24;
                    readLightGrid(param_21, param_22, param_23, param_24, pc, volumes, volumesSmplr);
                    float4 stored_1 = param_23;
                    float4 side_1 = param_24;
                    float param_25 = side_1.w;
                    exposure = sunExposure(param_25);
                    sky *= fast::clamp(side_1.w, 0.0, 1.0);
                    nearby *= smoothstep(0.02999999932944774627685546875, 0.4000000059604644775390625, side_1.w);
                }
                if (sky > 0.001000000047497451305389404296875)
                {
                    base = mix(base, pc.view->haze.xyz, float3(sky));
                }
                if (in.mode == 5u)
                {
                    uint _1981 = pc.textureIndex & 536870911u;
                    float4 reflection = textures[_1981].sample(texturesSmplr[_1981], fast::clamp(in.uv + offset, float2(0.0), float2(1.0)), level(0.0));
                    base += ((reflection.xyz - (base * reflection.w)) * (0.4199999868869781494140625 + (0.4799999892711639404296875 * rim)));
                }
                bool _2007 = exposure > 0.0;
                bool _2018;
                if (_2007)
                {
                    _2018 = ((flash > 0.001000000047497451305389404296875) || (nearby > 0.0)) || (relief != 0.0);
                }
                else
                {
                    _2018 = _2007;
                }
                if (_2018)
                {
                    exposure *= sunlightVisibility(pc, in.shadowClip, textures, texturesSmplr);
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
                bool _2181 = in.mode == 6u;
                bool _2187;
                if (_2181)
                {
                    _2187 = in.uv.x > 0.0;
                }
                else
                {
                    _2187 = _2181;
                }
                bool _2193;
                if (_2187)
                {
                    _2193 = in.color.w < 1.0;
                }
                else
                {
                    _2193 = _2187;
                }
                if (_2193)
                {
                    float3 through = refract(-v, normalWave, 0.75);
                    float travel = fast::max(in.uv.x + wave.z, 0.0) / fast::max(-through.y, 0.100000001490116119384765625);
                    float4 hit = pc.view->camera * float4(in.position + (through * travel), 1.0);
                    bool _2232 = hit.w > 0.0;
                    bool _2244;
                    if (_2232)
                    {
                        _2244 = all(abs(hit.xy) <= float2(hit.w));
                    }
                    else
                    {
                        _2244 = _2232;
                    }
                    if (_2244)
                    {
                        float2 sampleUV = ((hit.xy / float2(hit.w)) * float2(0.5, -0.5)) + float2(0.5);
                        uint _2262 = pc.textureIndex & 536870911u;
                        float4 bed = textures[_2262].sample(texturesSmplr[_2262], sampleUV, level(0.0));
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
