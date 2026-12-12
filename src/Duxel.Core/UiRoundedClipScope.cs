using System.Numerics;

namespace Duxel.Core;

/// <summary>Intersects local paint with a shape. Scopes must be disposed in reverse order.</summary>
public readonly struct UiRoundedClipScope : IDisposable
{
    private readonly UiDrawListBuilder? _builder;
    private readonly int _depth;
    internal UiRoundedClipScope(UiDrawListBuilder builder, int depth)
    {
        _builder = builder;
        _depth = depth;
    }
    public void Dispose() => _builder?.EndRoundedClip(_depth);
}

public sealed partial class UiDrawListBuilder
{
    // Auxiliary records use the existing 32-byte primitive stream. Negative thickness tags a mask;
    // Color stores a signed relative parent index, preserving links across whole-list rebasing.
    private const float PolygonMask = -6;
    private const float TransformedPolygonMask = -7;
    private const float CornerRadiiMask = -8;
    private const float TransformedCornerRadiiMask = -9;
    private const float CompoundPolygonMask = -10;
    private const float TransformedCompoundPolygonMask = -11;
    private readonly record struct PaintShape(UiRect Bounds, float Radius, UiPolygon? Polygon = null,
        float Stroke = 0, UiCornerRadii? Corners = null, float ScaleY = 1, bool CutCorners = false, float StrokeInset = 0)
    {
        internal int ShapeRecords => Polygon is { } polygon ? polygon.Vertices.Length : Corners.HasValue ? 1 : 0;
        internal UiRect PaintBounds => Bounds with { Height = Bounds.Height * ScaleY };
        internal Matrix3x2 ToShapeSpace => Matrix3x2.CreateScale(1, 1 / ScaleY, new Vector2(0, Bounds.Y));
    }
    private readonly List<PaintShape> _paintShapes = [];
    private PooledBuffer<UiRectFilledPrimitive>? _roundedClipBuffer;
    private uint _roundedClipRecord;
    private bool HasPaintClip => _circleCutoutRadius > 0 || _paintShapes.Count != 0;

    public UiRoundedClipScope RoundedClip(UiRect bounds, float radius)
        => RoundedClip(bounds, radius, 1);

    internal UiRoundedClipScope RoundedClip(UiRect bounds, float radius, float scaleY)
    {
        ValidateClipBounds(bounds);
        if (!float.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));
        if (!float.IsFinite(scaleY) || scaleY <= 0)
            throw new ArgumentOutOfRangeException(nameof(scaleY));
        return BeginPaintShape(new(bounds, MathF.Min(radius, MathF.Min(bounds.Width, bounds.Height) / 2), ScaleY: scaleY));
    }

    public UiRoundedClipScope PolygonClip(UiRect bounds, UiPolygon polygon)
        => PolygonClip(bounds, polygon, 0);

    /// <summary>Clips paint to a rectangle with individual circular corner radii.</summary>
    public UiRoundedClipScope RoundedClip(UiRect bounds, UiCornerRadii corners)
        => RoundedClip(bounds, corners, 0);

    internal UiRoundedClipScope RoundedClip(UiRect bounds, UiCornerRadii corners, float stroke, bool cutCorners = false,
        float strokeInset = 0, float scaleY = 1)
    {
        ValidateClipBounds(bounds);
        corners = corners.Fit(new(bounds.Width, bounds.Height));
        return !cutCorners && stroke == 0 && corners.Uniform
            ? BeginPaintShape(new(bounds, corners.TopLeft, ScaleY: scaleY))
            : BeginPaintShape(new(bounds, 0, Stroke: stroke, Corners: corners, ScaleY: scaleY, CutCorners: cutCorners, StrokeInset: strokeInset));
    }

    internal UiRoundedClipScope PolygonClip(UiRect bounds, UiPolygon polygon, float stroke, float strokeInset = 0)
    {
        ValidateClipBounds(bounds);
        ArgumentNullException.ThrowIfNull(polygon);
        return BeginPaintShape(new(bounds, 0, polygon, stroke, StrokeInset: strokeInset));
    }

    private static void ValidateClipBounds(UiRect bounds)
    {
        if (!float.IsFinite(bounds.X) || !float.IsFinite(bounds.Y) || !float.IsFinite(bounds.Width)
            || !float.IsFinite(bounds.Height) || !float.IsFinite(bounds.X + bounds.Width)
            || !float.IsFinite(bounds.Y + bounds.Height) || bounds.Width < 0 || bounds.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(bounds));
    }

    private UiRoundedClipScope BeginPaintShape(PaintShape shape)
    {
        _paintShapes.Add(shape);
        PushClipRect(shape.PaintBounds, intersectWithCurrentClipRect: true);
        return new(this, _paintShapes.Count);
    }

    internal void EndRoundedClip(int depth)
    {
        if (_paintShapes.Count != depth)
            throw new InvalidOperationException("Paint clip scopes must close in reverse order.");
        _paintShapes.RemoveAt(depth - 1);
        PopClipRect();
        _roundedClipRecord = 0;
    }

    private static int MaskParent(ReadOnlySpan<UiRectFilledPrimitive> records, int index)
    {
        var record = records[index];
        if (record.BorderThickness >= 0 || record.Color.Rgba == 0)
            return -1;
        var delta = unchecked((int)record.Color.Rgba);
        var parent = checked(index + delta);
        if (delta >= 0 || parent < 0)
            throw new InvalidOperationException("Paint mask parent must precede its child.");
        return parent;
    }

    private static bool IsCircleMask(float kind) => kind >= 0 || kind == -2;

    internal static int MaskPayloadLength(UiRectFilledPrimitive mask) => mask.BorderThickness switch
    {
        -3 or -4 or -5 => 1,
        PolygonMask or CompoundPolygonMask => checked((int)mask.CornerRadius),
        TransformedPolygonMask or TransformedCompoundPolygonMask => checked(1 + (int)mask.CornerRadius),
        CornerRadiiMask => 1,
        TransformedCornerRadiiMask => 2,
        _ => 0
    };

    private static UiRectFilledPrimitive PolygonHeader(PaintShape shape, uint parent, bool transformed)
    {
        var polygon = shape.Polygon!;
        var kind = polygon.HasMultipleContours
            ? (transformed ? TransformedCompoundPolygonMask : CompoundPolygonMask)
            : (transformed ? TransformedPolygonMask : PolygonMask);
        return new(shape.Bounds, new(parent), polygon.Vertices.Length, kind, new(BitConverter.SingleToUInt32Bits(shape.Stroke)));
    }

    private static UiRectFilledPrimitive PolygonVertex(UiPolygon polygon, int index, float strokeInset)
    {
        var point = polygon.Vertices[index];
        // The first vertex's fourth coordinate carries the inset without a separate mask.
        return new(new(point.X, point.Y, polygon.ContourEnd(index), index == 0 ? strokeInset : 0), default);
    }

    private static UiRectFilledPrimitive CornerRadiiPayload(UiCornerRadii corners, float strokeInset)
        => new(new(corners.TopLeft, corners.TopRight, corners.BottomRight, corners.BottomLeft), default, CornerRadius: strokeInset);

    private static UiRectFilledPrimitive CornerRadiiHeader(PaintShape shape, uint parent, float kind)
        => new(shape.Bounds, new(parent), shape.CutCorners ? 1 : 0, kind, new(BitConverter.SingleToUInt32Bits(shape.Stroke)));

    private static UiRectFilledPrimitive MaskTransform(Matrix3x2 transform)
        => new(new(transform.M11, transform.M12, transform.M21, transform.M22), default, transform.M31, transform.M32);

    private static bool MatchesShape(ReadOnlySpan<UiRectFilledPrimitive> records, int index, PaintShape shape, bool circle)
    {
        var item = records[index];
        if (circle)
            return IsCircleMask(item.BorderThickness) && item.Rect == shape.Bounds;
        if (item.Rect != shape.Bounds)
            return false;
        if (shape.Corners is { } corners)
        {
            var scaled = shape.ScaleY != 1;
            return item.BorderThickness == (scaled ? TransformedCornerRadiiMask : CornerRadiiMask)
                && item.CornerRadius == (shape.CutCorners ? 1 : 0)
                && item.BorderColor.Rgba == BitConverter.SingleToUInt32Bits(shape.Stroke)
                && (!scaled || records[index + 1] == MaskTransform(shape.ToShapeSpace))
                && records[index + (scaled ? 2 : 1)] == CornerRadiiPayload(corners, shape.StrokeInset);
        }
        if (shape.Polygon is not { } polygon)
            return item.CornerRadius == shape.Radius && (shape.ScaleY == 1 ? item.BorderThickness == -1
                : item.BorderThickness == -4 && records[index + 1] == MaskTransform(shape.ToShapeSpace));
        var vertices = polygon.Vertices;
        if (item.BorderThickness != (polygon.HasMultipleContours ? CompoundPolygonMask : PolygonMask) || item.CornerRadius != vertices.Length ||
            item.BorderColor.Rgba != BitConverter.SingleToUInt32Bits(shape.Stroke))
            return false;
        for (var vertex = 0; vertex < vertices.Length; vertex++)
        {
            if (records[index + 1 + vertex] != PolygonVertex(polygon, vertex, shape.StrokeInset))
                return false;
        }
        return true;
    }

    private static bool ContainsMask(ReadOnlySpan<UiRectFilledPrimitive> records, uint head, PaintShape shape, bool circle)
    {
        for (var index = checked((int)head - 1); index >= 0; index = MaskParent(records, index))
        {
            if (MatchesShape(records, index, shape, circle))
                return true;
        }
        return false;
    }

    private UiDrawCommand IntersectRoundedCommandClip(UiDrawCommand command)
    {
        var clip = command.ClipRect;
        foreach (var shape in _paintShapes)
        {
            var bounds = shape.PaintBounds;
            clip = Intersect(clip, bounds with
            {
                X = bounds.X - command.Translation.X,
                Y = bounds.Y - command.Translation.Y
            });
        }
        return command with
        {
            ClipRect = clip
        };
    }

    private uint ComposePaintClips(PooledBuffer<UiRectFilledPrimitive> records, UiDrawCommand command)
    {
        var head = command.CircleCutoutIndexPlusOne;
        uint Add(PaintShape shape, bool circle)
        {
            shape = shape with
            {
                Bounds = shape.Bounds with
                {
                    X = shape.Bounds.X - command.Translation.X,
                    Y = shape.Bounds.Y - command.Translation.Y
                }
            };
            if (ContainsMask(records.AsSpan(), head, shape, circle))
                return head;
            var next = records.Count;
            var parent = head == 0 ? 0u : unchecked((uint)(checked((int)head - 1) - next));
            if (shape.Polygon is { } polygon)
            {
                records.Add(PolygonHeader(shape, parent, transformed: false));
                for (var index = 0; index < polygon.Vertices.Length; index++)
                    records.Add(PolygonVertex(polygon, index, shape.StrokeInset));
            }
            else if (shape.Corners is { } corners)
            {
                var scaled = shape.ScaleY != 1;
                records.Add(CornerRadiiHeader(shape, parent, scaled ? TransformedCornerRadiiMask : CornerRadiiMask));
                if (scaled)
                    records.Add(MaskTransform(shape.ToShapeSpace));
                records.Add(CornerRadiiPayload(corners, shape.StrokeInset));
            }
            else if (shape.ScaleY != 1)
            {
                records.Add(new(shape.Bounds, new(parent), shape.Radius, -4));
                records.Add(MaskTransform(shape.ToShapeSpace));
            }
            else
                records.Add(new(shape.Bounds, new UiColor(parent), shape.Radius, circle ? -2 : -1));
            return checked((uint)next + 1);
        }
        if (_circleCutoutRadius > 0)
            head = Add(CirclePaintShape(), true);
        foreach (var shape in _paintShapes)
            head = Add(shape, false);
        return head;
    }

    private uint GetRoundedClipRecord()
    {
        if (ReferenceEquals(_roundedClipBuffer, _rectFilledPrimitives) && _roundedClipRecord > 0
            && _roundedClipRecord <= _rectFilledPrimitives.Count)
        {
            var span = _rectFilledPrimitives.AsSpan();
            var circle = CirclePaintShape();
            var matches = _circleCutoutRadius == 0 || ContainsMask(span, _roundedClipRecord, circle, true);
            for (var index = (int)_roundedClipRecord - 1; index >= 0; index = MaskParent(span, index))
            {
                var allowed = _circleCutoutRadius > 0 && MatchesShape(span, index, circle, true);
                foreach (var shape in _paintShapes)
                    allowed |= MatchesShape(span, index, shape, false);
                matches &= allowed;
            }
            foreach (var shape in _paintShapes)
                matches &= ContainsMask(span, _roundedClipRecord, shape, false);
            if (matches)
                return _roundedClipRecord;
        }
        _roundedClipRecord = ComposePaintClips(_rectFilledPrimitives, default);
        _roundedClipBuffer = _rectFilledPrimitives;
        return _roundedClipRecord;
    }

    private PaintShape CirclePaintShape()
        => new(new(_circleCutoutCenter.X, _circleCutoutCenter.Y, _circleCutoutRadius, 0), _circleCutoutRadius);

    private UiDrawList ApplyRoundedClipsToReference(UiDrawList source)
    {
        var commands = source.Commands.AsSpan().ToArray();
        var records = new PooledBuffer<UiRectFilledPrimitive>((source.RectFilledPrimitives?.Count ?? 0) + commands.Length, pooled: false);
        if (source.RectFilledPrimitives is { } original)
            records.AddRange(original);
        for (var index = 0; index < commands.Length; index++)
        {
            var command = IntersectRoundedCommandClip(commands[index]);
            if (command.Callback is not null)
                throw new NotSupportedException("Paint clips cannot wrap an external draw callback.");
            if (command.ElementCount != 0)
                commands[index] = command with
                {
                    CircleCutoutIndexPlusOne = ComposePaintClips(records, command)
                };
        }
        var result = source with
        {
            Vertices = UiPooledList<UiDrawVertex>.RentAndCopy(source.Vertices.AsSpan()),
            Indices = UiPooledList<uint>.RentAndCopy(source.Indices.AsSpan()),
            Commands = UiPooledList<UiDrawCommand>.RentAndCopy(commands.AsSpan()),
            RectFilledPrimitives = UiPooledList<UiRectFilledPrimitive>.RentAndCopy(records.AsSpan()),
            CircleFilledPrimitives = source.CircleFilledPrimitives is null ? null
                : UiPooledList<UiCircleFilledPrimitive>.RentAndCopy(source.CircleFilledPrimitives.AsSpan()),
            OwnsBuffers = true,
            StaticGeometryStamp = 0,
            CommandStateStamp = UiDrawList.ComputeCommandStateStamp(commands),
            CommandScheduleStamp = UiDrawList.CommandScheduleStampEnabled ? UiDrawList.ComputeCommandScheduleStamp(commands) : 0
        };
        return result with
        {
            StaticGeometryStamp = result.GetStaticGeometryStamp()
        };
    }
}

public readonly partial struct UiControlContext
{
    /// <summary>Clips paint only; interactive controls must also respect their layout allocation.</summary>
    public UiRoundedClipScope RoundedClip(UiRect bounds, float radius) => _ui.BeginRoundedClip(bounds, radius);

    public UiRoundedClipScope RoundedClip(UiRect bounds, UiCornerRadii corners)
        => _ui.BeginRoundedClip(bounds, corners);

    internal UiRoundedClipScope CutCornerClip(UiRect bounds, UiCornerRadii corners)
        => _ui.BeginRoundedClip(bounds, corners, cutCorners: true);

    internal void PaintCornerOutline(UiRect bounds, UiCornerRadii corners, UiColor color, float thickness, bool cutCorners = false,
        float strokeInset = 0)
    {
        using var clip = _ui.BeginRoundedClip(bounds, corners, thickness, cutCorners, strokeInset);
        // Choose the direction that leaves the largest empty center out of the stroke draw.
        var edge = thickness + strokeInset + MathF.Max(1, 1 / _ui.ContentScale);
        var top = MathF.Min(bounds.Height, MathF.Max(corners.TopLeft, corners.TopRight) + edge);
        var bottom = MathF.Min(bounds.Height - top, MathF.Max(corners.BottomLeft, corners.BottomRight) + edge);
        var left = MathF.Min(bounds.Width, MathF.Max(corners.TopLeft, corners.BottomLeft) + edge);
        var right = MathF.Min(bounds.Width - left, MathF.Max(corners.TopRight, corners.BottomRight) + edge);
        var horizontalCenter = (bounds.Height - top - bottom) * MathF.Max(0, bounds.Width - 2 * edge);
        var verticalCenter = (bounds.Width - left - right) * MathF.Max(0, bounds.Height - 2 * edge);
        var vertical = verticalCenter > horizontalCenter;
        var span = vertical ? bounds.Width : bounds.Height;
        var cross = vertical ? bounds.Height : bounds.Width;
        var before = vertical ? left : top;
        var after = vertical ? right : bottom;
        var crossBefore = MathF.Min(cross, edge);
        var crossAfter = MathF.Min(cross - crossBefore, edge);
        var middle = span - before - after;
        Span<UiRect> strips = stackalloc UiRect[4]
        {
            Strip(bounds, vertical, 0, 0, before, cross),
            Strip(bounds, vertical, span - after, 0, after, cross),
            Strip(bounds, vertical, before, 0, middle, crossBefore),
            Strip(bounds, vertical, before, cross - crossAfter, middle, crossAfter)
        };
        var count = 0;
        foreach (var strip in strips)
            if (strip.Width > 0 && strip.Height > 0)
                strips[count++] = strip;
        _ui.GetWindowDrawList().AddFilledRects(strips[..count], color, _ui.WhiteTextureId);

        static UiRect Strip(UiRect bounds, bool vertical, float along, float across, float length, float width)
            => vertical
                ? new UiRect(bounds.X + along, bounds.Y + across, length, width)
                : new UiRect(bounds.X + across, bounds.Y + along, width, length);
    }

    /// <summary>Clips paint to a polygon using its even-odd fill rule.</summary>
    public UiRoundedClipScope PolygonClip(UiRect bounds, UiPolygon polygon) => _ui.BeginPolygonClip(bounds, polygon);

    internal UiRoundedClipScope PolygonStrokeClip(UiRect bounds, UiPolygon polygon, float width, float strokeInset = 0)
        => _ui.BeginPolygonClip(bounds, polygon, width, strokeInset);
}

public sealed partial class UiImmediateContext
{
    internal UiRoundedClipScope BeginRoundedClip(UiRect bounds, float radius)
    {
        EnsureNotMeasuring();
        return _builder.RoundedClip(bounds, radius);
    }

    internal UiRoundedClipScope BeginScaledRoundedClip(UiRect bounds, float radius, float scaleY)
    {
        EnsureNotMeasuring();
        return _builder.RoundedClip(bounds, radius, scaleY);
    }

    internal UiRoundedClipScope BeginPolygonClip(UiRect bounds, UiPolygon polygon, float stroke = 0, float strokeInset = 0)
    {
        EnsureNotMeasuring();
        return _builder.PolygonClip(bounds, polygon, stroke, strokeInset);
    }

    internal UiRoundedClipScope BeginRoundedClip(UiRect bounds, UiCornerRadii corners, float stroke = 0, bool cutCorners = false,
        float strokeInset = 0, float scaleY = 1)
    {
        EnsureNotMeasuring();
        return _builder.RoundedClip(bounds, corners, stroke, cutCorners, strokeInset, scaleY);
    }
}
