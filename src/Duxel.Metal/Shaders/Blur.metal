// Generated from vector_blur.comp.spv by scripts/Build-MetalShaders.ps1.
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

struct Colors;
struct Words;

struct Parameters
{
    uint2 source;
    uint2 destination;
    uint width;
    uint height;
    uint mode;
    uint linearRgb;
    float2 deviation;
    uint radius;
    int left;
    int top;
    int right;
    int bottom;
};

struct Colors
{
    float4 data[1];
};

struct Words
{
    uint data[1];
};

constant uint3 gl_WorkGroupSize [[maybe_unused]] = uint3(8u, 8u, 1u);

static inline __attribute__((always_inline))
float4 pixel(thread const int2& point, constant Parameters& pc)
{
    bool _66 = any(point < int2(0));
    bool _89;
    if (!_66)
    {
        _89 = any(point >= int2(int(pc.width), int(pc.height)));
    }
    else
    {
        _89 = _66;
    }
    if (_89)
    {
        return float4(0.0);
    }
    return (reinterpret_cast<device Colors*>(as_type<ulong>(pc.source)))->data[(uint(point.y) * pc.width) + uint(point.x)];
}

static inline __attribute__((always_inline))
float linearChannel(thread const float& value)
{
    float _27;
    if (value <= 0.040449999272823333740234375)
    {
        _27 = value / 12.9200000762939453125;
    }
    else
    {
        _27 = powr((value + 0.054999999701976776123046875) / 1.05499994754791259765625, 2.400000095367431640625);
    }
    return _27;
}

static inline __attribute__((always_inline))
float srgbChannel(thread const float& value)
{
    float _47;
    if (value <= 0.003130800090730190277099609375)
    {
        _47 = value * 12.9200000762939453125;
    }
    else
    {
        _47 = (1.05499994754791259765625 * powr(value, 0.4166666567325592041015625)) - 0.054999999701976776123046875;
    }
    return _47;
}

kernel void main0(constant Parameters& pc [[buffer(0)]], uint3 gl_GlobalInvocationID [[thread_position_in_grid]], uint gl_LocalInvocationIndex [[thread_index_in_threadgroup]])
{
    threadgroup spvUnsafeArray<float, 2049> weights;
    threadgroup float total;
    uint2 point = gl_GlobalInvocationID.xy;
    uint index = (point.y * pc.width) + point.x;
    if (pc.mode == 1u)
    {
        float sigma = length(pc.deviation);
        uint count = pc.radius + 1u;
        float _176;
        for (uint i = gl_LocalInvocationIndex; i < count; i += 64u)
        {
            float offset = float(i);
            if (sigma == 0.0)
            {
                _176 = 1.0;
            }
            else
            {
                _176 = exp((((-0.5) * offset) * offset) / (sigma * sigma));
            }
            weights[i] = _176;
        }
        threadgroup_barrier(mem_flags::mem_threadgroup);
        if (gl_LocalInvocationIndex == 0u)
        {
            total = 0.0;
            for (uint i_1 = 0u; i_1 < count; i_1++)
            {
                total += (weights[i_1] * ((i_1 == 0u) ? 1.0 : 2.0));
            }
            for (uint i_2 = 0u; i_2 < count; i_2++)
            {
                weights[i_2] /= total;
            }
        }
        threadgroup_barrier(mem_flags::mem_threadgroup);
        bool _247 = point.x >= pc.width;
        bool _256;
        if (!_247)
        {
            _256 = point.y >= pc.height;
        }
        else
        {
            _256 = _247;
        }
        if (_256)
        {
            return;
        }
        float2 _264;
        if (sigma == 0.0)
        {
            _264 = float2(0.0);
        }
        else
        {
            _264 = pc.deviation / float2(sigma);
        }
        float2 direction = _264;
        float4 result = float4(0.0);
        bool _279 = direction.x == 0.0;
        bool _286;
        if (!_279)
        {
            _286 = direction.y == 0.0;
        }
        else
        {
            _286 = _279;
        }
        if (_286)
        {
            bool horizontal = direction.x != 0.0;
            uint _296;
            if (horizontal)
            {
                _296 = point.x;
            }
            else
            {
                _296 = point.y;
            }
            int coordinate = int(_296);
            uint _308;
            if (horizontal)
            {
                _308 = point.y;
            }
            else
            {
                _308 = point.x;
            }
            int crossAxis = int(_308);
            int _320;
            if (horizontal)
            {
                _320 = pc.left;
            }
            else
            {
                _320 = pc.top;
            }
            int first = _320;
            int _334;
            if (horizontal)
            {
                _334 = pc.right;
            }
            else
            {
                _334 = pc.bottom;
            }
            int last = _334 - 1;
            int _348;
            if (horizontal)
            {
                _348 = pc.top;
            }
            else
            {
                _348 = pc.left;
            }
            bool _357 = crossAxis < _348;
            bool _373;
            if (!_357)
            {
                int _363;
                if (horizontal)
                {
                    _363 = pc.bottom;
                }
                else
                {
                    _363 = pc.right;
                }
                _373 = crossAxis >= _363;
            }
            else
            {
                _373 = _357;
            }
            if (_373)
            {
                (reinterpret_cast<device Colors*>(as_type<ulong>(pc.destination)))->data[index] = result;
                return;
            }
            float _385;
            if (horizontal)
            {
                _385 = direction.x;
            }
            else
            {
                _385 = direction.y;
            }
            bool increasing = _385 >= 0.0;
            uint _397;
            if (horizontal)
            {
                _397 = 1u;
            }
            else
            {
                _397 = pc.width;
            }
            int stride = int(_397) * (increasing ? 1 : (-1));
            int _415;
            if (increasing)
            {
                _415 = first - coordinate;
            }
            else
            {
                _415 = coordinate - last;
            }
            int firstTap = max((-int(pc.radius)), _415);
            int _432;
            if (increasing)
            {
                _432 = last - coordinate;
            }
            else
            {
                _432 = coordinate - first;
            }
            int lastTap = min(int(pc.radius), _432);
            for (int k = firstTap; k <= lastTap; k++)
            {
                result += ((reinterpret_cast<device Colors*>(as_type<ulong>(pc.source)))->data[uint(int(index) + (stride * k))] * weights[abs(k)]);
            }
        }
        else
        {
            int _480 = -int(pc.radius);
            for (int k_1 = _480; k_1 <= int(pc.radius); k_1++)
            {
                float2 location = float2(point) + (direction * float(k_1));
                int2 first_1 = int2(floor(location));
                float2 fraction = fract(location);
                int2 param = first_1;
                int2 param_1 = first_1 + int2(1, 0);
                int2 param_2 = first_1 + int2(0, 1);
                int2 param_3 = first_1 + int2(1);
                float4 value = mix(mix(pixel(param, pc), pixel(param_1, pc), float4(fraction.x)), mix(pixel(param_2, pc), pixel(param_3, pc), float4(fraction.x)), float4(fraction.y));
                result += (value * weights[abs(k_1)]);
            }
        }
        (reinterpret_cast<device Colors*>(as_type<ulong>(pc.destination)))->data[index] = result;
        return;
    }
    bool _558 = point.x >= pc.width;
    bool _567;
    if (!_558)
    {
        _567 = point.y >= pc.height;
    }
    else
    {
        _567 = _558;
    }
    if (_567)
    {
        return;
    }
    if (pc.mode == 0u)
    {
        float4 value_1 = unpack_unorm4x8_to_float((reinterpret_cast<device Words*>(as_type<ulong>(pc.source)))->data[index]);
        bool _591 = pc.linearRgb != 0u;
        bool _598;
        if (_591)
        {
            _598 = value_1.w != 0.0;
        }
        else
        {
            _598 = _591;
        }
        if (_598)
        {
            float3 straight = value_1.xyz / float3(value_1.w);
            float param_4 = straight.x;
            float param_5 = straight.y;
            float param_6 = straight.z;
            float _624 = value_1.w;
            float3 _625 = float3(linearChannel(param_4), linearChannel(param_5), linearChannel(param_6)) * _624;
            value_1.x = _625.x;
            value_1.y = _625.y;
            value_1.z = _625.z;
        }
        (reinterpret_cast<device Colors*>(as_type<ulong>(pc.destination)))->data[index] = value_1;
    }
    else
    {
        float4 value_2 = (reinterpret_cast<device Colors*>(as_type<ulong>(pc.source)))->data[index];
        bool _648 = pc.linearRgb != 0u;
        bool _654;
        if (_648)
        {
            _654 = value_2.w != 0.0;
        }
        else
        {
            _654 = _648;
        }
        if (_654)
        {
            float3 straight_1 = value_2.xyz / float3(value_2.w);
            float param_7 = straight_1.x;
            float param_8 = straight_1.y;
            float param_9 = straight_1.z;
            float _678 = value_2.w;
            float3 _679 = float3(srgbChannel(param_7), srgbChannel(param_8), srgbChannel(param_9)) * _678;
            value_2.x = _679.x;
            value_2.y = _679.y;
            value_2.z = _679.z;
        }
        (reinterpret_cast<device Words*>(as_type<ulong>(pc.destination)))->data[index] = pack_float_to_unorm4x8(value_2);
    }
}
