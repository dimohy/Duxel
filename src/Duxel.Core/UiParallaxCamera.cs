using System.Numerics;

namespace Duxel.Core;

/// <summary>Places local 2D layers in a viewport. Offset is a screen-space displacement in logical pixels.</summary>
public readonly record struct UiParallaxCamera(UiRect Bounds, UiVector2 Offset)
{
    /// <summary>Defaults to the full viewport. Set this to the visible part when embedding the camera in a scrolling host.</summary>
    public UiRect? Clip { get; init; }

    public UiRect VisibleViewport
    {
        get
        {
            if (Clip is not { } clip) return Bounds;
            var x = MathF.Max(Bounds.X, clip.X);
            var y = MathF.Max(Bounds.Y, clip.Y);
            return new(x, y, MathF.Max(0, MathF.Min(Bounds.X + Bounds.Width, clip.X + clip.Width) - x),
                MathF.Max(0, MathF.Min(Bounds.Y + Bounds.Height, clip.Y + clip.Height) - y));
        }
    }

    /// <summary>Zero scroll factor anchors a layer. One moves it by the full offset. Submit transparent layers back to front.</summary>
    public UiLayer3D Layer(float scrollFactor, float depth = .5f, bool writeDepth = false)
        => new(Matrix4x4.Identity, writeDepth)
        {
            Viewport = VisibleViewport,
            PlaneModel = new(new(Bounds.X + scrollFactor * Offset.X, Bounds.Y + scrollFactor * Offset.Y), depth)
        };
}
