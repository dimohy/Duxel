#version 460
#extension GL_EXT_buffer_reference : require

layout(buffer_reference, std430, buffer_reference_align = 4) readonly buffer Words { uint data[]; };
layout(push_constant) uniform MeshPush
{
    layout(offset = 16) float opacity;
    layout(offset = 24) Words vertices;
    layout(offset = 32) Words frame;
} pc;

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

void main()
{
    uint v = uint(gl_VertexIndex) * 14u;
    uint instance = 36u + uint(gl_InstanceIndex) * 24u;
    vec4 p = unpack4(pc.vertices, v);
    vec4 n = unpack4(pc.vertices, v + 4u);
    vec4 weights = unpack4(pc.vertices, v + 10u);
    mat4 world = matrixAt(instance);
    if (dot(weights, vec4(1)) > 0.0)
    {
        uint palette = 36u + pc.frame.data[32] * 24u;
        uint joints = pc.vertices.data[v + 9u];
        mat4 skin = mat4(0);
        for (uint i = 0; i < 4; i++)
        {
            if (weights[i] > 0.0)
                skin += weights[i] * matrixAt(palette + ((joints >> (i * 8u)) & 255u) * 16u);
        }
        world *= skin;
    }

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
}
