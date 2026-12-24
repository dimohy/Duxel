#extension GL_EXT_buffer_reference : require

// The camera and lighting that the batches of a scene share. Keep in sync with MeshHeader in
// VulkanRendererBackend.Mesh.cs. System.Numerics row vectors become GLSL columns without a transpose.
layout(buffer_reference, std430, buffer_reference_align = 16) readonly buffer View
{
    mat4 camera;
    vec4 eyeAmbient, sunlight, lightFog, haze, pointRange, pointColor;
    mat4 sun;
    vec4 shadow; // Strength, bias, normal bias and the bits of the resolution.
    vec4 effects;
    float renderScale;
    uint reserved, shadowSlot, postSlot;
};
