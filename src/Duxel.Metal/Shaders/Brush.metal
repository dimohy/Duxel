#include <metal_stdlib>
using namespace metal;

float4 shade(float2 point, float4 first, float4 second, float4 third) {
    /* DUXEL_SHADE */
}

fragment float4 main0(float4 pos [[position]], constant float4 *brush [[buffer(0)]]) {
    float2 p = (pos.xy + brush[5].zw) * brush[4].xy / brush[4].zw;
    float2 at = float2x2(brush[3].xy,brush[3].zw) * p + brush[5].xy;
    return saturate(shade(at, brush[0], brush[1], brush[2]));
}
