using System;
using Duxel.Core;

namespace Duxel.Scenes;

/// <summary>Build one deterministic field. Submit it one sprite at a time or as an ordered batch.</summary>
public sealed class SpriteField
{
    private readonly UiSprite[] _stars;
    public int Count => _stars.Length;
    public UiRect Area { get; }

    public SpriteField(UiRect area, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        Area = area;
        _stars = new UiSprite[count];
        for (int i = 0; i < _stars.Length; i++)
        {
            float scatter = Hash01((uint)i);
            float distance = MathF.Sqrt((i + .5f) / count);
            float angle = (i % 4) * MathF.PI * .5f + distance * MathF.Tau + (scatter - .5f) * .85f;
            float x = area.X + area.Width * (.5f + .46f * distance * MathF.Cos(angle));
            float y = area.Y + area.Height * (.5f + .44f * distance * MathF.Sin(angle));
            float radius = i % 11 == 0 ? 2.6f : .85f + scatter * .75f;
            var color = i % 11 == 0 ? new UiColor(255, 214, 138) : i % 4 == 1
                ? new(183, 156, 255, 148) : new(130, 220, 231, 166);
            _stars[i] = new(new(x, y), new(x + radius, y + radius), default, new(1, 1), color);
        }
    }

    public void Submit(UiDrawListBuilder draw, UiTextureId texture, bool batch)
    {
        if (batch)
            draw.AddSprites(texture, _stars);
        else
            foreach (ref readonly var star in _stars.AsSpan())
                draw.AddImage(texture, star.Min, star.Max, star.UvMin, star.UvMax, star.Tint);
    }

    private static float Hash01(uint value)
    {
        value = unchecked((value ^ (value >> 16)) * 0x45d9f3bu);
        value = unchecked((value ^ (value >> 16)) * 0x45d9f3bu);
        return ((value ^ (value >> 16)) & 0xffff) / 65535f;
    }
}
