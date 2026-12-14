// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2021 The Android Open Source Project
// Adapted from the Android 16 RippleShader for Duxel's Vulkan primitive and clipping model.
float RippleCircle(float distance, float radius, float blur)
{
    return radius > 0.0
        ? 1.0 - smoothstep(1.0 - blur * 0.5, 1.0 + blur * 0.5, distance / radius)
        : 0.0;
}

float RippleGrid(vec2 point, vec2 center, float angle, float spacing)
{
    vec2 fromCenter = center - point;
    float c = cos(angle);
    float s = sin(angle);
    vec2 cell = mod(center + vec2(c * fromCenter.x + s * fromCenter.y,
        c * fromCenter.y - s * fromCenter.x), spacing);
    float radius = spacing * 0.325;
    return RippleCircle(length(cell - spacing * 0.5), radius, radius * 62.5);
}

float RippleSparkles(vec2 position, vec2 size, vec2 phaseAndScale)
{
    const float pi = 3.141592653589793;
    const float effectOpacity = 141.0 / 255.0;
    float phase = phaseAndScale.x;
    float cellSize = 2.1 / phaseAndScale.y;
    vec2 cell = (position - mod(position, cellSize)) / size;
    vec2 seed = fract(cell * vec2(5.3987, 5.4421));
    seed += dot(seed.yx, seed + vec2(21.5351, 14.3137));
    float product = seed.x * seed.y;
    float noise = fract(product * 95.4307) + fract(product * 75.04961) - 1.0;
    float light = 0.0;
    for (int i = 0; i < 4; i++)
    {
        float value = noise + sin(pi * (phase * 0.001 + 0.35 * float(i))) - 0.1 * float(i);
        light += step(0.0, value) - step(0.05, value);
    }
    if (light <= 0.0)
        return 0.0;
    vec2 point = position / size * 0.8;
    float rotation = phase * pi / 128.0;
    float nearGrid = RippleGrid(point, 0.75 + phase * 0.01 * vec2(cos(0.825), sin(0.825)), rotation + 1.7 * pi, 0.17);
    float middleGrid = RippleGrid(point, 0.3 - phase * 0.0066 * vec2(cos(0.675), sin(0.675)), -rotation, 0.2);
    float farGrid = RippleGrid(point, 1.5 - phase * 0.0066 * vec2(cos(0.525), sin(0.525)), rotation + 2.75 * pi, 0.275);
    return min(light, 1.0) * effectOpacity * clamp(0.45 + 0.4 * (nearGrid * nearGrid + middleGrid - farGrid), 0.0, 1.0);
}

vec4 PatternedRippleColor(vec2 point, vec2 origin, vec2 halfSize, float radius, float progress,
    vec2 phaseAndScale, vec4 ink)
{
    float fadeIn = min(progress / 0.13, 1.0);
    float distance = length(point - mix(origin, halfSize, min(progress * 2.0, 1.0)));
    float waveRadius = radius * progress;
    float waveOpacity = min(fadeIn, clamp((1.0 - progress) / 0.6, 0.0, 1.0));
    float alpha = RippleCircle(distance, waveRadius, 1.0) * waveOpacity * ink.a;
    vec4 wave = vec4(ink.rgb * alpha, alpha);
    if (progress >= 0.5)
        return wave;
    float ringWidth = radius * 0.05;
    float ring = RippleCircle(distance, waveRadius + ringWidth, 1.0)
        - RippleCircle(distance, waveRadius - ringWidth, 1.0);
    float sparkle = ring * min(fadeIn, clamp((0.5 - progress) * 10.0, 0.0, 1.0));
    if (sparkle > 0.0)
        sparkle *= RippleSparkles(point, halfSize * 2.0, phaseAndScale);
    return mix(wave, vec4(141.0 / 255.0), sparkle);
}
