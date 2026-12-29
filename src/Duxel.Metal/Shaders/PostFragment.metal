// Generated from mesh_post.frag by scripts/Build-MetalShaders.ps1.
#pragma clang diagnostic ignored "-Wmissing-prototypes"

#include <metal_stdlib>
#include <simd/simd.h>

using namespace metal;

struct main0_out
{
    float4 result [[color(0)]];
};

struct main0_in
{
    float2 uv [[user(locn0)]];
    float4 effects [[user(locn1), flat]];
    uint slot [[user(locn2)]];
    float renderScale [[user(locn3), flat]];
};

static inline __attribute__((always_inline))
float4 reconstruct(thread const float2& p, thread const float4& c, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, thread uint& slot, thread float& renderScale)
{
    bool _60 = renderScale <= 0.0;
    bool _66;
    if (!_60)
    {
        _66 = renderScale >= 1.0;
    }
    else
    {
        _66 = _60;
    }
    if (_66)
    {
        return c;
    }
    float2 stepUV = float2(1.0) / float2(int2(textures[slot].get_width(), textures[slot].get_height()));
    float4 a = textures[slot].sample(texturesSmplr[slot], fast::clamp(p + float2(stepUV.x, 0.0), float2(0.0), float2(1.0)));
    float4 b = textures[slot].sample(texturesSmplr[slot], fast::clamp(p - float2(stepUV.x, 0.0), float2(0.0), float2(1.0)));
    float4 d = textures[slot].sample(texturesSmplr[slot], fast::clamp(p + float2(0.0, stepUV.y), float2(0.0), float2(1.0)));
    float4 e = textures[slot].sample(texturesSmplr[slot], fast::clamp(p - float2(0.0, stepUV.y), float2(0.0), float2(1.0)));
    float4 lo = fast::min(fast::min(a, b), fast::min(d, e));
    float4 hi = fast::max(fast::max(a, b), fast::max(d, e));
    float contrast = fast::max(dot(hi.xyz - lo.xyz, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)), hi.w - lo.w);
    float strength = (1.0 - renderScale) * (1.39999997615814208984375 - smoothstep(0.119999997317790985107421875, 0.64999997615814208984375, contrast));
    float4 value = fast::clamp(c + ((c - ((((a + b) + d) + e) * 0.25)) * strength), fast::min(lo, c), fast::max(hi, c));
    return float4(fast::min(value.xyz, float3(value.w)), value.w);
}

static inline __attribute__((always_inline))
float3 highlight(thread const float2& at, thread const array<texture2d<float>, 5>& textures, thread const array<sampler, 5>& texturesSmplr, thread uint& slot)
{
    float3 color = textures[slot].sample(texturesSmplr[slot], fast::clamp(at, float2(0.0), float2(1.0))).xyz;
    return color * smoothstep(0.64999997615814208984375, 1.0, dot(color, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875)));
}

fragment main0_out main0(main0_in in [[stage_in]], array<texture2d<float>, 5> textures [[texture(0)]], array<sampler, 5> texturesSmplr [[sampler(0)]])
{
    main0_out out = {};
    float2 param = in.uv;
    float4 param_1 = textures[in.slot].sample(texturesSmplr[in.slot], in.uv);
    float4 layer = reconstruct(param, param_1, textures, texturesSmplr, in.slot, in.renderScale);
    float3 color = mix(float3(dot(layer.xyz, float3(0.2125999927520751953125, 0.715200006961822509765625, 0.072200000286102294921875))), layer.xyz, float3(1.0 + in.effects.y));
    color = fast::clamp(color * exp2(in.effects.x), float3(0.0), float3(layer.w));
    if (in.effects.w > 0.0)
    {
        float2 pixel = float2(1.0) / float2(int2(textures[in.slot].get_width(), textures[in.slot].get_height()));
        float3 glow = float3(0.0);
        for (int i = 0; i < 4; i++)
        {
            float2 offset = pixel * float2(((i & 1) == 0) ? 1.0 : (-1.0), ((i & 2) == 0) ? 1.0 : (-1.0));
            float2 param_2 = in.uv + (offset * 1.5);
            float2 param_3 = in.uv + (offset * 3.5);
            glow += (highlight(param_2, textures, texturesSmplr, in.slot) + (highlight(param_3, textures, texturesSmplr, in.slot) * 0.5));
        }
        color += (glow * (in.effects.w / 6.0));
    }
    float2 centered = (in.uv * 2.0) - float2(1.0);
    float vignette = 1.0 - (in.effects.z * smoothstep(0.180000007152557373046875, 1.75, dot(centered, centered)));
    out.result = float4(color * vignette, layer.w);
    return out;
}
