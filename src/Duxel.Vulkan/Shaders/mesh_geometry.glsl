#extension GL_EXT_buffer_reference : require

layout(buffer_reference, std430, buffer_reference_align = 4) readonly buffer Words { uint data[]; };
layout(push_constant) uniform MeshPush
{
    layout(offset = 16) float opacity;
    layout(offset = 24) Words vertices;
    layout(offset = 32) Words frame;
} pc;

vec4 unpack4(Words w, uint i)
{
    return uintBitsToFloat(uvec4(w.data[i], w.data[i+1], w.data[i+2], w.data[i+3]));
}

// System.Numerics row vectors become GLSL columns without a per-frame transpose.
mat4 matrixAt(uint i)
{
    return mat4(unpack4(pc.frame, i), unpack4(pc.frame, i+4),
                unpack4(pc.frame, i+8), unpack4(pc.frame, i+12));
}

// Keep these word offsets in sync with MeshHeader in VulkanRendererBackend.Mesh.cs.
const uint headerWords = 68u;
const uint instanceWords = 24u;
mat4 meshTransform(uint v, uint instance)
{
    vec4 weights = unpack4(pc.vertices, v + 10u);
    mat4 world = matrixAt(instance);
    if (dot(weights, vec4(1)) > 0.0)
    {
        uint palette = headerWords + pc.frame.data[65] * instanceWords;
        uint joints = pc.vertices.data[v + 9u];
        mat4 skin = mat4(0);
        for (uint i = 0; i < 4; i++)
        {
            if (weights[i] > 0.0)
                skin += weights[i] * matrixAt(palette + ((joints >> (i * 8u)) & 255u) * 16u);
        }
        world *= skin;
    }
    return world;
}
