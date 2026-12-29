// Generated from vector_stroke.comp.spv by scripts/Build-MetalShaders.ps1.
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
[[clang::optnone]] T spvFAdd(T l, T r)
{
    return fma(T(1), l, r);
}

template<typename T>
[[clang::optnone]] T spvFSub(T l, T r)
{
    return fma(T(-1), r, l);
}

struct Scene;
struct Targets;
struct Output;
struct Target;

struct DashCurve
{
    float4 ab;
    float4 cd;
    short cubic;
    float3 weights;
};

struct Parameters
{
    device Scene* scene;
    device Targets* targets;
    float2 scale;
    float2 origin;
    uint programCount;
    uint first;
};

struct Scene
{
    float4 data[1];
};

struct Target
{
    device Output* edges;
    uint capacity;
    uint count;
    uint offset;
    uint reserved0;
    uint reserved1;
    uint reserved2;
};

struct Output
{
    float4 data[1];
};

struct Targets
{
    Target data[1];
};

constant uint VectorSceneProtocolVersion_tmp [[function_constant(1)]];
constant uint VectorSceneProtocolVersion = is_function_constant_defined(VectorSceneProtocolVersion_tmp) ? VectorSceneProtocolVersion_tmp : 6u;
constant bool _3977 = (VectorSceneProtocolVersion != 6u);

struct Target_1
{
    device Output* edges;
    uint capacity;
    uint count;
    uint offset;
    uint reserved0;
    uint reserved1;
    uint reserved2;
};

constant uint3 gl_WorkGroupSize [[maybe_unused]] = uint3(64u, 1u, 1u);

static inline __attribute__((always_inline))
void dashBegin(thread const uint& path, constant Parameters& pc, thread int& dashTop, thread uint& dashCurveIndex, thread uint& dashCurveCount, thread uint& dashPath)
{
    dashTop = 0;
    dashCurveIndex = 0u;
    dashCurveCount = uint(pc.scene->data[path].x);
    dashPath = path;
}

static inline __attribute__((always_inline))
DashCurve dashRead(thread const uint& path, thread const uint& index, constant Parameters& pc)
{
    uint at = (path + 1u) + (index * 3u);
    float4 meta = pc.scene->data[at + 2u];
    float3 _1725;
    if (meta.x == 2.0)
    {
        _1725 = meta.yzw;
    }
    else
    {
        _1725 = float3(0.0);
    }
    return DashCurve{ pc.scene->data[at], pc.scene->data[at + 1u], short(meta.x == 1.0), _1725 };
}

static inline __attribute__((always_inline))
void storeDashCurve(thread const int& index, thread const DashCurve& curve, thread spvUnsafeArray<float4, 22>& dashStackAB, thread spvUnsafeArray<float4, 22>& dashStackCD, thread spvUnsafeArray<float4, 22>& dashStackTypeAndWeights)
{
    dashStackAB[index] = curve.ab;
    dashStackCD[index] = curve.cd;
    dashStackTypeAndWeights[index] = float4(float(bool(curve.cubic)), curve.weights);
}

static inline __attribute__((always_inline))
DashCurve loadDashCurve(thread const int& index, thread spvUnsafeArray<float4, 22>& dashStackAB, thread spvUnsafeArray<float4, 22>& dashStackCD, thread spvUnsafeArray<float4, 22>& dashStackTypeAndWeights)
{
    float4 typeAndWeights = dashStackTypeAndWeights[index];
    return DashCurve{ dashStackAB[index], dashStackCD[index], short(typeAndWeights.x != 0.0), typeAndWeights.yzw };
}

static inline __attribute__((always_inline))
float conicSecondDerivativeBound(thread float2& a, thread float2& b, thread float2& c, thread const float3& weights)
{
    float2 center = (fast::min(fast::min(a, b), c) + fast::max(fast::max(a, b), c)) * 0.5;
    a -= center;
    b -= center;
    c -= center;
    float minimum = fast::min(weights.x, fast::min(weights.y, weights.z));
    float maximum = fast::max(weights.x, fast::max(weights.y, weights.z));
    float magnitude = fast::max(length(a), fast::max(length(b), length(c))) * maximum;
    float2 n0 = a * weights.x;
    float2 n1 = b * weights.y;
    float2 n2 = c * weights.z;
    float first = 2.0 * fast::max(length(n1 - n0), length(n2 - n1));
    float second = 2.0 * length((n0 - (n1 * 2.0)) + n2);
    float d1 = 2.0 * fast::max(abs(weights.y - weights.x), abs(weights.z - weights.y));
    float d2 = 2.0 * abs((weights.x - (2.0 * weights.y)) + weights.z);
    return ((second / minimum) + (((magnitude * d2) + ((2.0 * first) * d1)) / (minimum * minimum))) + ((((2.0 * magnitude) * d1) * d1) / ((minimum * minimum) * minimum));
}

static inline __attribute__((always_inline))
void dashSplit(thread const DashCurve& curve, thread const float& t, thread DashCurve& left, thread DashCurve& right)
{
    if (curve.weights.x > 0.0)
    {
        float3 a = float3(curve.ab.xy * curve.weights.x, curve.weights.x);
        float3 b = float3(curve.ab.zw * curve.weights.y, curve.weights.y);
        float3 c = float3(curve.cd.zw * curve.weights.z, curve.weights.z);
        float3 ab = (a * (1.0 - t)) + (b * t);
        float3 bc = (b * (1.0 - t)) + (c * t);
        float3 middle = (ab * (1.0 - t)) + (bc * t);
        float2 point = middle.xy / float2(middle.z);
        left = DashCurve{ float4(curve.ab.xy, ab.xy / float2(ab.z)), float4(point.xyxy), short(false), float3(a.z, ab.z, middle.z) };
        right = DashCurve{ float4(point, bc.xy / float2(bc.z)), float4(curve.cd.zw, curve.cd.zw), short(false), float3(middle.z, bc.z, c.z) };
        return;
    }
    float2 a_1 = spvFAdd(curve.ab.xy * spvFSub(1.0, t), curve.ab.zw * t);
    float2 b_1 = spvFAdd(curve.ab.zw * spvFSub(1.0, t), curve.cd.xy * t);
    float2 c_1 = spvFAdd(curve.cd.xy * spvFSub(1.0, t), curve.cd.zw * t);
    float2 d = spvFAdd(a_1 * spvFSub(1.0, t), b_1 * t);
    float2 e = spvFAdd(b_1 * spvFSub(1.0, t), c_1 * t);
    float2 p = spvFAdd(d * spvFSub(1.0, t), e * t);
    if (!bool(curve.cubic))
    {
        p = spvFAdd(curve.ab.xy * spvFSub(1.0, t), curve.cd.zw * t);
    }
    DashCurve _1956;
    if (bool(curve.cubic))
    {
        _1956 = DashCurve{ float4(curve.ab.xy, a_1), float4(d, p), short(true), float3(0.0) };
    }
    else
    {
        _1956 = DashCurve{ float4(curve.ab.xy, curve.ab.xy), float4(p.xyxy), short(false), float3(0.0) };
    }
    left = _1956;
    DashCurve _1998;
    if (bool(curve.cubic))
    {
        _1998 = DashCurve{ float4(p, e), float4(c_1, curve.cd.zw), short(true), float3(0.0) };
    }
    else
    {
        _1998 = DashCurve{ float4(p.xyxy), float4(curve.cd.zw, curve.cd.zw), short(false), float3(0.0) };
    }
    right = _1998;
}

static inline __attribute__((always_inline))
bool dashNext(thread uint& curveIndex, thread float2& parameters, thread float2& first, thread float2& last, constant Parameters& pc, thread bool& overflow, thread spvUnsafeArray<float4, 22>& dashStackAB, thread spvUnsafeArray<float4, 22>& dashStackCD, thread spvUnsafeArray<float4, 22>& dashStackTypeAndWeights, thread int& dashTop, thread uint& dashCurveIndex, thread uint& dashCurveCount, thread uint& dashPath, thread spvUnsafeArray<float2, 22>& dashParameters, thread float& dashTolerance)
{
    DashCurve param_11;
    DashCurve param_12;
    for (uint _step = 0u; _step < 1000000u; _step++)
    {
        if (dashTop == 0)
        {
            if (dashCurveIndex >= dashCurveCount)
            {
                return false;
            }
            uint _2231 = dashCurveIndex;
            dashCurveIndex = _2231 + uint(1);
            uint param = dashPath;
            uint param_1 = _2231;
            int param_2 = 0;
            DashCurve param_3 = dashRead(param, param_1, pc);
            storeDashCurve(param_2, param_3, dashStackAB, dashStackCD, dashStackTypeAndWeights);
            dashParameters[0] = float2(0.0, 1.0);
            dashTop = 1;
        }
        dashTop--;
        int param_4 = dashTop;
        DashCurve curve = loadDashCurve(param_4, dashStackAB, dashStackCD, dashStackTypeAndWeights);
        float2 interval = dashParameters[dashTop];
        float2 chordA = spvFAdd(curve.ab.xy * 0.666666686534881591796875, curve.cd.zw / float2(3.0));
        float2 chordB = spvFAdd(curve.ab.xy * 0.3333333432674407958984375, curve.cd.zw * 0.666666686534881591796875);
        float2 error = fast::max(abs(curve.ab.zw - chordA), abs(curve.cd.xy - chordB));
        if (curve.weights.x > 0.0)
        {
            float2 param_5 = curve.ab.xy;
            float2 param_6 = curve.ab.zw;
            float2 param_7 = curve.cd.zw;
            float3 param_8 = curve.weights;
            float _2312 = conicSecondDerivativeBound(param_5, param_6, param_7, param_8);
            error = float2(_2312 / 8.0);
        }
        bool _2318 = !bool(curve.cubic);
        bool _2324;
        if (_2318)
        {
            _2324 = curve.weights.x == 0.0;
        }
        else
        {
            _2324 = _2318;
        }
        bool _2336;
        if (!_2324)
        {
            _2336 = fast::max(error.x, error.y) <= dashTolerance;
        }
        else
        {
            _2336 = _2324;
        }
        if (_2336)
        {
            if (all(curve.ab.xy == curve.cd.zw))
            {
                continue;
            }
            curveIndex = dashCurveIndex - 1u;
            parameters = interval;
            first = curve.ab.xy;
            last = curve.cd.zw;
            return true;
        }
        bool _2362 = dashTop >= 20;
        bool _2373;
        if (!_2362)
        {
            _2373 = (interval.y - interval.x) <= 9.5367431640625e-07;
        }
        else
        {
            _2373 = _2362;
        }
        if (_2373)
        {
            overflow = true;
            return false;
        }
        DashCurve param_9 = curve;
        float param_10 = 0.5;
        dashSplit(param_9, param_10, param_11, param_12);
        DashCurve left = param_11;
        DashCurve right = param_12;
        float middle = (interval.x + interval.y) * 0.5;
        int param_13 = dashTop;
        DashCurve param_14 = right;
        storeDashCurve(param_13, param_14, dashStackAB, dashStackCD, dashStackTypeAndWeights);
        int _2399 = dashTop;
        dashTop = _2399 + 1;
        dashParameters[_2399] = float2(middle, interval.y);
        int param_15 = dashTop;
        DashCurve param_16 = left;
        storeDashCurve(param_15, param_16, dashStackAB, dashStackCD, dashStackTypeAndWeights);
        int _2411 = dashTop;
        dashTop = _2411 + 1;
        dashParameters[_2411] = float2(interval.x, middle);
    }
    overflow = true;
    return false;
}

static inline __attribute__((always_inline))
float dashLength(thread const uint& path, constant Parameters& pc, thread bool& overflow, thread spvUnsafeArray<float4, 22>& dashStackAB, thread spvUnsafeArray<float4, 22>& dashStackCD, thread spvUnsafeArray<float4, 22>& dashStackTypeAndWeights, thread int& dashTop, thread uint& dashCurveIndex, thread uint& dashCurveCount, thread uint& dashPath, thread spvUnsafeArray<float2, 22>& dashParameters, thread float& dashTolerance)
{
    uint param = path;
    dashBegin(param, pc, dashTop, dashCurveIndex, dashCurveCount, dashPath);
    float _distance = 0.0;
    uint param_1;
    float2 param_2;
    float2 param_3;
    float2 param_4;
    for (;;)
    {
        bool _2439 = dashNext(param_1, param_2, param_3, param_4, pc, overflow, dashStackAB, dashStackCD, dashStackTypeAndWeights, dashTop, dashCurveIndex, dashCurveCount, dashPath, dashParameters, dashTolerance);
        uint _2440 = param_1;
        uint curve = _2440;
        float2 _2441 = param_2;
        float2 parameters = _2441;
        float2 _2442 = param_3;
        float2 first = _2442;
        float2 _2443 = param_4;
        float2 last = _2443;
        if (_2439)
        {
            _distance += length(last - first);
            continue;
        }
        else
        {
            break;
        }
    }
    return _distance;
}

static inline __attribute__((always_inline))
float2 unitVector(thread float2& v)
{
    float m = fast::max(abs(v.x), abs(v.y));
    if (m == 0.0)
    {
        return float2(0.0);
    }
    v /= float2(m);
    return v / float2(length(v));
}

static inline __attribute__((always_inline))
void edge(thread float2& a, thread float2& b, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase)
{
    a = (mapping * a) + translation;
    b = (mapping * b) + translation;
    a = ((rint(((a * pc.scale) + pc.origin) * 256.0) / float2(256.0)) - pc.origin) / pc.scale;
    b = ((rint(((b * pc.scale) + pc.origin) * 256.0) / float2(256.0)) - pc.origin) / pc.scale;
    if (all(a == b))
    {
        return;
    }
    if (a.y == b.y)
    {
        return;
    }
    if (cursor >= capacity)
    {
        overflow = true;
        return;
    }
    destination->data[base + cursor] = float4(a, b);
    float height = bounds.w - bounds.y;
    uint _636;
    if (height <= 0.0)
    {
        _636 = 0u;
    }
    else
    {
        _636 = uint(fast::clamp(floor(((fast::min(a.y, b.y) - bounds.y) / height) * 64.0), 0.0, 63.0));
    }
    uint first = _636;
    uint _660;
    if (height <= 0.0)
    {
        _660 = 0u;
    }
    else
    {
        _660 = uint(fast::clamp(floor(((fast::max(a.y, b.y) - bounds.y) / height) * 64.0), 0.0, 63.0));
    }
    uint last = _660;
    for (uint i = first; i <= last; i++)
    {
        float4 range = destination->data[bandBase + i];
        range.x = fast::min(range.x, float(cursor));
        range.y = fast::max(range.y, float(cursor + 1u));
        destination->data[bandBase + i] = range;
    }
    cursor++;
}

static inline __attribute__((always_inline))
float2 normalVector(thread const float2& tangent, thread float& radius)
{
    return float2(-tangent.y, tangent.x) * radius;
}

static inline __attribute__((always_inline))
void triangle(thread float2& a, thread const float2& b, thread float2& c, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase)
{
    float2 first = b - a;
    float2 second = c - a;
    if (((first.x * second.y) - (first.y * second.x)) < 0.0)
    {
        float2 swap = a;
        a = c;
        c = swap;
    }
    float2 param = a;
    float2 param_1 = b;
    edge(param, param_1, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
    float2 param_2 = b;
    float2 param_3 = c;
    edge(param_2, param_3, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
    float2 param_4 = c;
    float2 param_5 = a;
    edge(param_4, param_5, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
}

static inline __attribute__((always_inline))
void conicDerivative(thread const float2& a, thread const float2& b, thread const float2& c, thread const float3& weights, thread float2& quadratic, thread float2& linear, thread float2& constant0)
{
    float2 n0 = a * weights.x;
    float2 n1 = ((b * weights.y) - n0) * 2.0;
    float2 n2 = (n0 - ((b * 2.0) * weights.y)) + (c * weights.z);
    float d1 = 2.0 * (weights.y - weights.x);
    float d2 = (weights.x - (2.0 * weights.y)) + weights.z;
    constant0 = (n1 * weights.x) - (n0 * d1);
    linear = ((n2 * weights.x) - (n0 * d2)) * 2.0;
    quadratic = (n2 * d1) - (n1 * d2);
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
void evaluate(thread const float4& ab, thread const float4& cd, thread const float& t, thread const float3& weights, thread float2& point, thread float2& tangent)
{
    if (weights.x > 0.0)
    {
        float2 param = ab.xy;
        float2 param_1 = ab.zw;
        float2 param_2 = cd.zw;
        float3 param_3 = weights;
        float param_4 = t;
        point = conicPoint(param, param_1, param_2, param_3, param_4);
        float2 param_5 = ab.xy;
        float2 param_6 = ab.zw;
        float2 param_7 = cd.zw;
        float3 param_8 = weights;
        float2 param_9;
        float2 param_10;
        float2 param_11;
        conicDerivative(param_5, param_6, param_7, param_8, param_9, param_10, param_11);
        float2 quadratic = param_9;
        float2 linear = param_10;
        float2 constant0 = param_11;
        float2 param_12 = (((quadratic * t) + linear) * t) + constant0;
        float2 _812 = unitVector(param_12);
        tangent = _812;
        return;
    }
    float2 a = spvFAdd(ab.xy * spvFSub(1.0, t), ab.zw * t);
    float2 b = spvFAdd(ab.zw * spvFSub(1.0, t), cd.xy * t);
    float2 c = spvFAdd(cd.xy * spvFSub(1.0, t), cd.zw * t);
    float2 d = spvFAdd(a * spvFSub(1.0, t), b * t);
    float2 e = spvFAdd(b * spvFSub(1.0, t), c * t);
    point = (d * (1.0 - t)) + (e * t);
    float2 param_13 = e - d;
    float2 _877 = unitVector(param_13);
    tangent = _877;
}

static inline __attribute__((always_inline))
float radialRoot(thread const float4& ab, thread const float4& cd, thread const float2& tangent, thread const float3& weights)
{
    float2 c = ab.zw - ab.xy;
    float2 middle = cd.xy - ab.zw;
    float2 b = middle - c;
    float2 a = (cd.zw - ab.xy) - (middle * 3.0);
    if (weights.x > 0.0)
    {
        float2 param = ab.xy;
        float2 param_1 = ab.zw;
        float2 param_2 = cd.zw;
        float3 param_3 = weights;
        float2 param_4;
        float2 param_5;
        float2 param_6;
        conicDerivative(param, param_1, param_2, param_3, param_4, param_5, param_6);
        a = param_4;
        b = param_5;
        c = param_6;
        b *= 0.5;
    }
    float2 normal = float2(-tangent.y, tangent.x);
    float qa = dot(normal, a);
    float qb = 2.0 * dot(normal, b);
    float qc = dot(normal, c);
    uint count = 0u;
    spvUnsafeArray<float, 2> roots;
    if (qa == 0.0)
    {
        if (qb != 0.0)
        {
            uint _961 = count;
            count = _961 + uint(1);
            roots[_961] = (-qc) / qb;
        }
    }
    else
    {
        float discriminant = (qb * qb) - ((4.0 * qa) * qc);
        if (discriminant >= 0.0)
        {
            float q = (-0.5) * (qb + (((qb < 0.0) ? (-1.0) : 1.0) * sqrt(discriminant)));
            if (q == 0.0)
            {
                uint _999 = count;
                count = _999 + uint(1);
                roots[_999] = (-qb) / (2.0 * qa);
            }
            else
            {
                uint _1008 = count;
                count = _1008 + uint(1);
                roots[_1008] = q / qa;
                uint _1014 = count;
                count = _1014 + uint(1);
                roots[_1014] = qc / q;
            }
        }
    }
    float2 param_11;
    float2 param_12;
    for (uint i = 0u; i < count; i++)
    {
        float t = roots[i];
        if ((t <= 0.0) || (t >= 1.0))
        {
            continue;
        }
        float4 param_7 = ab;
        float4 param_8 = cd;
        float param_9 = t;
        float3 param_10 = weights;
        evaluate(param_7, param_8, param_9, param_10, param_11, param_12);
        float2 p = param_11;
        float2 direction = param_12;
        if (dot(direction, tangent) > 0.0)
        {
            return t;
        }
    }
    return 2.0;
}

static inline __attribute__((always_inline))
void emitPrimitive(thread const float4& ab, thread const float4& cd, thread const uint& kind, thread const float& rotation, thread float4& tangents, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0)
{
    float3 _1072;
    if (kind == 7u)
    {
        _1072 = tangents.xyz;
    }
    else
    {
        _1072 = float3(0.0);
    }
    float3 weights = _1072;
    if (kind == 7u)
    {
        float2 param = ab.zw - ab.xy;
        float2 _1090 = unitVector(param);
        float2 param_1 = cd.zw - ab.zw;
        float2 _1097 = unitVector(param_1);
        tangents = float4(_1090, _1097);
    }
    if ((kind >= 4u) && (kind != 7u))
    {
        float2 param_2 = ab.xy;
        float2 param_3 = ab.zw;
        edge(param_2, param_3, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
        float2 param_4 = ab.zw;
        float2 param_5 = cd.xy;
        edge(param_4, param_5, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
        if (kind == 5u)
        {
            float2 param_6 = cd.xy;
            float2 param_7 = cd.zw;
            edge(param_6, param_7, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
            float2 param_8 = cd.zw;
            float2 param_9 = ab.xy;
            edge(param_8, param_9, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
        }
        else
        {
            float2 param_10 = cd.xy;
            float2 param_11 = ab.xy;
            edge(param_10, param_11, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
        }
    }
    else
    {
        if (kind == 2u)
        {
            uint count = max(1u, uint(ceil(1.57079637050628662109375 / angle)));
            float2 previous = float2(0.0, radius);
            float2 _1189;
            for (uint i = 1u; i <= count; i++)
            {
                float theta = (3.1415927410125732421875 * float(i)) / float(count);
                if (i == count)
                {
                    _1189 = float2(-1.0, 0.0);
                }
                else
                {
                    _1189 = float2(cos(theta), sin(theta));
                }
                float2 tangent = _1189;
                float2 param_12 = tangent;
                float2 normal = normalVector(param_12, radius);
                float2 param_13 = ab.xy + previous;
                float2 param_14 = ab.xy + normal;
                float2 param_15 = ab.xy - normal;
                triangle(param_13, param_14, param_15, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                float2 param_16 = ab.xy + previous;
                float2 param_17 = ab.xy - normal;
                float2 param_18 = ab.xy - previous;
                triangle(param_16, param_17, param_18, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                previous = normal;
            }
        }
        else
        {
            if (kind == 3u)
            {
                uint count_1 = max(1u, uint(ceil((abs(rotation) * 0.5) / angle)));
                float start = precise::atan2(ab.w, ab.z);
                float2 previous_1 = ab.xy + (ab.zw * radius);
                bool reverse = rotation < 0.0;
                if (reverse)
                {
                    float2 param_19 = previous_1;
                    float2 param_20 = ab.xy;
                    edge(param_19, param_20, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                }
                else
                {
                    float2 param_21 = ab.xy;
                    float2 param_22 = previous_1;
                    edge(param_21, param_22, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                }
                float2 _1309;
                for (uint i_1 = 1u; i_1 <= count_1; i_1++)
                {
                    float theta_1 = start + ((rotation * float(i_1)) / float(count_1));
                    if (i_1 == count_1)
                    {
                        _1309 = cd.xy;
                    }
                    else
                    {
                        _1309 = float2(cos(theta_1), sin(theta_1));
                    }
                    float2 normal_1 = _1309;
                    float2 point = ab.xy + (normal_1 * radius);
                    if (reverse)
                    {
                        float2 param_23 = point;
                        float2 param_24 = previous_1;
                        edge(param_23, param_24, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                    }
                    else
                    {
                        float2 param_25 = previous_1;
                        float2 param_26 = point;
                        edge(param_25, param_26, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                    }
                    previous_1 = point;
                }
                if (reverse)
                {
                    float2 param_27 = ab.xy;
                    float2 param_28 = previous_1;
                    edge(param_27, param_28, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                }
                else
                {
                    float2 param_29 = previous_1;
                    float2 param_30 = ab.xy;
                    edge(param_29, param_30, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                }
            }
            else
            {
                float2 differenceA = device0 * ((ab.xy - (ab.zw * 2.0)) + cd.xy);
                float2 differenceB = device0 * ((ab.zw - (cd.xy * 2.0)) + cd.zw);
                uint _1390;
                if (kind == 1u)
                {
                    _1390 = 1u;
                }
                else
                {
                    _1390 = max(1u, uint(ceil(sqrt(3.0 * fast::max(length(differenceA), length(differenceB))))));
                }
                uint positional = _1390;
                if (kind == 7u)
                {
                    float2 param_31 = device0 * ab.xy;
                    float2 param_32 = device0 * ab.zw;
                    float2 param_33 = device0 * cd.zw;
                    float3 param_34 = weights;
                    float _1426 = conicSecondDerivativeBound(param_31, param_32, param_33, param_34);
                    positional = max(1u, uint(ceil(sqrt(_1426 * 0.5))));
                }
                uint _1435;
                if (kind == 1u)
                {
                    _1435 = 1u;
                }
                else
                {
                    _1435 = max(1u, uint(ceil((abs(rotation) * 0.5) / angle)));
                }
                uint radial = _1435;
                float start_1 = precise::atan2(tangents.y, tangents.x);
                uint p = 1u;
                uint r = 1u;
                float radialT = 2.0;
                float2 radialTangent = float2(0.0);
                while (r < radial)
                {
                    float theta_2 = start_1 + ((rotation * float(r)) / float(radial));
                    radialTangent = float2(cos(theta_2), sin(theta_2));
                    float4 param_35 = ab;
                    float4 param_36 = cd;
                    float2 param_37 = radialTangent;
                    float3 param_38 = weights;
                    radialT = radialRoot(param_35, param_36, param_37, param_38);
                    if (radialT < 1.0)
                    {
                        break;
                    }
                    r++;
                }
                float2 previous_2 = ab.xy;
                float2 param_39 = tangents.xy;
                float2 previousNormal = normalVector(param_39, radius);
                float _1521;
                float2 point_1;
                float2 tangent_1;
                float2 param_44;
                float2 param_45;
                float2 param_50;
                float2 param_51;
                while ((p <= positional) || (r < radial))
                {
                    if (p <= positional)
                    {
                        _1521 = float(p) / float(positional);
                    }
                    else
                    {
                        _1521 = 2.0;
                    }
                    float positionalT = _1521;
                    if (positionalT <= radialT)
                    {
                        if (p == positional)
                        {
                            point_1 = cd.zw;
                            tangent_1 = tangents.zw;
                        }
                        else
                        {
                            float4 param_40 = ab;
                            float4 param_41 = cd;
                            float param_42 = positionalT;
                            float3 param_43 = weights;
                            evaluate(param_40, param_41, param_42, param_43, param_44, param_45);
                            point_1 = param_44;
                            tangent_1 = param_45;
                        }
                        p++;
                    }
                    else
                    {
                        float4 param_46 = ab;
                        float4 param_47 = cd;
                        float param_48 = radialT;
                        float3 param_49 = weights;
                        evaluate(param_46, param_47, param_48, param_49, param_50, param_51);
                        point_1 = param_50;
                        tangent_1 = param_51;
                        tangent_1 = radialTangent;
                        r++;
                        radialT = 2.0;
                        while (r < radial)
                        {
                            float theta_3 = start_1 + ((rotation * float(r)) / float(radial));
                            radialTangent = float2(cos(theta_3), sin(theta_3));
                            float4 param_52 = ab;
                            float4 param_53 = cd;
                            float2 param_54 = radialTangent;
                            float3 param_55 = weights;
                            radialT = radialRoot(param_52, param_53, param_54, param_55);
                            if (radialT < 1.0)
                            {
                                break;
                            }
                            r++;
                        }
                    }
                    float2 param_56 = tangent_1;
                    float2 normal_2 = normalVector(param_56, radius);
                    float2 param_57 = previous_2 + previousNormal;
                    float2 param_58 = point_1 + normal_2;
                    float2 param_59 = point_1 - normal_2;
                    triangle(param_57, param_58, param_59, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                    float2 param_60 = previous_2 + previousNormal;
                    float2 param_61 = point_1 - normal_2;
                    float2 param_62 = previous_2 - previousNormal;
                    triangle(param_60, param_61, param_62, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase);
                    previous_2 = point_1;
                    previousNormal = normal_2;
                }
            }
        }
    }
}

static inline __attribute__((always_inline))
float dashCross(thread const float2& a, thread const float2& b)
{
    return (a.x * b.y) - (a.y * b.x);
}

static inline __attribute__((always_inline))
void dashPolygon(thread float2& a, thread float2& b, thread float2& c, thread float2& d, thread const uint& count, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0)
{
    float2 param = b - a;
    float2 param_1 = c - a;
    float _2955;
    if (count == 4u)
    {
        float2 param_2 = c - a;
        float2 param_3 = d - a;
        _2955 = dashCross(param_2, param_3);
    }
    else
    {
        _2955 = 0.0;
    }
    float area = dashCross(param, param_1) + _2955;
    if (area < 0.0)
    {
        float2 swap = a;
        a = (count == 4u) ? d : c;
        if (count == 4u)
        {
            d = swap;
        }
        else
        {
            c = swap;
        }
        if (count == 4u)
        {
            swap = b;
            b = c;
            c = swap;
        }
    }
    float4 param_4 = float4(a, b);
    float4 param_5 = float4(c, d);
    uint param_6 = (count == 4u) ? 5u : 4u;
    float param_7 = 0.0;
    float4 param_8 = float4(0.0);
    emitPrimitive(param_4, param_5, param_6, param_7, param_8, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
}

static inline __attribute__((always_inline))
void dashCap(thread const float2& point, thread const float2& tangent, thread const uint& cap, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0)
{
    if (cap == 1u)
    {
        float4 param = float4(point, 0.0, 0.0);
        float4 param_1 = float4(0.0);
        uint param_2 = 2u;
        float param_3 = 0.0;
        float4 param_4 = float4(0.0);
        emitPrimitive(param, param_1, param_2, param_3, param_4, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
    }
    if (cap == 2u)
    {
        float2 param_5 = tangent;
        float2 n = normalVector(param_5, radius);
        float2 end = point + (tangent * radius);
        float2 param_6 = point + n;
        float2 param_7 = end + n;
        float2 param_8 = end - n;
        float2 param_9 = point - n;
        uint param_10 = 4u;
        dashPolygon(param_6, param_7, param_8, param_9, param_10, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
    }
}

static inline __attribute__((always_inline))
float2 dashTangent(thread const DashCurve& curve, thread const bool& end)
{
    if (curve.weights.x > 0.0)
    {
        float2 _2083;
        if (end)
        {
            _2083 = curve.cd.zw - curve.ab.zw;
        }
        else
        {
            _2083 = curve.ab.zw - curve.ab.xy;
        }
        float2 tangent = _2083;
        float2 _2105;
        if (all(tangent == float2(0.0)))
        {
            _2105 = curve.cd.zw - curve.ab.xy;
        }
        else
        {
            _2105 = tangent;
        }
        float2 param = _2105;
        float2 _2119 = unitVector(param);
        return _2119;
    }
    if (!bool(curve.cubic))
    {
        float2 param_1 = curve.cd.zw - curve.ab.xy;
        float2 _2134 = unitVector(param_1);
        return _2134;
    }
    float2 _2138;
    if (end)
    {
        _2138 = curve.cd.zw - curve.cd.xy;
    }
    else
    {
        _2138 = curve.ab.zw - curve.ab.xy;
    }
    float2 tangent_1 = _2138;
    if (all(tangent_1 == float2(0.0)))
    {
        float2 _2163;
        if (end)
        {
            _2163 = curve.cd.zw - curve.ab.zw;
        }
        else
        {
            _2163 = curve.cd.xy - curve.ab.xy;
        }
        tangent_1 = _2163;
    }
    if (all(tangent_1 == float2(0.0)))
    {
        tangent_1 = curve.cd.zw - curve.ab.xy;
    }
    float2 param_2 = tangent_1;
    float2 _2196 = unitVector(param_2);
    return _2196;
}

static inline __attribute__((always_inline))
DashCurve dashSlice(thread DashCurve& curve, thread const float& first, thread const float& last)
{
    DashCurve left;
    DashCurve right;
    if (first != 0.0)
    {
        DashCurve param = curve;
        float param_1 = first;
        DashCurve param_2;
        DashCurve param_3;
        dashSplit(param, param_1, param_2, param_3);
        left = param_2;
        right = param_3;
        curve = right;
    }
    if (last != 1.0)
    {
        DashCurve param_4 = curve;
        float param_5 = (last - first) / (1.0 - first);
        DashCurve param_6;
        DashCurve param_7;
        dashSplit(param_4, param_5, param_6, param_7);
        left = param_6;
        right = param_7;
        curve = left;
    }
    return curve;
}

static inline __attribute__((always_inline))
void dashJoin(thread const float2& point, thread const float2& first, thread const float2& last, thread const uint& join, thread const float& miter, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0)
{
    float2 param = first;
    float2 param_1 = last;
    float _cross = dashCross(param, param_1);
    float cosine = fast::clamp(dot(first, last), -1.0, 1.0);
    if (join == 1u)
    {
        if (_cross == 0.0)
        {
            if (cosine < 0.0)
            {
                float2 param_2 = point;
                float2 param_3 = first;
                uint param_4 = 1u;
                dashCap(param_2, param_3, param_4, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
            }
        }
        else
        {
            float _sign = (_cross > 0.0) ? (-1.0) : 1.0;
            float2 a = float2(-first.y, first.x) * _sign;
            float2 b = float2(-last.y, last.x) * _sign;
            float4 param_5 = float4(point, a);
            float4 param_6 = float4(b, 0.0, 0.0);
            uint param_7 = 3u;
            float param_8 = ((_cross < 0.0) ? (-1.0) : 1.0) * acos(cosine);
            float4 param_9 = float4(0.0);
            emitPrimitive(param_5, param_6, param_7, param_8, param_9, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        }
    }
    else
    {
        if (abs(_cross) > 9.9999997473787516355514526367188e-06)
        {
            float _sign_1 = (_cross > 0.0) ? (-1.0) : 1.0;
            float2 a_1 = float2(-first.y, first.x) * (radius * _sign_1);
            float2 b_1 = float2(-last.y, last.x) * (radius * _sign_1);
            float2 sum = a_1 + b_1;
            float2 intersection = sum * ((radius * radius) / dot(sum, a_1));
            bool _3187 = join == 0u;
            bool _3196;
            if (_3187)
            {
                _3196 = length(intersection) <= (radius * miter);
            }
            else
            {
                _3196 = _3187;
            }
            if (_3196)
            {
                float2 param_10 = point + a_1;
                float2 param_11 = point + intersection;
                float2 param_12 = point + b_1;
                float2 param_13 = point;
                uint param_14 = 4u;
                dashPolygon(param_10, param_11, param_12, param_13, param_14, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
            }
            else
            {
                float2 param_15 = point + a_1;
                float2 param_16 = point;
                float2 param_17 = point + b_1;
                float2 param_18 = float2(0.0);
                uint param_19 = 3u;
                dashPolygon(param_15, param_16, param_17, param_18, param_19, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
            }
        }
    }
}

static inline __attribute__((always_inline))
void dashPatch(thread const DashCurve& curve, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0)
{
    DashCurve param = curve;
    bool param_1 = false;
    float2 first = dashTangent(param, param_1);
    DashCurve param_2 = curve;
    bool param_3 = true;
    float2 last = dashTangent(param_2, param_3);
    float2 param_4 = first;
    float2 param_5 = last;
    float rotation = precise::atan2(dashCross(param_4, param_5), dot(first, last));
    float2 param_6 = curve.cd.xy - curve.ab.xy;
    float2 param_7 = curve.cd.zw - curve.ab.zw;
    float turn = dashCross(param_6, param_7);
    if ((turn > 0.0) && (rotation < 0.0))
    {
        rotation += 6.283185482025146484375;
    }
    if ((turn < 0.0) && (rotation > 0.0))
    {
        rotation -= 6.283185482025146484375;
    }
    uint _2585;
    if (curve.weights.x > 0.0)
    {
        _2585 = 7u;
    }
    else
    {
        _2585 = bool(curve.cubic) ? 0u : 1u;
    }
    float4 _2595;
    if (curve.weights.x > 0.0)
    {
        _2595 = float4(curve.weights, 0.0);
    }
    else
    {
        _2595 = float4(first, last);
    }
    float4 param_8 = curve.ab;
    float4 param_9 = curve.cd;
    uint param_10 = _2585;
    float param_11 = rotation;
    float4 param_12 = _2595;
    emitPrimitive(param_8, param_9, param_10, param_11, param_12, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
}

static inline __attribute__((always_inline))
uint dashRoots(thread const float& a, thread const float& b, thread const float& c, thread float2& roots)
{
    roots = float2(0.0);
    if (a == 0.0)
    {
        if (b == 0.0)
        {
            return 0u;
        }
        roots.x = (-c) / b;
        return 1u;
    }
    float d = (b * b) - ((4.0 * a) * c);
    if (d < 0.0)
    {
        return 0u;
    }
    float q = (-0.5) * (b + (((b < 0.0) ? (-1.0) : 1.0) * sqrt(d)));
    if (q == 0.0)
    {
        roots.x = (-b) / (2.0 * a);
        return 1u;
    }
    roots = float2(q / a, c / q);
    return 2u;
}

static inline __attribute__((always_inline))
void dashCurve(thread DashCurve& curve, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0)
{
    bool _2627 = !bool(curve.cubic);
    bool _2633;
    if (_2627)
    {
        _2633 = curve.weights.x == 0.0;
    }
    else
    {
        _2633 = _2627;
    }
    if (_2633)
    {
        DashCurve param = curve;
        dashPatch(param, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        return;
    }
    float2 c = curve.ab.zw - curve.ab.xy;
    float2 middle = curve.cd.xy - curve.ab.zw;
    float2 b = middle - c;
    float2 a = (curve.cd.zw - curve.ab.xy) - (middle * 3.0);
    if (curve.weights.x > 0.0)
    {
        float2 param_1 = curve.ab.xy;
        float2 param_2 = curve.ab.zw;
        float2 param_3 = curve.cd.zw;
        float3 param_4 = curve.weights;
        float2 param_5;
        float2 param_6;
        float2 param_7;
        conicDerivative(param_1, param_2, param_3, param_4, param_5, param_6, param_7);
        a = param_5;
        b = param_6;
        c = param_7;
        b *= 0.5;
    }
    float2 param_8 = a;
    float2 param_9 = b;
    float qa = dashCross(param_8, param_9);
    float2 param_10 = a;
    float2 param_11 = c;
    float qb = dashCross(param_10, param_11);
    float2 param_12 = b;
    float2 param_13 = c;
    float qc = dashCross(param_12, param_13);
    uint count;
    float2 roots;
    if (((qa == 0.0) && (qb == 0.0)) && (qc == 0.0))
    {
        float x = fast::max(abs(a.x), fast::max(abs(b.x), abs(c.x)));
        float y = fast::max(abs(a.y), fast::max(abs(b.y), abs(c.y)));
        uint _2756;
        if (x >= y)
        {
            float param_14 = a.x;
            float param_15 = 2.0 * b.x;
            float param_16 = c.x;
            float2 param_17;
            uint _2771 = dashRoots(param_14, param_15, param_16, param_17);
            roots = param_17;
            _2756 = _2771;
        }
        else
        {
            float param_18 = a.y;
            float param_19 = 2.0 * b.y;
            float param_20 = c.y;
            float2 param_21;
            uint _2785 = dashRoots(param_18, param_19, param_20, param_21);
            roots = param_21;
            _2756 = _2785;
        }
        count = _2756;
    }
    else
    {
        if (((qb * qb) - ((4.0 * qa) * qc)) < 0.0)
        {
            float _2802;
            if (qb == 0.0)
            {
                _2802 = -1.0;
            }
            else
            {
                _2802 = ((-2.0) * qc) / qb;
            }
            roots = float2(_2802);
            count = (qb == 0.0) ? 0u : 1u;
        }
        else
        {
            float param_22 = qa;
            float param_23 = qb;
            float param_24 = qc;
            float2 param_25;
            uint _2824 = dashRoots(param_22, param_23, param_24, param_25);
            roots = param_25;
            count = _2824;
        }
    }
    bool _2827 = count == 2u;
    bool _2835;
    if (_2827)
    {
        _2835 = roots.x > roots.y;
    }
    else
    {
        _2835 = _2827;
    }
    if (_2835)
    {
        roots = roots.yx;
    }
    float previous = 0.0;
    float2 priorTangent = float2(0.0);
    DashCurve param_28;
    DashCurve param_29;
    for (uint i = 0u; i < count; i++)
    {
        float cut = roots[i];
        if (((cut < 0.00048828125) || (cut >= 0.99951171875)) || (cut <= previous))
        {
            continue;
        }
        DashCurve param_26 = curve;
        float param_27 = (cut - previous) / (1.0 - previous);
        dashSplit(param_26, param_27, param_28, param_29);
        DashCurve left = param_28;
        DashCurve right = param_29;
        DashCurve param_30 = left;
        bool param_31 = false;
        if (dot(priorTangent, dashTangent(param_30, param_31)) < (-0.999000012874603271484375))
        {
            float4 param_32 = float4(left.ab.xy, 0.0, 0.0);
            float4 param_33 = float4(0.0);
            uint param_34 = 2u;
            float param_35 = 0.0;
            float4 param_36 = float4(0.0);
            emitPrimitive(param_32, param_33, param_34, param_35, param_36, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        }
        DashCurve param_37 = left;
        dashPatch(param_37, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        DashCurve param_38 = left;
        bool param_39 = true;
        priorTangent = dashTangent(param_38, param_39);
        curve = right;
        previous = cut;
    }
    DashCurve param_40 = curve;
    bool param_41 = false;
    if (dot(priorTangent, dashTangent(param_40, param_41)) < (-0.999000012874603271484375))
    {
        float4 param_42 = float4(curve.ab.xy, 0.0, 0.0);
        float4 param_43 = float4(0.0);
        uint param_44 = 2u;
        float param_45 = 0.0;
        float4 param_46 = float4(0.0);
        emitPrimitive(param_42, param_43, param_44, param_45, param_46, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
    }
    DashCurve param_47 = curve;
    dashPatch(param_47, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
}

static inline __attribute__((always_inline))
void dashInterval(thread const uint& path, thread const float& start, thread const float& end, thread const bool& omitStart, thread const bool& omitEnd, thread const uint2& style, thread const float& miter, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0, thread spvUnsafeArray<float4, 22>& dashStackAB, thread spvUnsafeArray<float4, 22>& dashStackCD, thread spvUnsafeArray<float4, 22>& dashStackTypeAndWeights, thread int& dashTop, thread uint& dashCurveIndex, thread uint& dashCurveCount, thread uint& dashPath, thread spvUnsafeArray<float2, 22>& dashParameters, thread float& dashTolerance)
{
    uint param = path;
    dashBegin(param, pc, dashTop, dashCurveIndex, dashCurveCount, dashPath);
    uint firstCurve = 4294967295u;
    uint lastCurve = 0u;
    float _distance = 0.0;
    float firstT = 0.0;
    float lastT = 1.0;
    uint param_1;
    float2 param_2;
    float2 param_3;
    float2 param_4;
    for (;;)
    {
        bool _3251 = dashNext(param_1, param_2, param_3, param_4, pc, overflow, dashStackAB, dashStackCD, dashStackTypeAndWeights, dashTop, dashCurveIndex, dashCurveCount, dashPath, dashParameters, dashTolerance);
        uint _3252 = param_1;
        uint curve = _3252;
        float2 _3253 = param_2;
        float2 parameters = _3253;
        float2 _3254 = param_3;
        float2 a = _3254;
        float2 _3255 = param_4;
        float2 b = _3255;
        if (_3251)
        {
            float next = _distance + length(b - a);
            float _length = next - _distance;
            if ((start <= next) && (end >= _distance))
            {
                float low = fast::clamp(parameters.x + (((parameters.y - parameters.x) * (start - _distance)) / _length), parameters.x, parameters.y);
                float high = fast::clamp(parameters.x + (((parameters.y - parameters.x) * (end - _distance)) / _length), parameters.x, parameters.y);
                if (firstCurve == 4294967295u)
                {
                    firstCurve = curve;
                    firstT = low;
                }
                lastCurve = curve;
                lastT = high;
            }
            if (next >= end)
            {
                break;
            }
            _distance = next;
            continue;
        }
        else
        {
            break;
        }
    }
    if (firstCurve == 4294967295u)
    {
        float2 point = pc.scene->data[path].zw;
        float2 param_5 = point;
        float2 param_6 = float2(1.0, 0.0);
        uint param_7 = style.x;
        dashCap(param_5, param_6, param_7, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        if (style.x == 2u)
        {
            float2 param_8 = point;
            float2 param_9 = float2(-1.0, 0.0);
            uint param_10 = style.x;
            dashCap(param_8, param_9, param_10, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        }
        return;
    }
    if (start == end)
    {
        uint param_11 = path;
        uint param_12 = firstCurve;
        DashCurve _dot = dashRead(param_11, param_12, pc);
        bool _3382;
        if (!bool(_dot.cubic))
        {
            _3382 = _dot.weights.x > 0.0;
        }
        else
        {
            _3382 = bool(_dot.cubic);
        }
        float2 point_1;
        float2 tangent;
        if (_3382)
        {
            float4 param_13 = _dot.ab;
            float4 param_14 = _dot.cd;
            float param_15 = firstT;
            float3 param_16 = _dot.weights;
            float2 param_17;
            float2 param_18;
            evaluate(param_13, param_14, param_15, param_16, param_17, param_18);
            point_1 = param_17;
            tangent = param_18;
        }
        else
        {
            point_1 = mix(_dot.ab.xy, _dot.cd.zw, float2(firstT));
            DashCurve param_19 = _dot;
            bool param_20 = false;
            tangent = dashTangent(param_19, param_20);
        }
        float2 param_21 = point_1;
        float2 param_22 = tangent;
        uint param_23 = style.x;
        dashCap(param_21, param_22, param_23, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        if (style.x == 2u)
        {
            float2 param_24 = point_1;
            float2 param_25 = -tangent;
            uint param_26 = style.x;
            dashCap(param_24, param_25, param_26, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        }
        return;
    }
    bool firstPiece = true;
    float2 previous = float2(0.0);
    float2 finalPoint = float2(0.0);
    for (uint i = firstCurve; i <= lastCurve; i++)
    {
        uint param_27 = path;
        uint param_28 = i;
        DashCurve param_29 = dashRead(param_27, param_28, pc);
        float param_30 = (i == firstCurve) ? firstT : 0.0;
        float param_31 = (i == lastCurve) ? lastT : 1.0;
        DashCurve _3472 = dashSlice(param_29, param_30, param_31);
        DashCurve piece = _3472;
        bool _3480 = all(piece.ab.xy == piece.cd.zw);
        bool _3515;
        if (_3480)
        {
            bool _3485 = !bool(piece.cubic);
            bool _3491;
            if (_3485)
            {
                _3491 = piece.weights.x == 0.0;
            }
            else
            {
                _3491 = _3485;
            }
            bool _3514;
            if (!_3491)
            {
                bool _3502 = all(piece.ab.xy == piece.ab.zw);
                bool _3513;
                if (_3502)
                {
                    _3513 = all(piece.ab.xy == piece.cd.xy);
                }
                else
                {
                    _3513 = _3502;
                }
                _3514 = _3513;
            }
            else
            {
                _3514 = _3491;
            }
            _3515 = _3514;
        }
        else
        {
            _3515 = _3480;
        }
        if (_3515)
        {
            continue;
        }
        DashCurve param_32 = piece;
        bool param_33 = false;
        float2 tangent_1 = dashTangent(param_32, param_33);
        if (!firstPiece)
        {
            float2 param_34 = piece.ab.xy;
            float2 param_35 = previous;
            float2 param_36 = tangent_1;
            uint param_37 = style.y;
            float param_38 = miter;
            dashJoin(param_34, param_35, param_36, param_37, param_38, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        }
        else
        {
            if (!omitStart)
            {
                float2 param_39 = piece.ab.xy;
                float2 param_40 = -tangent_1;
                uint param_41 = style.x;
                dashCap(param_39, param_40, param_41, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
            }
        }
        firstPiece = false;
        DashCurve param_42 = piece;
        dashCurve(param_42, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
        DashCurve param_43 = piece;
        bool param_44 = true;
        previous = dashTangent(param_43, param_44);
        finalPoint = piece.cd.zw;
    }
    if ((!firstPiece) && (!omitEnd))
    {
        float2 param_45 = finalPoint;
        float2 param_46 = previous;
        uint param_47 = style.x;
        dashCap(param_45, param_46, param_47, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
    }
}

static inline __attribute__((always_inline))
void emitDashes(thread const float4& specification, thread float& radius, thread float2x2& mapping, thread float2& translation, constant Parameters& pc, thread uint& cursor, thread uint& capacity, thread bool& overflow, device Output* thread & destination, thread uint& base, thread float4& bounds, thread uint& bandBase, thread float& angle, thread float2x2& device0, thread spvUnsafeArray<float4, 22>& dashStackAB, thread spvUnsafeArray<float4, 22>& dashStackCD, thread spvUnsafeArray<float4, 22>& dashStackTypeAndWeights, thread int& dashTop, thread uint& dashCurveIndex, thread uint& dashCurveCount, thread uint& dashPath, thread spvUnsafeArray<float2, 22>& dashParameters, thread float& dashTolerance, thread uint& sourceOffset, thread float& deviceScale)
{
    uint metadata = sourceOffset + uint(specification.x);
    uint pathIndex = uint(specification.y);
    float4 style = pc.scene->data[metadata];
    float4 options = pc.scene->data[metadata + 1u];
    uint patternCount = uint(style.x);
    uint directory = (metadata + 2u) + patternCount;
    uint path = sourceOffset + uint(pc.scene->data[directory + pathIndex].x);
    dashTolerance = 0.5 / deviceScale;
    uint param = path;
    float _3635 = dashLength(param, pc, overflow, dashStackAB, dashStackCD, dashStackTypeAndWeights, dashTop, dashCurveIndex, dashCurveCount, dashPath, dashParameters, dashTolerance);
    float total = _3635;
    float calibration = 1.0;
    if (options.y > 0.0)
    {
        float sum = 0.0;
        for (uint i = 0u; i < uint(options.z); i++)
        {
            uint param_1 = sourceOffset + uint(pc.scene->data[directory + i].x);
            float _3665 = dashLength(param_1, pc, overflow, dashStackAB, dashStackCD, dashStackTypeAndWeights, dashTop, dashCurveIndex, dashCurveCount, dashPath, dashParameters, dashTolerance);
            sum += _3665;
        }
        if (sum > 0.0)
        {
            calibration = sum / options.y;
        }
    }
    float period = 0.0;
    for (uint i_1 = 0u; i_1 < patternCount; i_1++)
    {
        period += (pc.scene->data[(metadata + 2u) + i_1].x * calibration);
    }
    float skipped = mod(mod(options.x * calibration, period) + period, period);
    uint initial = 0u;
    while (skipped > (pc.scene->data[(metadata + 2u) + initial].x * calibration))
    {
        skipped -= (pc.scene->data[(metadata + 2u) + initial].x * calibration);
        initial = (initial + 1u) % patternCount;
    }
    float initialRemaining = (pc.scene->data[(metadata + 2u) + initial].x * calibration) - skipped;
    bool wraps = false;
    if (pc.scene->data[path].y != 0.0)
    {
        float position = 0.0;
        float remaining = initialRemaining;
        uint index = initial;
        bool firstAtOrigin = false;
        bool sawDash = false;
        for (uint _step = 0u; _step < 1000000u; _step++)
        {
            float end = position + fast::min(remaining, total - position);
            if (((index & 1u) == 0u) && (!sawDash))
            {
                firstAtOrigin = position == 0.0;
                sawDash = true;
            }
            if (end >= total)
            {
                wraps = (index & 1u) == 0u;
                break;
            }
            if ((end == position) && (remaining > 0.0))
            {
                overflow = true;
                return;
            }
            position = end;
            index = (index + 1u) % patternCount;
            remaining = pc.scene->data[(metadata + 2u) + index].x * calibration;
        }
        wraps = wraps && firstAtOrigin;
    }
    float position_1 = 0.0;
    float remaining_1 = initialRemaining;
    uint index_1 = initial;
    for (uint _step_1 = 0u; _step_1 < 1000000u; _step_1++)
    {
        float end_1 = position_1 + fast::min(remaining_1, total - position_1);
        if ((index_1 & 1u) == 0u)
        {
            uint param_2 = path;
            float param_3 = position_1;
            float param_4 = end_1;
            bool param_5 = wraps && (position_1 == 0.0);
            bool param_6 = wraps && (end_1 == total);
            uint2 param_7 = uint2(style.yz);
            float param_8 = style.w;
            dashInterval(param_2, param_3, param_4, param_5, param_6, param_7, param_8, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0, dashStackAB, dashStackCD, dashStackTypeAndWeights, dashTop, dashCurveIndex, dashCurveCount, dashPath, dashParameters, dashTolerance);
        }
        if (end_1 >= total)
        {
            bool _3906;
            if (wraps)
            {
                _3906 = uint(pc.scene->data[path].x) > 0u;
            }
            else
            {
                _3906 = wraps;
            }
            if (_3906)
            {
                uint param_9 = path;
                uint param_10 = 0u;
                DashCurve first = dashRead(param_9, param_10, pc);
                uint param_11 = path;
                uint param_12 = uint(pc.scene->data[path].x) - 1u;
                DashCurve last = dashRead(param_11, param_12, pc);
                DashCurve param_13 = last;
                bool param_14 = true;
                DashCurve param_15 = first;
                bool param_16 = false;
                float2 param_17 = first.ab.xy;
                float2 param_18 = dashTangent(param_13, param_14);
                float2 param_19 = dashTangent(param_15, param_16);
                uint param_20 = uint(style.z);
                float param_21 = style.w;
                dashJoin(param_17, param_18, param_19, param_20, param_21, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
            }
            return;
        }
        if ((end_1 == position_1) && (remaining_1 > 0.0))
        {
            overflow = true;
            return;
        }
        position_1 = end_1;
        index_1 = (index_1 + 1u) % patternCount;
        remaining_1 = pc.scene->data[(metadata + 2u) + index_1].x * calibration;
    }
    overflow = true;
}

kernel void main0(constant Parameters& pc [[buffer(0)]], uint3 gl_GlobalInvocationID [[thread_position_in_grid]])
{
    float radius;
    float2x2 mapping;
    float2 translation;
    uint cursor;
    uint capacity;
    bool overflow;
    device Output* destination;
    uint base;
    float4 bounds;
    uint bandBase;
    float angle;
    float2x2 device0;
    spvUnsafeArray<float4, 22> dashStackAB;
    spvUnsafeArray<float4, 22> dashStackCD;
    spvUnsafeArray<float4, 22> dashStackTypeAndWeights;
    int dashTop;
    uint dashCurveIndex;
    uint dashCurveCount;
    uint dashPath;
    spvUnsafeArray<float2, 22> dashParameters;
    float dashTolerance;
    uint sourceOffset;
    float deviceScale;
    uint primitiveCount;
    if (_3977)
    {
        return;
    }
    uint program = pc.first + gl_GlobalInvocationID.y;
    if (program >= pc.programCount)
    {
        return;
    }
    Target_1 _4011;
    _4011.capacity = pc.targets->data[program].capacity;
    _4011.count = pc.targets->data[program].count;
    _4011.offset = pc.targets->data[program].offset;
    _4011.reserved0 = pc.targets->data[program].reserved0;
    _4011.reserved1 = pc.targets->data[program].reserved1;
    _4011.reserved2 = pc.targets->data[program].reserved2;
    Target_1 target = _4011;
    primitiveCount = target.count;
    capacity = target.capacity;
    sourceOffset = target.offset;
    destination = target.edges;
    uint index = gl_GlobalInvocationID.x;
    if (index >= primitiveCount)
    {
        return;
    }
    float4 matrix = pc.scene->data[sourceOffset];
    float4 parameters = pc.scene->data[sourceOffset + 1u];
    mapping = float2x2(float2(matrix.xy), float2(matrix.zw));
    translation = parameters.xy;
    radius = parameters.z;
    device0 = float2x2(float2(mapping[0] * pc.scale), float2(mapping[1] * pc.scale));
    float aa = dot(device0[0], device0[0]);
    float bb = dot(device0[1], device0[1]);
    float cc = dot(device0[0], device0[1]);
    deviceScale = sqrt(((aa + bb) + sqrt(((aa - bb) * (aa - bb)) + ((4.0 * cc) * cc))) * 0.5);
    angle = 2.0 * asin(sqrt(fast::min(0.25 / fast::max(radius * deviceScale, 1.0000000031710768509710513471353e-30), 2.0) * 0.5));
    uint source = (sourceOffset + 3u) + (index * 5u);
    float4 ab = pc.scene->data[source];
    float4 cd = pc.scene->data[source + 1u];
    float4 operation = pc.scene->data[source + 2u];
    bounds = pc.scene->data[source + 3u];
    float4 tangents = pc.scene->data[source + 4u];
    uint kind = uint(operation.x);
    base = (primitiveCount * 65u) + (index * capacity);
    bandBase = primitiveCount + (index * 64u);
    for (uint i = 0u; i < 64u; i++)
    {
        destination->data[bandBase + i] = float4(float(capacity), 0.0, 0.0, 0.0);
    }
    cursor = 0u;
    overflow = false;
    if (kind == 6u)
    {
        float4 param = ab;
        emitDashes(param, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0, dashStackAB, dashStackCD, dashStackTypeAndWeights, dashTop, dashCurveIndex, dashCurveCount, dashPath, dashParameters, dashTolerance, sourceOffset, deviceScale);
    }
    else
    {
        float4 param_1 = ab;
        float4 param_2 = cd;
        uint param_3 = kind;
        float param_4 = operation.y;
        float4 param_5 = tangents;
        emitPrimitive(param_1, param_2, param_3, param_4, param_5, radius, mapping, translation, pc, cursor, capacity, overflow, destination, base, bounds, bandBase, angle, device0);
    }
    float _4221;
    if (overflow)
    {
        _4221 = -1.0;
    }
    else
    {
        _4221 = float(cursor);
    }
    destination->data[index] = float4(_4221, 0.0, 0.0, 0.0);
}
