#extension GL_EXT_buffer_reference : require

layout(buffer_reference, std430, buffer_reference_align = 4) writeonly buffer BrushPixels
{
    uint data[];
};

layout(push_constant) uniform BrushInputs
{
    BrushPixels pixels;
    uvec2 outputSize;
    vec4 logicalAndFullPixelSize;
    vec4 inverseTransform;
    vec4 translationAndPixelOrigin;
    vec4 first;
    vec4 second;
    vec4 third;
} brush;

vec2 BrushCoordinate(uvec2 pixel)
{
    vec2 point = (vec2(pixel) + vec2(0.5) + brush.translationAndPixelOrigin.zw)
        * brush.logicalAndFullPixelSize.xy / brush.logicalAndFullPixelSize.zw;
    return mat2(brush.inverseTransform.xy, brush.inverseTransform.zw) * point + brush.translationAndPixelOrigin.xy;
}

void StoreBrushColor(uvec2 pixel, vec4 color)
{
    color = clamp(color, 0.0, 1.0);
    brush.pixels.data[pixel.y * brush.outputSize.x + pixel.x] = packUnorm4x8(vec4(color.rgb * color.a, color.a));
}
