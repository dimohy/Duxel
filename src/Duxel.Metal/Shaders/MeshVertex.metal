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
constant bool _131 = (!skinned);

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
    if (_131)
    {
        return world;
    }
    Vertex _142;
    _142.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _142.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _142.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _142.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _142.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _142.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _142.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _142.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _142.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _142.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _142.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _142.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _142.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _142.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _142;
    float4 weights = float4(v.weights[0], v.weights[1], v.weights[2], v.weights[3]);
    if (dot(weights, float4(1.0)) > 0.0)
    {
        float4x4 skin = float4x4(float4(0.0), float4(0.0), float4(0.0), float4(0.0));
        for (uint i = 0u; i < 4u; i++)
        {
            if (weights[i] > 0.0)
            {
                float4x4 _196 = pc.joints->data[(v.joints >> (i * 8u)) & 255u] * weights[i];
                skin = float4x4(skin[0] + _196[0], skin[1] + _196[1], skin[2] + _196[2], skin[3] + _196[3]);
            }
        }
        world = world * skin;
    }
    return world;
}

static inline __attribute__((always_inline))
float3 meshPosition(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    Vertex _63;
    _63.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _63.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _63.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _63.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _63.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _63.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _63.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _63.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _63.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _63.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _63.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _63.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _63.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _63.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _63;
    return float3(v.number[0], v.number[1], v.number[2]);
}

static inline __attribute__((always_inline))
float2 meshUV(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    Vertex _100;
    _100.number[0] = pc.vertices->data[int(gl_VertexIndex)].number[0];
    _100.number[1] = pc.vertices->data[int(gl_VertexIndex)].number[1];
    _100.number[2] = pc.vertices->data[int(gl_VertexIndex)].number[2];
    _100.number[3] = pc.vertices->data[int(gl_VertexIndex)].number[3];
    _100.number[4] = pc.vertices->data[int(gl_VertexIndex)].number[4];
    _100.number[5] = pc.vertices->data[int(gl_VertexIndex)].number[5];
    _100.number[6] = pc.vertices->data[int(gl_VertexIndex)].number[6];
    _100.number[7] = pc.vertices->data[int(gl_VertexIndex)].number[7];
    _100.color = pc.vertices->data[int(gl_VertexIndex)].color;
    _100.joints = pc.vertices->data[int(gl_VertexIndex)].joints;
    _100.weights[0] = pc.vertices->data[int(gl_VertexIndex)].weights[0];
    _100.weights[1] = pc.vertices->data[int(gl_VertexIndex)].weights[1];
    _100.weights[2] = pc.vertices->data[int(gl_VertexIndex)].weights[2];
    _100.weights[3] = pc.vertices->data[int(gl_VertexIndex)].weights[3];
    Vertex v = _100;
    return float2(v.number[6], v.number[7]);
}

static inline __attribute__((always_inline))
float4 meshColor(constant MeshPush& pc, thread uint& gl_VertexIndex)
{
    return unpack_unorm4x8_to_float(pc.vertices->data[int(gl_VertexIndex)].color);
}

static inline __attribute__((always_inline))
float3 meshNormal(constant MeshPush& pc, thread uint& gl_VertexIndex)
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
    return float3(v.number[3], v.number[4], v.number[5]);
}

vertex main0_out main0(constant MeshPush& pc [[buffer(0)]], uint gl_VertexIndex [[vertex_id]], uint gl_InstanceIndex [[instance_id]])
{
    main0_out out = {};
    float4x4 world = meshTransform(pc, gl_VertexIndex, gl_InstanceIndex);
    float4 transformed = world * float4(meshPosition(pc, gl_VertexIndex), 1.0);
    out.gl_Position = pc.view->camera * transformed;
    out.gl_Position.y = -out.gl_Position.y;
    out.position = transformed.xyz;
    out.uv = meshUV(pc, gl_VertexIndex);
    out.mode = pc.instances->data[int(gl_InstanceIndex)].mode;
    float4 tint = pc.instances->data[int(gl_InstanceIndex)].tint;
    float4 _273;
    if (out.mode == 3u)
    {
        _273 = tint;
    }
    else
    {
        _273 = tint * meshColor(pc, gl_VertexIndex);
    }
    out.color = _273;
    out.surface = float4(pc.instances->data[int(gl_InstanceIndex)].surface[0], pc.instances->data[int(gl_InstanceIndex)].surface[1], pc.instances->data[int(gl_InstanceIndex)].surface[2], pc.opacity);
    out.normal = float3(0.0, 1.0, 0.0);
    bool _299 = out.mode == 0u;
    bool _306;
    if (!_299)
    {
        _306 = out.mode == 2u;
    }
    else
    {
        _306 = _299;
    }
    if (_306)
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
