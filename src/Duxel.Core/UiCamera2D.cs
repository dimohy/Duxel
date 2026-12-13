using System.Numerics;

namespace Duxel.Core;

/// <summary>An orthographic camera in logical pixels. World Y increases downwards; zoom 1 maps one world unit to one pixel.</summary>
public readonly struct UiCamera2D
{
    private readonly float _zoom;
    public UiRect Viewport { get; }
    public UiVector2 Center { get; }
    public float Zoom => _zoom == 0 ? 1 : _zoom;

    public UiCamera2D(UiRect viewport, UiVector2 center, float zoom = 1)
    {
        if (!float.IsFinite(zoom) || zoom <= 0) throw new ArgumentOutOfRangeException(nameof(zoom));
        if (!float.IsFinite(viewport.X) || !float.IsFinite(viewport.Y) || !float.IsFinite(viewport.Width)
            || !float.IsFinite(viewport.Height) || viewport.Width < 0 || viewport.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(viewport));
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y)) throw new ArgumentOutOfRangeException(nameof(center));
        Viewport = viewport;
        Center = center;
        _zoom = zoom;
    }

    /// <summary>Maps world units to screen coordinates. Positive Y points down and Center maps to the viewport midpoint.</summary>
    public UiVector2 WorldToScreen(UiVector2 world) =>
        new(Viewport.X + Viewport.Width * .5f + (world.X - Center.X) * Zoom,
            Viewport.Y + Viewport.Height * .5f + (world.Y - Center.Y) * Zoom);

    /// <summary>Maps a screen position, such as a pointer, to world coordinates even outside the viewport.</summary>
    public UiVector2 ScreenToWorld(UiVector2 screen) =>
        new(Center.X + (screen.X - Viewport.X - Viewport.Width * .5f) / Zoom,
            Center.Y + (screen.Y - Viewport.Y - Viewport.Height * .5f) / Zoom);

    /// <summary>Moves the scene by a screen-space drag delta at the current zoom.</summary>
    public UiCamera2D PanByScreenDelta(UiVector2 delta) =>
        new(Viewport, new(Center.X - delta.X / Zoom, Center.Y - delta.Y / Zoom), Zoom);

    /// <summary>Projects retained world-space geometry without baking pan or zoom into
    /// its vertices. A clipped host reveals a subregion without recentering the camera.</summary>
    public bool TryCreateLayer(UiRect clip, out UiLayer3D layer)
    {
        var visible = new UiParallaxCamera(Viewport, default) { Clip = clip }.VisibleViewport;
        if (visible.Width <= 0 || visible.Height <= 0)
        {
            layer = default;
            return false;
        }
        var middle = new UiVector2(visible.X + visible.Width * .5f, visible.Y + visible.Height * .5f);
        var world = ScreenToWorld(middle);
        layer = new UiLayer3D(Matrix4x4.CreateScale(Zoom, Zoom, 1), WriteDepth: false)
        {
            Viewport = visible,
            PlaneModel = new(new(middle.X - world.X, middle.Y - world.Y))
        };
        return true;
    }

    /// <summary>Changes zoom while keeping the world point under the screen anchor stationary.</summary>
    public UiCamera2D WithZoomAt(UiVector2 anchor, float zoom)
    {
        var world = ScreenToWorld(anchor);
        var scaled = new UiCamera2D(Viewport, Center, zoom);
        var moved = scaled.ScreenToWorld(anchor);
        return new(Viewport, new(Center.X + (world.X - moved.X), Center.Y + (world.Y - moved.Y)), zoom);
    }

    /// <summary>World bounds visible through the intersection of the viewport and the host's screen-space clip.</summary>
    public UiRect GetVisibleWorld(UiRect clip)
    {
        var x = MathF.Max(Viewport.X, clip.X);
        var y = MathF.Max(Viewport.Y, clip.Y);
        var width = MathF.Max(0, MathF.Min(Viewport.X + Viewport.Width, clip.X + clip.Width) - x);
        var height = MathF.Max(0, MathF.Min(Viewport.Y + Viewport.Height, clip.Y + clip.Height) - y);
        var origin = ScreenToWorld(new(x, y));
        return new(origin.X, origin.Y, width / Zoom, height / Zoom);
    }
}
