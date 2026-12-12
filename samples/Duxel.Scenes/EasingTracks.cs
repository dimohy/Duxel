using System;
using Duxel.Core;

namespace Duxel.Scenes;

/// <summary>Animate toward a normalized target, or inspect a fixed time in a full 0 → 1 transition.</summary>
public sealed class EasingTracks(string id)
{
    private readonly string _linear = id + "/linear", _sine = id + "/sine", _cubic = id + "/cubic";
    public readonly record struct Positions(int Linear, int Sine, int Cubic, int Target);

    public Positions Draw(UiImmediateContext ui, UiRect area, float target,
        float duration, bool pulseSize, float? progress = null)
    {
        if (progress.HasValue) target = 1;
        var draw = ui.GetWindowDrawList();
        float from = area.X + 24, length = MathF.Max(1, area.Width - 48);
        float goal = from + target * length;
        var texture = ui.WhiteTextureId;
        draw.AddLine(new(goal, area.Y + 12), new(goal, area.Y + area.Height - 12), new(209, 224, 248, 112), 1.5f, texture);

        return new(
            Linear: Track(_linear, UiAnimationEasing.Linear, new(102, 219, 204), 0),
            Sine: Track(_sine, UiAnimationEasing.InOutSine, new(252, 198, 128), 1),
            Cubic: Track(_cubic, UiAnimationEasing.OutCubic, new(189, 163, 248), 2),
            Target: (int)MathF.Round(target * 100));

        int Track(string key, UiAnimationEasing easing, UiColor color, int row)
        {
            float t = progress.HasValue ? UiAnimationCurve.Evaluate(progress.Value, easing)
                : ui.AnimateFloat(key, target, duration, easing);
            float y = area.Y + (row + .5f) * area.Height / 3;
            draw.AddLine(new(from, y), new(from + length, y), new(78, 113, 144), 1.5f, texture);
            for (int i = 0; i <= 10; i++)
            {
                float x = from + length * i / 10;
                draw.AddLine(new(x, y - 4), new(x, y + 4), new(101, 140, 165, 130), 1, texture);
            }
            draw.AddCircle(new(goal, y), 9, new(209, 224, 248, 130), 20);

            float distance = target - t;
            if (MathF.Abs(distance) > .01f)
            {
                float direction = MathF.Sign(distance);
                for (int i = 4; i > 0; i--)
                {
                    float previous = Math.Clamp(t - direction * MathF.Min(.025f * i, MathF.Abs(distance) * .7f), 0, 1);
                    draw.AddCircleFilled(new(from + previous * length, y), 4.2f - i * .65f,
                        new UiColor((color.Rgba & 0x00ffffffu) | (uint)(115 - i * 19) << 24), texture);
                }
            }
            var center = new UiVector2(from + t * length, y);
            float pulse = pulseSize ? MathF.Sin(t * MathF.PI) : 0;
            draw.AddCircleFilled(center, 15 + 8 * pulse, new UiColor((color.Rgba & 0x00ffffffu) | (uint)(55 + 80 * pulse) << 24), ui.WhiteTextureId);
            draw.AddCircleFilled(center, 9 + 3 * pulse, color, ui.WhiteTextureId);
            return (int)MathF.Round(t * 100);
        }
    }
}
