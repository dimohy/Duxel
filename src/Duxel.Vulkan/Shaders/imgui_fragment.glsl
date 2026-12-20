#extension GL_EXT_nonuniform_qualifier : enable
#extension GL_EXT_control_flow_attributes : require
#include "imgui_gradient.glsl"
#include "imgui_brush_stack.glsl"

layout(location = 0) in vec2 fragUV;
layout(location = 1) in vec4 fragColor;
layout(location = 2) in vec4 fragPrimitiveData;
layout(location = 3) in vec2 fragPrimitiveParams;
layout(location = 4) in vec4 fragBorderColor;
layout(location = 5) flat in uint fragPrimitiveKind;
layout(location = 6) in vec2 fragLocalPosition;
layout(location = 7) flat in vec4 fragLocalClip;
layout(location = 8) in vec3 fragGradientCoordinates;
layout(location = 9) flat in vec4 fragGradientMiddleColor;
layout(location = 10) flat in vec2 fragGradientSettings;
layout(location = 14) flat in uvec3 fragGradientStops;
#ifdef DUXEL_CIRCLE_CUTOUT
#extension GL_EXT_buffer_reference : require
#extension GL_EXT_buffer_reference_uvec2 : require
layout(buffer_reference, std430, buffer_reference_align = 4) readonly buffer PaintClipData { uint data[]; };
layout(location = 11) flat in vec3 fragCircleCutout;
layout(location = 12) flat in uvec2 fragPaintClipAddress;
#endif

layout(location = 0, index = 0) out vec4 outColor;
#ifdef DUXEL_SINGLE_SOURCE_BLEND
vec4 outBlendFactor;
#else
layout(location = 0, index = 1) out vec4 outBlendFactor;
#endif

layout(set = 0, binding = 0) uniform sampler2D uTextures[];

layout(push_constant) uniform PushConstants
{
    layout(offset = 40) uint texIndexAndMode;
    layout(offset = 112) vec4 localClip;
} pc;
layout(constant_id = 0) const bool EnableLayer3D = false;
layout(constant_id = 1) const bool EnableCompiledLayers = false;
layout(constant_id = 4) const bool EnableOpaqueCoverage = false;
layout(constant_id = 5) const float TextGammaX = 0.0;
layout(constant_id = 6) const float TextGammaY = 0.0;
layout(constant_id = 7) const float TextGammaZ = 0.0;
layout(constant_id = 8) const float TextGammaW = 0.0;
layout(constant_id = 9) const float TextContrast = 0.0;
layout(constant_id = 10) const float TextSubpixelLevel = -1.0;
layout(constant_id = 11) const bool TextBgr = false;
layout(constant_id = 12) const float TextGamma = 1.0;

const uint SubpixelCoverageModeBit = 0x80000000u;
const uint PremultipliedImageModeBit = 0x40000000u;
const uint TintFromTextureAlphaModeBit = 0x20000000u;
const uint TextureIndexMask = 0xFFFFu;

// DirectWrite coverage on an encoded target. Apply foreground-dependent
// contrast and gamma before opacity (Microsoft Terminal, dwrite_helpers.hlsl).
vec3 TextCoverage(vec3 samples, vec3 ink)
{
    if (TextBgr) samples = samples.bgr;
    if (TextSubpixelLevel < 1.0)
        samples = mix(vec3(dot(samples, vec3(1.0 / 3.0))), samples, TextSubpixelLevel);
    float lightness = dot(ink, vec3(0.30, 0.59, 0.11));
    float contrast = TextContrast * clamp(3.0 - 4.0 * lightness, 0.0, 1.0);
    vec3 a = samples * (1.0 + contrast) / (1.0 + samples * contrast);

    // The window only estimates the surface under a glyph. Fade to the
    // foreground-only curve when ink and window are close (e.g. an inverted button).
    const float highContrast = 0.60;
    uint hint = (pc.texIndexAndMode >> 16) & 0x1FFu;
    float bg = (float(hint) - 1.0) / 255.0;
    float difference = hint == 0u ? 0.0 : abs(lightness - bg);

    // Neutral text needs one gamma conversion of the ink for all three channels.
    if (difference >= highContrast && ink.r == ink.g && ink.g == ink.b)
    {
        vec3 linear = mix(vec3(pow(bg, TextGamma)), vec3(pow(ink.r, TextGamma)), a);
        return clamp((pow(linear, vec3(1.0 / TextGamma)) - bg) / (ink.r - bg), 0.0, 1.0);
    }

    float weight = smoothstep(0.25, highContrast, difference);
    vec3 correction = (ink * TextGammaX + TextGammaY) * a + (ink * TextGammaZ + TextGammaW);
    vec3 coverage = a + (a * (1.0 - a)) * correction;
    if (weight > 0.0)
    {
        vec3 linear = mix(vec3(pow(bg, TextGamma)), pow(ink, vec3(TextGamma)), a);
        vec3 encoded = pow(linear, vec3(1.0 / TextGamma));
        vec3 delta = ink - bg;
        bvec3 distinct = greaterThan(abs(delta), vec3(1.0 / 255.0));
        vec3 opacity = (encoded - bg) / mix(vec3(1.0), delta, distinct);
        coverage = mix(coverage, mix(a, opacity, distinct), weight);
    }
    return clamp(coverage, 0.0, 1.0);
}

float RoundedRectDistance(vec2 point, vec2 halfSize, float radius)
{
    vec2 q = abs(point) - max(halfSize - vec2(radius), vec2(0.0));
    vec2 outside = max(q, vec2(0.0));
    return length(outside) + min(max(q.x, q.y), 0.0) - radius;
}

#ifdef DUXEL_CIRCLE_CUTOUT
// Polygon vertices follow the mask header and, for affine masks, the matrix record.
float PolygonDistance(PaintClipData mask, vec4 bounds, vec2 point, bool transformed, bool compound)
{
    uint count = uint(uintBitsToFloat(mask.data[4]));
    uint start = transformed ? 16u : 8u;
    uint last = start + (count - 1u) * 8u;
    vec2 a = uintBitsToFloat(uvec2(mask.data[last], mask.data[last + 1u])) * bounds.zw;
    vec2 p = point - bounds.xy;
    float nearest = 3.402823e38;
    bool inside = false;
    for (uint i = 0u; i < count; ++i)
    {
        uint index = start + i * 8u;
        if (compound)
        {
            uint contourEnd = uint(uintBitsToFloat(mask.data[index + 2u]));
            if (contourEnd != 0u)
            {
                uint closing = start + (contourEnd - 1u) * 8u;
                a = uintBitsToFloat(uvec2(mask.data[closing], mask.data[closing + 1u])) * bounds.zw;
            }
        }
        vec2 b = uintBitsToFloat(uvec2(mask.data[index], mask.data[index + 1u])) * bounds.zw;
        vec2 edge = b - a;
        vec2 relative = p - a;
        vec2 delta = relative - edge * clamp(dot(relative, edge) / max(dot(edge, edge), 1e-30), 0.0, 1.0);
        nearest = min(nearest, dot(delta, delta));
        if ((a.y > p.y) != (b.y > p.y))
            inside = inside != (relative.x < edge.x * relative.y / edge.y);
        a = b;
    }
    return sqrt(nearest) * (inside ? -1.0 : 1.0);
}
#endif

float SideSquared(vec2 p, float first, float last)
{
    vec2 delta = vec2(p.x - clamp(p.x, first, max(first, last)), p.y);
    return dot(delta, delta);
}

void CornerDistance(vec2 p, float radius, inout float nearest, inout bool inside)
{
    // Outside the corner quadrant, the nearest arc points are its endpoints on the sides.
    // The side segments already include both endpoints.
    vec2 q = p - vec2(radius);
    if (q.x < 0.0 && q.y < 0.0)
    {
        float distance = length(q) - radius;
        nearest = min(nearest, distance * distance);
        inside = inside && distance <= 0.0;
    }
}

float RoundedCornerDistance(vec2 p, vec2 size, vec4 radii)
{
    vec2 reverse = size - p;
    bool inside = all(greaterThanEqual(p, vec2(0.0))) && all(greaterThanEqual(reverse, vec2(0.0)));
    float nearest = min(
        min(SideSquared(p, radii.x, size.x - radii.y), SideSquared(vec2(p.x, reverse.y), radii.w, size.x - radii.z)),
        min(SideSquared(p.yx, radii.x, size.y - radii.w), SideSquared(vec2(p.y, reverse.x), radii.y, size.y - radii.z)));
    CornerDistance(p, radii.x, nearest, inside);
    CornerDistance(vec2(reverse.x, p.y), radii.y, nearest, inside);
    CornerDistance(reverse, radii.z, nearest, inside);
    CornerDistance(vec2(p.x, reverse.y), radii.w, nearest, inside);
    return sqrt(nearest) * (inside ? -1.0 : 1.0);
}

float CutSegmentSquared(vec2 p, float cut)
{
    float x = clamp((p.x - p.y + cut) * 0.5, 0.0, cut);
    vec2 delta = p - vec2(x, cut - x);
    return dot(delta, delta);
}

float CutCornerDistance(vec2 p, vec2 size, vec4 cuts)
{
    vec2 reverse = size - p;
    vec2 topRight = vec2(reverse.x, p.y);
    vec2 bottomLeft = vec2(p.x, reverse.y);
    bool inside = all(greaterThanEqual(p, vec2(0.0))) && all(greaterThanEqual(reverse, vec2(0.0))) &&
        all(greaterThanEqual(vec4(p.x + p.y, topRight.x + topRight.y,
            reverse.x + reverse.y, bottomLeft.x + bottomLeft.y), cuts));
    float nearestSide = min(
        min(SideSquared(p, cuts.x, size.x - cuts.y), SideSquared(bottomLeft, cuts.w, size.x - cuts.z)),
        min(SideSquared(p.yx, cuts.x, size.y - cuts.w), SideSquared(topRight.yx, cuts.y, size.y - cuts.z)));
    float nearestCut = min(min(CutSegmentSquared(p, cuts.x), CutSegmentSquared(topRight, cuts.y)),
        min(CutSegmentSquared(reverse, cuts.z), CutSegmentSquared(bottomLeft, cuts.w)));
    return sqrt(min(nearestSide, nearestCut)) * (inside ? -1.0 : 1.0);
}

#ifdef DUXEL_CIRCLE_CUTOUT
float CornerRadiiDistance(PaintClipData mask, vec4 bounds, vec2 point, bool transformed)
{
    uint offset = transformed ? 16u : 8u;
    vec4 radii = uintBitsToFloat(uvec4(mask.data[offset], mask.data[offset + 1u], mask.data[offset + 2u], mask.data[offset + 3u]));
    return mask.data[4] == 0u ? RoundedCornerDistance(point - bounds.xy, bounds.zw, radii)
        : CutCornerDistance(point - bounds.xy, bounds.zw, radii);
}
#endif

#ifndef DUXEL_BACKDROP_COMPOSITE
#include "imgui_patterned_ripple.glsl"

vec3 AsymmetricShadowDistances(vec3 otherRadii, bool cutCorners)
{
    vec2 halfSize = fragPrimitiveData.zw;
    vec4 radii = vec4(fragPrimitiveParams.x, otherRadii);
    vec3 distances;
    // Use the same contour code for the body and the two offset shadow layers.
    [[dont_unroll]] for (int layer = 0; layer < 3; ++layer)
    {
        vec2 offset = layer == 0 ? vec2(0.0) : (layer == 1 ? fragGradientCoordinates.xy : fragGradientSettings);
        float scale = layer == 0 ? 1.0 : fragGradientMiddleColor[layer - 1];
        vec2 position = (fragPrimitiveData.xy - offset) / scale + halfSize;
        distances[layer] = scale * (cutCorners ? CutCornerDistance(position, halfSize * 2.0, radii)
            : RoundedCornerDistance(position, halfSize * 2.0, radii));
    }
    return distances;
}

float UniformShadowDistance(vec2 offset, float scale)
{
    return RoundedRectDistance(fragPrimitiveData.xy - offset, fragPrimitiveData.zw * scale, fragPrimitiveParams.x * scale);
}

float ShadowCoverage(float distance, float blur, float aaWidth, float penumbraInset)
{
    if (penumbraInset > 0.0)
    {
        float progress = clamp((distance + penumbraInset) / (blur + penumbraInset), 0.0, 1.0);
        return max(exp(-4.0 * progress * progress) - 0.01831564, 0.0);
    }
    if (blur == 0.0)
        return clamp(0.5 - distance / aaWidth, 0.0, 1.0);
    // Approximate the normal CDF on the signed boundary distance. The support
    // matches the four-sigma extent of the raster shadow.
    float x = clamp(distance / (blur * 0.5), -4.0, 4.0);
    return 0.5 - 0.5 * tanh(0.79788456 * (x + 0.044715 * x * x * x));
}
#endif

void main()
{
    vec4 localClip = EnableCompiledLayers ? fragLocalClip : pc.localClip;
#ifdef DUXEL_BACKDROP_COMPOSITE
    // Both indices are dynamically uniform. Existing bindless capacity is 4096.
    uint blackIndex = pc.texIndexAndMode & 0xFFFFu;
    uint whiteIndex = pc.texIndexAndMode >> 16;
    vec4 black = texture(uTextures[blackIndex], fragUV);
    vec4 white = texture(uTextures[whiteIndex], fragUV);
    vec4 coverage = clamp(vec4(1.0) - white + black, vec4(0.0), vec4(1.0));
    if (max(max(coverage.r, coverage.g), max(coverage.b, coverage.a)) <= 0.0) discard;
    // Black already contains premultiplied RGB, including independent LCD coverage.
    outColor = vec4(black.rgb * fragColor.rgb, black.a) * fragColor.a;
#ifdef DUXEL_SINGLE_SOURCE_BLEND
    // Scalar captures already store matching color and alpha coverage. Allow one
    // quantization step in the black/white difference before decoding an LCD pair.
    if (any(greaterThan(abs(coverage.rgb - black.aaa), vec3(1.1 / 255.0))))
    {
        float alpha = dot(coverage.rgb, vec3(1.0 / 3.0));
        vec3 straight = clamp(black.rgb / max(coverage.rgb, vec3(1.0 / 255.0)), 0.0, 1.0);
        outColor = vec4(straight * fragColor.rgb * alpha, alpha) * fragColor.a;
    }
#else
    outBlendFactor = coverage * fragColor.a;
#endif
#else
    // The push-constant index is dynamically uniform, so no nonuniformEXT is needed.
    bool shaderText = fragPrimitiveKind == 12u;
    vec4 texel = texture(uTextures[pc.texIndexAndMode & TextureIndexMask], fragUV);
    // Color images interpolate premultiplied texels. Decode after filtering for the shared tint/coverage path.
    if ((pc.texIndexAndMode & TintFromTextureAlphaModeBit) != 0u)
        texel.rgb = vec3(1.0);
    else if ((pc.texIndexAndMode & PremultipliedImageModeBit) != 0u)
        texel.rgb /= max(texel.a, 0.00000001);

    if (shaderText)
    {
        vec2 coverage = fragPrimitiveData.xy;
        if (any(lessThan(coverage, vec2(0.0))) || any(greaterThan(coverage, vec2(1.0)))) discard;
        // Shader brush output is already premultiplied. Apply glyph and style opacity once.
        vec4 paint = texture(uTextures[pc.texIndexAndMode >> 16], fragGradientCoordinates.xy);
        outColor = paint * (texel.a * fragGradientMiddleColor.a);
        if (outColor.a <= 0.0) discard;
        outBlendFactor = vec4(outColor.a);
    }
    else if (fragPrimitiveKind == 10u)
    {
        const uint asymmetricBit = 0x80000000u;
        bool asymmetric = (fragGradientStops.x & asymmetricBit) != 0u;
        bool cutCorners = (fragGradientStops.y & asymmetricBit) != 0u;
        vec3 distances = asymmetric
            ? AsymmetricShadowDistances(uintBitsToFloat(uvec3(fragGradientStops.xy & ~asymmetricBit, fragGradientStops.z)), cutCorners)
            : vec3(UniformShadowDistance(vec2(0.0), 1.0), 0.0, 0.0);
        float distance = distances.x;
        float aaWidth = max(fwidthFine(distance), 0.0001);
        float outside = clamp(0.5 + distance / aaWidth, 0.0, 1.0) * fragGradientMiddleColor.a;
        if (outside <= 0.0) discard;
        float ambientInset = fragGradientMiddleColor.z;
        float spotInset = ambientInset > 0.0 ? fragPrimitiveParams.y : 0.0;
        float front = fragColor.a == 0.0 ? 0.0
            : fragColor.a * ShadowCoverage(asymmetric ? distances.y : UniformShadowDistance(fragGradientCoordinates.xy, fragGradientMiddleColor.x),
                fragGradientCoordinates.z, aaWidth, ambientInset);
        float back = fragBorderColor.a == 0.0 ? 0.0
            : fragBorderColor.a * ShadowCoverage(asymmetric ? distances.z : UniformShadowDistance(fragGradientSettings, fragGradientMiddleColor.y),
                fragPrimitiveParams.y, aaWidth, spotInset) * (1.0 - front);
        float alpha = (front + back) * outside;
        if (alpha <= 0.0) discard;
        outColor = vec4((fragColor.rgb * front + fragBorderColor.rgb * back) * outside, alpha);
        outBlendFactor = vec4(alpha);
    }
    else if (fragPrimitiveKind == 11u)
    {
        outColor = PatternedRippleColor(fragGradientCoordinates.xy, fragGradientSettings, fragPrimitiveData.zw,
            fragPrimitiveParams.x, fragPrimitiveParams.y, fragGradientMiddleColor.xy, fragColor)
            * fragGradientMiddleColor.a;
        if (outColor.a <= 0.0) discard;
        outBlendFactor = vec4(outColor.a);
    }
    else if (fragPrimitiveKind != 0u)
    {
        float distance = fragPrimitiveKind == 1u
            ? length(fragPrimitiveData.xy) - fragPrimitiveParams.x
            : RoundedRectDistance(fragPrimitiveData.xy, fragPrimitiveData.zw, fragPrimitiveParams.x);
        // Use local derivatives for consistent analytic edge coverage across drivers.
        float aaWidth = max(fwidthFine(distance), 0.0001);
        float outerCoverage = clamp(0.5 - distance / aaWidth, 0.0, 1.0);
        bool isGradient = IsGradientPrimitive(fragPrimitiveKind);
        if ((isGradient || fragPrimitiveKind == 9u) && fragPrimitiveParams.x == 0.0) outerCoverage = 1.0;
        if (isGradient && fragPrimitiveParams.y < 0.0 &&
            (any(lessThan(fragPrimitiveData.xy, vec2(0.0))) || any(greaterThan(fragPrimitiveData.xy, vec2(1.0)))))
            discard;
        if (fragPrimitiveKind == 5u || fragPrimitiveKind == 6u)
        {
            vec2 edge = min(fragUV, vec2(1.0) - fragUV);
            vec2 uvWidth = max(fwidth(fragUV), vec2(0.000001));
            outerCoverage = min(outerCoverage, clamp(0.5 + min(edge.x / uvWidth.x, edge.y / uvWidth.y), 0.0, 1.0));
        }
        float innerCoverage = outerCoverage;
        float borderWeight = 0.0;
        if (fragPrimitiveParams.y > 0.0)
        {
            innerCoverage = clamp(0.5 - (distance + fragPrimitiveParams.y) / aaWidth, 0.0, 1.0);
            borderWeight = max(outerCoverage - innerCoverage, 0.0);
        }

        vec4 fillColor = fragColor;
        if (isGradient)
            fillColor = GradientColor(fragPrimitiveKind, fragGradientCoordinates, fragColor,
                fragGradientMiddleColor, fragBorderColor, fragGradientSettings, fragGradientStops);
        else if (fragPrimitiveKind == 9u)
            fillColor = BrushStackColor(fragGradientStops, fragGradientCoordinates.xy, fragGradientMiddleColor.a);
        vec4 fill = fillColor * texel;
        vec4 border = fragBorderColor * texel;
        float alpha = fill.a * innerCoverage + border.a * borderWeight;
        if (alpha <= 0.0)
        {
            discard;
        }

        vec3 premultiplied = fill.rgb * fill.a * innerCoverage
            + border.rgb * border.a * borderWeight;
        outColor = vec4(premultiplied, alpha);
        outBlendFactor = vec4(alpha);
    }
    else if ((pc.texIndexAndMode & SubpixelCoverageModeBit) != 0u)
    {
        if (TextSubpixelLevel >= 0.0 && (pc.texIndexAndMode & PremultipliedImageModeBit) == 0u)
        {
            if (all(lessThanEqual(texel.rgb, vec3(0.0)))) discard;
            texel.rgb = TextCoverage(texel.rgb, fragColor.rgb);
            texel.a = dot(texel.rgb, vec3(1.0 / 3.0));
        }
        vec3 coverage = texel.rgb * fragColor.a;
        float alphaCoverage = texel.a * fragColor.a;
#ifdef DUXEL_SINGLE_SOURCE_BLEND
        // A single alpha cannot carry independent subpixel coverage.
        {
#else
        // Projected/scaled text cannot preserve a physical RGB subpixel grid.
        if (EnableLayer3D)
        {
#endif
            // Native ClearType masks may carry coverage only in RGB.
            alphaCoverage = dot(coverage, vec3(1.0 / 3.0));
            coverage = vec3(alphaCoverage);
        }
        if (max(max(coverage.r, coverage.g), max(coverage.b, alphaCoverage)) <= 0.0)
        {
            discard;
        }
        outColor = vec4(fragColor.rgb * coverage, alphaCoverage);
        outBlendFactor = vec4(coverage, alphaCoverage);
    }
    else
    {
        // Standard alpha blending expressed through dual-source factors:
        // premultiplied src.rgb with blendFactor = alpha reproduces
        // SrcAlpha/OneMinusSrcAlpha exactly under One/OneMinusSrc1Color.
        vec4 c = fragColor * texel;
        if (c.a <= 0.0)
        {
            discard;
        }
        outColor = vec4(c.rgb * c.a, c.a);
        outBlendFactor = vec4(c.a);
    }

#endif

#ifdef DUXEL_CIRCLE_CUTOUT
    if (any(notEqual(fragPaintClipAddress, uvec2(0u))))
    {
        PaintClipData mask = PaintClipData(fragPaintClipAddress);
        float coverage = 1.0;
        for (;;)
        {
            vec4 bounds = uintBitsToFloat(uvec4(mask.data[0], mask.data[1], mask.data[2], mask.data[3]));
            float kind = uintBitsToFloat(mask.data[5]);
            vec2 point = fragLocalPosition;
            bool transformed = (kind <= -3.0 && kind >= -5.0) || kind == -7.0 || kind == -9.0 || kind == -11.0;
            if (transformed)
            {
                vec4 basis = uintBitsToFloat(uvec4(mask.data[8], mask.data[9], mask.data[10], mask.data[11]));
                vec2 offset = uintBitsToFloat(uvec2(mask.data[12], mask.data[13]));
                point = vec2(point.x * basis.x + point.y * basis.z, point.x * basis.y + point.y * basis.w) + offset;
            }
            if (kind == -3.0)
            {
                if (any(lessThan(point, bounds.xy)) || any(greaterThanEqual(point, bounds.xy + bounds.zw)))
                {
                    coverage = 0.0;
                    break;
                }
            }
            else if (kind <= -6.0)
            {
                bool compound = kind == -10.0 || kind == -11.0;
                bool polygon = kind >= -7.0 || compound;
                float distance = polygon
                    ? PolygonDistance(mask, bounds, point, transformed, compound)
                    : CornerRadiiDistance(mask, bounds, point, transformed);
                float width = max(fwidth(distance), 0.0001);
                float stroke = uintBitsToFloat(mask.data[7]);
                uint payload = transformed ? 16u : 8u;
                distance += uintBitsToFloat(mask.data[payload + (polygon ? 3u : 4u)]);
                float alpha = clamp(0.5 - distance / width, 0.0, 1.0);
                if (stroke > 0.0)
                    alpha = min(alpha, clamp(0.5 + (distance + stroke) / width, 0.0, 1.0));
                coverage = min(coverage, alpha);
            }
            else
            {
                bool inside = kind == -1.0 || kind == -4.0;
                float distance = inside
                    ? RoundedRectDistance(point - bounds.xy - bounds.zw * 0.5, bounds.zw * 0.5, uintBitsToFloat(mask.data[4]))
                    : length(point - bounds.xy) - bounds.z;
                float width = max(fwidth(distance), 0.0001);
                coverage = min(coverage, clamp(0.5 + (inside ? -distance : distance) / width, 0.0, 1.0));
            }
            int parent = kind < 0.0 ? int(mask.data[6]) : 0;
            if (parent == 0) break;
            // Parent links are strictly backward relative record indices, checked by the CPU.
            int delta = parent * 32;
            uvec2 address = uvec2(mask);
            uint low = address.x + uint(delta);
            uint high = address.y + 0xffffffffu + (low < address.x ? 1u : 0u);
            mask = PaintClipData(uvec2(low, high));
        }
        if (coverage <= 0.0) discard;
        outColor *= coverage;
        outBlendFactor *= coverage;
    }
    if (fragCircleCutout.z > 0.0)
    {
        float distance = length(fragLocalPosition - fragCircleCutout.xy) - fragCircleCutout.z;
        float coverage = clamp(0.5 + distance / max(fwidth(distance), 0.0001), 0.0, 1.0);
        if (coverage <= 0.0) discard;
        outColor *= coverage;
        outBlendFactor *= coverage;
    }

#endif
    // Keep clipped fragments available to the derivative group until coverage is evaluated.
    if (EnableLayer3D && (any(lessThan(fragLocalPosition, localClip.xy))
        || any(greaterThanEqual(fragLocalPosition, localClip.xy + localClip.zw))))
    {
        discard;
    }
    if (EnableOpaqueCoverage && outColor.a < 1.0)
    {
        // Location 0/index 0 alpha drives the hardware sample mask. Covered
        // samples write opaque RGB and depth; uncovered samples retain the back
        // plane. Keep alpha blending to preserve opaque framebuffer alpha.
        // Fully covered opaque samples already have straight color and factors
        // of one. Avoid their identity division; fractional edges still unpremultiply.
        outColor.rgb /= outColor.a;
        outBlendFactor.rgb = vec3(1.0);
    }
}
