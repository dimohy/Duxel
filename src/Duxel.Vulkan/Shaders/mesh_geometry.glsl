#include "mesh_view.glsl"

struct Vertex { float number[8]; uint color, joints; float weights[4]; };
struct Instance { mat4 world; vec4 tint; vec3 surface; uint mode; };
layout(buffer_reference, std430, buffer_reference_align = 4) readonly buffer Vertices { Vertex data[]; };
layout(buffer_reference, std430, buffer_reference_align = 16) readonly buffer Instances { Instance data[]; };
layout(buffer_reference, std430, buffer_reference_align = 16) readonly buffer Joints { mat4 data[]; };

layout(push_constant) uniform MeshPush
{
    layout(offset = 16) float opacity;
    layout(offset = 24) Vertices vertices;
    layout(offset = 32) Instances instances;
    layout(offset = 80) View view;
    layout(offset = 88) Joints joints;
} pc;

// Rigid meshes have no weights. Their pipeline leaves the palette out.
layout(constant_id = 1) const bool skinned = true;

vec3 meshPosition() { Vertex v = pc.vertices.data[gl_VertexIndex]; return vec3(v.number[0], v.number[1], v.number[2]); }
vec3 meshNormal() { Vertex v = pc.vertices.data[gl_VertexIndex]; return vec3(v.number[3], v.number[4], v.number[5]); }
vec2 meshUV() { Vertex v = pc.vertices.data[gl_VertexIndex]; return vec2(v.number[6], v.number[7]); }
vec4 meshColor() { return unpackUnorm4x8(pc.vertices.data[gl_VertexIndex].color); }

mat4 meshTransform()
{
    mat4 world = pc.instances.data[gl_InstanceIndex].world;
    if (!skinned) return world;
    Vertex v = pc.vertices.data[gl_VertexIndex];
    vec4 weights = vec4(v.weights[0], v.weights[1], v.weights[2], v.weights[3]);
    if (dot(weights, vec4(1)) > 0.0)
    {
        uint first = pc.instances.data[gl_InstanceIndex].mode >> 3u;
        mat4 skin = mat4(0);
        for (uint i = 0; i < 4; i++)
        {
            if (weights[i] > 0.0)
                skin += weights[i] * pc.joints.data[first + ((v.joints >> (i * 8u)) & 255u)];
        }
        world *= skin;
    }
    return world;
}
