#version 460
#extension GL_EXT_nonuniform_qualifier : require

// One bindless slot per view, uniform across every instance of the draw.
layout(set = 0, binding = 0) uniform sampler2D textures[];
layout(location = 0) in vec2 uv;
layout(location = 1) flat in vec4 effects;
layout(location = 2) flat in uint slot;
layout(location = 0) out vec4 result;

const vec3 luminance = vec3(0.2126, 0.7152, 0.0722);

vec3 highlight(vec2 at)
{
    vec3 color = texture(textures[slot], clamp(at, 0.0, 1.0)).rgb;
    return color * smoothstep(0.65, 1.0, dot(color, luminance));
}

void main()
{
    vec4 layer = texture(textures[slot], uv);
    // Premultiplied color preserves anti-aliased edges and the underlying sky.
    vec3 color = mix(vec3(dot(layer.rgb, luminance)), layer.rgb, 1.0 + effects.y);
    color = clamp(color * exp2(effects.x), 0.0, layer.a);
    if (effects.w > 0.0)
    {
        vec2 pixel = 1.0 / vec2(textureSize(textures[slot], 0));
        vec3 glow = vec3(0.0);
        for (int i = 0; i < 4; ++i)
        {
            vec2 offset = pixel * vec2((i & 1) == 0 ? 1.0 : -1.0, (i & 2) == 0 ? 1.0 : -1.0);
            glow += highlight(uv + offset * 1.5) + highlight(uv + offset * 3.5) * 0.5;
        }
        color += glow * (effects.w / 6.0);
    }
    vec2 centered = uv * 2.0 - 1.0;
    float vignette = 1.0 - effects.z * smoothstep(0.18, 1.75, dot(centered, centered));
    result = vec4(color * vignette, layer.a);
}
