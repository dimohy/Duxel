#version 460
#extension GL_GOOGLE_include_directive : require
#include "mesh_geometry.glsl"

layout(location = 0) out vec2 uv;
layout(location = 1) out float alpha;
layout(location = 2) flat out float cutoff;

void main()
{
    uint v = uint(gl_VertexIndex) * 14u;
    uint instance = headerWords + uint(gl_InstanceIndex) * instanceWords;
    mat4 world = meshTransform(v, instance);
    gl_Position = matrixAt(40u) * (world * vec4(unpack4(pc.vertices, v).xyz, 1.0));
    gl_Position.y = -gl_Position.y;
    uv = unpack4(pc.vertices, v + 4u).zw;
    alpha = unpack4(pc.frame, instance + 16u).w * unpackUnorm4x8(pc.vertices.data[v + 8u]).a;
    // A legacy projected shadow is a receiver decal, never a caster.
    cutoff = pc.frame.data[instance + 23u] == 3u ? 2.0 : unpack4(pc.frame, instance + 20u).z;
}
