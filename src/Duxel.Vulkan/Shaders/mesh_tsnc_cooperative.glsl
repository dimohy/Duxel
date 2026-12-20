// Bias vectors and a zero vector fill the first 8 * H bytes including padding.
layout(buffer_reference, std430, buffer_reference_align = 64) readonly buffer Model { uint raw[]; };
const uint H = TSNC_WIDTH;
const uint bias0 = 0;
const uint bias1 = bias0 + H * 2;
const uint bias2 = bias1 + H * 2;
const int fp = gl_ComponentTypeFloat16NV;

void decodeMaterial(inout vec4 base, out vec2 normalXY, out vec3 arm)
{
    vec3 l1 = texture(textures[pc.maps.x], uv).rgb;
    vec3 l2 = texture(textures[pc.maps.y], uv).rgb;
    vec3 l3 = texture(textures[pc.maps.z], uv).rgb;
    Model model = Model(pc.model);
    coopvecNV<float16_t, 12> latent = coopvecNV<float16_t, 12>(
        f16vec3(base.rgb), f16vec3(l1), f16vec3(l2), f16vec3(l3));
    coopvecNV<float16_t, TSNC_WIDTH> a, b, zero;
    // A trailing zero vector keeps the shader independent of replicated composites.
    coopVecLoadNV(zero, model.raw, bias2 + 32u);
    coopvecNV<float16_t, 9> outputRgb;
    coopVecMatMulAddNV(a, latent, fp, model.raw, 8u * H, fp, model.raw, bias0, fp,
        H, 12u, gl_CooperativeVectorMatrixLayoutInferencingOptimalNV, false, 0u);
    a = max(a, zero);
    coopVecMatMulAddNV(b, a, fp, model.raw, pc.offsets.x, fp, model.raw, bias1, fp,
        H, H, gl_CooperativeVectorMatrixLayoutInferencingOptimalNV, false, 0u);
    b = max(b, zero);
    coopVecMatMulAddNV(outputRgb, b, fp, model.raw, pc.offsets.y, fp, model.raw, bias2, fp,
        9u, H, gl_CooperativeVectorMatrixLayoutInferencingOptimalNV, false, 0u);
    base = vec4(clamp(vec3(outputRgb[0], outputRgb[1], outputRgb[2]), 0.0, 1.0), 1.0);
    normalXY = clamp(vec2(outputRgb[3], outputRgb[4]), 0.0, 1.0);
    arm = clamp(vec3(outputRgb[6], outputRgb[7], outputRgb[8]), 0.0, 1.0);
}
