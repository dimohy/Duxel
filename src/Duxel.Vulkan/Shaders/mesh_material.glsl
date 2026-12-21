// Map tangent normals without requiring extra vertex attributes. Use the geometric
// normal for degenerate UVs. The sign of the UV Jacobian preserves mirrored islands.
vec3 materialNormal(vec3 n, vec2 xy)
{
    vec3 dx = dFdx(position), dy = dFdy(position);
    vec2 sx = dFdx(uv), sy = dFdy(uv);
    vec3 t = dx * sy.y - dy * sx.y;
    vec3 b = dy * sx.x - dx * sy.x;
    float determinant = sx.x * sy.y - sy.x * sx.y;
    t -= n * dot(n, t);
    if (abs(determinant) < 1e-16 || dot(t, t) < 1e-20) return n;
    t = normalize(t) * sign(determinant);
    vec3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b) * determinant);
    float z = sqrt(max(0.0, 1.0 - dot(xy, xy)));
    vec3 mapped = t * xy.x + bitangent * xy.y + n * z;
    return dot(mapped, mapped) > 1e-12 ? normalize(mapped) : n;
}

#ifdef TSNC_COOPERATIVE
#include "mesh_tsnc_cooperative.glsl"
#elif defined(TSNC_WIDTH)
// Intel TSNC v2, 12 -> H -> H -> 9. The host converts coefficients once,
// padding each output row to 3 vec4s. A draw has one uniform model address.
layout(buffer_reference, std430, buffer_reference_align = 4) readonly buffer Model { vec4 weights[]; };
const int groups = TSNC_WIDTH / 4;

vec4 activate(vec4 x)
{
    if (pc.maps.w == 0u) return max(x, vec4(0.0));
    if (pc.maps.w == 1u) return x / (1.0 + exp(-x));
    return 0.5 * x * (1.0 + x * inversesqrt(0.544790 + x * x));
}

void decodeMaterial(inout vec4 base, out vec2 normalXY, out vec3 arm)
{
    vec3 l1 = texture(textures[pc.maps.x], uv).rgb;
    vec3 l2 = texture(textures[pc.maps.y], uv).rgb;
    vec3 l3 = texture(textures[pc.maps.z], uv).rgb;
    vec4 latent[3] = vec4[3](vec4(base.rgb, l1.r), vec4(l1.gb, l2.rg), vec4(l2.b, l3));
    Model model = Model(pc.model);
    vec4 h0[groups], h1[groups];
    [[unroll]] for (int g = 0; g < groups; g++)
    {
        vec4 sum = model.weights[12 * groups + g];
        [[unroll]] for (int i = 0; i < 12; i++)
            sum = fma(model.weights[i * groups + g], vec4(latent[i / 4][i % 4]), sum);
        h0[g] = activate(sum);
    }
    const int second = 13 * groups;
    [[unroll]] for (int g = 0; g < groups; g++)
    {
        vec4 sum = model.weights[second + TSNC_WIDTH * groups + g];
        [[unroll]] for (int i = 0; i < TSNC_WIDTH; i++)
            sum = fma(model.weights[second + i * groups + g], vec4(h0[i / 4][i % 4]), sum);
        h1[g] = activate(sum);
    }
    const int last = (14 + TSNC_WIDTH) * groups;
    vec4 result[3];
    [[unroll]] for (int g = 0; g < 3; g++)
    {
        vec4 sum = model.weights[last + TSNC_WIDTH * 3 + g];
        [[unroll]] for (int i = 0; i < TSNC_WIDTH; i++)
            sum = fma(model.weights[last + i * 3 + g], vec4(h1[i / 4][i % 4]), sum);
        result[g] = clamp(sum, 0.0, 1.0);
    }
    base = vec4(result[0].xyz, 1.0);
    normalXY = vec2(result[0].w, result[1].x);
    arm = vec3(result[1].zw, result[2].x);
}
#else
void decodeMaterial(inout vec4 base, out vec2 normalXY, out vec3 arm)
{
    normalXY = texture(textures[pc.maps.x], uv).rg;
    arm = texture(textures[pc.maps.y], uv).rgb;
    if (pc.maps.w != 0u)
    {
        vec2 pair = texture(textures[pc.maps.z], uv).rg;
        base.b = pair.x;
        arm.b = pair.y;
    }
}
#endif
