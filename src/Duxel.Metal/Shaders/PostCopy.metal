#include <metal_stdlib>
using namespace metal;

// Full-resolution camera without grading, glow or reconstruction. Preserve
// the premultiplied alpha limit of the general post-processing pass.
struct Layer { float2 uv [[user(locn0)]]; };

fragment float4 main0(Layer in [[stage_in]], texture2d<float> camera [[texture(0)]],
                     sampler linear [[sampler(0)]])
{
    float4 c = camera.sample(linear, in.uv);
    return float4(min(c.rgb, float3(c.a)), c.a);
}
