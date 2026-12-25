using System.Numerics;

namespace Duxel.Core;

/// <summary>One axis-aligned image in a shared texture. UV endpoints may be reversed.</summary>
public readonly record struct UiSprite(UiVector2 Min, UiVector2 Max, UiVector2 UvMin, UiVector2 UvMax, UiColor Tint);

/// <summary>Four transformed corners in UV order. The diagonal joins A and C.</summary>
public readonly record struct UiSpriteQuad(UiVector2 A, UiVector2 B, UiVector2 C, UiVector2 D,
    UiVector2 UvMin, UiVector2 UvMax, UiColor Tint)
{
    public UiSpriteQuad(in UiSprite sprite) : this(sprite.Min, new(sprite.Max.X, sprite.Min.Y),
        sprite.Max, new(sprite.Min.X, sprite.Max.Y), sprite.UvMin, sprite.UvMax, sprite.Tint) { }
}

public sealed partial class UiDrawListBuilder
{
    /// <summary>Expands each image on the GPU without a CPU vertex or index stream.</summary>
    public void AddSpriteInstances(UiTextureId texture, ReadOnlySpan<UiSprite> sprites)
        => AddSpriteInstancesCore(texture, sprites, default);

    /// <summary>Draws transformed sprites in input order. Rotation, shear and reversed UVs
    /// share the same draw as ordinary axis-aligned sprites.</summary>
    public void AddSpriteQuadInstances(UiTextureId texture, ReadOnlySpan<UiSpriteQuad> quads)
        => AddSpriteInstancesCore(texture, default, quads);

    private void AddSpriteInstancesCore(UiTextureId texture, ReadOnlySpan<UiSprite> sprites, ReadOnlySpan<UiSpriteQuad> quads)
    {
        int count = sprites.IsEmpty ? quads.Length : sprites.Length;
        if (!IsPresentationPass || count == 0) return;
        int start = _rectFilledPrimitives.Count;
        _rectFilledPrimitives.SetCount(checked(start + 2 * count));
        var records = _rectFilledPrimitives.AsSpan()[start..];
        // Each pair stores exact positions A/C, B/D, UV endpoints and tint. For
        // axis-aligned sprites only A/C are needed to determine the bounds.
        var bounds = new SpriteBounds();
        for (int i = 0; i < sprites.Length; i++)
        {
            ref readonly var s = ref sprites[i];
            bounds.Include(s.Min, s.Max);
            records[2 * i] = new(new(s.Min.X, s.Min.Y, s.Max.X, s.Max.Y), s.Tint, s.Max.X, s.Min.Y);
            records[2 * i + 1] = new(new(s.UvMin.X, s.UvMin.Y, s.UvMax.X, s.UvMax.Y), default, s.Min.X, s.Max.Y);
        }
        for (int i = 0; i < quads.Length; i++)
        {
            ref readonly var q = ref quads[i];
            bounds.Include(q.A, q.B);
            bounds.Include(q.C, q.D);
            records[2 * i] = new(new(q.A.X, q.A.Y, q.C.X, q.C.Y), q.Tint, q.B.X, q.B.Y);
            records[2 * i + 1] = new(new(q.UvMin.X, q.UvMin.Y, q.UvMax.X, q.UvMax.Y), default, q.D.X, q.D.Y);
        }
        AddRectFilledPrimitiveCommand(_currentClipRect, texture, (uint)start, bounds.ToRect(),
            (uint)UiRectGeometryVariant.Sprite, (uint)records.Length);
    }

    // Accumulate both corners in parallel. Reduce x/y pairs once per draw, including
    // reversed coordinates and the two off-diagonal corners of transformed images.
    private struct SpriteBounds()
    {
        private Vector4 _min = new(float.PositiveInfinity);
        private Vector4 _max = new(float.NegativeInfinity);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public void Include(UiVector2 a, UiVector2 b)
        {
            var pair = new Vector4(a.X, a.Y, b.X, b.Y);
#if NET9_0_OR_GREATER
            _min = Vector4.MinNative(_min, pair);
            _max = Vector4.MaxNative(_max, pair);
#else
            _min = Vector4.Min(_min, pair);
            _max = Vector4.Max(_max, pair);
#endif
        }

        public readonly UiRect ToRect()
        {
            float x = MathF.Min(_min.X, _min.Z), y = MathF.Min(_min.Y, _min.W);
            return new(x, y, MathF.Max(_max.X, _max.Z) - x, MathF.Max(_max.Y, _max.W) - y);
        }
    }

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
            var bounds = new SpriteBounds();
            var swap = false;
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
                // See AddQuadIndices.
                swap = i == 0 ? SwapsQuad(vertexStart, indexStart)
                    : !swap && s.Min.X == sprites[i - 1].Min.X && s.Min == sprites[i - 1].Min && s.Max == sprites[i - 1].Max;
                indices[index + 1] = first + (swap ? 2u : 1u);
                indices[index + 2] = first + (swap ? 3u : 2u);
                indices[index + 3] = first;
                indices[index + 4] = first + (swap ? 1u : 2u);
                indices[index + 5] = first + (swap ? 2u : 3u);
                bounds.Include(s.Min, s.Max);
            }
            AddCommand(new(_currentClipRect, texture, (uint)indexStart, (uint)(count * 6), 0,
                Bounds: bounds.ToRect(), HasBounds: true));
            sprites = sprites[count..];
        }
    }
}
