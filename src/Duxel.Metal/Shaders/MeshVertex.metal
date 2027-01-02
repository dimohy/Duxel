// Generated from mesh.vert.spv by scripts/Build-MetalShaders.ps1.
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

struct Vertices;
struct Instances;
struct View;
struct Joints;
struct Vertex_1;

struct Vertex
{
    spvUnsafeArray<float, 8> number;
    uint color;
    uint joints;
    spvUnsafeArray<float, 4> weights;
};

struct MeshPush
{
    char _m0_pad[16];
    float opacity;
    const device Vertices* vertices;
    const device Instances* instances;
    char _m3_pad[40];
    const device View* view;
    const device Joints* joints;
};

struct Vertex_1
{
    float number[8];
    uint color;
    uint joints;
    float weights[4];
};

struct Vertices
{
    Vertex_1 data[1];
};

struct Instance
{
    float4x4 world;
    float4 tint;
    packed_float3 surface;
    uint mode;
};

struct Instances
{
    Instance data[1];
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

struct Joints
{
    float4x4 data[1];
};

constant bool skinned_tmp [[function_constant(1)]];
constant bool skinned = is_function_constant_defined(skinned_tmp) ? skinned_tmp : true;
constant bool _148 = (!skinned);

struct main0_out
{
    float2 uv [[user(locn0)]];
    float4 color [[user(locn1)]];
    float3 position [[user(locn2)]];
    float3 normal [[user(locn3)]];
    float4 surface [[user(locn4)]];
    uint mode [[user(locn5)]];
    float4 shadowClip [[user(locn6)]];
    float4 gl_Position [[position]];
};

static inline __attribute__((always_inline))
float4x4 meshTransform(constant MeshPush& pc, thread uint& gl_VertexIndex, thread uint& gl_InstanceIndex)
{
    float4x4 world = pc.instances->data[int(gl_InstanceIndex)].world;
    if (_148)
    {
        return world;
    }
    Vertex _159;
    _159.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _159.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _159.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _159.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _159.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _159.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _159.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _159.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _159.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _159.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _159.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _159.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _159.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _159.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _159;
    float4 weights = float4(v.weights[0], v.weights[1], v.weights[2], v.weights[3]);
    if (dot(weights, float4(1.0)) > 0.0)
    {
        uint first = pc.instances->data[int(gl_InstanceIndex)].mode >> 3u;
        float4x4 skin = float4x4(float4(0.0), float4(0.0), float4(0.0), float4(0.0));
        for (uint i = 0u; i < 4u; i++)
        {
            if (weights[i] > 0.0)
            {
                float4x4 _222 = pc.joints->data[first + ((v.joints >> (i * 8u)) & 255u)] * weights[i];
                skin = float4x4(skin[0] + _222[0], skin[1] + _222[1], skin[2] + _222[2], skin[3] + _222[3]);
            }
        }
        world = world * skin;
    }
    return world;
}

static inline __attribute__((always_inline))
float3 meshPosition(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    Vertex _81;
    _81.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _81.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _81.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _81.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _81.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _81.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _81.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _81.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _81.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _81.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _81.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _81.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _81.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _81.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _81;
    return float3(v.number[0], v.number[1], v.number[2]);
}

static inline __attribute__((always_inline))
float2 meshUV(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    Vertex _117;
    _117.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _117.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _117.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _117.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _117.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _117.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _117.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _117.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _117.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _117.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _117.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _117.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _117.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _117.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _117;
    return float2(v.number[6], v.number[7]);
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

static inline __attribute__((always_inline))
float3 waterWave(thread const float2& metres, thread const float& phase, thread const float4& weight, thread const float& micro)
{
    float2 param = metres;
    float param_1 = phase;
    float4 param_2 = weight;
    float param_3 = micro;
    float2 param_4;
    float3 _629 = waterWave(param, param_1, param_2, param_3, param_4);
    float2 swell = param_4;
    return _629;
}

static inline __attribute__((always_inline))
float4 meshColor(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    return unpack_unorm4x8_to_float(pc.vertices->data[int(gl_VertexIndex)].color);
}

static inline __attribute__((always_inline))
float3 meshNormal(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    Vertex _98;
    _98.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _98.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _98.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _98.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _98.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _98.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _98.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _98.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _98.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _98.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _98.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _98.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _98.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _98.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _98;
    return float3(v.number[3], v.number[4], v.number[5]);
}

vertex main0_out main0(constant MeshPush& pc [[buffer(0)]], uint gl_VertexIndex [[vertex_id]], uint gl_InstanceIndex [[instance_id]])
{
    main0_out out = {};
    float4x4 world = meshTransform(pc, gl_VertexIndex, gl_InstanceIndex);
    float4 transformed = world * float4(meshPosition(pc, gl_VertexIndex), 1.0);
    out.uv = meshUV(pc, gl_VertexIndex);
    out.mode = pc.instances->data[int(gl_InstanceIndex)].mode & 7u;
    if (out.mode == 6u)
    {
        float2 waves = float2(pc.instances->data[int(gl_InstanceIndex)].surface[0], pc.instances->data[int(gl_InstanceIndex)].surface[1]);
        float scale = (1.13999998569488525390625 * sqrt(waves.x)) * fast::clamp(out.uv.y, 0.0, 1.0);
        float2 param = transformed.xz;
        float param_1 = waves.y;
        float4 param_2 = float4(scale);
        float param_3 = scale;
        transformed.y += waterWave(param, param_1, param_2, param_3).z;
    }
    out.gl_Position = pc.view->camera * transformed;
    out.gl_Position.y = -out.gl_Position.y;
    out.position = transformed.xyz;
    float4 tint = pc.instances->data[int(gl_InstanceIndex)].tint;
    float4 _727;
    if (out.mode >= 3u)
    {
        _727 = tint;
    }
    else
    {
        _727 = tint * meshColor(pc, gl_VertexIndex);
    }
    out.color = _727;
    out.surface = float4(pc.instances->data[int(gl_InstanceIndex)].surface[0], pc.instances->data[int(gl_InstanceIndex)].surface[1], pc.instances->data[int(gl_InstanceIndex)].surface[2], pc.opacity);
    out.normal = float3(0.0, 1.0, 0.0);
    bool _752 = out.mode == 0u;
    bool _758;
    if (!_752)
    {
        _758 = out.mode == 2u;
    }
    else
    {
        _758 = _752;
    }
    bool _764;
    if (!_758)
    {
        _764 = out.mode >= 6u;
    }
    else
    {
        _764 = _758;
    }
    if (_764)
    {
        float3x3 basis = float3x3(world[0].xyz, world[1].xyz, world[2].xyz);
        float3x3 cofactors = float3x3(float3(cross(basis[1], basis[2])), float3(cross(basis[2], basis[0])), float3(cross(basis[0], basis[1])));
        float3 result = cofactors * meshNormal(pc, gl_VertexIndex);
        if (dot(result, result) > 1.0000000458137049657431332655433e-18)
        {
            out.normal = fast::normalize(result) * ((dot(basis[0], cofactors[0]) < 0.0) ? (-1.0) : 1.0);
        }
    }
    out.shadowClip = float4(0.0);
    float4 shadow = pc.view->shadow;
    if (shadow.x > 0.0)
    {
        out.shadowClip = pc.view->sun * float4(out.position + (out.normal * shadow.z), 1.0);
        out.shadowClip.y = -out.shadowClip.y;
    }
    out.gl_Position.y = -(out.gl_Position.y);    // Invert Y-axis for Metal
    return out;
}
