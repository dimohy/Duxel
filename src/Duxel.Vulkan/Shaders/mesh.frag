#version 460
#extension GL_EXT_nonuniform_qualifier : require

layout(set = 0, binding = 0) uniform sampler2D textures[];
layout(push_constant) uniform MeshPush { layout(offset = 40) uint textureIndex; } pc;
layout(location = 0) in vec2 uv;
layout(location = 1) in vec4 color;
layout(location = 2) in vec3 position;
layout(location = 3) in vec3 normal;
layout(location = 4) flat in vec4 eyeAmbient;
layout(location = 5) flat in vec4 sunlight;
layout(location = 6) flat in vec4 lightFog;
layout(location = 7) flat in vec4 haze;
layout(location = 8) flat in vec4 surface;
layout(location = 9) flat in uint mode;
layout(location = 0) out vec4 result;

void main()
{
    vec4 texel = texture(textures[pc.textureIndex & 0x1fffffffu], uv);
    if ((pc.textureIndex & 0x40000000u) != 0u && texel.a > 0.0) texel.rgb /= texel.a;
    float coverage = clamp(color.a * texel.a, 0.0, 1.0);
    float alpha = surface.w * (mode == 3u ? clamp(color.a, 0.0, 1.0) : 1.0);
    if (alpha <= 0.0 || coverage < surface.z) discard;
    vec3 base = mode == 3u ? color.rgb : color.rgb * texel.rgb;
    vec3 ray = eyeAmbient.xyz - position;
    float distanceToEye = length(ray);
    vec3 n = dot(normal, normal) < 1e-12 ? vec3(0, 1, 0) : normalize(normal);
    if (mode == 0u)
    {
        vec3 l = normalize(sunlight.xyz);
        float diffuse = max(0.0, dot(n, l));
        vec3 h = ray / max(distanceToEye, 1e-5) + l;
        float specular = pow(max(0.0, dot(n, h / max(length(h), 1e-5))), mix(96.0, 4.0, surface.x));
        vec3 f0 = mix(vec3(0.10), base, surface.y);
        vec3 direct = (base * (1.0 - 0.5 * surface.y) + f0 * specular * (1.0 - surface.x)) * diffuse;
        base = base * eyeAmbient.w * (0.84 + 0.16 * n.y) + direct * lightFog.xyz * sunlight.w;
    }
    else if (mode == 2u) base = n * 0.5 + 0.5;
    float fog = max(distanceToEye - haze.w, 0.0) * lightFog.w;
    base = mix(haze.rgb, base, exp2(-fog * fog));
    result = vec4(base * alpha, alpha);
}
