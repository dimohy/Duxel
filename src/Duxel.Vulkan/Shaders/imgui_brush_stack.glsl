// Brush compositing uses premultiplied colors. Artistic blend functions use straight RGB over the overlap.

float BrushDodge(float source, float destination)
{
    if (destination == 0.0) return 0.0;
    if (source == 1.0) return 1.0;
    return min(1.0, destination / (1.0 - source));
}

float BrushBurn(float source, float destination)
{
    if (destination == 1.0) return 1.0;
    if (source == 0.0) return 0.0;
    return 1.0 - min(1.0, (1.0 - destination) / source);
}

vec3 BrushHardlight(vec3 source, vec3 destination)
{
    return mix(2.0 * source * destination,
        1.0 - 2.0 * (1.0 - source) * (1.0 - destination), greaterThan(source, vec3(0.5)));
}

vec3 BrushSoftlight(vec3 source, vec3 destination)
{
    vec3 curve = mix(sqrt(destination), ((16.0 * destination - 12.0) * destination + 4.0) * destination,
        lessThanEqual(destination, vec3(0.25)));
    return mix(destination - (1.0 - 2.0 * source) * destination * (1.0 - destination),
        destination + (2.0 * source - 1.0) * (curve - destination), greaterThan(source, vec3(0.5)));
}

float BrushLuminosity(vec3 color) { return dot(color, vec3(0.3, 0.59, 0.11)); }
float BrushMinimum(vec3 color) { return min(color.r, min(color.g, color.b)); }
float BrushMaximum(vec3 color) { return max(color.r, max(color.g, color.b)); }
float BrushSaturation(vec3 color) { return BrushMaximum(color) - BrushMinimum(color); }

vec3 SetBrushLuminosity(vec3 rgb, float luminosity)
{
    vec3 color = rgb + luminosity - BrushLuminosity(rgb);
    float low = BrushMinimum(color);
    float high = BrushMaximum(color);
    if (low < 0.0)
        color = luminosity + (color - luminosity) * (luminosity / (luminosity - low));
    if (high > 1.0)
        color = luminosity + (color - luminosity) * ((1.0 - luminosity) / (high - luminosity));
    return clamp(color, 0.0, 1.0);
}

vec3 SetBrushSaturation(vec3 color, float saturation)
{
    float span = BrushSaturation(color);
    return span > 0.0 ? (color - BrushMinimum(color)) * (saturation / span) : vec3(0.0);
}

vec3 BrushArtisticBlend(uint mode, vec3 source, vec3 destination)
{
    switch (mode) // UiBrushBlendMode, artistic modes
    {
        case 14u: return source + destination - source * destination; // Screen
        case 15u: return BrushHardlight(destination, source); // Overlay
        case 16u: return min(source, destination); // Darken
        case 17u: return max(source, destination); // Lighten
        case 18u: return vec3(BrushDodge(source.r, destination.r), BrushDodge(source.g, destination.g), BrushDodge(source.b, destination.b));
        case 19u: return vec3(BrushBurn(source.r, destination.r), BrushBurn(source.g, destination.g), BrushBurn(source.b, destination.b));
        case 20u: return BrushHardlight(source, destination);
        case 21u: return BrushSoftlight(source, destination);
        case 22u: return abs(destination - source); // Difference
        case 23u: return source + destination - 2.0 * source * destination; // Exclusion
        case 24u: return source * destination; // Multiply
        case 25u: return SetBrushLuminosity(SetBrushSaturation(source, BrushSaturation(destination)), BrushLuminosity(destination)); // Hue
        case 26u: return SetBrushLuminosity(SetBrushSaturation(destination, BrushSaturation(source)), BrushLuminosity(destination)); // Saturation
        case 27u: return SetBrushLuminosity(source, BrushLuminosity(destination)); // Color
        default: return SetBrushLuminosity(destination, BrushLuminosity(source)); // Luminosity
    }
}

vec4 BrushBlend(uint mode, vec4 source, vec4 destination)
{
    float sa = source.a;
    float da = destination.a;
    switch (mode) // UiBrushBlendMode, Porter–Duff and arithmetic modes
    {
        case 0u: return source + destination * (1.0 - sa); // SrcOver
        case 1u: return vec4(0.0); // Clear
        case 2u: return source;
        case 3u: return destination;
        case 4u: return destination + source * (1.0 - da); // DstOver
        case 5u: return source * da; // SrcIn
        case 6u: return destination * sa; // DstIn
        case 7u: return source * (1.0 - da); // SrcOut
        case 8u: return destination * (1.0 - sa); // DstOut
        case 9u: return source * da + destination * (1.0 - sa); // SrcAtop
        case 10u: return destination * sa + source * (1.0 - da); // DstAtop
        case 11u: return source * (1.0 - da) + destination * (1.0 - sa); // Xor
        case 12u: return min(source + destination, vec4(1.0)); // Plus
        case 13u: return source * destination; // Modulate
    }
    if (sa == 0.0) return destination;
    if (da == 0.0) return source;
    vec3 mixed = BrushArtisticBlend(mode, clamp(source.rgb / sa, 0.0, 1.0), clamp(destination.rgb / da, 0.0, 1.0));
    return vec4(source.rgb * (1.0 - da) + destination.rgb * (1.0 - sa) + mixed * (sa * da), sa + da * (1.0 - sa));
}

#ifndef DUXEL_WEBGL
uvec2 BrushRecordAddress(uvec2 base, uint words)
{
    uint low = base.x + 4u * words;
    return uvec2(low, base.y + (low < base.x ? 1u : 0u));
}

vec4 BrushStackColor(uvec3 storage, vec2 localPosition, float opacity)
{
    GradientStopData records = GradientStopData(storage.xy);
    vec4 color = vec4(0.0);
    uint index = 0u;
    for (uint layer = 0u; layer < storage.z; ++layer)
    {
        vec4 paint = unpackUnorm4x8(records.data[index + 6u]);
        uint geometry = records.data[index + 7u];
        uint count = records.data[index + 8u];
        uint mode = uint(uintBitsToFloat(records.data[index + 9u]));
        if (geometry != 0u)
        {
            vec2 origin = uintBitsToFloat(uvec2(records.data[index], records.data[index + 1u]));
            vec2 axis = uintBitsToFloat(uvec2(records.data[index + 2u], records.data[index + 3u]));
            vec2 relative = localPosition - origin;
            vec3 coordinates = vec3(relative, axis.x);
            if (geometry == 2u) coordinates.x = dot(relative, axis) / dot(axis, axis);
            uint kind = geometry == 4u ? 7u : geometry == 5u ? 8u : 4u;
            vec4 middle = unpackUnorm4x8(records.data[index + 14u]);
            vec4 end = unpackUnorm4x8(records.data[index + 15u]);
            vec2 settings = uintBitsToFloat(uvec2(records.data[index + 4u], records.data[index + 5u]));
            if (count != 0u) middle.a = 1.0;
            paint = GradientColor(kind, coordinates, paint, middle, end, settings,
                uvec3(BrushRecordAddress(storage.xy, index + 16u), count));
        }
        color = BrushBlend(mode, vec4(paint.rgb * paint.a, paint.a), color);
        index += 16u + ((count + 1u) / 2u) * 8u;
    }
    if (color.a <= 0.0) return vec4(0.0);
    return vec4(clamp(color.rgb / color.a, 0.0, 1.0), min(color.a, 1.0) * opacity);
}
#endif
