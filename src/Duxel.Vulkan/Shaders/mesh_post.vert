#version 460
#extension GL_GOOGLE_include_directive : require
#include "mesh_view.glsl"

layout(push_constant) uniform MeshPush { layout(offset = 80) View view; } pc;

layout(location = 0) out vec2 uv;
layout(location = 1) flat out vec4 effects;
layout(location = 2) flat out uint slot;
layout(location = 3) flat out float renderScale;

void main()
{
    uv = vec2((gl_VertexIndex << 1) & 2, gl_VertexIndex & 2);
    gl_Position = vec4(uv * 2.0 - 1.0, 0.0, 1.0);
    effects = pc.view.effects;
    slot = pc.view.postSlot;
    renderScale = pc.view.renderScale;
}
