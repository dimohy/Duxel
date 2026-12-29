using System.Runtime.InteropServices;

namespace Duxel.Core;

// Preserve each acquired image independently: it may be several frames old.
// Snapshots own only changing command bytes; resident geometry uses its revision contract.
internal sealed class UiDamageCommand
{
    internal UiDrawCommand Command;
    internal UiWidgetDrawTransform? WidgetTransform;
    internal UiLayer3D? ProjectedPlane;
    internal long RetainedCommandRevision;
    internal string? Key;
    internal ulong Revision;
    internal ulong TextureRevision, SecondaryTextureRevision;
    internal uint IndexOrigin;
    internal byte[] Geometry = [], Indices = [];
    internal int GeometryLength, IndexLength, Readers;
    internal UiRect Bounds;
    internal UiRectFilledPrimitive[] PaintMasks = [];
    internal int PaintMaskCount;
}

internal sealed partial class UiDamageTracker
{
    private readonly bool _sparseDamageEnabled;
    private UiRect _logicalDamageFullBounds;
    private UiVector2 _damagePixelOffset, _damagePixelScale;

    internal UiDamageTracker(bool sparse = true) => _sparseDamageEnabled = sparse;

    internal void BeginFrame(UiRect full, UiVector2 offset, UiVector2 scale)
    {
        _logicalDamageFullBounds = full;
        _damagePixelOffset = offset;
        _damagePixelScale = scale;
        _backdropSources.Clear();
    }

    internal void AddBackdropSource(UiRect source, UiRect? trigger = null)
    {
        if (source is { Width: > 0, Height: > 0 })
            _backdropSources.Add(new(source, trigger ?? source));
    }

    private static int NextPaintMask(ReadOnlySpan<UiRectFilledPrimitive> records, int index)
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
    private static bool PaintMasksEqual(UiDamageCommand snapshot, UiDrawList list, UiDrawCommand command)
    {
        var records = list.RectFilledPrimitives is { } primitives ? primitives.AsSpan() : ReadOnlySpan<UiRectFilledPrimitive>.Empty;
        var count = 0;
        for (var index = checked((int)command.CircleCutoutIndexPlusOne - 1); index >= 0; index = NextPaintMask(records, index))
        {
            var length = PaintMaskRecordCount(records[index]);
            if (length > snapshot.PaintMaskCount - count
                || !snapshot.PaintMasks.AsSpan(count, length).SequenceEqual(records.Slice(index, length)))
                return false;
            count += length;
        }
        return count == snapshot.PaintMaskCount;
    }
    private static int PaintMaskRecordCount(UiRectFilledPrimitive head)
        // Matrices and polygon vertices participate in visual damage detection.
        => 1 + UiDrawListBuilder.MaskPayloadLength(head);

    private static void CapturePaintMasks(UiDamageCommand snapshot, UiDrawList list, UiDrawCommand command)
    {
        var records = list.RectFilledPrimitives is { } primitives ? primitives.AsSpan() : ReadOnlySpan<UiRectFilledPrimitive>.Empty;
        var count = 0;
        for (var index = checked((int)command.CircleCutoutIndexPlusOne - 1); index >= 0; index = NextPaintMask(records, index))
            count += PaintMaskRecordCount(records[index]);
        if (snapshot.PaintMasks.Length < count)
            snapshot.PaintMasks = new UiRectFilledPrimitive[count];
        snapshot.PaintMaskCount = count;
        count = 0;
        for (var index = checked((int)command.CircleCutoutIndexPlusOne - 1); index >= 0; index = NextPaintMask(records, index))
        {
            var length = PaintMaskRecordCount(records[index]);
            records.Slice(index, length).CopyTo(snapshot.PaintMasks.AsSpan(count, length));
            count += length;
        }
    }
    // Only copy geometry when it differs from the previous immutable slot.
    // The renderer owns the history and the pool for its swapchain images.
    internal UiDamageCommand Capture(UiDrawList list, in UiDrawCommand command, string? key, ulong revision,
        UiWidgetDrawTransform? widget, UiLayer3D? plane, ulong textureRevision, ulong secondaryRevision,
        UiDamageCommand? previous, Stack<UiDamageCommand> available)
    {
        ReadOnlySpan<byte> geometry = [], indices = [];
        uint indexOrigin = 0;
        if (key is null)
            ReadStreamedDamageGeometry(list, in command, out geometry, out indices, out indexOrigin);

        if (previous is not null && previous.WidgetTransform == widget && previous.ProjectedPlane == plane && previous.Key == key
            && previous.Revision == revision && previous.TextureRevision == textureRevision
            && previous.SecondaryTextureRevision == secondaryRevision && EquivalentDamageCommand(previous.Command, command, key is null)
            && PaintMasksEqual(previous, list, command) && geometry.SequenceEqual(previous.Geometry.AsSpan(0, previous.GeometryLength))
            && EquivalentDamageIndices(previous.Indices.AsSpan(0, previous.IndexLength), previous.IndexOrigin, indices, indexOrigin))
            return previous;

        var bounds = ScreenDamageBounds(in command, widget);
        // Include analytic coverage and fractional pixel rounding at both edges.
        var pixels = widget is null || bounds is { Width: > 0, Height: > 0 } ? new UiRect(
            (bounds.X - _damagePixelOffset.X) * _damagePixelScale.X - 2,
            (bounds.Y - _damagePixelOffset.Y) * _damagePixelScale.Y - 2,
            bounds.Width * _damagePixelScale.X + 4, bounds.Height * _damagePixelScale.Y + 4) : default;
        var snapshot = available.TryPop(out var reusable) ? reusable : new UiDamageCommand();
        snapshot.Command = command;
        snapshot.WidgetTransform = widget;
        snapshot.ProjectedPlane = plane;
        snapshot.RetainedCommandRevision = 0;
        snapshot.Key = key;
        snapshot.Revision = revision;
        snapshot.Bounds = pixels;
        snapshot.TextureRevision = textureRevision;
        snapshot.SecondaryTextureRevision = secondaryRevision;
        snapshot.IndexOrigin = indexOrigin;
        CapturePaintMasks(snapshot, list, command);
        if (snapshot.Geometry.Length < geometry.Length)
            snapshot.Geometry = new byte[geometry.Length];
        if (snapshot.Indices.Length < indices.Length)
            snapshot.Indices = new byte[indices.Length];
        geometry.CopyTo(snapshot.Geometry);
        indices.CopyTo(snapshot.Indices);
        snapshot.GeometryLength = geometry.Length;
        snapshot.IndexLength = indices.Length;
        return snapshot;
    }

    private static void ReadStreamedDamageGeometry(UiDrawList list, scoped in UiDrawCommand command,
        out ReadOnlySpan<byte> geometry, out ReadOnlySpan<byte> indices, out uint indexOrigin)
    {
        var offset = checked((int)command.IndexOffset);
        var count = checked((int)command.ElementCount);
        indices = [];
        indexOrigin = 0;
        if (command.Kind == UiDrawCommandKind.Triangles)
        {
            var source = list.Indices.AsSpan().Slice(offset, count);
            uint min = uint.MaxValue, max = 0;
            foreach (var index in source)
            {
                min = Math.Min(min, index);
                max = Math.Max(max, index);
            }
            indices = MemoryMarshal.AsBytes(source);
            indexOrigin = min;
            geometry = MemoryMarshal.AsBytes(list.Vertices.AsSpan().Slice(
                checked((int)(min + command.VertexOffset)), checked((int)(max - min + 1))));
        }
        else
        {
            geometry = command.Kind == UiDrawCommandKind.RectFilledPrimitives
                ? MemoryMarshal.AsBytes(list.RectFilledPrimitives!.AsSpan().Slice(offset, count))
                : MemoryMarshal.AsBytes(list.CircleFilledPrimitives!.AsSpan().Slice(offset, count));
        }
    }

    internal static UiRect ScreenDamageBounds(in UiDrawCommand command, UiWidgetDrawTransform? widget)
    {
        var clip = command.ClipRect;
        // A filter covers the scissored triangle, including drops and shadows
        // outside the solid rectangle used by the non-filter fallback.
        var local = command.HasBounds && command.UserData is not UiBackdropFilterDraw ? Intersect(command.Bounds, clip) : clip;
        var moved = local with { X = local.X + command.Translation.X, Y = local.Y + command.Translation.Y };
        if (widget is null)
            return moved;
        if (local.Width <= 0 || local.Height <= 0)
            return default;
        return Intersect(UiWidgetAffineLayout.MapBounds(moved, widget.ToParent), widget.ParentClip);

        static UiRect Intersect(UiRect first, UiRect second)
        {
            var x = MathF.Max(first.X, second.X);
            var y = MathF.Max(first.Y, second.Y);
            var right = MathF.Min(first.X + first.Width, second.X + second.Width);
            var bottom = MathF.Min(first.Y + first.Height, second.Y + second.Height);
            return new(x, y, MathF.Max(0, right - x), MathF.Max(0, bottom - y));
        }
    }
}
