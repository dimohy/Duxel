#version 460
#extension GL_GOOGLE_include_directive : require
#include "mesh_geometry.glsl"

layout(location = 0) out vec2 uv;
layout(location = 1) out vec4 color;
layout(location = 2) out vec3 position;
layout(location = 3) out vec3 normal;
layout(location = 4) flat out vec4 eyeAmbient;
layout(location = 5) flat out vec4 sunlight;
layout(location = 6) flat out vec4 lightFog;
layout(location = 7) flat out vec4 haze;
layout(location = 8) flat out vec4 surface;
layout(location = 9) flat out uint mode;
layout(location = 10) flat out vec4 pointRange;
layout(location = 11) flat out vec4 pointColor;
layout(location = 12) out vec4 shadowClip;
layout(location = 13) flat out vec2 shadowStrengthBias;
layout(location = 14) flat out uint shadowSlot;

void main()
{
    uint v = uint(gl_VertexIndex) * 14u;
    uint instance = headerWords + uint(gl_InstanceIndex) * instanceWords;
    vec4 p = unpack4(pc.vertices, v);
    vec4 n = unpack4(pc.vertices, v + 4u);
    mat4 world = meshTransform(v, instance);
    vec4 transformed = world * vec4(p.xyz, 1.0);
    gl_Position = matrixAt(0) * transformed;
    gl_Position.y = -gl_Position.y;
    position = transformed.xyz;
    uv = n.zw;
    mode = pc.frame.data[instance + 23u];
    vec4 tint = unpack4(pc.frame, instance + 16u);
    color = mode == 3u ? tint : tint * unpackUnorm4x8(pc.vertices.data[v + 8u]);
    // Apply layer opacity after the material's binary coverage test.
    surface = vec4(unpack4(pc.frame, instance + 20u).xyz, pc.opacity);
    eyeAmbient = unpack4(pc.frame, 16u);
    sunlight = unpack4(pc.frame, 20u);
    lightFog = unpack4(pc.frame, 24u);
    haze = unpack4(pc.frame, 28u);

    // Cofactors support nonuniform scaling. A planar shadow is deliberately singular.
    normal = vec3(0, 1, 0);
    if (mode == 0u || mode == 2u)
    {
        mat3 basis = mat3(world);
        mat3 cofactors = mat3(cross(basis[1], basis[2]), cross(basis[2], basis[0]), cross(basis[0], basis[1]));
        vec3 result = cofactors * vec3(p.w, n.xy);
        if (dot(result, result) > 1e-18)
            normal = normalize(result) * (dot(basis[0], cofactors[0]) < 0.0 ? -1.0 : 1.0);
    }

    pointRange = unpack4(pc.frame, 32u);
    pointColor = unpack4(pc.frame, 36u);
    vec3 shadow = unpack4(pc.frame, 56u).xyz;
    shadowStrengthBias = shadow.xy;
    shadowSlot = pc.frame.data[66];
    shadowClip = vec4(0.0);
    if (shadow.x > 0.0)
    {
        shadowClip = matrixAt(40u) * vec4(position + normal * shadow.z, 1.0);
        shadowClip.y = -shadowClip.y;
    }
}
