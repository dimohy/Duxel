#include <metal_stdlib>
using namespace metal;

// The shadow map is an R32Float colour attachment. With full coverage the
// hardware depth test can reject hidden fragments before shading.
fragment float main0(float4 position [[position]])
{
    return position.z;
}
