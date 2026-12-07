#extension GL_EXT_buffer_reference : require
#extension GL_EXT_buffer_reference_uvec2 : require

layout(buffer_reference, std430, buffer_reference_align = 4) readonly buffer GradientStopData { uint data[]; };

bool IsGradientPrimitive(uint kind)
{
    return kind == 4u || kind == 7u || kind == 8u;
}

float GradientPosition(uint kind, vec3 coordinates, uint tileMode)
{
    if (kind == 7u)
    {
        if (tileMode == 0u && max(abs(coordinates.x), abs(coordinates.y)) >= coordinates.z)
            return 1.0;
        return length(coordinates.xy / coordinates.z);
    }
    if (kind == 8u)
    {
        // UI coordinates increase downward, so positive angles turn clockwise.
        if (coordinates.x == 0.0)
            return coordinates.y > 0.0 ? 0.25 : (coordinates.y < 0.0 ? 0.75 : 0.0);
        return fract(atan(coordinates.y, coordinates.x) * 0.15915494309189535);
    }
    return coordinates.x;
}

float StopPosition(GradientStopData stops, uint index)
{
    return uintBitsToFloat(stops.data[(index >> 1) * 8u + (index & 1u)]);
}

vec4 StopColor(GradientStopData stops, uint index)
{
    return unpackUnorm4x8(stops.data[(index >> 1) * 8u + 6u + (index & 1u)]);
}

vec4 ExplicitGradientColor(uvec3 storage, float position, uint tileMode, float opacity)
{
    GradientStopData stops = GradientStopData(storage.xy);
    uint right = storage.z;
    uint left = 0u;
    // An upper bound preserves both sides of a hard stop. Tiled gradients use the interior color at 1.
    bool includeEqual = position != 1.0 || tileMode == 0u;
    while (left < right)
    {
        uint mid = left + (right - left) / 2u;
        float stop = StopPosition(stops, mid);
        if (stop < position || (includeEqual && stop == position))
            left = mid + 1u;
        else
            right = mid;
    }

    vec4 color;
    if (right == 0u || right == storage.z)
        color = StopColor(stops, right == 0u ? 0u : right - 1u);
    else
    {
        float start = StopPosition(stops, right - 1u);
        float end = StopPosition(stops, right);
        color = mix(StopColor(stops, right - 1u), StopColor(stops, right), (position - start) / (end - start));
    }
    color.a *= opacity;
    return color;
}

vec4 GradientColor(uint kind, vec3 coordinates, vec4 start, vec4 middle, vec4 end, vec2 settings, uvec3 stops)
{
    // The two-slot gradient record stores UiGradientTileMode alongside the middle stop.
    uint tileMode = uint(settings.y);
    float position = GradientPosition(kind, coordinates, tileMode);
    if (tileMode == 1u)
        position = fract(position);
    else if (tileMode == 2u)
        position = 1.0 - abs(mod(position, 2.0) - 1.0);
    else if (tileMode == 3u && (position < 0.0 || position > 1.0))
        return vec4(0.0);
    if (stops.z != 0u)
        return ExplicitGradientColor(stops, position, tileMode, middle.a);
    position = clamp(position, 0.0, 1.0);
    float stop = settings.x;
    return position <= stop
        ? mix(start, middle, position / stop)
        : mix(middle, end, (position - stop) / (1.0 - stop));
}

