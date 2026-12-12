#nullable enable
using System;
using Duxel.Core;

namespace Duxel.Scenes;

/// <summary>Keep one GPU simulation between frames. Use zero seconds to redraw without advancing.</summary>
public sealed class ParticleArena : IDisposable
{
    public const int Capacity = 512;
    private UiGpuParticleSystem? _system;

    public void Reset()
    {
        _system?.Dispose();
        _system = null;
    }

    public void Draw(UiDrawListBuilder draw, UiRect bounds, int count, float seconds, float speed)
    {
        if (count is < 1 or > Capacity) throw new ArgumentOutOfRangeException(nameof(count));
        if (_system?.Count > count) Reset();
        int previousCount = _system?.Count ?? 0;
        if (previousCount < count)
        {
            var seeds = new UiGpuParticle[count - previousCount];
            for (int j = 0; j < seeds.Length; j++)
            {
                int i = previousCount + j;
                float x = ((i * 131 + 41) % 521) / 521f, y = ((i * 73 + 19) % 509) / 509f;
                float angle = i * 2.4f;
                seeds[j] = new()
                {
                    Position = new(bounds.X + 5 + x * (bounds.Width - 10), bounds.Y + 5 + y * (bounds.Height - 10)),
                    Direction = new(MathF.Cos(angle), MathF.Sin(angle)), SpeedScale = .65f + (i % 7) * .11f,
                    SizeScale = .68f + (i % 5) * .11f, AngularSpeed = (i % 2 == 0 ? 1 : -1) * .7f, SideOffset = i % 3,
                    Color = (i % 3 == 0 ? new UiColor(251, 194, 104) : new UiColor(90, 213, 196)).Rgba
                };
            }
            if (_system is null) _system = new(seeds);
            else _system.Append(seeds);
        }
        draw.AddGpuParticles(new(_system!, bounds, seconds, Radius: 4, Speed: speed));
    }

    public void Dispose() => Reset();
}
