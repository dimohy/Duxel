// Generated from mesh_post.vert.spv by scripts/Build-MetalShaders.ps1.
#include <metal_stdlib>
#include <simd/simd.h>

using namespace metal;

struct View;

struct MeshPush
{
    char _m0_pad[80];
    const device View* view;
};

struct View
{
    float4x4 camera;
    float4 eyeAmbient;
    float4 sunlight;
    float4 lightFog;
    float4 haze;
    float4 pointRange;
    float4 pointColor;
    float4x4 sun;
    float4 shadow;
    float4 effects;
    float renderScale;
    uint reserved;
    uint shadowSlot;
    uint postSlot;
};

struct main0_out
{
    float2 uv [[user(locn0)]];
    float4 effects [[user(locn1)]];
    uint slot [[user(locn2)]];
    float renderScale [[user(locn3)]];
    float4 gl_Position [[position]];
};

vertex main0_out main0(constant MeshPush& pc [[buffer(0)]], uint gl_VertexIndex [[vertex_id]])
{
    main0_out out = {};
    out.uv = float2(float((int(gl_VertexIndex) << 1) & 2), float(int(gl_VertexIndex) & 2));
    out.gl_Position = float4((out.uv * 2.0) - float2(1.0), 0.0, 1.0);
    out.effects = pc.view->effects;
    out.slot = pc.view->postSlot;
    out.renderScale = pc.view->renderScale;
    out.gl_Position.y = -(out.gl_Position.y);    // Invert Y-axis for Metal
    return out;
}
