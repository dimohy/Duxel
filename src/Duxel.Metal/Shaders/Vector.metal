// Generated from vector_scene.comp.spv by scripts/Build-MetalShaders.ps1.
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

// Implementation of the GLSL mod() function, which is slightly different than Metal fmod()
template<typename Tx, typename Ty>
inline Tx mod(Tx x, Ty y)
{
    return x - y * floor(x / y);
}

template<typename T>
[[clang::optnone]] T spvFMul(T l, T r)
{
    return fma(l, r, T(0));
}

template<typename T, int Cols, int Rows>
[[clang::optnone]] vec<T, Cols> spvFMulVectorMatrix(vec<T, Rows> v, matrix<T, Cols, Rows> m)
{
    vec<T, Cols> res = vec<T, Cols>(0);
    for (uint i = Rows; i > 0; --i)
    {
        vec<T, Cols> tmp(0);
        for (uint j = 0; j < Cols; ++j)
        {
            tmp[j] = m[j][i - 1];
        }
        res = fma(tmp, vec<T, Cols>(v[i - 1]), res);
    }
    return res;
}

template<typename T, int Cols, int Rows>
[[clang::optnone]] vec<T, Rows> spvFMulMatrixVector(matrix<T, Cols, Rows> m, vec<T, Cols> v)
{
    vec<T, Rows> res = vec<T, Rows>(0);
    for (uint i = Cols; i > 0; --i)
    {
        res = fma(m[i - 1], vec<T, Rows>(v[i - 1]), res);
    }
    return res;
}

template<typename T, int LCols, int LRows, int RCols, int RRows>
[[clang::optnone]] matrix<T, RCols, LRows> spvFMulMatrixMatrix(matrix<T, LCols, LRows> l, matrix<T, RCols, RRows> r)
{
    static_assert(LCols == RRows, "column-row configuration mismatch");
    matrix<T, RCols, LRows> res;
    for (uint i = 0; i < RCols; i++)
    {
        vec<T, LRows> tmp(0);
        for (uint j = 0; j < LCols; j++)
        {
            tmp = fma(vec<T, LRows>(r[i][j]), l[j], tmp);
        }
        res[i] = tmp;
    }
    return res;
}

template<typename T>
[[clang::optnone]] T spvFAdd(T l, T r)
{
    return fma(T(1), l, r);
}

template<typename T>
[[clang::optnone]] T spvFSub(T l, T r)
{
    return fma(T(-1), r, l);
}

// Returns the inverse of a matrix, by using the algorithm of calculating the classical
// adjoint and dividing by the determinant. The contents of the matrix are changed.
static inline __attribute__((always_inline))
float2x2 spvInverse2x2(float2x2 m)
{
    float2x2 adj;	// The adjoint matrix (inverse after dividing by determinant)

    // Create the transpose of the cofactors, as the classical adjoint of the matrix.
    adj[0][0] =  m[1][1];
    adj[0][1] = -m[0][1];

    adj[1][0] = -m[1][0];
    adj[1][1] =  m[0][0];

    // Calculate the determinant as a combination of the cofactors of the first row.
    float det = (adj[0][0] * m[0][0]) + (adj[0][1] * m[1][0]);

    // Divide the classical adjoint matrix by the determinant.
    // If determinant is zero, matrix is not invertable, so leave it unchanged.
    return (det != 0.0f) ? (adj * (1.0f / det)) : m;
}

struct Scene;
struct Pixels;
struct Dependencies;
struct StrokeTargets;
struct ReadPixels;
struct StrokeEdges;
struct StrokeTarget;
struct Dependency;

struct Parameters
{
    device Scene* scene;
    device Pixels* pixels;
    uint width;
    uint height;
    uint commandCount;
    float sourceWidth;
    float sourceHeight;
    device Dependencies* dependencies;
    uint tileOffset;
    uint tileColumns;
    uint tileRows;
    uint flags;
    float4 camera;
    device StrokeTargets* strokes;
    uint background;
};

struct Scene
{
    float4 data[1];
};

struct Pixels
{
    uint data[1];
};

struct Dependency
{
    device ReadPixels* pixels;
    uint width;
    uint height;
    float4 bounds;
};

struct ReadPixels
{
    uint data[1];
};

struct Dependencies
{
    Dependency data[1];
};

struct StrokeTarget
{
    device StrokeEdges* edges;
    uint capacity;
    uint count;
    uint offset;
    uint reserved0;
    uint reserved1;
    uint reserved2;
};

struct StrokeEdges
{
    float4 data[1];
};

struct StrokeTargets
{
    StrokeTarget data[1];
};

struct StrokeTarget_1
{
    device StrokeEdges* edges;
    uint capacity;
    uint count;
    uint offset;
    uint reserved0;
    uint reserved1;
    uint reserved2;
};

struct Dependency_1
{
    device ReadPixels* pixels;
    uint width;
    uint height;
    float4 bounds;
};

constant uint VectorSceneProtocolVersion_tmp [[function_constant(1)]];
constant uint VectorSceneProtocolVersion = is_function_constant_defined(VectorSceneProtocolVersion_tmp) ? VectorSceneProtocolVersion_tmp : 6u;
constant bool _3091 = (VectorSceneProtocolVersion != 6u);
#ifndef SPIRV_CROSS_CONSTANT_ID_0
#define SPIRV_CROSS_CONSTANT_ID_0 8u
#endif
constant uint StackCapacity = SPIRV_CROSS_CONSTANT_ID_0;
constant uint _3317 = (StackCapacity * 4u);
constant uint3 gl_WorkGroupSize [[maybe_unused]] = uint3(8u, 8u, 1u);

constant spvUnsafeArray<float, 6> _2889 = spvUnsafeArray<float, 6>({ 0.0, 0.0, 1.0, 1.0, 1.0, 0.0 });
constant spvUnsafeArray<float2, 4> _3291 = spvUnsafeArray<float2, 4>({ float2(0.375, 0.125), float2(0.875, 0.375), float2(0.125, 0.625), float2(0.625, 0.875) });

static inline __attribute__((always_inline))
float4 quantize(thread const float4& color)
{
    return rint(fast::clamp(color, float4(0.0), float4(1.0)) * 255.0) / float4(255.0);
}

static inline __attribute__((always_inline))
float rectangleCoverage(thread const float4& rectangle, thread const float2& point)
{
    float2 covered = fast::min(point + float2(0.5), rectangle.zw) - fast::max(point - float2(0.5), rectangle.xy);
    float coverage = fast::clamp(fast::min(covered.x, covered.y), 0.0, 1.0);
    float2 outside = fast::max(rectangle.xy - point, point - rectangle.zw);
    float _2335;
    if (all(outside > float2(0.0)))
    {
        _2335 = fast::min(coverage, fast::max(0.0, 0.5 - length(outside)));
    }
    else
    {
        _2335 = coverage;
    }
    return _2335;
}

static inline __attribute__((always_inline))
float shaderChannel(thread const float& color)
{
    float value = floor(color * 4096.0) / 4096.0;
    return (value == 0.5) ? 0.4999999701976776123046875 : value;
}

static inline __attribute__((always_inline))
float4 shaderColor(thread const float4& color)
{
    float param = color.x;
    float param_1 = color.y;
    float param_2 = color.z;
    float param_3 = color.w;
    return float4(shaderChannel(param), shaderChannel(param_1), shaderChannel(param_2), shaderChannel(param_3));
}

static inline __attribute__((always_inline))
float4 layerSource(thread const float4& color, thread const float& opacity, thread const float& coverage)
{
    float4 _220;
    if (opacity == 1.0)
    {
        _220 = color * coverage;
    }
    else
    {
        float4 param = (color * opacity) * coverage;
        _220 = shaderColor(param);
    }
    return _220;
}

static inline __attribute__((always_inline))
float4 over(thread float4& foreground, thread const float4& background)
{
    foreground = rint(fast::clamp(foreground, float4(0.0), float4(1.0)) * 255.0) / float4(255.0);
    return rint(fast::clamp(foreground + (background * (1.0 - foreground.w)), float4(0.0), float4(1.0)) * 255.0) / float4(255.0);
}

static inline __attribute__((always_inline))
float4 resolveSamples(thread const float4& a, thread const float4& b, thread const float4& c, thread const float4& d)
{
    float4 sum = ((round(a * 255.0) + round(b * 255.0)) + round(c * 255.0)) + round(d * 255.0);
    return floor((sum + float4(1.0)) * 0.25) / float4(255.0);
}

static inline __attribute__((always_inline))
bool triangleCoordinates(thread const float2& p, thread const float2& a, thread const float2& b, thread const float2& c, thread float3& weights)
{
    float determinant = ((b.y - c.y) * (a.x - c.x)) + ((c.x - b.x) * (a.y - c.y));
    if (determinant == 0.0)
    {
        return false;
    }
    weights.x = (((b.y - c.y) * (p.x - c.x)) + ((c.x - b.x) * (p.y - c.y))) / determinant;
    weights.y = (((c.y - a.y) * (p.x - c.x)) + ((a.x - c.x) * (p.y - c.y))) / determinant;
    weights.z = (1.0 - weights.x) - weights.y;
    return all(weights >= float3(0.0));
}

static inline __attribute__((always_inline))
float analyticCoverage(thread const uint& offset, thread const float2& devicePoint, thread const float2& scale, thread const float2& origin, thread float2& materialPoint, constant Parameters& pc)
{
    float4 rect = pc.scene->data[offset];
    float4 rxFrame = pc.scene->data[offset + 1u];
    float4 rest = pc.scene->data[offset + 2u];
    float2 radii = rxFrame.xy;
    float2x2 frame = float2x2(float2(rxFrame.zw), float2(rest.xy));
    float2 translation = rest.zw;
    float2x2 mapping = float2x2(float2(frame[0] * scale), float2(frame[1] * scale));
    float2 mappedOrigin = (translation * scale) + origin;
    float2x2 inv = spvInverse2x2(mapping);
    float2 gradientX = float2(inv[0].x, inv[1].x);
    float2 gradientY = float2(inv[0].y, inv[1].y);
    float2 plane = float2(1.0) / float2(length(gradientX), length(gradientY));
    float coverageScale = fast::min(1.0, fast::min(rect.z * plane.x, rect.w * plane.y));
    float bias0 = 1.0 - (0.5 * coverageScale);
    float2 first = rect.xy;
    float2 last = rect.xy + rect.zw;
    float2 delta = radii * 0.58578646183013916015625;
    spvUnsafeArray<float2, 8> _2627 = spvUnsafeArray<float2, 8>({ float2(first.x, first.y + delta.y), float2(first.x + delta.x, first.y), float2(last.x - delta.x, first.y), float2(last.x, first.y + delta.y), float2(last.x, last.y - delta.y), float2(last.x - delta.x, last.y), float2(first.x + delta.x, last.y), float2(first.x, last.y - delta.y) });
    spvUnsafeArray<float2, 8> local = _2627;
    spvUnsafeArray<float2, 8> positions;
    for (uint i = 0u; i < 8u; i++)
    {
        positions[i] = (mapping * local[i]) + mappedOrigin;
    }
    float winding = (determinant(mapping) > 0.0) ? 1.0 : (-1.0);
    spvUnsafeArray<float2, 8> normals;
    float2 _2678;
    for (uint i_1 = 0u; i_1 < 8u; i_1++)
    {
        float2 edge = positions[(i_1 + 1u) & 7u] - positions[i_1];
        if (length(edge) == 0.0)
        {
            _2678 = float2(0.0);
        }
        else
        {
            _2678 = fast::normalize(float2(edge.y, -edge.x)) * winding;
        }
        normals[i_1] = _2678;
    }
    float2 center = (first + last) * 0.5;
    float2 centerPosition = (mapping * center) + mappedOrigin;
    materialPoint = float2(0.0);
    spvUnsafeArray<uint3, 4> triangles;
    float3 param_4;
    float _2956;
    float _2976;
    float _2998;
    float _3018;
    for (uint i_2 = 0u; i_2 < 8u; i_2++)
    {
        uint next = (i_2 + 1u) & 7u;
        spvUnsafeArray<float2, 6> _2751 = spvUnsafeArray<float2, 6>({ positions[i_2], positions[next], positions[i_2] + normals[i_2], positions[next] + normals[i_2], positions[i_2] + normals[(i_2 + 7u) & 7u], centerPosition });
        spvUnsafeArray<float2, 6> p = _2751;
        spvUnsafeArray<float2, 6> _2769 = spvUnsafeArray<float2, 6>({ local[i_2], local[next], local[i_2], local[next], local[i_2], center });
        spvUnsafeArray<float2, 6> l = _2769;
        for (uint j = 0u; j < 6u; j++)
        {
            p[j] = rint(p[j] * 256.0) / float2(256.0);
        }
        bool _2796 = local[i_2].x != local[next].x;
        bool _2806;
        if (_2796)
        {
            _2806 = local[i_2].y != local[next].y;
        }
        else
        {
            _2806 = _2796;
        }
        bool diagonal = _2806;
        triangles[0] = diagonal ? uint3(0u, 2u, 1u) : uint3(0u, 1u, 3u);
        triangles[1] = diagonal ? uint3(2u, 1u, 3u) : uint3(0u, 3u, 2u);
        triangles[2] = uint3(0u, 4u, 2u);
        triangles[3] = uint3(5u, 0u, 1u);
        for (uint j_1 = 0u; j_1 < 4u; j_1++)
        {
            uint3 t = triangles[j_1];
            float2 param = devicePoint;
            float2 param_1 = p[t.x];
            float2 param_2 = p[t.y];
            float2 param_3 = p[t.z];
            bool _2857 = triangleCoordinates(param, param_1, param_2, param_3, param_4);
            float3 weights = param_4;
            if (!_2857)
            {
                continue;
            }
            float2 point = ((l[t.x] * weights.x) + (l[t.y] * weights.y)) + (l[t.z] * weights.z);
            float outset = ((_2889[t.x] * weights.x) + (_2889[t.y] * weights.y)) + (_2889[t.z] * weights.z);
            float _distance = fast::min(fast::min(point.x - first.x, last.x - point.x) * plane.x, fast::min(point.y - first.y, last.y - point.y) * plane.y);
            if (point.x < (first.x + radii.x))
            {
                _2956 = (point.x - first.x) - radii.x;
            }
            else
            {
                if (point.x > (last.x - radii.x))
                {
                    _2976 = (point.x - last.x) + radii.x;
                }
                else
                {
                    _2976 = 0.0;
                }
                _2956 = _2976;
            }
            if (point.y < (first.y + radii.y))
            {
                _2998 = (point.y - first.y) - radii.y;
            }
            else
            {
                if (point.y > (last.y - radii.y))
                {
                    _3018 = (point.y - last.y) + radii.y;
                }
                else
                {
                    _3018 = 0.0;
                }
                _2998 = _3018;
            }
            float2 uv = float2(_2956, _2998);
            bool _3035 = uv.x != 0.0;
            bool _3041;
            if (_3035)
            {
                _3041 = uv.y != 0.0;
            }
            else
            {
                _3041 = _3035;
            }
            if (_3041)
            {
                float2 normalized = uv / (radii * radii);
                float2 gradient = (gradientX * normalized.x) + (gradientY * normalized.y);
                _distance = fast::min(_distance, (0.5 * (1.0 - dot(uv, normalized))) / length(gradient));
            }
            materialPoint = (frame * point) + translation;
            return fast::clamp(coverageScale * ((_distance - outset) + bias0), 0.0, 1.0);
        }
    }
    return 0.0;
}

static inline __attribute__((always_inline))
int edgeWinding(thread const float2& point, thread const float2& a, thread const float2& b)
{
    bool _421 = point.y < fast::min(a.y, b.y);
    bool _433;
    if (!_421)
    {
        _433 = point.y >= fast::max(a.y, b.y);
    }
    else
    {
        _433 = _421;
    }
    if (_433)
    {
        return 0;
    }
    float x = a.x + (((point.y - a.y) / (b.y - a.y)) * (b.x - a.x));
    int _464;
    if (x > point.x)
    {
        _464 = (b.y > a.y) ? 1 : (-1);
    }
    else
    {
        _464 = 0;
    }
    return _464;
}

static inline __attribute__((always_inline))
bool containsStroke(thread const float2& point, thread const float4& specification, thread bool& strokeOverflow, constant Parameters& pc)
{
    uint _1402 = uint(specification.y);
    StrokeTarget_1 _1406;
    _1406.capacity = pc.strokes->data[_1402].capacity;
    _1406.count = pc.strokes->data[_1402].count;
    _1406.offset = pc.strokes->data[_1402].offset;
    _1406.reserved0 = pc.strokes->data[_1402].reserved0;
    _1406.reserved1 = pc.strokes->data[_1402].reserved1;
    _1406.reserved2 = pc.strokes->data[_1402].reserved2;
    StrokeTarget_1 target = _1406;
    uint source = uint(specification.x) + 3u;
    int winding = 0;
    uint _1476;
    for (uint i = 0u; i < target.count; i++)
    {
        float4 bounds = pc.scene->data[(source + (i * 5u)) + 3u];
        bool _1440 = any(point < bounds.xy);
        bool _1449;
        if (!_1440)
        {
            _1449 = any(point > bounds.zw);
        }
        else
        {
            _1449 = _1440;
        }
        if (_1449)
        {
            continue;
        }
        float _length = target.edges->data[i].x;
        if (_length < 0.0)
        {
            strokeOverflow = true;
            return false;
        }
        float height = bounds.w - bounds.y;
        if (height <= 0.0)
        {
            _1476 = 0u;
        }
        else
        {
            _1476 = uint(fast::clamp(floor(((point.y - bounds.y) / height) * 64.0), 0.0, 63.0));
        }
        uint band = _1476;
        float4 range = target.edges->data[(target.count + (i * 64u)) + band];
        uint start = (target.count * 65u) + (i * target.capacity);
        uint _1520 = uint(range.x);
        for (uint edgeIndex = _1520; edgeIndex < uint(range.y); edgeIndex++)
        {
            float4 edge = target.edges->data[start + edgeIndex];
            float2 param = point;
            float2 param_1 = edge.xy;
            float2 param_2 = edge.zw;
            winding += edgeWinding(param, param_1, param_2);
        }
    }
    return winding != 0;
}

static inline __attribute__((always_inline))
float4 placeCurve(thread const float4& controls, thread const float4& placement)
{
    float4 placed = spvFSub(spvFAdd(controls, placement.xyxy), placement.zwzw);
    return placed;
}

static inline __attribute__((always_inline))
float conicRequired(thread float2& a, thread float2& b, thread float2& c, thread const float& weight, thread const float& inverseTolerance)
{
    float2 center = (fast::min(fast::min(a, b), c) + fast::max(fast::max(a, b), c)) * 0.5;
    a -= center;
    b -= center;
    c -= center;
    float magnitude = sqrt(fast::max(fast::max(dot(a, a), dot(b, b)), dot(c, c)));
    float2 difference = (a - (b * (2.0 * weight))) + c;
    float numerator = (length(difference) * inverseTolerance) + (fast::max(0.0, (magnitude * inverseTolerance) - 1.0) * abs(2.0 - (2.0 * weight)));
    return sqrt(numerator / (4.0 * fast::min(weight, 1.0)));
}

static inline __attribute__((always_inline))
float2 snapPoint(thread const float2& point, thread const float2& scale, thread const float2& origin)
{
    return ((rint(((point * scale) + origin) * 256.0) / float2(256.0)) - origin) / scale;
}

static inline __attribute__((always_inline))
float2 conicPoint(thread const float2& a, thread const float2& b, thread const float2& c, thread const float3& weights, thread const float& t)
{
    float3 h0 = float3(a * weights.x, weights.x);
    float3 h1 = float3(b * weights.y, weights.y);
    float3 h2 = float3(c * weights.z, weights.z);
    float3 first = spvFAdd(h0 * spvFSub(1.0, t), h1 * t);
    float3 last = spvFAdd(h1 * spvFSub(1.0, t), h2 * t);
    float3 value = spvFAdd(first * spvFSub(1.0, t), last * t);
    return value.xy / float2(value.z);
}

static inline __attribute__((always_inline))
float2 curvePoint(thread const float4& ab, thread const float4& cd, thread const uint& index, thread const uint& count, thread const float2& scale, thread const float2& origin, thread const float& weight)
{
    if (index == 0u)
    {
        float2 param = ab.xy;
        float2 param_1 = scale;
        float2 param_2 = origin;
        return snapPoint(param, param_1, param_2);
    }
    if (index == count)
    {
        float2 param_3 = cd.zw;
        float2 param_4 = scale;
        float2 param_5 = origin;
        return snapPoint(param_3, param_4, param_5);
    }
    float t = float(index) / float(count);
    if (weight > 0.0)
    {
        float2 param_6 = ab.xy;
        float2 param_7 = ab.zw;
        float2 param_8 = cd.zw;
        float3 param_9 = float3(1.0, weight, 1.0);
        float param_10 = t;
        float2 param_11 = conicPoint(param_6, param_7, param_8, param_9, param_10);
        float2 param_12 = scale;
        float2 param_13 = origin;
        return snapPoint(param_11, param_12, param_13);
    }
    float2 a = spvFAdd(ab.xy * spvFSub(1.0, t), ab.zw * t);
    float2 b = spvFAdd(ab.zw * spvFSub(1.0, t), cd.xy * t);
    float2 c = spvFAdd(cd.xy * spvFSub(1.0, t), cd.zw * t);
    float2 d = spvFAdd(a * spvFSub(1.0, t), b * t);
    float2 e = spvFAdd(b * spvFSub(1.0, t), c * t);
    float2 p = spvFAdd(d * spvFSub(1.0, t), e * t);
    float2 param_14 = p;
    float2 param_15 = scale;
    float2 param_16 = origin;
    return snapPoint(param_14, param_15, param_16);
}

static inline __attribute__((always_inline))
int curveWinding(thread const float2& point, thread const float2& devicePoint, thread const uint& offset, thread const float2& scale, thread const float2& origin, thread const bool& placed, thread const float4& placement, constant Parameters& pc)
{
    float4 ab = pc.scene->data[offset];
    float4 cd = pc.scene->data[offset + 1u];
    if (placed)
    {
        float4 param = ab;
        float4 param_1 = placement;
        ab = placeCurve(param, param_1);
        float4 param_2 = cd;
        float4 param_3 = placement;
        cd = placeCurve(param_2, param_3);
    }
    float4 intervals = pc.scene->data[offset + 2u];
    if (intervals.x == 0.0)
    {
        float2 deviceA = spvFAdd(spvFMul(ab.xy, scale), origin);
        float2 deviceB = spvFAdd(spvFMul(cd.zw, scale), origin);
        float2 a = rint(deviceA * 256.0) / float2(256.0);
        float2 b = rint(deviceB * 256.0) / float2(256.0);
        bool _714 = devicePoint.y < fast::min(a.y, b.y);
        bool _726;
        if (!_714)
        {
            _726 = devicePoint.y >= fast::max(a.y, b.y);
        }
        else
        {
            _726 = _714;
        }
        if (_726)
        {
            return 0;
        }
        float x = spvFAdd(a.x, spvFMul(spvFSub(devicePoint.y, a.y), spvFSub(b.x, a.x)) / spvFSub(b.y, a.y));
        int _755;
        if (x > devicePoint.x)
        {
            _755 = (b.y > a.y) ? 1 : (-1);
        }
        else
        {
            _755 = 0;
        }
        return _755;
    }
    float2 minimum = fast::min(fast::min(ab.xy, ab.zw), fast::min(cd.xy, cd.zw));
    float2 maximum = fast::max(fast::max(ab.xy, ab.zw), fast::max(cd.xy, cd.zw));
    float2 guard = (float2(1.0) / scale) + (fast::max(abs(minimum), abs(maximum)) * 9.9999999747524270787835121154785e-07);
    bool _810 = point.y < (minimum.y - guard.y);
    bool _822;
    if (!_810)
    {
        _822 = point.y > (maximum.y + guard.y);
    }
    else
    {
        _822 = _810;
    }
    bool _834;
    if (!_822)
    {
        _834 = point.x > (maximum.x + guard.x);
    }
    else
    {
        _834 = _822;
    }
    if (_834)
    {
        return 0;
    }
    float2 differenceA = ((ab.xy - (ab.zw * 2.0)) + cd.xy) * scale;
    float2 differenceB = ((ab.zw - (cd.xy * 2.0)) + cd.zw) * scale;
    float required = sqrt(3.0 * fast::max(length(differenceA), length(differenceB)));
    float _875;
    if (intervals.x < 0.0)
    {
        _875 = -intervals.x;
    }
    else
    {
        _875 = 0.0;
    }
    float weight = _875;
    if (weight > 0.0)
    {
        float2 param_4 = ab.xy * scale;
        float2 param_5 = ab.zw * scale;
        float2 param_6 = cd.zw * scale;
        float param_7 = weight;
        float param_8 = 4.0;
        float _905 = conicRequired(param_4, param_5, param_6, param_7, param_8);
        required = _905;
    }
    uint count = uint(exp2(fast::max(0.0, ceil(log2(fast::max(required, 1.0))))));
    uint cutCount = 1u;
    spvUnsafeArray<uint, 6> cuts;
    cuts[0] = 0u;
    for (uint root = 0u; root < uint(intervals.w); root++)
    {
        float index = intervals[1u + root] * float(count);
        uint lower = uint(floor(index));
        uint upper = uint(ceil(index));
        if (lower > cuts[cutCount - 1u])
        {
            uint _955 = cutCount;
            cutCount = _955 + uint(1);
            cuts[_955] = lower;
        }
        if (upper > cuts[cutCount - 1u])
        {
            uint _967 = cutCount;
            cutCount = _967 + uint(1);
            cuts[_967] = upper;
        }
    }
    if (count > cuts[cutCount - 1u])
    {
        uint _981 = cutCount;
        cutCount = _981 + uint(1);
        cuts[_981] = count;
    }
    int winding = 0;
    bool _1098;
    for (uint part = 1u; part < cutCount; part++)
    {
        uint low = cuts[part - 1u];
        uint high = cuts[part];
        float4 param_9 = ab;
        float4 param_10 = cd;
        uint param_11 = low;
        uint param_12 = count;
        float2 param_13 = scale;
        float2 param_14 = origin;
        float param_15 = weight;
        float2 a_1 = curvePoint(param_9, param_10, param_11, param_12, param_13, param_14, param_15);
        float4 param_16 = ab;
        float4 param_17 = cd;
        uint param_18 = high;
        uint param_19 = count;
        float2 param_20 = scale;
        float2 param_21 = origin;
        float param_22 = weight;
        float2 b_1 = curvePoint(param_16, param_17, param_18, param_19, param_20, param_21, param_22);
        bool _1043 = point.y < fast::min(a_1.y, b_1.y);
        bool _1055;
        if (!_1043)
        {
            _1055 = point.y >= fast::max(a_1.y, b_1.y);
        }
        else
        {
            _1055 = _1043;
        }
        if (_1055)
        {
            continue;
        }
        bool increasing = b_1.y > a_1.y;
        while ((high - low) > 1u)
        {
            uint middle = low + ((high - low) / 2u);
            float4 param_23 = ab;
            float4 param_24 = cd;
            uint param_25 = middle;
            uint param_26 = count;
            float2 param_27 = scale;
            float2 param_28 = origin;
            float param_29 = weight;
            float2 p = curvePoint(param_23, param_24, param_25, param_26, param_27, param_28, param_29);
            if (increasing)
            {
                _1098 = p.y > point.y;
            }
            else
            {
                _1098 = p.y <= point.y;
            }
            if (_1098)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }
        float4 param_30 = ab;
        float4 param_31 = cd;
        uint param_32 = low;
        uint param_33 = count;
        float2 param_34 = scale;
        float2 param_35 = origin;
        float param_36 = weight;
        float4 param_37 = ab;
        float4 param_38 = cd;
        uint param_39 = high;
        uint param_40 = count;
        float2 param_41 = scale;
        float2 param_42 = origin;
        float param_43 = weight;
        float2 param_44 = point;
        float2 param_45 = curvePoint(param_30, param_31, param_32, param_33, param_34, param_35, param_36);
        float2 param_46 = curvePoint(param_37, param_38, param_39, param_40, param_41, param_42, param_43);
        winding += edgeWinding(param_44, param_45, param_46);
    }
    return winding;
}

static inline __attribute__((always_inline))
bool containsPoint(thread const float2& point, thread const float2& devicePoint, thread const float4& bounds, thread const float4& specification, thread const float2& deviceScale, thread const float2& deviceOrigin, thread const float4& placement, thread bool& strokeOverflow, constant Parameters& pc)
{
    if ((uint(specification.w) & 32u) != 0u)
    {
        float2 param = point;
        float4 param_1 = specification;
        bool _1172 = containsStroke(param, param_1, strokeOverflow, pc);
        return _1172;
    }
    uint offset = uint(specification.x);
    uint count = uint(specification.y);
    uint flags = uint(specification.w);
    bool placed = (flags & 256u) != 0u;
    if ((flags & 2u) != 0u)
    {
        uint band = min(uint(((point.y - bounds.y) / (bounds.w - bounds.y)) * float(count)), (count - 1u));
        float4 entry = pc.scene->data[offset + band];
        offset = uint(entry.x);
        count = uint(entry.y);
    }
    int winding = 0;
    for (uint i = 0u; i < count; i++)
    {
        if ((flags & 4u) != 0u)
        {
            float2 param_2 = point;
            float2 param_3 = devicePoint;
            uint param_4 = offset + (i * 3u);
            float2 param_5 = deviceScale;
            float2 param_6 = deviceOrigin;
            bool param_7 = placed;
            float4 param_8 = placement;
            winding += curveWinding(param_2, param_3, param_4, param_5, param_6, param_7, param_8, pc);
            continue;
        }
        float4 edge = pc.scene->data[offset + i];
        if (placed)
        {
            float4 param_9 = edge;
            float4 param_10 = placement;
            edge = placeCurve(param_9, param_10);
        }
        float4 _1282 = edge;
        float2 _1295 = ((rint(((_1282.xy * deviceScale) + deviceOrigin) * 256.0) / float2(256.0)) - deviceOrigin) / deviceScale;
        edge.x = _1295.x;
        edge.y = _1295.y;
        float4 _1300 = edge;
        float2 _1313 = ((rint(((_1300.zw * deviceScale) + deviceOrigin) * 256.0) / float2(256.0)) - deviceOrigin) / deviceScale;
        edge.z = _1313.x;
        edge.w = _1313.y;
        bool _1325 = point.y < fast::min(edge.y, edge.w);
        bool _1337;
        if (!_1325)
        {
            _1337 = point.y >= fast::max(edge.y, edge.w);
        }
        else
        {
            _1337 = _1325;
        }
        if (_1337)
        {
            continue;
        }
        float x = edge.x + (((point.y - edge.y) / (edge.w - edge.y)) * (edge.z - edge.x));
        if (x > point.x)
        {
            winding += ((edge.w > edge.y) ? 1 : (-1));
        }
    }
    bool _1381;
    if ((flags & 1u) != 0u)
    {
        _1381 = (winding & 1) != 0;
    }
    else
    {
        _1381 = winding != 0;
    }
    return _1381;
}

static inline __attribute__((always_inline))
float4 paint(thread const uint& command, thread float2& point, constant Parameters& pc)
{
    float4 specification = pc.scene->data[command + 1u];
    float4 field = pc.scene->data[command + 2u];
    if (specification.z == 0.0)
    {
        return field;
    }
    float4 parameters = pc.scene->data[command + 3u];
    float4 _inverse = pc.scene->data[command + 4u];
    float4 translation = pc.scene->data[command + 5u];
    point = float2((_inverse.x * point.x) + (_inverse.z * point.y), (_inverse.y * point.x) + (_inverse.w * point.y)) + translation.xy;
    if (specification.z == 3.0)
    {
        uint _1640 = uint(parameters.x);
        Dependency_1 _1644;
        _1644.width = pc.dependencies->data[_1640].width;
        _1644.height = pc.dependencies->data[_1640].height;
        _1644.bounds = pc.dependencies->data[_1640].bounds;
        Dependency_1 dependency = _1644;
        float2 size = float2(float(dependency.width), float(dependency.height));
        float2 coordinate = (fract((point - field.xy) / field.zw) * size) - float2(0.5);
        int2 first = int2(floor(coordinate));
        float2 weight = fract(coordinate);
        spvUnsafeArray<float4, 4> colors;
        for (uint sampleIndex = 0u; sampleIndex < 4u; sampleIndex++)
        {
            int2 location = first + int2(int(sampleIndex & 1u), int(sampleIndex >> 1u));
            if (location.x < 0)
            {
                location.x += int(dependency.width);
            }
            if (location.y < 0)
            {
                location.y += int(dependency.height);
            }
            if (location.x >= int(dependency.width))
            {
                location.x -= int(dependency.width);
            }
            if (location.y >= int(dependency.height))
            {
                location.y -= int(dependency.height);
            }
            colors[sampleIndex] = unpack_unorm4x8_to_float(dependency.pixels->data[(uint(location.y) * dependency.width) + uint(location.x)]);
        }
        float4 result = mix(mix(colors[0], colors[1], float4(weight.x)), mix(colors[2], colors[3], float4(weight.x)), float4(weight.y));
        float _1794 = result.w;
        float4 _1797 = result;
        float3 _1800 = _1797.xyz / float3(fast::max(_1794, 9.9999999392252902907785028219223e-09));
        result.x = _1800.x;
        result.y = _1800.y;
        result.z = _1800.z;
        return result;
    }
    if (specification.z == 5.0)
    {
        uint _1820 = uint(parameters.x);
        Dependency_1 _1823;
        _1823.width = pc.dependencies->data[_1820].width;
        _1823.height = pc.dependencies->data[_1820].height;
        _1823.bounds = pc.dependencies->data[_1820].bounds;
        Dependency_1 dependency_1 = _1823;
        float2 coordinate_1 = (((point - dependency_1.bounds.xy) / dependency_1.bounds.zw) * float2(float(dependency_1.width), float(dependency_1.height))) - float2(0.5);
        int2 first_1 = int2(floor(coordinate_1));
        float2 weight_1 = fract(coordinate_1);
        spvUnsafeArray<float4, 4> colors_1;
        for (uint sampleIndex_1 = 0u; sampleIndex_1 < 4u; sampleIndex_1++)
        {
            int2 location_1 = clamp(first_1 + int2(int(sampleIndex_1 & 1u), int(sampleIndex_1 >> 1u)), int2(0), int2(int(dependency_1.width), int(dependency_1.height)) - int2(1));
            colors_1[sampleIndex_1] = unpack_unorm4x8_to_float(dependency_1.pixels->data[(uint(location_1.y) * dependency_1.width) + uint(location_1.x)]);
        }
        float4 result_1 = mix(mix(colors_1[0], colors_1[1], float4(weight_1.x)), mix(colors_1[2], colors_1[3], float4(weight_1.x)), float4(weight_1.y));
        float _1922 = result_1.w;
        float4 _1924 = result_1;
        float3 _1927 = _1924.xyz / float3(fast::max(_1922, 9.9999999392252902907785028219223e-09));
        result_1.x = _1927.x;
        result_1.y = _1927.y;
        result_1.z = _1927.z;
        return result_1;
    }
    if (specification.z == 4.0)
    {
        float2 dimensions = field.zw;
        if (parameters.w == 0.0)
        {
            dimensions = parameters.xy * fast::min(field.z / parameters.x, field.w / parameters.y);
        }
        float2 coordinate_2 = (((point - field.xy) - ((field.zw - dimensions) * 0.5)) / dimensions) * parameters.xy;
        bool _1982 = any(coordinate_2 < float2(0.0));
        bool _1991;
        if (!_1982)
        {
            _1991 = any(coordinate_2 >= parameters.xy);
        }
        else
        {
            _1991 = _1982;
        }
        if (_1991)
        {
            return float4(0.0);
        }
        coordinate_2 -= float2(0.5);
        int2 first_2 = int2(floor(coordinate_2));
        float2 weight_2 = fract(coordinate_2);
        spvUnsafeArray<float4, 4> colors_2;
        for (uint sampleIndex_2 = 0u; sampleIndex_2 < 4u; sampleIndex_2++)
        {
            int2 location_2 = clamp(first_2 + int2(int(sampleIndex_2 & 1u), int(sampleIndex_2 >> 1u)), int2(0), int2(parameters.xy) - int2(1));
            colors_2[sampleIndex_2] = pc.scene->data[(uint(parameters.z) + (uint(location_2.y) * uint(parameters.x))) + uint(location_2.x)];
        }
        float4 result_2 = mix(mix(colors_2[0], colors_2[1], float4(weight_2.x)), mix(colors_2[2], colors_2[3], float4(weight_2.x)), float4(weight_2.y));
        float _2076 = result_2.w;
        float4 _2078 = result_2;
        float3 _2081 = _2078.xyz / float3(fast::max(_2076, 9.9999999392252902907785028219223e-09));
        result_2.x = _2081.x;
        result_2.y = _2081.y;
        result_2.z = _2081.z;
        return result_2;
    }
    float position;
    if (specification.z == 1.0)
    {
        float2 direction = field.zw - field.xy;
        float lengthSquared = dot(direction, direction);
        float _2108;
        if (lengthSquared == 0.0)
        {
            _2108 = 1.0;
        }
        else
        {
            _2108 = (dot(point - field.xy, direction) / lengthSquared) + 9.9999997473787516355514526367188e-06;
        }
        position = _2108;
    }
    else
    {
        float2 ray = point - field.xy;
        float2 focus = field.xy - field.zw;
        float a = dot(ray, ray);
        float b = 2.0 * dot(focus, ray);
        float c = dot(focus, focus) - (parameters.x * parameters.x);
        float _2157;
        if (a == 0.0)
        {
            _2157 = 1000000015047466219876688855040.0;
        }
        else
        {
            _2157 = ((-b) + sqrt(fast::max(0.0, (b * b) - ((4.0 * a) * c)))) / (2.0 * a);
        }
        float root = _2157;
        float _2181;
        if (root <= 0.0)
        {
            _2181 = 1.0;
        }
        else
        {
            _2181 = 1.0 / root;
        }
        position = _2181;
    }
    uint spread = uint(parameters.w) & 3u;
    float _2195;
    if (spread == 1u)
    {
        _2195 = fract(position);
    }
    else
    {
        float _2203;
        if (spread == 2u)
        {
            _2203 = 1.0 - abs(mod(position, 2.0) - 1.0);
        }
        else
        {
            _2203 = fast::clamp(position, 0.0, 1.0);
        }
        _2195 = _2203;
    }
    position = _2195;
    uint start = uint(parameters.y);
    uint count = uint(parameters.z);
    if (count == 0u)
    {
        return float4(0.0);
    }
    float4 previous = pc.scene->data[start + 1u];
    float previousOffset = pc.scene->data[start].x;
    if (position < previousOffset)
    {
        return previous;
    }
    for (uint i = 1u; i < count; i++)
    {
        float nextOffset = pc.scene->data[start + (2u * i)].x;
        float4 next = pc.scene->data[(start + (2u * i)) + 1u];
        if (position < nextOffset)
        {
            return mix(previous, next, float4((position - previousOffset) / (nextOffset - previousOffset)));
        }
        previous = next;
        previousOffset = nextOffset;
    }
    return previous;
}

kernel void main0(constant Parameters& pc [[buffer(0)]], uint3 gl_GlobalInvocationID [[thread_position_in_grid]])
{
    bool strokeOverflow = false;
    if (_3091)
    {
        return;
    }
    uint2 pixel = gl_GlobalInvocationID.xy;
    bool _3107 = pixel.x >= pc.width;
    bool _3116;
    if (!_3107)
    {
        _3116 = pixel.y >= pc.height;
    }
    else
    {
        _3116 = _3107;
    }
    if (_3116)
    {
        return;
    }
    float4 background = unpack_unorm4x8_to_float(pc.background);
    float _3126 = background.w;
    float4 _3127 = background;
    float3 _3129 = _3127.xyz * _3126;
    background.x = _3129.x;
    background.y = _3129.y;
    background.z = _3129.z;
    float4 param = background;
    background = quantize(param);
    float2 sourceSize = float2(pc.sourceWidth, pc.sourceHeight);
    float2 _3153;
    if (pc.camera.x > 0.0)
    {
        _3153 = pc.camera.xy;
    }
    else
    {
        _3153 = float2(float(pc.width), float(pc.height));
    }
    float2 extent = _3153;
    float2 _3175;
    if ((pc.flags & 2u) != 0u)
    {
        _3175 = extent / sourceSize;
    }
    else
    {
        _3175 = float2(fast::min(extent.x / pc.sourceWidth, extent.y / pc.sourceHeight));
    }
    float2 scale = _3175;
    float2 origin = (extent - (sourceSize * scale)) * 0.5;
    float2 devicePoint = (float2(pixel) + pc.camera.zw) + float2(0.5);
    float2 paintPoint = (devicePoint - origin) / scale;
    float viewportCoverage = 1.0;
    if ((pc.flags & 1u) == 0u)
    {
        float2 coverage = fast::min(devicePoint + float2(0.5), origin + (sourceSize * scale)) - fast::max(devicePoint - float2(0.5), origin);
        viewportCoverage = fast::clamp(fast::min(coverage.x, coverage.y), 0.0, 1.0);
    }
    if (viewportCoverage == 0.0)
    {
        pc.pixels->data[(pixel.y * pc.width) + pixel.x] = pack_float_to_unorm4x8(background);
        return;
    }
    spvUnsafeArray<float2, 4> points;
    for (uint sampleIndex = 0u; sampleIndex < 4u; sampleIndex++)
    {
        points[sampleIndex] = (((float2(pixel) + pc.camera.zw) + _3291[sampleIndex]) - origin) / scale;
    }
    spvUnsafeArray<float2, StackCapacity> rasterOrigins;
    rasterOrigins[0] = float2(0.0);
    spvUnsafeArray<float4, _3317> layers;
    for (uint sampleIndex_1 = 0u; sampleIndex_1 < 4u; sampleIndex_1++)
    {
        layers[sampleIndex_1] = background;
    }
    uint depth = 0u;
    uint startCommand = 0u;
    if (pc.tileColumns != 0u)
    {
        bool bounded = true;
        spvUnsafeArray<uint, 4> cells;
        for (uint sampleIndex_2 = 0u; sampleIndex_2 < 4u; sampleIndex_2++)
        {
            float2 point = points[sampleIndex_2];
            bool _3353;
            if (bounded)
            {
                _3353 = all(point >= float2(0.0));
            }
            else
            {
                _3353 = bounded;
            }
            bool _3360;
            if (_3353)
            {
                _3360 = all(point < sourceSize);
            }
            else
            {
                _3360 = _3353;
            }
            bounded = _3360;
            uint2 cell = min(uint2(fast::max(point / sourceSize, float2(0.0)) * float2(float(pc.tileColumns), float(pc.tileRows))), uint2(pc.tileColumns - 1u, pc.tileRows - 1u));
            cells[sampleIndex_2] = (cell.y * pc.tileColumns) + cell.x;
        }
        bool _3407;
        if (bounded)
        {
            _3407 = cells[0] == cells[1];
        }
        else
        {
            _3407 = bounded;
        }
        bool _3415;
        if (_3407)
        {
            _3415 = cells[0] == cells[2];
        }
        else
        {
            _3415 = _3407;
        }
        bool _3423;
        if (_3415)
        {
            _3423 = cells[0] == cells[3];
        }
        else
        {
            _3423 = _3415;
        }
        if (_3423)
        {
            startCommand = uint(pc.scene->data[pc.tileOffset + cells[0]].x);
        }
    }
    float _3715;
    float2 param_22;
    float2 param_27;
    float _3915;
    float2 param_36;
    float4 _4013;
    for (uint i = startCommand; i < pc.commandCount; i++)
    {
        uint command = i * 6u;
        float4 extra = pc.scene->data[command + 5u];
        if (extra.w == 1.0)
        {
            depth++;
            rasterOrigins[depth] = rasterOrigins[depth - 1u];
            if (pc.scene->data[command + 1u].x == 1.0)
            {
                rasterOrigins[depth] = floor((pc.scene->data[command].xy * scale) + origin);
            }
            for (uint s = 0u; s < 4u; s++)
            {
                layers[(depth * 4u) + s] = float4(0.0);
            }
            continue;
        }
        if (extra.w == 2.0)
        {
            depth--;
            float coverage_1 = (depth == 0u) ? viewportCoverage : 1.0;
            float sourceCoverage = 1.0;
            if (pc.scene->data[command + 1u].x == 1.0)
            {
                float4 clip = pc.scene->data[command];
                float2 minimum = (clip.xy * scale) + origin;
                float2 maximum = ((clip.xy + clip.zw) * scale) + origin;
                float4 param_1 = float4(minimum, maximum);
                float2 param_2 = devicePoint;
                sourceCoverage = rectangleCoverage(param_1, param_2);
            }
            for (uint s_1 = 0u; s_1 < 4u; s_1++)
            {
                float4 color = layers[((depth + 1u) * 4u) + s_1];
                float4 param_3 = color;
                float param_4 = extra.z;
                float param_5 = sourceCoverage;
                color = layerSource(param_3, param_4, param_5);
                float4 param_6 = color * coverage_1;
                float4 param_7 = layers[(depth * 4u) + s_1];
                float4 _3605 = over(param_6, param_7);
                layers[(depth * 4u) + s_1] = _3605;
            }
            continue;
        }
        if (extra.w == 3.0)
        {
            depth--;
            for (uint s_2 = 0u; s_2 < 4u; s_2++)
            {
                float4 param_8 = layers[(depth * 4u) + s_2] * layers[((depth + 1u) * 4u) + s_2].w;
                layers[(depth * 4u) + s_2] = quantize(param_8);
            }
            continue;
        }
        bool _3651 = extra.w == 4.0;
        bool _3659;
        if (!_3651)
        {
            _3659 = extra.w == 6.0;
        }
        else
        {
            _3659 = _3651;
        }
        if (_3659)
        {
            uint maskIndex = depth * 4u;
            float4 param_9 = layers[maskIndex];
            float4 param_10 = layers[maskIndex + 1u];
            float4 param_11 = layers[maskIndex + 2u];
            float4 param_12 = layers[maskIndex + 3u];
            float4 mask = resolveSamples(param_9, param_10, param_11, param_12);
            uint _3687 = depth;
            uint _3688 = _3687 - uint(1);
            depth = _3688;
            uint sourceIndex = _3688 * 4u;
            float4 param_13 = layers[sourceIndex];
            float4 param_14 = layers[sourceIndex + 1u];
            float4 param_15 = layers[sourceIndex + 2u];
            float4 param_16 = layers[sourceIndex + 3u];
            float4 source = resolveSamples(param_13, param_14, param_15, param_16);
            if (extra.w == 6.0)
            {
                _3715 = mask.w;
            }
            else
            {
                _3715 = dot(mask.xyz, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875));
            }
            float opacity = _3715;
            float4 param_17 = source * opacity;
            float4 color_1 = quantize(param_17);
            for (uint s_3 = 0u; s_3 < 4u; s_3++)
            {
                layers[sourceIndex + s_3] = color_1;
            }
            continue;
        }
        if (extra.w == 5.0)
        {
            break;
        }
        float4 bounds = pc.scene->data[command];
        bool _3771 = any(paintPoint < (bounds.xy - (float2(1.0) / scale)));
        bool _3784;
        if (!_3771)
        {
            _3784 = any(paintPoint > (bounds.zw + (float2(1.0) / scale)));
        }
        else
        {
            _3784 = _3771;
        }
        if (_3784)
        {
            continue;
        }
        float4 specification = pc.scene->data[command + 1u];
        uint pathFlags = uint(specification.w);
        if ((pathFlags & 512u) != 0u)
        {
            float2 margin = float2(0.00390625) / scale;
            bounds = float4(fast::max(float2(0.0), bounds.xy - margin), fast::min(sourceSize, bounds.zw + margin));
        }
        float coverage_2 = 1.0;
        float2 materialPoint = paintPoint;
        bool uniformCoverage = (pathFlags & 216u) != 0u;
        if ((pathFlags & 128u) != 0u)
        {
            uint at = uint(specification.x);
            uint param_18 = at;
            float2 param_19 = devicePoint;
            float2 param_20 = scale;
            float2 param_21 = origin;
            float _3853 = analyticCoverage(param_18, param_19, param_20, param_21, param_22, pc);
            materialPoint = param_22;
            coverage_2 = _3853;
            if (specification.y == 2.0)
            {
                uint param_23 = at + 3u;
                float2 param_24 = devicePoint;
                float2 param_25 = scale;
                float2 param_26 = origin;
                float _3872 = analyticCoverage(param_23, param_24, param_25, param_26, param_27, pc);
                float2 innerPoint = param_27;
                coverage_2 = fast::clamp(coverage_2 - _3872, 0.0, 1.0);
            }
        }
        else
        {
            if ((pathFlags & 64u) != 0u)
            {
                float4 outer = float4((bounds.xy * scale) + origin, (bounds.zw * scale) + origin);
                float4 inner = pc.scene->data[uint(specification.x)];
                if (all(inner.zw > inner.xy))
                {
                    float4 param_28 = float4((inner.xy * scale) + origin, (inner.zw * scale) + origin);
                    float2 param_29 = devicePoint;
                    _3915 = rectangleCoverage(param_28, param_29);
                }
                else
                {
                    _3915 = 0.0;
                }
                float hole = _3915;
                float4 param_30 = outer;
                float2 param_31 = devicePoint;
                coverage_2 = fast::clamp(rectangleCoverage(param_30, param_31) - hole, 0.0, 1.0);
            }
            else
            {
                if ((pathFlags & 8u) != 0u)
                {
                    uint param_32 = uint(specification.x);
                    float2 param_33 = devicePoint;
                    float2 param_34 = scale;
                    float2 param_35 = origin;
                    float _3966 = analyticCoverage(param_32, param_33, param_34, param_35, param_36, pc);
                    materialPoint = param_36;
                    coverage_2 = _3966;
                }
                else
                {
                    if ((pathFlags & 16u) != 0u)
                    {
                        float4 rectangle = float4((bounds.xy * scale) + origin, (bounds.zw * scale) + origin);
                        float4 param_37 = rectangle;
                        float2 param_38 = devicePoint;
                        coverage_2 = rectangleCoverage(param_37, param_38);
                    }
                }
            }
        }
        if (coverage_2 == 0.0)
        {
            continue;
        }
        uint coveredSamples = 15u;
        if (!uniformCoverage)
        {
            coveredSamples = 0u;
            if ((pathFlags & 256u) != 0u)
            {
                _4013 = pc.scene->data[command + 4u];
            }
            else
            {
                _4013 = float4(0.0);
            }
            float4 placement = _4013;
            for (uint s_4 = 0u; s_4 < 4u; s_4++)
            {
                float2 point_1 = points[s_4];
                bool _4040 = any(point_1 < bounds.xy);
                bool _4049;
                if (!_4040)
                {
                    _4049 = any(point_1 > bounds.zw);
                }
                else
                {
                    _4049 = _4040;
                }
                bool _4079;
                if (!_4049)
                {
                    float2 param_39 = point_1;
                    float2 param_40 = (float2(pixel) + pc.camera.zw) + _3291[s_4];
                    float4 param_41 = bounds;
                    float4 param_42 = specification;
                    float2 param_43 = scale;
                    float2 param_44 = origin;
                    float4 param_45 = placement;
                    bool _4077 = containsPoint(param_39, param_40, param_41, param_42, param_43, param_44, param_45, strokeOverflow, pc);
                    _4079 = !_4077;
                }
                else
                {
                    _4079 = _4049;
                }
                if (_4079)
                {
                    continue;
                }
                coveredSamples |= (1u << s_4);
            }
            if (coveredSamples == 0u)
            {
                continue;
            }
        }
        uint param_46 = command;
        float2 param_47 = materialPoint;
        float4 _4099 = paint(param_46, param_47, pc);
        float4 color_2 = _4099;
        color_2.w *= extra.z;
        float _4107 = color_2.w;
        float4 _4108 = color_2;
        float3 _4110 = _4108.xyz * _4107;
        color_2.x = _4110.x;
        color_2.y = _4110.y;
        color_2.z = _4110.z;
        uint paintFlags = uint(pc.scene->data[command + 3u].w);
        if ((paintFlags & 8u) != 0u)
        {
            float param_48 = color_2.w;
            color_2.w = rint(fast::clamp(shaderChannel(param_48), 0.0, 1.0) * 255.0) / 255.0;
            float4 _4139 = color_2;
            float _4142 = color_2.w;
            float3 _4144 = fast::min(_4139.xyz, float3(_4142));
            color_2.x = _4144.x;
            color_2.y = _4144.y;
            color_2.z = _4144.z;
        }
        if ((paintFlags & 4u) != 0u)
        {
            uint rank = 0u;
            for (uint bit = 0u; bit < 3u; bit++)
            {
                uint2 ditherPixel = uint2((int2(pixel) + int2(pc.camera.zw)) - int2(rasterOrigins[depth]));
                uint quadrant = ((ditherPixel.x >> bit) & 1u) + (((ditherPixel.y >> bit) & 1u) * 2u);
                rank += (quadrant << (2u * (2u - bit)));
            }
            float normalized = floor((((float(rank) + 0.5) / 64.0) * 255.0) + 0.5) / 255.0;
            float4 _4210 = color_2;
            float _4218 = color_2.w;
            float3 _4220 = fast::clamp(_4210.xyz + float3((normalized - 0.5) / 255.0), float3(0.0), float3(_4218));
            color_2.x = _4220.x;
            color_2.y = _4220.y;
            color_2.z = _4220.z;
        }
        color_2 *= (coverage_2 * ((depth == 0u) ? viewportCoverage : 1.0));
        if ((paintFlags & 4u) != 0u)
        {
            float4 param_49 = color_2;
            color_2 = shaderColor(param_49);
        }
        for (uint s_5 = 0u; s_5 < 4u; s_5++)
        {
            if ((coveredSamples & (1u << s_5)) == 0u)
            {
                continue;
            }
            float4 param_50 = color_2;
            float4 param_51 = layers[(depth * 4u) + s_5];
            float4 _4272 = over(param_50, param_51);
            layers[(depth * 4u) + s_5] = _4272;
        }
    }
    uint _4289;
    if (strokeOverflow)
    {
        _4289 = pack_float_to_unorm4x8(float4(1.0, 0.0, 1.0, 1.0));
    }
    else
    {
        float4 param_52 = layers[0];
        float4 param_53 = layers[1];
        float4 param_54 = layers[2];
        float4 param_55 = layers[3];
        _4289 = pack_float_to_unorm4x8(resolveSamples(param_52, param_53, param_54, param_55));
    }
    pc.pixels->data[(pixel.y * pc.width) + pixel.x] = _4289;
}
