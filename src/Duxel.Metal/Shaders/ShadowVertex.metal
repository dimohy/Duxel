// Generated from mesh_shadow.vert.spv by scripts/Build-MetalShaders.ps1.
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
constant bool _110 = (!skinned);

struct main0_out
{
    float2 uv [[user(locn0)]];
    float alpha [[user(locn1)]];
    float cutoff [[user(locn2)]];
    float4 gl_Position [[position]];
};

static inline __attribute__((always_inline))
float4x4 meshTransform(constant MeshPush& pc, thread uint& gl_VertexIndex, thread uint& gl_InstanceIndex)
{
    float4x4 world = pc.instances->data[int(gl_InstanceIndex)].world;
    if (_110)
    {
        return world;
    }
    Vertex _121;
    _121.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _121.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _121.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _121.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _121.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _121.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _121.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _121.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _121.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _121.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _121.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _121.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _121.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _121.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _121;
    float4 weights = float4(v.weights[0], v.weights[1], v.weights[2], v.weights[3]);
    if (dot(weights, float4(1.0)) > 0.0)
    {
        uint first = pc.instances->data[int(gl_InstanceIndex)].mode >> 3u;
        float4x4 skin = float4x4(float4(0.0), float4(0.0), float4(0.0), float4(0.0));
        for (uint i = 0u; i < 4u; i++)
        {
            if (weights[i] > 0.0)
            {
                float4x4 _187 = pc.joints->data[first + ((v.joints >> (i * 8u)) & 255u)] * weights[i];
                skin = float4x4(skin[0] + _187[0], skin[1] + _187[1], skin[2] + _187[2], skin[3] + _187[3]);
            }
        }
        world = world * skin;
    }
    return world;
}

static inline __attribute__((always_inline))
float3 meshPosition(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    Vertex _61;
    _61.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _61.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _61.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _61.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _61.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _61.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _61.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _61.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _61.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _61.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _61.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _61.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _61.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _61.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _61;
    return float3(v.number[0], v.number[1], v.number[2]);
}

static inline __attribute__((always_inline))
float2 meshUV(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    Vertex _79;
    _79.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _79.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _79.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _79.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _79.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _79.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _79.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _79.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _79.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _79.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _79.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _79.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _79.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _79.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _79;
    return float2(v.number[6], v.number[7]);
}

static inline __attribute__((always_inline))
float4 meshColor(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    return unpack_unorm4x8_to_float(pc.vertices->data[int(gl_VertexIndex)].color);
}

vertex main0_out main0(constant MeshPush& pc [[buffer(0)]], uint gl_VertexIndex [[vertex_id]], uint gl_InstanceIndex [[instance_id]])
{
    main0_out out = {};
    out.gl_Position = pc.view->sun * (meshTransform(pc, gl_VertexIndex, gl_InstanceIndex) * float4(meshPosition(pc, gl_VertexIndex), 1.0));
    out.gl_Position.y = -out.gl_Position.y;
    out.uv = meshUV(pc, gl_VertexIndex);
    out.alpha = pc.instances->data[int(gl_InstanceIndex)].tint.w * meshColor(pc, gl_VertexIndex).w;
    float _257;
    if ((pc.instances->data[int(gl_InstanceIndex)].mode & 7u) >= 3u)
    {
        _257 = 2.0;
    }
    else
    {
        _257 = pc.instances->data[int(gl_InstanceIndex)].surface[2u];
    }
    out.cutoff = _257;
    out.gl_Position.y = -(out.gl_Position.y);    // Invert Y-axis for Metal
    return out;
}
