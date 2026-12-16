#version 460
// Full target triangle. The draw command's scissor bounds the filter.
layout(push_constant) uniform Draw {
    layout(offset = 32) uvec2 address;
    layout(offset = 40) uint slot;
} pc;
layout(location = 0) flat out uvec3 inputData;
void main() {
    vec2 corner = vec2((gl_VertexIndex << 1) & 2, gl_VertexIndex & 2);
    gl_Position = vec4(corner * 2.0 - 1.0, 0.0, 1.0);
    inputData = uvec3(pc.address, pc.slot);
}
