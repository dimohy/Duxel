#version 460
#extension GL_EXT_nonuniform_qualifier : require

layout(set = 0, binding = 0) uniform sampler2D textures[];
layout(push_constant) uniform MeshPush { layout(offset = 40) uint textureIndex; } pc;
layout(location = 0) in vec2 uv;
layout(location = 1) in float alpha;
layout(location = 2) flat in float cutoff;
layout(location = 0) out float depth;

void main()
{
    if (cutoff > 0.0 && clamp(alpha * texture(textures[pc.textureIndex & 0x1fffffffu], uv).a, 0.0, 1.0) < cutoff)
        discard;
    depth = gl_FragCoord.z;
}
