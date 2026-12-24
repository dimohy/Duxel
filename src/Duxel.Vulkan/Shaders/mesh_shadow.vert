#version 460
#extension GL_GOOGLE_include_directive : require
#include "mesh_geometry.glsl"

layout(location = 0) out vec2 uv;
layout(location = 1) out float alpha;
layout(location = 2) flat out float cutoff;

void main()
{
    gl_Position = pc.view.sun * (meshTransform() * vec4(meshPosition(), 1.0));
    gl_Position.y = -gl_Position.y;
    uv = meshUV();
    alpha = pc.instances.data[gl_InstanceIndex].tint.w * meshColor().a;
    // A legacy projected shadow is a receiver decal, never a caster.
    cutoff = pc.instances.data[gl_InstanceIndex].mode == 3u ? 2.0 : pc.instances.data[gl_InstanceIndex].surface.z;
}
