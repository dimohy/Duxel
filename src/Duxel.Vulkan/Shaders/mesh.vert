#version 460
#extension GL_GOOGLE_include_directive : require
#include "mesh_geometry.glsl"
#include "mesh_water.glsl"

layout(location = 0) out vec2 uv;
layout(location = 1) out vec4 color;
layout(location = 2) out vec3 position;
layout(location = 3) out vec3 normal;
layout(location = 4) flat out vec4 surface;
layout(location = 5) flat out uint mode;
layout(location = 6) out vec4 shadowClip;

void main()
{
    mat4 world = meshTransform();
    vec4 transformed = world * vec4(meshPosition(), 1.0);
    uv = meshUV();
    mode = pc.instances.data[gl_InstanceIndex].mode & 7u;
    if (mode == 6u)
    {
        vec2 waves = pc.instances.data[gl_InstanceIndex].surface.xy;
        float scale = 1.14*sqrt(waves.x)*clamp(uv.y,0.0,1.0);
        transformed.y += waterWave(transformed.xz,waves.y,vec4(scale),scale).z;
    }
    gl_Position = pc.view.camera * transformed;
    gl_Position.y = -gl_Position.y;
    position = transformed.xyz;
    vec4 tint = pc.instances.data[gl_InstanceIndex].tint;
    color = mode >= 3u ? tint : tint * meshColor();
    // Apply layer opacity after the material's binary coverage test.
    surface = vec4(pc.instances.data[gl_InstanceIndex].surface, pc.opacity);

    // Cofactors support nonuniform scaling. A planar shadow is deliberately singular.
    normal = vec3(0, 1, 0);
    if (mode == 0u || mode == 2u || mode >= 6u)
    {
        mat3 basis = mat3(world);
        mat3 cofactors = mat3(cross(basis[1], basis[2]), cross(basis[2], basis[0]), cross(basis[0], basis[1]));
        vec3 result = cofactors * meshNormal();
        if (dot(result, result) > 1e-18)
            normal = normalize(result) * (dot(basis[0], cofactors[0]) < 0.0 ? -1.0 : 1.0);
    }

    shadowClip = vec4(0.0);
    vec4 shadow = pc.view.shadow;
    if (shadow.x > 0.0)
    {
        shadowClip = pc.view.sun * vec4(position + normal * shadow.z, 1.0);
        shadowClip.y = -shadowClip.y;
    }
}
