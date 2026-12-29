// Generated from backdrop.glsl and glass.glsl by scripts/Build-MetalShaders.ps1.
#pragma clang diagnostic ignored "-Wmissing-prototypes"

#include <metal_stdlib>
#include <simd/simd.h>

using namespace metal;

struct Filter
{
    float4 params[36];
};

struct main0_out
{
    float4 outputColor [[color(0)]];
};

static inline __attribute__((always_inline))
float2 pageCoordinate(thread const float2& point, thread const float& level0, constant Filter& _118)
{
    float2 uv = (_118.params[1].xy + ((point + _118.params[4].xy) * _118.params[0].zw)) - _118.params[3].xy;
    float cell = exp2(ceil(level0));
    return fast::clamp(uv, float2(cell * 0.5), (floor(_118.params[3].zw / float2(cell)) - float2(0.5)) * cell) / _118.params[2].yz;
}

static inline __attribute__((always_inline))
float3 readPage(thread const float2& point, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    float2 param = point;
    float param_1 = 0.0;
    return sheet.sample(linearClamp, pageCoordinate(param, param_1, _118), level(0.0)).xyz;
}

static inline __attribute__((always_inline))
float3 frostTap(thread const float2& point, thread const float& level0, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    float2 param = point;
    float param_1 = level0;
    return sheet.sample(linearClamp, pageCoordinate(param, param_1, _118), level(level0)).xyz;
}

static inline __attribute__((always_inline))
float3 frost(thread const float2& at, thread const float& sigma, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    if (sigma < 0.2599999904632568359375)
    {
        float2 param = at;
        return readPage(param, _118, sheet, linearClamp);
    }
    float pixels = sigma * fast::min(_118.params[0].z, _118.params[0].w);
    float level0 = fast::clamp(log2(fast::max(1.0, pixels * 0.87999999523162841796875)), 0.0, _118.params[2].w);
    float2 x = float2(1.2200000286102294921875 * sigma, 0.0);
    float2 y = x.yx;
    float2 param_1 = at;
    float param_2 = level0;
    float3 middle = frostTap(param_1, param_2, _118, sheet, linearClamp);
    float2 param_3 = at + x;
    float param_4 = level0;
    float2 param_5 = at - x;
    float param_6 = level0;
    float2 param_7 = at + y;
    float param_8 = level0;
    float2 param_9 = at - y;
    float param_10 = level0;
    float3 axis = ((frostTap(param_3, param_4, _118, sheet, linearClamp) + frostTap(param_5, param_6, _118, sheet, linearClamp)) + frostTap(param_7, param_8, _118, sheet, linearClamp)) + frostTap(param_9, param_10, _118, sheet, linearClamp);
    float2 param_11 = (at + x) + y;
    float param_12 = level0;
    float2 param_13 = (at - x) - y;
    float param_14 = level0;
    float2 param_15 = (at + x) - y;
    float param_16 = level0;
    float2 param_17 = (at - x) + y;
    float param_18 = level0;
    float3 corner = ((frostTap(param_11, param_12, _118, sheet, linearClamp) + frostTap(param_13, param_14, _118, sheet, linearClamp)) + frostTap(param_15, param_16, _118, sheet, linearClamp)) + frostTap(param_17, param_18, _118, sheet, linearClamp);
    return ((middle * 0.1599999964237213134765625) + (axis * 0.119999997317790985107421875)) + (corner * 0.0900000035762786865234375);
}

static inline __attribute__((always_inline))
float4 toastHead(thread const float2& p, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    float x = fast::min(p.x, _118.params[4].w - p.x);
    float y = fast::min(p.y, _118.params[5].x - p.y);
    float2 progress = float2(x / 143.0, p.y / 120.0) * 4.0;
    float variance = 0.0;
    for (int i = 0; i < 4; i++)
    {
        float2 mask = fast::clamp(progress - float2(float(i)), float2(0.0), float2(1.0));
        variance += ((float((i + 1) * (i + 1)) * mask.x) * mask.y);
    }
    float sigma = _118.params[5].y * sqrt(variance / 30.0);
    float alpha = (_118.params[5].z * smoothstep(0.0, 20.0, y)) * smoothstep(0.0, 0.89999997615814208984375, sigma);
    float2 param = p;
    float param_1 = sigma;
    return float4(frost(param, param_1, _118, sheet, linearClamp) * alpha, alpha);
}

static inline __attribute__((always_inline))
float roundBox(thread const float2& p, thread const float2& halfSize, thread const float& radius)
{
    float2 q = (abs(p) - halfSize) + float2(radius);
    return (length(fast::max(q, float2(0.0))) + fast::min(fast::max(q.x, q.y), 0.0)) - radius;
}

static inline __attribute__((always_inline))
float square(thread const float& value)
{
    return value * value;
}

static inline __attribute__((always_inline))
float4 gatherPage(thread const float2& p, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    float4 fixedArea = _118.params[8];
    bool _826 = fixedArea.z > 0.0;
    bool _845;
    if (_826)
    {
        float2 param = p - fixedArea.xy;
        float2 param_1 = fixedArea.zw;
        float param_2 = fast::min(fixedArea.z, fixedArea.w);
        _845 = roundBox(param, param_1, param_2) < 0.0;
    }
    else
    {
        _845 = _826;
    }
    if (_845)
    {
        if (_118.params[9].x <= 0.0)
        {
            return float4(0.0);
        }
        float2 from = p - fixedArea.xy;
        float2 inward = from * (1.0 + (0.1599999964237213134765625 * _118.params[9].x));
        float2 param_3 = inward;
        float2 param_4 = fixedArea.zw;
        float param_5 = fast::min(fixedArea.z, fixedArea.w);
        bool outside = roundBox(param_3, param_4, param_5) > 0.0;
        float2 at = fixedArea.xy + inward;
        float2 param_6 = at;
        float _890;
        if (outside)
        {
            _890 = 1.0 - _118.params[9].y;
        }
        else
        {
            _890 = 1.0;
        }
        return float4(readPage(param_6, _118, sheet, linearClamp) * _890, 1.0);
    }
    float dist = length(p);
    float span = fast::max(1.0, _118.params[4].w);
    float reach = _118.params[5].w;
    float weight = 1.0 - smoothstep(0.60000002384185791015625 * reach, reach, dist);
    float dusk = _118.params[9].y * smoothstep(0.100000001490116119384765625 * span, reach, dist);
    if (weight <= 0.0)
    {
        return float4(0.0, 0.0, 0.0, dusk);
    }
    float2 dir = p / float2(fast::max(dist, 0.001000000047497451305389404296875));
    float scale = fast::clamp(span / 600.0, 0.25, 1.0);
    float roll = exp((-dist) / (_118.params[7].y * span));
    float u = (((dist - _118.params[5].y) * 2.0) * sqrt(_118.params[7].w)) / reach;
    float param_7 = u;
    float crest = exp(-square(param_7));
    float param_8 = (u + 2.599999904632568359375) / 1.39999997615814208984375;
    float trough = exp(-square(param_8));
    float ring = _118.params[5].z * scale;
    float2 offset = (p * ((_118.params[5].x * _118.params[7].x) * roll)) - ((dir * ((crest * _118.params[6].y) - (trough * _118.params[6].z))) * ring);
    float haze = (((_118.params[6].x * scale) * roll) * roll) * smoothstep(48.0, 48.0 + (span * 0.2199999988079071044921875), dist);
    float param_9 = ((u * 0.5) + 0.20000000298023223876953125) / 0.89999997615814208984375;
    haze += ((_118.params[6].w * ring) * exp(-square(param_9)));
    float a = smoothstep(0.20000000298023223876953125, 1.2000000476837158203125, (length(offset) + haze) * weight);
    if (a <= 0.0)
    {
        return float4(0.0, 0.0, 0.0, dusk);
    }
    float2 at_1 = p + (offset * weight);
    float2 param_10 = at_1;
    float param_11 = haze * weight;
    float3 color = frost(param_10, param_11, _118, sheet, linearClamp);
    float2 split = (((dir * crest) * ring) * _118.params[7].z) * weight;
    if (dot(split, split) > 0.0900000035762786865234375)
    {
        float2 param_12 = at_1 + split;
        float param_13 = haze * weight;
        color.x = frost(param_12, param_13, _118, sheet, linearClamp).x;
        float2 param_14 = at_1 - split;
        float param_15 = haze * weight;
        color.z = frost(param_14, param_15, _118, sheet, linearClamp).z;
    }
    return float4((color * a) * (1.0 - dusk), a + (dusk * (1.0 - a)));
}

static inline __attribute__((always_inline))
float unite(thread const float& a, thread const float& b, thread const float& softness)
{
    float k = fast::max(softness, 0.001000000047497451305389404296875);
    float t = fast::clamp(0.5 + ((0.5 * (a - b)) / k), 0.0, 1.0);
    return mix(a, b, t) - ((k * t) * (1.0 - t));
}

static inline __attribute__((always_inline))
float ownShape(thread const float2& p, constant Filter& _118)
{
    float4 r = _118.params[5];
    float _595;
    if (p.x < 0.0)
    {
        float _601;
        if (p.y < 0.0)
        {
            _601 = r.x;
        }
        else
        {
            _601 = r.w;
        }
        _595 = _601;
    }
    else
    {
        float _614;
        if (p.y < 0.0)
        {
            _614 = r.y;
        }
        else
        {
            _614 = r.z;
        }
        _595 = _614;
    }
    float radius = _595;
    float2 param = p;
    float2 param_1 = _118.params[4].zw;
    float param_2 = radius;
    float d = roundBox(param, param_1, param_2);
    if (_118.params[8].z > 0.0)
    {
        float k = _118.params[9].y;
        if (_118.params[9].w != 0.0)
        {
            float _653;
            if (_118.params[9].w > 0.0)
            {
                _653 = p.x;
            }
            else
            {
                _653 = p.y;
            }
            float reach = (_653 - _118.params[9].z) / abs(_118.params[9].w);
            k *= exp(0.20000000298023223876953125 - sqrt((reach * reach) + 0.039999999105930328369140625));
        }
        float2 param_3 = p - _118.params[8].xy;
        float2 param_4 = _118.params[8].zw;
        float param_5 = _118.params[9].x;
        float param_6 = d;
        float param_7 = roundBox(param_3, param_4, param_5);
        float param_8 = k;
        d = unite(param_6, param_7, param_8);
    }
    for (int i = 0; i < 4; i++)
    {
        if (float(i) >= _118.params[7].w)
        {
            break;
        }
        float4 drop = _118.params[10 + i];
        float param_9 = d;
        float param_10 = length(p - drop.xy) - drop.z;
        float param_11 = drop.w;
        d = unite(param_9, param_10, param_11);
    }
    return d;
}

static inline __attribute__((always_inline))
float neighbor(thread const int& i, thread const float2& p, constant Filter& _118)
{
    float4 rect = _118.params[24 + (3 * i)];
    float2 param = p - rect.xy;
    float2 param_1 = rect.zw;
    float param_2 = _118.params[25 + (3 * i)].x;
    return roundBox(param, param_1, param_2);
}

static inline __attribute__((always_inline))
float shape(thread const float2& p, constant Filter& _118)
{
    float2 param = p;
    float d = ownShape(param, _118);
    for (int i = 0; i < 4; i++)
    {
        if (float(i) >= _118.params[23].y)
        {
            break;
        }
        int param_1 = i;
        float2 param_2 = p;
        float param_3 = d;
        float param_4 = neighbor(param_1, param_2, _118);
        float param_5 = abs(_118.params[25 + (3 * i)].y);
        d = unite(param_3, param_4, param_5);
    }
    return d;
}

static inline __attribute__((always_inline))
float2 fieldNormal(thread const float2& p, thread const float2& size, thread const float& width, thread const float& e, constant Filter& _118)
{
    float radius = fast::min(fast::min(size.x, size.y), fast::max(width, _118.params[5].x));
    float2 param = p;
    float2 param_1 = size;
    float param_2 = radius;
    float dist = roundBox(param, param_1, param_2);
    float2 param_3 = p + float2(e, 0.0);
    float2 param_4 = size;
    float param_5 = radius;
    float2 param_6 = p + float2(0.0, e);
    float2 param_7 = size;
    float param_8 = radius;
    return fast::normalize((float2(roundBox(param_3, param_4, param_5), roundBox(param_6, param_7, param_8)) - float2(dist)) + float2(9.9999999747524270787835121154785e-07));
}

static inline __attribute__((always_inline))
float3 readBezel(thread const float2& at, thread const float2& spread, thread const float& sigma, thread const float& pixels, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    float extent = length(spread) * pixels;
    if (extent < 0.20000000298023223876953125)
    {
        float2 param = at;
        float param_1 = sigma;
        return frost(param, param_1, _118, sheet, linearClamp);
    }
    if (sigma > 0.0)
    {
        float2 offset = spread * 0.77777779102325439453125;
        float2 param_2 = at + offset;
        float param_3 = sigma;
        float2 param_4 = at;
        float param_5 = sigma;
        float2 param_6 = at - offset;
        float param_7 = sigma;
        return float3(frost(param_2, param_3, _118, sheet, linearClamp).x, frost(param_4, param_5, _118, sheet, linearClamp).y, frost(param_6, param_7, _118, sheet, linearClamp).z);
    }
    float level0 = fast::min(_118.params[2].w, log2(fast::max(1.0, extent / 3.0)));
    float2 stepSize = spread / float2(3.0);
    float2 param_8 = at + stepSize;
    float param_9 = level0;
    float3 a = frostTap(param_8, param_9, _118, sheet, linearClamp);
    float2 param_10 = at + (stepSize * 2.0);
    float param_11 = level0;
    float3 b = frostTap(param_10, param_11, _118, sheet, linearClamp);
    float2 param_12 = at - stepSize;
    float param_13 = level0;
    float3 c = frostTap(param_12, param_13, _118, sheet, linearClamp);
    float2 param_14 = at - (stepSize * 2.0);
    float param_15 = level0;
    float3 d = frostTap(param_14, param_15, _118, sheet, linearClamp);
    float2 param_16 = at + spread;
    float param_17 = level0;
    float2 param_18 = at;
    float param_19 = level0;
    float2 param_20 = at - spread;
    float param_21 = level0;
    return float3(((a.x + (2.0 * b.x)) + (3.0 * frostTap(param_16, param_17, _118, sheet, linearClamp).x)) / 6.0, (((b.y + d.y) + (2.0 * (a.y + c.y))) + (3.0 * frostTap(param_18, param_19, _118, sheet, linearClamp).y)) / 9.0, ((c.z + (2.0 * d.z)) + (3.0 * frostTap(param_20, param_21, _118, sheet, linearClamp).z)) / 6.0);
}

static inline __attribute__((always_inline))
float commandReflection(thread const float2& inset, thread const bool& lower, thread const bool& dark, thread const float& d, thread const float& side)
{
    float u = inset.x;
    float v = inset.y;
    float4 face;
    float4 tail;
    float4 wall;
    float4 lip;
    float tilt;
    if (dark)
    {
        face = lower ? float4(8.6350002288818359375, 5.747000217437744140625, 3.6140000820159912109375, 1.60000002384185791015625) : float4(9.395000457763671875, 6.078999996185302734375, 3.9319999217987060546875, 1.60000002384185791015625);
        tail = lower ? float4(1.14900004863739013671875, 0.4000000059604644775390625, 4.1630001068115234375, 8.520000457763671875) : float4(-0.0579999983310699462890625, 0.09399999678134918212890625, 4.0939998626708984375, 9.98499965667724609375);
        wall = lower ? float4(3.3399999141693115234375, 0.14699999988079071044921875, 0.101000003516674041748046875, 0.3959999978542327880859375) : float4(4.36999988555908203125, 1.1150000095367431640625, 0.630999982357025146484375, 0.402000010013580322265625);
        lip = lower ? float4(-8.57499980926513671875, 29.965000152587890625, 1.1770000457763671875, 9.76200008392333984375) : float4(-10.8570003509521484375, 29.2049999237060546875, 0.99500000476837158203125, 9.48600006103515625);
        tilt = lower ? 1.30700004100799560546875 : 1.73899996280670166015625;
    }
    else
    {
        face = lower ? float4(3.9479999542236328125, 4.414000034332275390625, 3.7409999370574951171875, 3.2209999561309814453125) : float4(3.64400005340576171875, 3.67199993133544921875, 1.89900004863739013671875, 1.00199997425079345703125);
        tail = lower ? float4(2.1889998912811279296875, 0.4000000059604644775390625, 0.3910000026226043701171875, 13.6210002899169921875) : float4(0.20200000703334808349609375, -0.0199999995529651641845703125, 4.671000003814697265625, 9.90799999237060546875);
        wall = lower ? float4(0.92299997806549072265625, -0.670000016689300537109375, -0.685000002384185791015625, 0.453000009059906005859375) : float4(3.7200000286102294921875, 2.617000102996826171875, 0.50199997425079345703125, 0.4040000140666961669921875);
        lip = lower ? float4(0.2730000019073486328125, 2.4690001010894775390625, 3.927999973297119140625, 7.153999805450439453125) : float4(-0.240999996662139892578125, 2.065000057220458984375, 3.651999950408935546875, 8.25800037384033203125);
        tilt = lower ? 0.931999981403350830078125 : (-0.1319999992847442626953125);
    }
    float4 a = fast::clamp((float4(v) - float4(1.5, 2.5, 3.5, 6.5)) / float4(1.0, 1.0, 3.0, 1.25), float4(0.0), float4(1.0));
    float center = (face.x + dot(a, float4(face.yzw, tail.x) - face)) + ((tail.y - tail.x) * fast::clamp((v - 7.75) / 3.75, 0.0, 1.0));
    float3 b = fast::clamp((float3(v) - float3(1.5, 3.5, 7.5)) / float3(2.0, 4.0, 4.0), float3(0.0), float3(1.0));
    float rim = wall.x + dot(b, wall.yzw - wall.xyz);
    float along = smoothstep(tail.z, tail.w, u + (tilt * smoothstep(1.5, 6.5, v)));
    float light = mix(rim, center, along) + (mix(lip.x, lip.y, smoothstep(lip.z, lip.w, u)) * (1.0 - smoothstep(0.5, 1.5, v)));
    float4 edge = dark ? float4(-1.19299995899200439453125, 1.7400000095367431640625, 0.1599999964237213134765625, -0.36000001430511474609375) : float4(-0.1410000026226043701171875, 0.301999986171722412109375, 0.11900000274181365966796875, -0.157000005245208740234375);
    float _1713;
    if (dark)
    {
        _1713 = mix(0.864000022411346435546875, -2.13700008392333984375, side);
    }
    else
    {
        _1713 = mix(2.8090000152587890625, -3.23799991607666015625, side);
    }
    float normal = _1713;
    light += ((normal * fast::max(0.0, 1.0 - (4.0 * d))) * fast::max(0.0, d + 0.5));
    float front = 1.0 - smoothstep(1.5, 3.5, v);
    float back = smoothstep(2.0, 4.0, v) * (1.0 - smoothstep(4.0, 7.0, v));
    light += (((edge.x * front) * (1.0 - smoothstep(1.5, 4.0, u))) + ((edge.y * back) * (1.0 - smoothstep(0.0, 3.2999999523162841796875, u))));
    light += (((edge.z * (1.0 - smoothstep(1.0, 4.0, v))) * (1.0 - smoothstep(3.0, 6.0, u))) * (1.0 - smoothstep(-0.699999988079071044921875, -0.25, d)));
    light += (((edge.w * smoothstep(4.900000095367431640625, 6.400000095367431640625, v)) * (1.0 - smoothstep(6.400000095367431640625, 7.69999980926513671875, v))) * (1.0 - smoothstep(2.400000095367431640625, 6.0, u)));
    return light / 255.0;
}

static inline __attribute__((always_inline))
float dimLight(thread const float& loss)
{
    return powr(fast::max(0.0, 1.0 - loss), 0.4545454680919647216796875);
}

static inline __attribute__((always_inline))
float3 mirrorPatch(thread const float2& p, thread const float2& across, thread const float& level0, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    float2 param = p;
    float param_1 = level0;
    float2 param_2 = p + across;
    float param_3 = level0;
    float2 param_4 = p - across;
    float param_5 = level0;
    return (frostTap(param, param_1, _118, sheet, linearClamp) * 0.4000000059604644775390625) + ((frostTap(param_2, param_3, _118, sheet, linearClamp) + frostTap(param_4, param_5, _118, sheet, linearClamp)) * 0.300000011920928955078125);
}

static inline __attribute__((always_inline))
float3 mirrorRim(thread float3& glass, thread const float2& p, thread const float2& dir, thread const float& d, thread const float& radius, thread const float& rim, thread const float& size, thread const float& clear, constant Filter& _118, texture2d<float> sheet, sampler linearClamp)
{
    float4 surface = _118.params[22];
    float reach = surface.w;
    if ((reach <= 0.0) || (clear <= 0.0))
    {
        return glass;
    }
    float into = fast::clamp((-d) / (0.579999983310699462890625 * fast::max(1.0, fast::min(radius, reach))), 0.0, 1.0);
    if (into >= 1.0)
    {
        return glass;
    }
    float look = reach * (1.0 - into);
    float level0 = fast::clamp(log2(fast::max(1.0, (reach * 0.25) * fast::min(_118.params[0].z, _118.params[0].w))), 0.0, _118.params[2].w);
    float2 rimAt = p - (dir * d);
    float2 across = (float2(-dir.y, dir.x) * reach) * 0.699999988079071044921875;
    float3 seen = float3(0.0);
    float3 under = float3(0.0);
    float _1255;
    for (int i = 0; i < 3; i++)
    {
        float ahead = look * (0.4000000059604644775390625 + (0.300000011920928955078125 * float(i)));
        if (i == 0)
        {
            _1255 = 0.25;
        }
        else
        {
            _1255 = (i == 1) ? 0.3499999940395355224609375 : 0.4000000059604644775390625;
        }
        float weight = _1255;
        float2 param = rimAt + (dir * ahead);
        float2 param_1 = across;
        float param_2 = level0;
        seen += (mirrorPatch(param, param_1, param_2, _118, sheet, linearClamp) * weight);
        float2 param_3 = rimAt - (dir * fast::min(ahead, radius));
        float2 param_4 = across;
        float param_5 = level0;
        under += (mirrorPatch(param_3, param_4, param_5, _118, sheet, linearClamp) * weight);
    }
    float3 delta = abs(under - surface.xyz);
    under = mix(surface.xyz, under, float3(smoothstep(0.07999999821186065673828125, 0.23999999463558197021484375, fast::max(fast::max(delta.x, delta.y), delta.z))));
    float3 difference = (seen - under) * 1.7999999523162841796875;
    float amount = fast::max(fast::max(abs(difference.x), abs(difference.y)), abs(difference.z));
    float3 hue = difference / float3(fast::max(amount, 9.9999997473787516355514526367188e-05));
    float band = ((1.0 - into) * 0.699999988079071044921875) * smoothstep(0.0, size * 1.7999999523162841796875, -d);
    float strength = (clear * fast::max(rim, band)) * amount;
    glass *= (float3(1.0) - ((fast::max(-hue, float3(0.0)) * strength) * 0.64999997615814208984375));
    return glass + (fast::max(fast::clamp(under + hue, float3(0.0), float3(1.0)) - glass, float3(0.0)) * strength);
}

fragment main0_out main0(constant Filter& _118 [[buffer(0)]], texture2d<float> sheet [[texture(0)]], sampler linearClamp [[sampler(0)]], float4 gl_FragCoord [[position]])
{
    main0_out out = {};
    float2 px = gl_FragCoord.xy;
    float2 p = ((px - _118.params[1].xy) / _118.params[0].zw) - _118.params[4].xy;
    if (_118.params[4].z == (-2.0))
    {
        float2 param = p;
        out.outputColor = toastHead(param, _118, sheet, linearClamp);
        return out;
    }
    if (_118.params[4].z == (-1.0))
    {
        float2 param_1 = p;
        out.outputColor = gatherPage(param_1, _118, sheet, linearClamp);
        return out;
    }
    float2 halfSize = _118.params[4].zw;
    float2 n = p / halfSize;
    float unit = _118.params[7].x;
    float aa = 1.0 / fast::min(_118.params[0].z, _118.params[0].w);
    float2 param_2 = p;
    float mine = ownShape(param_2, _118);
    float d = mine;
    float cover = 1.0;
    float share = 1.0;
    float nearbyGlow = 0.0;
    float bevel = _118.params[14].x;
    float4 tint = _118.params[6];
    if (_118.params[23].y > 0.0)
    {
        float total = 1.0;
        float colors = 1.0;
        bool clearBody = tint.w < 1.0;
        float _1952;
        float _2004;
        for (int i = 0; i < 4; i++)
        {
            if (float(i) >= _118.params[23].y)
            {
                break;
            }
            int param_3 = i;
            float2 param_4 = p;
            float other = neighbor(param_3, param_4, _118);
            float4 peer = _118.params[25 + (3 * i)];
            float k = abs(peer.y);
            float param_5 = d;
            float param_6 = other;
            float param_7 = k;
            d = unite(param_5, param_6, param_7);
            float side = mine - other;
            share = fast::min(share, fast::clamp(0.5 - (side / (4.0 * aa)), 0.0, 1.0));
            if (peer.y > 0.0)
            {
                _1952 = step(side, 4.0 + (2.0 * aa));
            }
            else
            {
                _1952 = 1.0 - smoothstep(-4.0, 4.0, side);
            }
            cover *= _1952;
            float t = fast::clamp(0.5 + (side / k), 0.0, 1.0);
            float w = t / fast::max(1.0 - t, 9.9999997473787516355514526367188e-05);
            total += w;
            bevel += (w * peer.z);
            float4 pigment = _118.params[26 + (3 * i)];
            if (clearBody != (pigment.w < 1.0))
            {
                if (clearBody)
                {
                    _2004 = fast::min(1.0, 2.0 * t);
                }
                else
                {
                    _2004 = 0.0;
                }
                t = _2004;
                w = t / fast::max(1.0 - t, 9.9999997473787516355514526367188e-05);
            }
            tint += (pigment * w);
            colors += w;
            nearbyGlow += (peer.w * exp((-fast::max(0.0, -side)) / fast::max(halfSize.y, 0.5)));
        }
        tint /= float4(colors);
        bevel /= total;
    }
    float mask = 1.0 - smoothstep(-aa, aa, d);
    float4 shadow = _118.params[15];
    bool command = shadow.w < 0.0;
    float coat = fast::clamp((-1.0) - shadow.w, 0.0, 0.75);
    float vertical = 0.07999999821186065673828125 + (smoothstep(-0.100000001490116119384765625, 0.89999997615814208984375, n.y) * 0.920000016689300537109375);
    float fall = mix(smoothstep((-4.0) * unit, 14.0 * unit, d), 1.0, fast::max(0.0, shadow.w));
    float shade = 0.0;
    if ((shadow.x > 0.0) && (fall > 0.0))
    {
        float2 param_8 = p - float2(0.0, shadow.z);
        float contact = shape(param_8, _118);
        float2 param_9 = p - float2(0.0, shadow.z * 1.60000002384185791015625);
        float ambient = shape(param_9, _118);
        shade = fast::min(0.85000002384185791015625, ((shadow.x * vertical) * fall) * ((2.0 - smoothstep((-6.0) * unit, shadow.y, contact)) - smoothstep((-10.0) * unit, 1.5 * shadow.y, ambient)));
    }
    float4 outside = float4(0.0, 0.0, 0.0, 1.0 - powr(1.0 - shade, 0.4545454680919647216796875));
    float2 inset = (halfSize - abs(p)) * (12.0 / halfSize.y);
    float side_1 = 0.0;
    float edgeDistance = d / aa;
    float lift = fast::clamp(((halfSize.y / fast::max(60.0 * unit, 0.001000000047497451305389404296875)) - 1.0) * 25.0, 0.0, 1.0);
    if (command)
    {
        bool dark = tint.x > 0.5;
        float2 curve = fast::max(float2(0.0), float2(6.0) - inset);
        side_1 = curve.x / fast::max(0.001000000047497451305389404296875, length(curve));
        float diagonal = (4.0 * side_1) * (1.0 - side_1);
        float4 profile = dark ? float4(1.28219997882843017578125, 0.445800006389617919921875, 0.563899993896484375, 0.063699997961521148681640625) : float4(1.2007999420166015625, 0.011500000022351741790771484375, 0.104299999773502349853515625, 0.104999996721744537353515625);
        float distanceToEdge = ((edgeDistance - profile.y) + (profile.z * side_1)) - (profile.w * diagonal);
        mask = fast::clamp(0.5 - (distanceToEdge * profile.x), 0.0, 1.0);
        mask -= ((((dark ? 0.63510000705718994140625 : 0.2285999953746795654296875) * mask) * (1.0 - mask)) * ((2.0 * mask) - 1.0));
        float y = fast::clamp(inset.y / 12.0, 0.0, 1.0);
        float wall = y * (2.0 - y);
        float _2259;
        if (dark)
        {
            _2259 = 0.106200002133846282958984375 + (0.09849999845027923583984375 * wall);
        }
        else
        {
            _2259 = 0.0967999994754791259765625 + (0.087399996817111968994140625 * wall);
        }
        float alpha = _2259;
        if (p.y > 0.0)
        {
            alpha += (dark ? 0.0078999996185302734375 : 0.01070000045001506805419921875);
        }
        float2 phase = ((fract(px * 0.5) - float2(0.5)) * sign(p)) * 4.0;
        float band = smoothstep(0.039999999105930328369140625, 0.36000001430511474609375, edgeDistance) * (1.0 - smoothstep(0.5299999713897705078125, 0.980000019073486328125, edgeDistance));
        float incidence = 1.0 - smoothstep(0.25, 0.5099999904632568359375, edgeDistance);
        float scatter = (((-phase.x) + (phase.y * 0.62000000476837158203125)) + (1.2000000476837158203125 * (1.0 - incidence))) + (1.2999999523162841796875 * (side_1 - 0.699999988079071044921875));
        if (dark)
        {
            scatter -= ((1.84000003337860107421875 * incidence) * phase.x);
        }
        alpha -= (((fast::min(1.0, aa) * band) * scatter) * (dark ? 0.03599999845027923583984375 : 0.0040000001899898052215576171875));
        float lineWidth = (dark ? 1.4351999759674072265625 : 1.15830004215240478515625) / aa;
        float edgeAA = dark ? 0.379599988460540771484375 : 0.438499987125396728515625;
        outside.w = fast::max(outside.w, alpha * (1.0 - smoothstep(lineWidth - edgeAA, lineWidth + edgeAA, edgeDistance)));
        float verticalEdge = smoothstep(0.0, 1.0, side_1);
        if (dark)
        {
            mask *= fast::clamp(0.5 + (inset.y / aa), 0.0, 1.0);
            outside.w = mix(outside.w, (0.680000007152557373046875 * verticalEdge) * (1.0 - smoothstep(0.550000011920928955078125, 1.4500000476837158203125, edgeDistance)), smoothstep(0.0, 0.430000007152557373046875, (-fast::min(inset.x, inset.y)) / aa));
        }
        else
        {
            outside.w += ((((0.093000002205371856689453125 * verticalEdge) - 0.014999999664723873138427734375) * smoothstep(0.0, 0.449999988079071044921875, (-fast::min(inset.x, inset.y)) / aa)) * (1.0 - smoothstep(0.550000011920928955078125, 1.4500000476837158203125, edgeDistance)));
            float graze = smoothstep(0.4799999892711639404296875, 1.2400000095367431640625, edgeDistance);
            outside.w *= (1.0 - (mix(0.660000026226043701171875, 0.23999999463558197021484375, verticalEdge) * smoothstep(0.0, 0.62000000476837158203125, lift)));
            outside.w *= (1.0 - ((0.89999997615814208984375 * graze) * lift));
        }
    }
    float4 glint = _118.params[19];
    float2 radial = (p - glint.xy) / float2(fast::max(glint.z, 1.0));
    float glow = (glint.w * exp(-dot(radial, radial))) + nearbyGlow;
    bool _2492 = glow > 0.0;
    bool _2498;
    if (_2492)
    {
        _2498 = _118.params[23].x > 0.0;
    }
    else
    {
        _2498 = _2492;
    }
    if (_2498)
    {
        float3 page = _118.params[22].xyz;
        float halo = (glow * _118.params[23].x) * exp((-fast::max(0.0, d)) / fast::max(unit * 28.0, 0.5));
        halo *= (1.0 - smoothstep(26.0 * unit, 55.0 * unit, d));
        float lum = fast::max(dot(page, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)), 9.9999997473787516355514526367188e-05);
        float gain = (powr(lum, 1.0 / (1.0 + halo)) / lum) - 1.0;
        float peak = fast::max(page.x, fast::max(page.y, page.z));
        float alpha_1 = fast::clamp((gain * peak) / fast::max(0.001000000047497451305389404296875, 1.0 - peak), 0.0, 1.0);
        outside = (outside * (1.0 - alpha_1)) + float4(page * (alpha_1 / fast::max(peak, 0.001000000047497451305389404296875)), alpha_1);
    }
    float opacity = _118.params[2].x * _118.params[7].z;
    outside *= share;
    if (coat > 0.0)
    {
        float edge = length(fast::max(float2(0.0), float2(6.0) - inset)) - 6.0;
        float slope = 1.0 - (0.36000001430511474609375 * fast::min(1.0, (4.80000019073486328125 * side_1) * (1.0 - side_1)));
        coat *= fast::clamp(0.5 - ((slope * edge) / aa), 0.0, 1.0);
    }
    bool _2621 = cover <= 0.0;
    bool _2630;
    if (!_2621)
    {
        _2630 = (mask <= 0.0) && (coat <= 0.0);
    }
    else
    {
        _2630 = _2621;
    }
    if (_2630)
    {
        out.outputColor = (outside * opacity) * (1.0 - mask);
        return out;
    }
    float e = fast::max(0.100000001490116119384765625, 1.25 * unit);
    float2 param_10 = p + float2(e, 0.0);
    float2 param_11 = p + float2(0.0, e);
    float2 dir = fast::normalize((float2(shape(param_10, _118), shape(param_11, _118)) - float2(d)) + float2(9.9999999747524270787835121154785e-07));
    float4 optical = _118.params[14];
    int extra = int(fast::max(0.0, -_118.params[23].w));
    float4 _2676;
    if (extra > 0)
    {
        _2676 = _118.params[extra + 1];
    }
    else
    {
        _2676 = float4(1.0);
    }
    float4 lighting = _2676;
    float4 _2689;
    if (extra > 0)
    {
        _2689 = _118.params[extra + 2];
    }
    else
    {
        _2689 = float4(1.0, 10.0, 0.3499999940395355224609375, 2.2000000476837158203125);
    }
    float4 tuning = _2689;
    float t_1 = powr(fast::clamp((-d) / bevel, 0.0, 1.0), 0.71428573131561279296875);
    float thickness = sqrt(fast::max(0.0, t_1 * (2.0 - t_1)));
    float edge_1 = 1.0 - smoothstep(0.0, bevel * _118.params[20].x, -d);
    bool bezel = _118.params[18].z < 0.0;
    float2 bend;
    if (bezel)
    {
        float width = -_118.params[18].z;
        float depth = fast::clamp((-d) / width, 0.0, 1.0);
        float pull = optical.y * (1.0 - sqrt(depth * (2.0 - depth)));
        float2 param_12 = p;
        float2 param_13 = halfSize;
        float param_14 = width;
        float param_15 = e;
        bend = (-fieldNormal(param_12, param_13, param_14, param_15, _118)) * pull;
    }
    else
    {
        if (_118.params[18].z > 0.0)
        {
            float depth_1 = fast::max(fast::min(halfSize.x, halfSize.y) * _118.params[20].x, 0.00999999977648258209228515625);
            float ring = powr(fast::clamp(1.0 - (abs(d) / depth_1), 0.0, 1.0), _118.params[20].y);
            float2 view = _118.params[0].xy / _118.params[0].zw;
            bend = ((((-p) / float2(fast::max(length(p), 0.00999999977648258209228515625))) * ring) * _118.params[18].z) * view;
            edge_1 = ring;
        }
        else
        {
            float2 way = dir;
            bool _2821 = extra > 0;
            bool _2831;
            if (_2821)
            {
                _2831 = (bevel * _118.params[20].x) > _118.params[5].x;
            }
            else
            {
                _2831 = _2821;
            }
            bool _2837;
            if (_2831)
            {
                _2837 = _118.params[7].w == 0.0;
            }
            else
            {
                _2837 = _2831;
            }
            bool _2843;
            if (_2837)
            {
                _2843 = _118.params[8].z == 0.0;
            }
            else
            {
                _2843 = _2837;
            }
            if (_2843)
            {
                float2 param_16 = p;
                float2 param_17 = halfSize;
                float param_18 = bevel * _118.params[20].x;
                float param_19 = e;
                way = fieldNormal(param_16, param_17, param_18, param_19, _118);
            }
            bend = ((-way) * optical.y) * powr(edge_1, _118.params[20].y);
        }
    }
    float _2870;
    if (bezel)
    {
        _2870 = optical.z;
    }
    else
    {
        _2870 = 1.0 + (optical.z * thickness);
    }
    float zoom = _2870;
    float2 at = (p / float2(zoom)) + float2(_118.params[18].w, 0.0);
    float3 glass = float3(0.0);
    float4 surface = _118.params[16];
    bool thumb = _118.params[20].w < 0.0;
    float3 _2902;
    if (thumb)
    {
        _2902 = mix(float3(1.0), float3(0.91372549533843994140625, 0.9215686321258544921875, 0.93725490570068359375), float3(powr(1.0 - thickness, 1.60000002384185791015625)));
    }
    else
    {
        _2902 = tint.xyz;
    }
    float3 pigment_1 = _2902;
    if (tint.w >= 1.0)
    {
        float3 _2925;
        if (thumb)
        {
            _2925 = pigment_1;
        }
        else
        {
            float2 param_20 = p;
            _2925 = mix(tint.xyz, readPage(param_20, _118, sheet, linearClamp), float3(edge_1 * 0.100000001490116119384765625));
        }
        glass = _2925;
    }
    else
    {
        if (bezel)
        {
            float2 param_21 = at + bend;
            float2 param_22 = ((-bend) * _118.params[20].z) * 0.20000000298023223876953125;
            float param_23 = optical.w;
            float param_24 = 1.0 / aa;
            glass = readBezel(param_21, param_22, param_23, param_24, _118, sheet, linearClamp);
            glass = mix(float3(dot(glass, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875))), glass, float3(surface.w));
        }
        else
        {
            float rimBlur = powr(edge_1, 1.2999999523162841796875);
            float sigma = optical.w * mix(1.0, surface.z, rimBlur);
            if (sigma > 0.0)
            {
                float2 param_25 = at + bend;
                float param_26 = sigma;
                glass = frost(param_25, param_26, _118, sheet, linearClamp);
            }
            bool _2994 = sigma <= 0.0;
            bool _3001;
            if (!_2994)
            {
                _3001 = surface.y < 1.0;
            }
            else
            {
                _3001 = _2994;
            }
            if (_3001)
            {
                float _3008;
                if (_118.params[18].z > 0.0)
                {
                    _3008 = 0.0;
                }
                else
                {
                    _3008 = mix(tuning.z, tuning.w, rimBlur);
                }
                float lod = _3008 + log2(fast::max(0.001000000047497451305389404296875, unit / (2.269999980926513671875 * aa)));
                lod = fast::clamp(lod, 0.0, _118.params[2].w);
                float2 param_27 = at + bend;
                float param_28 = lod;
                float3 clear = frostTap(param_27, param_28, _118, sheet, linearClamp);
                bool _3040 = edge_1 > 0.001000000047497451305389404296875;
                bool _3046;
                if (_3040)
                {
                    _3046 = _118.params[20].z > 0.0;
                }
                else
                {
                    _3046 = _3040;
                }
                if (_3046)
                {
                    float2 split = (bend * _118.params[20].z) * 0.3499999940395355224609375;
                    float2 param_29 = (at + bend) + split;
                    float param_30 = lod;
                    clear.x = frostTap(param_29, param_30, _118, sheet, linearClamp).x;
                    float2 param_31 = (at + bend) - split;
                    float param_32 = lod;
                    clear.z = frostTap(param_31, param_32, _118, sheet, linearClamp).z;
                }
                float3 _3079;
                if (sigma > 0.0)
                {
                    _3079 = mix(clear, glass, float3(surface.y));
                }
                else
                {
                    _3079 = clear;
                }
                glass = _3079;
            }
            glass = mix(float3(dot(glass, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875))), glass, float3(surface.w));
        }
    }
    if (command)
    {
        float3 color = mix(glass, tint.xyz, float3(tint.w));
        if (glow > 0.0)
        {
            float value = fast::max(dot(color, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)), 9.9999997473787516355514526367188e-05);
            color *= (powr(value, 1.0 / (1.0 + glow)) / value);
        }
        float2 param_33 = inset;
        bool param_34 = p.y > 0.0;
        bool param_35 = tint.x > 0.5;
        float param_36 = edgeDistance;
        float param_37 = side_1;
        float reflected = commandReflection(param_33, param_34, param_35, param_36, param_37);
        if (tint.x > 0.5)
        {
            float high = smoothstep(0.0, 0.5299999713897705078125, lift) * smoothstep(0.0, 0.5, glint.w);
            float lip = 1.0 - smoothstep(1.0, 1.5, inset.y);
            reflected -= (((0.0470588244497776031494140625 * high) * lip) * smoothstep(1.5, 6.0, inset.x));
            float turn = 1.0 - smoothstep(0.3499999940395355224609375, 1.33000004291534423828125, abs((inset.x + inset.y) - 5.0));
            reflected += ((((((turn * 4.0) - 1.2200000286102294921875) * (1.0 - smoothstep(1.5, 2.599999904632568359375, fast::min(inset.x, inset.y)))) * smoothstep(0.5, 1.5, fast::min(inset.x, inset.y))) * (1.0 - smoothstep(4.0, 6.0, fast::max(inset.x, inset.y)))) / 255.0);
        }
        bool _3215 = tint.x > 0.5;
        bool _3222;
        if (!_3215)
        {
            _3222 = p.y > 0.0;
        }
        else
        {
            _3222 = _3215;
        }
        float _3223;
        if (_3222)
        {
            _3223 = 0.0;
        }
        else
        {
            _3223 = ((smoothstep(2.2999999523162841796875, 3.5499999523162841796875, inset.x) * (1.0 - smoothstep(5.0, 7.0, inset.x))) * smoothstep(2.5, 3.5, inset.y)) * (1.0 - smoothstep(3.5, 6.0, inset.y));
        }
        float dispersion = _3223;
        color += float3(reflected, reflected - ((0.449999988079071044921875 * dispersion) / 255.0), reflected);
        if (coat > 0.0)
        {
            float3 under = glass * (1.0 - outside.w);
            float3 resolved = floor((color * 255.0) + float3(0.5)) / float3(255.0);
            float3 covered = (resolved * mask) + (((mix(under, resolved, float3(mask)) - tint.xyz) * coat) / float3(1.0 - coat));
            color = covered / float3(fast::max(9.9999997473787516355514526367188e-05, mask));
            float spill = (-fast::min(0.0, covered.x)) / fast::max(0.001000000047497451305389404296875, glass.x * (1.0 - mask));
            outside.w = fast::min(1.0, outside.w + spill);
        }
        out.outputColor = mix(outside, float4(fast::clamp(color, float3(0.0), float3(1.0)), 1.0), float4(mask * cover)) * opacity;
        return out;
    }
    float up = fast::max(0.0, -dir.y);
    float down = fast::max(0.0, dir.y);
    float right = fast::max(0.0, dir.x);
    float left = fast::max(0.0, -dir.x);
    float light = surface.x;
    float top = (((1.0 - smoothstep(-0.0500000007450580596923828125, 0.75, n.y)) * (1.0 - (n.x * 0.119999997317790985107421875))) * 0.180000007152557373046875) + 0.0199999995529651641845703125;
    float3 reflection = powr(fast::max(float3(0.0), float3(1.0) - (((float3(1.0, 1.0, 0.7200000286102294921875) * top) * light) * lighting.z)), float3(0.4545454680919647216796875));
    glass *= reflection;
    if (tint.w < 1.0)
    {
        glass = mix(glass, pigment_1, float3(tint.w));
    }
    float ratio = d / bevel;
    float inner = (0.100000001490116119384765625 * light) * lighting.y;
    float param_38 = ((inner * 2.2000000476837158203125) * smoothstep(-0.189999997615814208984375, -0.0240000002086162567138671875, ratio)) * (((up + (0.60000002384185791015625 * left)) + (0.300000011920928955078125 * right)) + (0.1500000059604644775390625 * down));
    glass *= dimLight(param_38);
    float param_39 = ((inner * 2.0) * smoothstep(-0.730000019073486328125, -0.12999999523162841796875, ratio)) * left;
    glass *= dimLight(param_39);
    float param_40 = (ratio + 0.449999988079071044921875) / 0.2599999904632568359375;
    float param_41 = ((inner * 1.5) * exp(-square(param_40))) * ((((0.89999997615814208984375 * right) + (0.5 * up)) + (0.4000000059604644775390625 * left)) + (0.300000011920928955078125 * down));
    glass *= dimLight(param_41);
    float rimSize = fast::max(aa * 1.10000002384185791015625, unit) * _118.params[18].y;
    float rim = 1.0 - smoothstep(0.0, rimSize * 1.60000002384185791015625, abs(d + (1.7999999523162841796875 * rimSize)));
    float param_42 = right;
    float param_43 = p.y / (30.0 * unit);
    float param_44 = down;
    float param_45 = left;
    float specular = (((square(param_42) * exp(-square(param_43))) * 0.89999997615814208984375) + (0.20000000298023223876953125 * square(param_44))) + (0.550000011920928955078125 * square(param_45));
    float front = dot(dir, float2(0.89999997615814208984375, 0.43599998950958251953125));
    float lean = 0.4000000059604644775390625;
    if (extra > 0)
    {
        if (tuning.y > 4.0)
        {
            lean = 0.0;
        }
        else
        {
            front = dot(dir, float2(cos(tuning.y), sin(tuning.y)));
        }
    }
    float param_46 = front;
    specular = mix(specular, square(param_46) * ((front > 0.0) ? 0.89999997615814208984375 : 0.550000011920928955078125), lean);
    float shine = ((_118.params[23].z * 0.550000011920928955078125) * specular) * rim;
    bool _3559 = extra > 0;
    bool _3565;
    if (_3559)
    {
        _3565 = _118.params[23].z > 0.0;
    }
    else
    {
        _3565 = _3559;
    }
    if (_3565)
    {
        shine += ((((0.0199999995529651641845703125 * lighting.x) * light) * powr(1.0 - thickness, 6.0)) * mix(right, fast::max(0.0, front), lean));
    }
    if (shine > 0.0)
    {
        float2 param_47 = p + (dir * ((10.0 * unit) - d));
        float3 bounce = readPage(param_47, _118, sheet, linearClamp);
        glass += (mix(float3(1.0), bounce, float3(0.4000000059604644775390625)) * shine);
    }
    if (_118.params[22].w > 0.0)
    {
        float3 param_48 = glass;
        float2 param_49 = p;
        float2 param_50 = dir;
        float param_51 = d;
        float param_52 = fast::min(halfSize.x, halfSize.y);
        float param_53 = rim;
        float param_54 = rimSize;
        float param_55 = tuning.x * (1.0 - tint.w);
        float3 _3637 = mirrorRim(param_48, param_49, param_50, param_51, param_52, param_53, param_54, param_55, _118, sheet, linearClamp);
        glass = _3637;
    }
    float warm = mix(smoothstep(-0.1500000059604644775390625, 1.0, n.y), down, smoothstep(-0.550000011920928955078125, -0.2199999988079071044921875, ratio));
    glass += ((((float3(0.05200000107288360595703125, 0.04783999919891357421875, 0.044720001518726348876953125) * light) * lighting.w) * warm) * smoothstep(0.7200000286102294921875, 0.980000019073486328125, thickness));
    if (glow > 0.0)
    {
        float value_1 = fast::max(dot(glass, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)), 9.9999997473787516355514526367188e-05);
        glass *= (powr(value_1, 1.0 / (1.0 + glow)) / value_1);
    }
    float4 press = _118.params[21];
    float white = fast::clamp(press.w * (1.0 - (length(p - press.xy) / fast::max(0.00999999977648258209228515625, press.z))), 0.0, 1.0);
    glass = mix(glass, float3(1.0), float3(white));
    if (_118.params[20].z < 0.0)
    {
        float interior = smoothstep(0.0, 18.0 * unit, -d);
        glass = mix(glass, fast::min(glass, _118.params[6].xyz * (-_118.params[20].z)), float3(interior));
    }
    float4 line = _118.params[17];
    glass = mix(glass, line.xyz, float3(line.w * smoothstep((-_118.params[18].x) - aa, (-_118.params[18].x) + aa, d)));
    if (extra > 0)
    {
        bool _3760 = _118.params[20].w > 0.0;
        bool _3766;
        if (_3760)
        {
            _3766 = tint.w < 1.0;
        }
        else
        {
            _3766 = _3760;
        }
        if (_3766)
        {
            float4 stroke = _118.params[extra];
            glass = mix(glass, stroke.xyz, float3(stroke.w * smoothstep((-_118.params[20].w) - aa, (-_118.params[20].w) + aa, d)));
        }
        bool _3799;
        if (bezel)
        {
            _3799 = _118.params[20].y > 0.0;
        }
        else
        {
            _3799 = bezel;
        }
        if (_3799)
        {
            float aim = abs(dir.x + dir.y);
            float across = fast::max(-d, 0.0) / (1.2200000286102294921875 * sqrt(fast::max(1.0, aim)));
            if (across < 1.0)
            {
                glass = mix(glass, float3(1.0), float3((_118.params[20].y * powr(fast::min(1.0, aim), 1.5)) * (1.0 - powr(across, 1.5))));
            }
        }
    }
    else
    {
        glass *= (1.0 - (_118.params[23].w * smoothstep((-0.100000001490116119384765625) - aa, (-0.100000001490116119384765625) + aa, d)));
    }
    out.outputColor = mix(outside, float4(fast::clamp(glass, float3(0.0), float3(1.0)), 1.0), float4(mask * cover)) * opacity;
    return out;
}
