// Generated from mesh_shadow.frag by scripts/Build-MetalShaders.ps1.
#include <metal_stdlib>
#include <simd/simd.h>

using namespace metal;

struct MeshPush
{
    char _m0_pad[40];
    uint textureIndex;
};

struct main0_out
{
    float depth [[color(0)]];
};

struct main0_in
{
    float2 uv [[user(locn0)]];
    float alpha [[user(locn1)]];
    float cutoff [[user(locn2), flat]];
};

fragment main0_out main0(main0_in in [[stage_in]], constant MeshPush& pc [[buffer(0)]], array<texture2d<float>, 5> textures [[texture(0)]], array<sampler, 5> texturesSmplr [[sampler(0)]], float4 gl_FragCoord [[position]])
{
    main0_out out = {};
    bool _12 = in.cutoff > 0.0;
    bool _50;
    if (_12)
    {
        uint _33 = pc.textureIndex & 536870911u;
        _50 = fast::clamp(in.alpha * textures[_33].sample(texturesSmplr[_33], in.uv).w, 0.0, 1.0) < in.cutoff;
    }
    else
    {
        _50 = _12;
    }
    if (_50)
    {
        discard_fragment();
    }
    out.depth = gl_FragCoord.z;
    return out;
}
