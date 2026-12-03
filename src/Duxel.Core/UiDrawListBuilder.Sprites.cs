namespace Duxel.Core;

/// <summary>One axis-aligned image in a shared texture. UV endpoints may be reversed.</summary>
public readonly record struct UiSprite(UiVector2 Min, UiVector2 Max, UiVector2 UvMin, UiVector2 UvMax, UiColor Tint);

public sealed partial class UiDrawListBuilder
{
    /// <summary>Draws sprites from one texture in input order, using the current clip.</summary>
    public void AddSprites(UiTextureId texture, ReadOnlySpan<UiSprite> sprites)
    {
        if (!IsPresentationPass)
            return;

        while (!sprites.IsEmpty)
        {
            EnsureCapacityFor(4, 6);
            var vertexStart = _vertices.Count;
            var indexStart = _indices.Count;
            var count = Math.Min(sprites.Length, Math.Min((MaxVerticesPerList - vertexStart) / 4,
                (MaxIndicesPerList - indexStart) / 6));
            _vertices.SetCount(vertexStart + count * 4);
            _indices.SetCount(indexStart + count * 6);
            var vertices = _vertices.AsSpan()[vertexStart..];
            var indices = _indices.AsSpan()[indexStart..];
            var minX = float.PositiveInfinity;
            var minY = float.PositiveInfinity;
            var maxX = float.NegativeInfinity;
            var maxY = float.NegativeInfinity;
            for (var i = 0; i < count; i++)
            {
                ref readonly var s = ref sprites[i];
                var vertex = i * 4;
                var index = i * 6;
                vertices[vertex] = new(s.Min, s.UvMin, s.Tint);
                vertices[vertex + 1] = new(new(s.Max.X, s.Min.Y), new(s.UvMax.X, s.UvMin.Y), s.Tint);
                vertices[vertex + 2] = new(s.Max, s.UvMax, s.Tint);
                vertices[vertex + 3] = new(new(s.Min.X, s.Max.Y), new(s.UvMin.X, s.UvMax.Y), s.Tint);
                var first = (uint)(vertexStart + vertex);
                indices[index] = first;
                indices[index + 1] = first + 1;
                indices[index + 2] = first + 2;
                indices[index + 3] = first;
                indices[index + 4] = first + 2;
                indices[index + 5] = first + 3;
                minX = MathF.Min(minX, MathF.Min(s.Min.X, s.Max.X));
                minY = MathF.Min(minY, MathF.Min(s.Min.Y, s.Max.Y));
                maxX = MathF.Max(maxX, MathF.Max(s.Min.X, s.Max.X));
                maxY = MathF.Max(maxY, MathF.Max(s.Min.Y, s.Max.Y));
            }
            AddCommand(new(_currentClipRect, texture, (uint)indexStart, (uint)(count * 6), 0,
                Bounds: new(minX, minY, maxX - minX, maxY - minY), HasBounds: true));
            sprites = sprites[count..];
        }
    }
}
