namespace Duxel.Core;

public enum UiRectGeometryVariant : uint
{
    Filled = 0, Border = 1, LinearGradient = 2, Image = 3, RadialGradient = 4, SweepGradient = 5, GradientStops = 6, BrushStack = 7,
    SoftShadow = 8, ProjectedSoftShadow = 9, PatternedRipple = 10, TextGradient = 11, TextShader = 12,
    Sprite = 13
}

/// <summary>How a linear or radial gradient paints outside its stop interval.</summary>
public enum UiGradientTileMode : uint { Clamp, Repeated, Mirror, Decal }

/// <summary>A three-stop linear color field in the draw list's local coordinate space.</summary>
public readonly record struct UiLinearGradient(UiVector2 Start, UiVector2 End,
    UiColor StartColor, UiColor MiddleColor, UiColor EndColor, float MiddlePosition = .5f)
{
    public UiGradientTileMode TileMode { get; init; }
    public UiGradientStops? Stops { get; init; }
}

/// <summary>A three-stop gradient from a local center to a radius.</summary>
public readonly record struct UiRadialGradient(UiVector2 Center, float Radius,
    UiColor StartColor, UiColor MiddleColor, UiColor EndColor, float MiddlePosition = .5f)
{
    public UiGradientTileMode TileMode { get; init; }
    public UiGradientStops? Stops { get; init; }
}

/// <summary>A three-stop clockwise turn around a local center, starting along the positive X axis.</summary>
public readonly record struct UiSweepGradient(UiVector2 Center,
    UiColor StartColor, UiColor MiddleColor, UiColor EndColor, float MiddlePosition = .5f)
{
    public UiGradientStops? Stops { get; init; }
}

public readonly partial struct UiControlContext
{
    /// <summary>Paints a linear gradient through the current control clip and draw list.</summary>
    public void LinearGradient(UiRect bounds, UiLinearGradient gradient, float radius = 0) =>
        _ui.GetWindowDrawList().AddRectFilledGradient(bounds, gradient, _ui.WhiteTextureId, ClipRect, radius);

    /// <summary>Paints a radial gradient through the current control clip and draw list.</summary>
    public void RadialGradient(UiRect bounds, UiRadialGradient gradient, float radius = 0) =>
        _ui.GetWindowDrawList().AddRectFilledRadialGradient(bounds, gradient, _ui.WhiteTextureId, ClipRect, radius);

    /// <summary>Paints a sweep gradient through the current control clip and draw list.</summary>
    public void SweepGradient(UiRect bounds, UiSweepGradient gradient, float radius = 0) =>
        _ui.GetWindowDrawList().AddRectFilledSweepGradient(bounds, gradient, _ui.WhiteTextureId, ClipRect, radius);
}

public sealed partial class UiDrawListBuilder
{
    public void AddRectFilledGradient(UiRect rect, UiLinearGradient gradient, UiTextureId texture, UiRect clip, float radius = 0)
    {
        var direction = new UiVector2(gradient.End.X - gradient.Start.X, gradient.End.Y - gradient.Start.Y);
        var lengthSquared = direction.X * direction.X + direction.Y * direction.Y;
        if (!float.IsFinite(lengthSquared) || lengthSquared <= 0 || !float.IsFinite(gradient.Start.X) || !float.IsFinite(gradient.Start.Y))
            throw new ArgumentException("Gradient endpoints must define a finite nonzero line.", nameof(gradient));
        AddRectFilledGradientCore(rect, UiRectGeometryVariant.LinearGradient, gradient.Start, direction,
            gradient.StartColor, gradient.MiddleColor, gradient.EndColor, gradient.MiddlePosition, gradient.TileMode, gradient.Stops, texture, clip, radius);
    }

    public void AddRectFilledRadialGradient(UiRect rect, UiRadialGradient gradient, UiTextureId texture, UiRect clip, float radius = 0)
    {
        if (!float.IsFinite(gradient.Radius) || gradient.Radius <= 0)
            throw new ArgumentOutOfRangeException(nameof(gradient), "The gradient radius must be finite and positive.");
        AddRectFilledGradientCore(rect, UiRectGeometryVariant.RadialGradient, gradient.Center, new(gradient.Radius, 0),
            gradient.StartColor, gradient.MiddleColor, gradient.EndColor, gradient.MiddlePosition, gradient.TileMode, gradient.Stops, texture, clip, radius);
    }

    public void AddRectFilledSweepGradient(UiRect rect, UiSweepGradient gradient, UiTextureId texture, UiRect clip, float radius = 0) =>
        AddRectFilledGradientCore(rect, UiRectGeometryVariant.SweepGradient, gradient.Center, default,
            gradient.StartColor, gradient.MiddleColor, gradient.EndColor, gradient.MiddlePosition, UiGradientTileMode.Clamp, gradient.Stops, texture, clip, radius);

    // Slot 0 stores the rectangle, corner radius and endpoint colors. Slot 1 stores
    // the origin, line direction or radial radius, middle stop, tile mode and color.
    private void AddRectFilledGradientCore(UiRect rect, UiRectGeometryVariant variant, UiVector2 origin, UiVector2 parameters,
        UiColor startColor, UiColor middleColor, UiColor endColor, float middlePosition, UiGradientTileMode tileMode,
        UiGradientStops? stops, UiTextureId texture, UiRect clip, float radius)
    {
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            throw new ArgumentOutOfRangeException("gradient", "The gradient origin must be finite.");
        if (stops is null && (!float.IsFinite(middlePosition) || middlePosition <= 0 || middlePosition >= 1))
            throw new ArgumentOutOfRangeException("gradient", "The middle stop must lie strictly between the endpoints.");
        if (tileMode > UiGradientTileMode.Decal)
            throw new ArgumentOutOfRangeException("gradient", "Unknown gradient tile mode.");
        if (!float.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (!float.IsFinite(rect.X) || !float.IsFinite(rect.Y) || !float.IsFinite(rect.Width) || !float.IsFinite(rect.Height))
            throw new ArgumentOutOfRangeException(nameof(rect));
        if (rect.Width <= 0 || rect.Height <= 0)
            return;
        if (!IsPresentationPass)
            return;
        var offset = checked((uint)_rectFilledPrimitives.Count);
        var corner = MathF.Min(radius, MathF.Min(rect.Width, rect.Height) / 2);
        if (stops is not null)
        {
            _rectFilledPrimitives.Add(new(rect, default, corner));
            _rectFilledPrimitives.Add(new(new(origin.X, origin.Y, parameters.X, parameters.Y), new((uint)stops.Count),
                BorderThickness: (float)tileMode, BorderColor: new((uint)variant)));
            foreach (ref readonly var stop in stops.Records)
                _rectFilledPrimitives.Add(stop);
            AddRectFilledPrimitiveCommand(Intersect(clip, _currentClipRect), texture, offset, rect,
                (uint)UiRectGeometryVariant.GradientStops, checked((uint)stops.Records.Length + 2),
                radius > 0f && tileMode != UiGradientTileMode.Decal && stops.IsOpaque);
            return;
        }
        _rectFilledPrimitives.Add(new(rect, startColor, corner, 0, endColor));
        _rectFilledPrimitives.Add(new(new(origin.X, origin.Y, parameters.X, parameters.Y), middleColor, middlePosition, (float)tileMode));
        AddRectFilledPrimitiveCommand(Intersect(clip, _currentClipRect), texture, offset, rect,
            (uint)variant, 2,
            radius > 0f && tileMode != UiGradientTileMode.Decal
            && startColor.Rgba >> 24 == 255 && middleColor.Rgba >> 24 == 255 && endColor.Rgba >> 24 == 255);
    }
}
