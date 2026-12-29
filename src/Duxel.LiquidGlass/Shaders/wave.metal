// Generated from backdrop.glsl and wave.glsl by scripts/Build-MetalShaders.ps1.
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
float2 pageCoordinate(thread const float2& point, thread const float& level0, constant Filter& _85)
{
    float2 uv = (_85.params[1].xy + ((point + _85.params[4].xy) * _85.params[0].zw)) - _85.params[3].xy;
    float cell = exp2(ceil(level0));
    return fast::clamp(uv, float2(cell * 0.5), (floor(_85.params[3].zw / float2(cell)) - float2(0.5)) * cell) / _85.params[2].yz;
}

static inline __attribute__((always_inline))
float3 readPage(thread const float2& point, constant Filter& _85, texture2d<float> sheet, sampler linearClamp)
{
    float2 param = point;
    float param_1 = 0.0;
    return sheet.sample(linearClamp, pageCoordinate(param, param_1, _85), level(0.0)).xyz;
}

static inline __attribute__((always_inline))
float sq(thread const float& a)
{
    return a * a;
}

static inline __attribute__((always_inline))
float3 frostTap(thread const float2& point, thread const float& level0, constant Filter& _85, texture2d<float> sheet, sampler linearClamp)
{
    float2 param = point;
    float param_1 = level0;
    return sheet.sample(linearClamp, pageCoordinate(param, param_1, _85), level(level0)).xyz;
}

static inline __attribute__((always_inline))
float3 frost(thread const float2& at, thread const float& sigma, constant Filter& _85, texture2d<float> sheet, sampler linearClamp)
{
    if (sigma < 0.2599999904632568359375)
    {
        float2 param = at;
        return readPage(param, _85, sheet, linearClamp);
    }
    float pixels = sigma * fast::min(_85.params[0].z, _85.params[0].w);
    float level0 = fast::clamp(log2(fast::max(1.0, pixels * 0.87999999523162841796875)), 0.0, _85.params[2].w);
    float2 x = float2(1.2200000286102294921875 * sigma, 0.0);
    float2 y = x.yx;
    float2 param_1 = at;
    float param_2 = level0;
    float3 middle = frostTap(param_1, param_2, _85, sheet, linearClamp);
    float2 param_3 = at + x;
    float param_4 = level0;
    float2 param_5 = at - x;
    float param_6 = level0;
    float2 param_7 = at + y;
    float param_8 = level0;
    float2 param_9 = at - y;
    float param_10 = level0;
    float3 axis = ((frostTap(param_3, param_4, _85, sheet, linearClamp) + frostTap(param_5, param_6, _85, sheet, linearClamp)) + frostTap(param_7, param_8, _85, sheet, linearClamp)) + frostTap(param_9, param_10, _85, sheet, linearClamp);
    float2 param_11 = (at + x) + y;
    float param_12 = level0;
    float2 param_13 = (at - x) - y;
    float param_14 = level0;
    float2 param_15 = (at + x) - y;
    float param_16 = level0;
    float2 param_17 = (at - x) + y;
    float param_18 = level0;
    float3 corner = ((frostTap(param_11, param_12, _85, sheet, linearClamp) + frostTap(param_13, param_14, _85, sheet, linearClamp)) + frostTap(param_15, param_16, _85, sheet, linearClamp)) + frostTap(param_17, param_18, _85, sheet, linearClamp);
    return ((middle * 0.1599999964237213134765625) + (axis * 0.119999997317790985107421875)) + (corner * 0.0900000035762786865234375);
}

static inline __attribute__((always_inline))
float3 waveLayer(thread const float2& at, thread const float& radius, thread const float& scale, constant Filter& _85, texture2d<float> sheet, sampler linearClamp)
{
    float nearWidth = 7.0;
    float farWidth = fast::max(nearWidth + 0.001000000047497451305389404296875, _85.params[9].w);
    if (radius < 0.001000000047497451305389404296875)
    {
        float2 param = at;
        return readPage(param, _85, sheet, linearClamp);
    }
    float2 param_1 = at;
    float param_2 = nearWidth * scale;
    float3 soft = frost(param_1, param_2, _85, sheet, linearClamp);
    if (radius <= nearWidth)
    {
        float2 param_3 = at;
        return mix(readPage(param_3, _85, sheet, linearClamp), soft, float3(smoothstep(0.0, nearWidth, radius)));
    }
    float2 param_4 = at;
    float param_5 = farWidth * scale;
    return mix(soft, frost(param_4, param_5, _85, sheet, linearClamp), float3(smoothstep(nearWidth, farWidth, radius)));
}

static inline __attribute__((always_inline))
float3 waveLens(thread const float2& at, thread const float2& spread, thread const float& radius, thread const float& scale, constant Filter& _85, texture2d<float> sheet, sampler linearClamp)
{
    float2 param = at;
    float param_1 = radius;
    float param_2 = scale;
    float3 base = waveLayer(param, param_1, param_2, _85, sheet, linearClamp);
    if (dot(spread, spread) < 0.0625)
    {
        return base;
    }
    float2 delta = spread * scale;
    float2 param_3 = at - delta;
    float param_4 = radius;
    float param_5 = scale;
    float3 low = waveLayer(param_3, param_4, param_5, _85, sheet, linearClamp);
    float2 param_6 = at - (delta * 0.5);
    float param_7 = radius;
    float param_8 = scale;
    float3 lowMid = waveLayer(param_6, param_7, param_8, _85, sheet, linearClamp);
    float2 param_9 = at + (delta * 0.5);
    float param_10 = radius;
    float param_11 = scale;
    float3 highMid = waveLayer(param_9, param_10, param_11, _85, sheet, linearClamp);
    float2 param_12 = at + delta;
    float param_13 = radius;
    float param_14 = scale;
    float3 high = waveLayer(param_12, param_13, param_14, _85, sheet, linearClamp);
    return float3(dot(float3(low.x, lowMid.x, base.x), float3(0.57099997997283935546875, 0.342999994754791259765625, 0.086000002920627593994140625)), dot(float3(lowMid.y, base.y, highMid.y), float3(0.2060000002384185791015625, 0.587999999523162841796875, 0.2060000002384185791015625)), dot(float3(high.z, highMid.z, base.z), float3(0.57099997997283935546875, 0.342999994754791259765625, 0.086000002920627593994140625)));
}

static inline __attribute__((always_inline))
float3 srgb(thread const float3& lab)
{
    float3 v = float3x3(float3(1.0), float3(0.3963377773761749267578125, -0.105561353266239166259765625, -0.089484177529811859130859375), float3(0.21580375730991363525390625, -0.06385417282581329345703125, -1.2914855480194091796875)) * lab;
    v = fast::clamp(float3x3(float3(4.076741695404052734375, -1.26843798160552978515625, -0.0041960901580750942230224609375), float3(-3.30771160125732421875, 2.60975742340087890625, -0.70341861248016357421875), float3(0.2309699356555938720703125, -0.3413194119930267333984375, 1.7076146602630615234375)) * ((v * v) * v), float3(0.0), float3(1.0));
    return mix(v * 12.9200000762939453125, (powr(v, float3(0.4166666567325592041015625)) * 1.05499994754791259765625) - float3(0.054999999701976776123046875), step(float3(0.003130800090730190277099609375), v));
}

static inline __attribute__((always_inline))
float3 palette(thread const float& x, constant Filter& _85)
{
    float cycle = fract(x) * 7.0;
    int i = min(int(cycle), 6);
    float3 from = _85.params[12 + i].xyz;
    int _325;
    if (i == 6)
    {
        _325 = 12;
    }
    else
    {
        _325 = 13 + i;
    }
    float3 to = _85.params[_325].xyz;
    return mix(from, to, float3(smoothstep(0.0, 1.0, fract(cycle))));
}

static inline __attribute__((always_inline))
float4 bandInk(thread const float2& at, thread const float2& size, thread const float& d, thread const float& unit, thread const float& along, thread const float& t, thread const float& progress, thread float& gain, thread const float& bright, constant Filter& _85)
{
    float behind = fast::max(-d, 0.0);
    float tight = _85.params[23].y;
    float tones = _85.params[25].y;
    float alpha = _85.params[24].x;
    float edges = fast::min(fast::min(at.x, size.x - at.x), fast::min(at.y, size.y - at.y));
    float edgeSize = fast::max(_85.params[25].x, 1.0);
    float param = fast::max(0.0, edges) / edgeSize;
    float rim = step(0.5, _85.params[25].x) * exp(-sq(param));
    float wake = _85.params[28].w;
    float3 color;
    float opacity;
    if ((_85.params[12].w > 0.5) && (wake > 0.0))
    {
        float trail = 1.0 + (tones * ((sin(((along * 6.283185482025146484375) * 3.0) + (t * 0.60000002384185791015625)) * 0.180000007152557373046875) + (sin(((along * 6.283185482025146484375) * 7.0) - (t * 0.4000000059604644775390625)) * 0.07999999821186065673828125)));
        float depth = (behind * unit) / (wake * fast::max(0.0500000007450580596923828125, trail));
        float head = (fast::max(d, 0.0) * unit) / (wake * 0.300000011920928955078125);
        float3 param_1 = _85.params[14].xyz;
        float3 deep = srgb(param_1);
        float3 param_2 = _85.params[12].xyz;
        float3 vivid = srgb(param_2);
        float3 param_3 = _85.params[15].xyz;
        float3 pale = srgb(param_3);
        float3 param_4 = _85.params[13].xyz;
        float3 fill = srgb(param_4);
        float3 _541;
        if (depth < 0.070000000298023223876953125)
        {
            _541 = mix(pale, fill, float3(depth / 0.070000000298023223876953125));
        }
        else
        {
            float3 _554;
            if (depth < 0.2199999988079071044921875)
            {
                _554 = mix(fill, vivid, float3((depth - 0.070000000298023223876953125) / 0.1500000059604644775390625));
            }
            else
            {
                _554 = mix(vivid, deep, float3(fast::clamp((depth - 0.2199999988079071044921875) / 0.4000000059604644775390625, 0.0, 1.0)));
            }
            _541 = _554;
        }
        float3 current = _541;
        float _579;
        if (d <= 0.0)
        {
            _579 = fast::min(1.0, (0.89999997615814208984375 * exp((-depth) * 4.5)) + (0.3499999940395355224609375 * (1.0 - smoothstep(0.3499999940395355224609375, 1.0, depth))));
        }
        else
        {
            _579 = 0.0;
        }
        float body = _579;
        float _601;
        if (d > 0.0)
        {
            float param_5 = head;
            _601 = 0.449999988079071044921875 * exp((-1.60000002384185791015625) * sq(param_5));
        }
        else
        {
            _601 = 0.0;
        }
        float mist = _601;
        color = ((deep * 0.449999988079071044921875) * mist) + (current * body);
        opacity = body + mist;
        if (((_85.params[26].y > 0.0) && (depth < 1.0)) && (d <= 0.0))
        {
            float2 cell = floor(at / float2(16.0));
            uint seed = (uint(cell.x) * 1597334677u) + (uint(cell.y) * 3812015801u);
            seed = (seed ^ (seed >> 16u)) * 2246822519u;
            float h = float((seed ^ (seed >> 13u)) & 65535u) / 65535.0;
            float2 dotAt = ((cell + float2(0.20000000298023223876953125)) + (fract(float2(17.0, 71.0) * h) * 0.60000002384185791015625)) * 16.0;
            float spot = step(1.0 - (_85.params[26].y * 0.3499999940395355224609375), h) * (1.0 - smoothstep(0.5, 1.5, distance(at, dotAt)));
            spot *= ((0.5 + (0.5 * sin((t * 3.0) + (h * 40.0)))) * (1.0 - smoothstep(0.100000001490116119384765625, 1.0, depth)));
            color = mix(color, float3(1.0), float3(spot));
            opacity = mix(opacity, 1.0, spot);
        }
        float age = fast::clamp(behind / fast::max(0.20000000298023223876953125, _85.params[25].w), 0.0, 1.0);
        rim *= (smoothstep(0.0, 0.039999999105930328369140625, behind) * (1.0 - smoothstep(0.550000011920928955078125, 1.0, age)));
        float3 _747;
        if (age < 0.119999997317790985107421875)
        {
            _747 = mix(pale, fill, float3(age / 0.119999997317790985107421875));
        }
        else
        {
            float3 _759;
            if (age < 0.4000000059604644775390625)
            {
                _759 = mix(fill, vivid, float3((age - 0.119999997317790985107421875) / 0.2800000011920928955078125));
            }
            else
            {
                _759 = mix(vivid, deep, float3((age - 0.4000000059604644775390625) / 0.60000002384185791015625));
            }
            _747 = _759;
        }
        float3 edgeColor = _747;
        color = mix(color, mix(edgeColor, deep, float3(fast::clamp((edges / edgeSize) * 0.60000002384185791015625, 0.0, 1.0))), float3(rim));
        float param_6 = (d * unit) / fast::max(0.5, _85.params[25].z);
        float line = 0.85000002384185791015625 * exp(-sq(param_6));
        color = mix(color, mix(pale, float3(1.0), float3(0.60000002384185791015625)), float3(line));
        opacity = mix(mix(opacity, 1.0, rim), 1.0, line);
        gain *= fast::min(alpha, 1.0);
    }
    else
    {
        float body_1 = exp(((-d) * d) * tight);
        float slope = (((-2.0) * d) * tight) * body_1;
        float3 normal = fast::normalize(float3(0.0, (-slope) * 0.180000007152557373046875, 1.0));
        float blur = (4.0 * progress) * (1.0 - progress);
        float halo = (exp(((-d) * d) * 2.5) * 0.0500000007450580596923828125) * blur;
        float trail_1 = (smoothstep(0.0, 0.07999999821186065673828125, behind) * (1.0 - smoothstep(0.119999997317790985107421875, 0.64999997615814208984375, behind))) * 0.100000001490116119384765625;
        float intensity = fast::clamp((fast::max(trail_1, body_1) + (halo * (1.0 - body_1))) + (rim * smoothstep(0.0, 0.119999997317790985107421875, behind)), 0.0, 1.0);
        float y = 1.0 - (at.y / size.y);
        float h_1 = ((((normal.y * 0.07999999821186065673828125) + (y * 0.89999997615814208984375)) + (along * 0.1599999964237213134765625)) + (sin(((along * 12.0) + (y * 3.0)) + (t * 0.4000000059604644775390625)) * 0.014999999664723873138427734375)) + (t * 0.039999999105930328369140625);
        h_1 += (tones * (((d * 2.400000095367431640625) + (sin(((along * 6.283185482025146484375) * 2.0) + (t * 0.300000011920928955078125)) * 0.14000000059604644775390625)) + (sin(((along * 6.283185482025146484375) * 5.0) - (t * 0.2199999988079071044921875)) * 0.0599999986588954925537109375)));
        float delta = mix(0.180000007152557373046875, 0.0500000007450580596923828125, fast::clamp(tones, 0.0, 1.0));
        float param_7 = h_1;
        float param_8 = h_1 - delta;
        float param_9 = h_1 + delta;
        float3 param_10 = (palette(param_7, _85) * 0.5) + ((palette(param_8, _85) + palette(param_9, _85)) * 0.25);
        float3 paint = srgb(param_10);
        float3 halfVector = float3(0.16553783416748046875, 0.26013088226318359375, 0.95127761363983154296875);
        float fresnel = powr(1.0 - fast::clamp(normal.z, 0.0, 1.0), 3.0);
        float light = powr(fast::clamp(dot(normal, halfVector), 0.0, 1.0), 80.0);
        float entry = mix(0.20000000298023223876953125, 1.0, blur) * alpha;
        float high = (body_1 * entry) * _85.params[24].w;
        color = ((paint * intensity) * entry) + ((((paint * fresnel) * 0.550000011920928955078125) + (float3(light) * 1.10000002384185791015625)) * high);
        opacity = fast::min((intensity * entry) + (((fresnel * 0.4000000059604644775390625) + (light * 0.89999997615814208984375)) * high), 1.0);
    }
    return float4(color * bright, opacity) * gain;
}

static inline __attribute__((always_inline))
float arcPosition(thread const float2& p, thread const float2& size, thread const float2& gap)
{
    if (gap.x < gap.y)
    {
        float _1209;
        if (p.x >= 0.0)
        {
            _1209 = ((size.x * 0.5) + (size.y * 0.5)) + p.y;
        }
        else
        {
            _1209 = ((size.x * 1.5) + (size.y * 1.5)) - p.y;
        }
        return _1209;
    }
    float _1238;
    if (p.y < 0.0)
    {
        _1238 = p.x;
    }
    else
    {
        _1238 = (size.x + size.y) - p.x;
    }
    return _1238;
}

static inline __attribute__((always_inline))
float edgeBreadth(thread const float& arc, thread const float& perimeter, constant Filter& _85)
{
    float sum = 0.07999999821186065673828125;
    int _1268;
    for (int i = 0; i < 7; i++)
    {
        if (i < 3)
        {
            _1268 = 24 + i;
        }
        else
        {
            _1268 = (32 + i) - 3;
        }
        float3 peak = _85.params[_1268].xyz;
        float delta = arc - peak.x;
        delta -= (perimeter * floor((delta / perimeter) + 0.5));
        float param = delta / fast::max(peak.y, 0.001000000047497451305389404296875);
        sum += (peak.z * exp(-sq(param)));
    }
    return fast::max(0.039999999105930328369140625, mix(1.0, sum / 1.04980003833770751953125, _85.params[21].z));
}

fragment main0_out main0(constant Filter& _85 [[buffer(0)]], texture2d<float> sheet [[texture(0)]], sampler linearClamp [[sampler(0)]], float4 gl_FragCoord [[position]])
{
    main0_out out = {};
    float mode = _85.params[4].z;
    out.outputColor = float4(0.0);
    if (mode == 0.0)
    {
        return out;
    }
    float2 frag = gl_FragCoord.xy;
    float2 absolute = (frag - _85.params[1].xy) / _85.params[0].zw;
    float2 pixel = absolute - _85.params[4].xy;
    if (mode == 1.0)
    {
        float2 param = pixel;
        out.outputColor = float4(readPage(param, _85, sheet, linearClamp), 1.0);
        return out;
    }
    float k = _85.params[4].w;
    float2 raw = pixel / float2(k);
    float2 size = _85.params[5].xy;
    float side = _85.params[5].z;
    float time = _85.params[5].w;
    bool ring = side == 4.0;
    bool vertical = (side == 2.0) || (side == 3.0);
    bool band = _85.params[23].x > 0.0;
    float2 _1401;
    if (vertical)
    {
        _1401 = raw.yx;
    }
    else
    {
        _1401 = raw;
    }
    float2 q = _1401;
    float radius = _85.params[6].y;
    float stretch = _85.params[6].z;
    float turn = precise::atan2(q.y, q.x + 9.9999999747524270787835121154785e-07);
    float _1425;
    if (ring)
    {
        _1425 = 2.0 * turn;
    }
    else
    {
        _1425 = (q.x * stretch) * 0.0057999999262392520904541015625;
    }
    float phase = _1425;
    float bend = (0.62000000476837158203125 * sin(phase + (time * 1.10000002384185791015625))) + (0.37999999523162841796875 * sin(((phase * (ring ? 1.5 : 2.099999904632568359375)) - (time * 1.5)) + 1.7000000476837158203125));
    float2 within = float2(fast::max(0.0, (abs(q.x) * stretch) - _85.params[6].x), q.y);
    float len = fast::max(length(within), 0.001000000047497451305389404296875);
    float2 grad = (within * float2(stretch * sign(q.x), 1.0)) / float2(len);
    float mag = fast::max(0.001000000047497451305389404296875, length(grad));
    float2 _1495;
    if (vertical)
    {
        _1495 = grad.yx;
    }
    else
    {
        _1495 = grad;
    }
    float2 normal = _1495 / float2(mag);
    float d = ((len - radius) / mag) + (_85.params[6].w * bend);
    float energy = _85.params[7].y;
    float rim = _85.params[7].w;
    float light = _85.params[8].w;
    bool _1535;
    if (ring)
    {
        _1535 = _85.params[22].w > 0.0;
    }
    else
    {
        _1535 = ring;
    }
    bool _1541;
    if (_1535)
    {
        _1541 = _85.params[22].y > 0.0;
    }
    else
    {
        _1541 = _1535;
    }
    float _1542;
    if (_1541)
    {
        _1542 = smoothstep(_85.params[22].z * 0.89999997615814208984375, _85.params[22].z * 1.7999999523162841796875, length(raw));
    }
    else
    {
        _1542 = 1.0;
    }
    float held = _1542;
    float fade = _85.params[30].z;
    float progress = 1.0 - powr(fast::max(0.0, 1.0 - fade), 2.400000095367431640625);
    float zone = 60.0;
    float strength = _85.params[11].x;
    float glow = _85.params[7].z;
    float alongBand = 0.0;
    float _1579;
    if (vertical)
    {
        _1579 = size.x;
    }
    else
    {
        _1579 = size.y;
    }
    float unit = _1579;
    float gain = 1.0;
    if (band)
    {
        float2 uv = absolute / (size * k);
        float _1600;
        if (vertical)
        {
            _1600 = uv.y;
        }
        else
        {
            _1600 = uv.x;
        }
        float across = _1600;
        float _1611;
        if (vertical)
        {
            _1611 = _85.params[27].y / size.y;
        }
        else
        {
            _1611 = _85.params[27].x / size.x;
        }
        float midway = _1611;
        float x = 2.0 * (across - fast::clamp(midway, 0.0, 1.0));
        float cx = fast::clamp(x, -1.0, 1.0);
        float curve = _85.params[23].w;
        float _1643;
        if (vertical)
        {
            _1643 = size.y;
        }
        else
        {
            _1643 = size.x;
        }
        float shape = unit / _1643;
        float slope = (((curve * 4.0) * cx) * (1.0 - smoothstep(1.0, 1.5, abs(x)))) * shape;
        float _1667;
        if (vertical)
        {
            _1667 = uv.x;
        }
        else
        {
            _1667 = uv.y;
        }
        float axis = _1667;
        if ((side == 1.0) || (side == 3.0))
        {
            axis = 1.0 - axis;
        }
        bool _1688 = _85.params[28].w > 0.0;
        bool _1694;
        if (_1688)
        {
            _1694 = _85.params[12].w > 0.5;
        }
        else
        {
            _1694 = _1688;
        }
        bool colored = _1694;
        float _1697;
        if (colored)
        {
            _1697 = _85.params[25].w;
        }
        else
        {
            _1697 = sqrt(4.599999904632568359375 / _85.params[23].y);
        }
        float tail = fast::max(0.20000000298023223876953125, _1697);
        float start = ring ? 0.0 : (-0.20000000298023223876953125);
        float _1716;
        if (ring)
        {
            _1716 = (length(fast::max(_85.params[27].xy, size - _85.params[27].xy)) / unit) + tail;
        }
        else
        {
            _1716 = (1.0 + curve) + tail;
        }
        float end = _1716;
        progress = mix(_85.params[26].z, 1.0, progress);
        float pos = mix(start, end, progress);
        float _1750;
        if (ring)
        {
            _1750 = (length(raw) / unit) - pos;
        }
        else
        {
            _1750 = ((axis - pos) + ((curve * cx) * cx)) / sqrt(1.0 + (slope * slope));
        }
        float distanceAlong = _1750;
        d = unit * distanceAlong;
        float _1780;
        if (ring)
        {
            _1780 = turn / 6.283185482025146484375;
        }
        else
        {
            _1780 = across;
        }
        alongBand = _1780;
        float _1789;
        if (ring)
        {
            _1789 = 0.75;
        }
        else
        {
            _1789 = fast::max(0.75, ((0.5 * unit) * _85.params[23].z) / sqrt(_85.params[23].y));
        }
        zone = _1789;
        float _1806;
        if (colored)
        {
            _1806 = 1.0 - smoothstep(0.699999988079071044921875, 1.0, fade);
        }
        else
        {
            _1806 = powr(fast::max(0.0, 1.0 - fade), 1.2000000476837158203125);
        }
        gain = _1806;
        gain *= smoothstep(0.0, fast::max(0.001000000047497451305389404296875, _85.params[29].z), time);
        energy = 0.0;
    }
    bool _1836;
    if (!band)
    {
        _1836 = _85.params[8].z > 0.5;
    }
    else
    {
        _1836 = band;
    }
    float _1837;
    if (_1836)
    {
        _1837 = smoothstep(-zone, zone, d);
    }
    else
    {
        _1837 = 1.0;
    }
    float cover = _1837;
    if ((mode == 3.0) && (cover >= 1.0))
    {
        return out;
    }
    float lens = d / (_85.params[9].y * ((d > 0.0) ? 0.85000002384185791015625 : 1.5));
    float param_1 = lens;
    float2 push = (((normal * energy) * _85.params[9].x) * exp(-sq(param_1))) * held;
    float dist = fast::max(length(raw), 1.0);
    float2 gravity = ((raw / float2(dist)) * _85.params[7].x) * held;
    float2 sampleAt = (raw - push) + (gravity * exp((-dist) / 900.0));
    float2 split = (push - (gravity * exp((-dist) / 240.0))) * _85.params[9].z;
    float _1926;
    if (d > 0.0)
    {
        _1926 = _85.params[10].x;
    }
    else
    {
        _1926 = _85.params[10].y;
    }
    float param_2 = d / _1926;
    float haze = ((energy * _85.params[9].w) * exp(-sq(param_2))) * held;
    float leanAlpha = 0.0;
    bool _1949 = (_85.params[30].x > 0.0) || band;
    bool _1959;
    if (_1949)
    {
        _1959 = (absolute.y / k) > _85.params[27].z;
    }
    else
    {
        _1959 = _1949;
    }
    if (_1959)
    {
        float2 rel = (absolute / float2(k)) - _85.params[27].xy;
        float t = _85.params[30].w;
        float span = fast::max(_85.params[27].w, 0.001000000047497451305389404296875);
        float range = length(rel) / span;
        float _1985;
        if (band)
        {
            _1985 = _85.params[28].z;
        }
        else
        {
            _1985 = _85.params[29].y;
        }
        float duration = _1985;
        float param_3 = fast::max(0.0, 1.0 - (t / fast::max(duration, 0.001000000047497451305389404296875)));
        float easeOut = sq(param_3);
        float lean = _85.params[29].x * easeOut;
        leanAlpha = fast::clamp(lean, 0.0, 1.0);
        sampleAt += (((rel * lean) * 0.1599999964237213134765625) * exp((-range) / 0.449999988079071044921875));
        bool _2027;
        if (band)
        {
            _2027 = _85.params[28].y > 0.0;
        }
        else
        {
            _2027 = band;
        }
        bool _2034;
        if (_2027)
        {
            _2034 = t < _85.params[28].y;
        }
        else
        {
            _2034 = _2027;
        }
        if (_2034)
        {
            float stepTime = fast::clamp(t / _85.params[28].y, 0.0, 1.0);
            float wavefront = 1.0 - (0.920000016689300537109375 * powr(1.0 - stepTime, 2.400000095367431640625));
            float param_4 = (range - wavefront) * 26.0;
            float shape_1 = exp(-sq(param_4));
            float ripple = (_85.params[28].x * powr(1.0 - stepTime, 1.2000000476837158203125)) * smoothstep(0.0, fast::max(0.001000000047497451305389404296875, _85.params[29].z), t);
            sampleAt -= (((((rel / float2(fast::max(0.001000000047497451305389404296875, length(rel)))) * shape_1) * ripple) * span) * 0.05200000107288360595703125);
            haze += (((shape_1 * ripple) * span) * 0.032999999821186065673828125);
        }
    }
    if ((_85.params[31].z > 0.0) && (leanAlpha > 0.0))
    {
        float2 rel_1 = (absolute / float2(k)) - _85.params[31].xy;
        float2 halfSize = _85.params[31].zw;
        float r = fast::min(halfSize.x, halfSize.y);
        float2 withinAbs = (abs(rel_1) - halfSize) + float2(r);
        if ((length(fast::max(withinAbs, float2(0.0))) + fast::min(0.0, fast::max(withinAbs.x, withinAbs.y))) < r)
        {
            sampleAt = raw + (((rel_1 * _85.params[26].w) * 0.1599999964237213134765625) * leanAlpha);
            haze = 0.0;
            split = float2(0.0);
        }
    }
    float _2161;
    if (mode == 2.0)
    {
        _2161 = cover;
    }
    else
    {
        _2161 = smoothstep(0.0199999995529651641845703125, 0.60000002384185791015625, (length(sampleAt - raw) + haze) + length(split));
    }
    float own = _2161;
    float3 col = float3(0.0);
    if (own > 0.0)
    {
        float2 at = sampleAt * k;
        float3 _2189;
        if (band)
        {
            float2 param_5 = at;
            float param_6 = haze * k;
            _2189 = frost(param_5, param_6, _85, sheet, linearClamp);
        }
        else
        {
            float2 param_7 = at;
            float2 param_8 = split;
            float param_9 = haze;
            float param_10 = k;
            _2189 = waveLens(param_7, param_8, param_9, param_10, _85, sheet, linearClamp);
        }
        col = _2189;
        if (band)
        {
            col *= (1.0 - ((_85.params[26].x * leanAlpha) * smoothstep(0.100000001490116119384765625, 1.14999997615814208984375, length((absolute / float2(k)) - _85.params[27].xy) / fast::max(0.00999999977648258209228515625, _85.params[27].w))));
        }
    }
    if (mode == 3.0)
    {
        out.outputColor = float4(col * own, own);
        return out;
    }
    if (band)
    {
        float _2256;
        if (light > 0.5)
        {
            _2256 = _85.params[24].y;
        }
        else
        {
            _2256 = _85.params[24].z;
        }
        float bright = _2256;
        float open = 1.0;
        bool _2272;
        if (ring)
        {
            _2272 = _85.params[22].x > 0.0;
        }
        else
        {
            _2272 = ring;
        }
        bool _2278;
        if (_2272)
        {
            _2278 = _85.params[22].w > 0.0;
        }
        else
        {
            _2278 = _2272;
        }
        if (_2278)
        {
            float2 q0 = (abs(raw) - _85.params[22].xy) + float2(_85.params[22].z);
            float under = (length(fast::max(q0, float2(0.0))) + fast::min(fast::max(q0.x, q0.y), 0.0)) - _85.params[22].z;
            open = mix(smoothstep(-0.5, 0.5, under), 1.0, smoothstep(0.0, 0.2800000011920928955078125, progress));
        }
        float2 param_11 = absolute;
        float2 param_12 = size * k;
        float param_13 = d / unit;
        float param_14 = unit * k;
        float param_15 = alongBand;
        float param_16 = time;
        float param_17 = progress;
        float param_18 = gain * open;
        float param_19 = bright;
        float4 _2340 = bandInk(param_11, param_12, param_13, param_14, param_15, param_16, param_17, param_18, param_19, _85);
        float4 overlay = _2340;
        out.outputColor = overlay + (float4(col * own, own) * (1.0 - overlay.w));
        return out;
    }
    float2 center = (absolute / float2(k)) - (size * 0.5);
    float2 gap = (size * 0.5) - abs(center);
    float inset = fast::max(0.0, fast::min(gap.x, gap.y));
    float around = precise::atan2(center.y / size.y, (center.x / size.x) + 9.9999999747524270787835121154785e-07) / 6.283185482025146484375;
    float _2393;
    if (ring)
    {
        _2393 = turn / 6.283185482025146484375;
    }
    else
    {
        _2393 = q.x * 0.001359999994747340679168701171875;
    }
    float along = _2393;
    float _2406;
    if (ring)
    {
        _2406 = phase;
    }
    else
    {
        _2406 = along * 6.5;
    }
    float _2422;
    if (ring)
    {
        _2422 = phase * 0.5;
    }
    else
    {
        _2422 = along * 3.0;
    }
    float swell = 0.5 + ((0.5 * sin(_2406 + (time * 1.39999997615814208984375))) * cos((_2422 - (time * 0.699999988079071044921875)) + 1.2000000476837158203125));
    float tail_1 = _85.params[10].w * mix(0.60000002384185791015625, 1.2999999523162841796875, swell);
    float a = powr(fast::max(0.0, 1.0 + (d / tail_1)), 2.2999999523162841796875);
    if (d >= 0.0)
    {
        float s = fast::clamp(1.0 - (d / _85.params[10].z), 0.0, 1.0);
        a = ((s * s) * s) * ((s * ((s * 6.0) - 15.0)) + 10.0);
    }
    a = fast::clamp((((a * glow) * strength) * mix(0.60000002384185791015625, 1.0, exp((-inset) / 140.0))) * held, 0.0, 1.0);
    float edge = 0.0;
    float hair = 0.0;
    float pulse = 0.5;
    bool _2498 = rim > 0.0;
    bool _2518;
    if (_2498)
    {
        _2518 = inset < fast::max((_85.params[11].y * 2.2000000476837158203125) * (1.0 + (1.89999997615814208984375 * _85.params[21].z)), (_85.params[11].z * 0.5) + 0.75);
    }
    else
    {
        _2518 = _2498;
    }
    if (_2518)
    {
        float2 param_20 = center;
        float2 param_21 = size;
        float2 param_22 = gap;
        float arc = arcPosition(param_20, param_21, param_22);
        float perimeter = 2.0 * (size.x + size.y);
        float param_23 = arc;
        float param_24 = perimeter;
        float thickness = edgeBreadth(param_23, param_24, _85);
        float reach = 1.0 - smoothstep((-0.699999988079071044921875) * _85.params[10].z, 0.5 * _85.params[10].z, d);
        float bandWidth = fast::max(0.001000000047497451305389404296875, _85.params[11].y * thickness);
        pulse = 0.5 + (0.5 * sin((time * 3.400000095367431640625) - (((2.0 * arc) * 6.283185482025146484375) / perimeter)));
        float soft = fast::max(0.00999999977648258209228515625, _85.params[21].x);
        float param_25 = inset / bandWidth;
        edge = (((rim * reach) * exp(-sq(param_25))) * smoothstep(-soft, soft, d + ((radius - _85.params[8].x) / mag))) * mix(1.0, 0.699999988079071044921875 + (0.300000011920928955078125 * pulse), _85.params[21].y);
        if (_85.params[11].z > 0.0)
        {
            hair = ((((((1.0 - smoothstep(_85.params[11].z * 0.5, (_85.params[11].z * 0.5) + 0.75, inset)) * rim) * reach) * _85.params[11].w) * smoothstep(-soft, soft, d + ((radius - _85.params[8].y) / mag))) * mix(1.0, 0.550000011920928955078125 + (0.449999988079071044921875 * pulse), _85.params[21].y)) * mix(0.5, 1.0, smoothstep(0.100000001490116119384765625, 1.5, thickness));
        }
    }
    float film = 1.0 - ((1.0 - a) * (1.0 - edge));
    float total = 1.0 - ((1.0 - film) * (1.0 - hair));
    float4 outgoing = float4(col * own, own);
    if (total <= 0.0005000000237487256526947021484375)
    {
        out.outputColor = outgoing;
        return out;
    }
    float _2694;
    if (ring)
    {
        _2694 = 0.0;
    }
    else
    {
        _2694 = 0.0500000007450580596923828125 * sin((q.y * 0.0089999996125698089599609375) + time);
    }
    float flow = (((0.62000000476837158203125 + along) + (0.12999999523162841796875 * time)) + (d * 0.00150000001303851604461669921875)) + _2694;
    float param_26 = flow;
    float3 lab = palette(param_26, _85);
    float param_27 = (d - 30.0) / 50.0;
    lab = mix(lab, _85.params[19].xyz, float3(0.5 * exp(-sq(param_27))));
    float param_28 = (d + 84.0) / 72.0;
    lab = mix(lab, _85.params[20].xyz, float3(0.5 * exp(-sq(param_28))));
    float3 _2746 = lab;
    float2 _2748 = _2746.yz * 1.2200000286102294921875;
    lab.y = _2748.x;
    lab.z = _2748.y;
    float param_29 = (d + 8.0) / 26.0;
    lab = mix(lab, float3(0.9900000095367431640625, 0.0, 0.0), float3((0.699999988079071044921875 * (1.0 - light)) * exp(-sq(param_29))));
    float param_30 = (around + (time * (0.119999997317790985107421875 + (0.25 * _85.params[21].y)))) + (inset * 0.00120000005699694156646728515625);
    float3 lip = palette(param_30, _85);
    float3 _2785 = lip;
    float2 _2787 = _2785.yz * 1.10000002384185791015625;
    lip.y = _2787.x;
    lip.z = _2787.y;
    float3 param_31 = mix(lab, lip, float3(edge / ((edge + a) + 9.9999997473787516355514526367188e-05)));
    float3 body = srgb(param_31);
    float3 param_32 = lip;
    float3 line = mix(srgb(param_32), float3(1.0 - (0.949999988079071044921875 * light)), float3(_85.params[21].w * (0.5 + (0.5 * pulse))));
    float3 ink = ((body * film) * (1.0 - hair)) + (line * hair);
    float grain = ((fract(52.98291778564453125 * fract(dot(frag, float2(0.067110560834407806396484375, 0.005837149918079376220703125)))) - 0.5) * 2.0) / 255.0;
    float over = fast::clamp(total + grain, 0.0, 1.0);
    out.outputColor = float4(fast::clamp((ink / float3(total)) + float3(grain), float3(0.0), float3(1.0)) * over, over) + (outgoing * (1.0 - over));
    return out;
}
