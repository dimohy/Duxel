namespace Duxel.Core;

/// <summary>Controls how a brush layer combines with the accumulated brush color.</summary>
public enum UiBrushBlendMode : uint
{
    SrcOver, Clear, Src, Dst, DstOver, SrcIn, DstIn, SrcOut, DstOut, SrcAtop, DstAtop, Xor,
    Plus, Modulate, Screen, Overlay, Darken, Lighten, ColorDodge, ColorBurn, Hardlight, Softlight,
    Difference, Exclusion, Multiply, Hue, Saturation, Color, Luminosity
}

// Geometry is local to the painted rectangle. Direction is a linear axis or the radial radius in X.
internal readonly record struct UiBrushStackLayer(UiColor Start, UiColor Middle, UiColor End,
    UiBrushBlendMode BlendMode, UiRectGeometryVariant Kind = UiRectGeometryVariant.Filled,
    UiVector2 Origin = default, UiVector2 Direction = default, float MiddlePosition = .5f,
    UiGradientTileMode TileMode = UiGradientTileMode.Clamp, UiGradientStops? Stops = null);

public readonly partial struct UiControlContext
{
    internal void PaintBrushStack(UiRect bounds, ReadOnlySpan<UiBrushStackLayer> layers, float radius) =>
        _ui.GetWindowDrawList().AddBrushStack(bounds, layers, _ui.WhiteTextureId, ClipRect, radius);
}

public sealed partial class UiDrawListBuilder
{
    internal void AddBrushStack(UiRect rect, ReadOnlySpan<UiBrushStackLayer> layers, UiTextureId texture, UiRect clip, float radius)
    {
        if (!IsPresentationPass || layers.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
            return;
        var offset = checked((uint)_rectFilledPrimitives.Count);
        // The rectangle header is followed by two records per layer and its optional explicit stops.
        _rectFilledPrimitives.Add(new(rect, default, MathF.Min(radius, MathF.Min(rect.Width, rect.Height) / 2), 0, new((uint)layers.Length)));
        foreach (ref readonly var layer in layers)
        {
            _rectFilledPrimitives.Add(new(new(layer.Origin.X, layer.Origin.Y, layer.Direction.X, layer.Direction.Y),
                layer.Start, layer.MiddlePosition, (float)layer.TileMode, new((uint)layer.Kind)));
            var count = (uint)(layer.Stops?.Count ?? 0);
            _rectFilledPrimitives.Add(new(new(BitConverter.UInt32BitsToSingle(count), (float)layer.BlendMode, 0, 0),
                layer.Middle, BorderColor: layer.End));
            if (layer.Stops is { } stops)
                foreach (ref readonly var stop in stops.Records)
                    _rectFilledPrimitives.Add(stop);
        }
        AddRectFilledPrimitiveCommand(Intersect(clip, _currentClipRect), texture, offset, rect,
            (uint)UiRectGeometryVariant.BrushStack, checked((uint)_rectFilledPrimitives.Count - offset));
    }
}
