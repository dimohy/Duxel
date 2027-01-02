using System.Numerics;

namespace Duxel.Core;

/// <summary>A small perspective reflection of selected static meshes on one horizontal water patch.
/// Keep the same target and geometry across frames. Redraw when the eye or scenery changes.
/// The wave shader can animate against the same texture. Coordinates are local to the scene.</summary>
public sealed class UiWaterReflection
{
    private readonly UiOffscreenSurface _surface;
    private readonly Vector2 _center, _scale;
    private readonly float _height;
    private UiMeshView _mirror;
    private bool _active;

    /// <summary>A horizontal quad in world space with UV from zero at minimum XZ to one at maximum XZ.</summary>
    public UiMeshGeometry Geometry { get; }

    /// <summary>Borrow the RGBA8 texture until the next draw or Begin. Copy it before queuing asynchronous work.</summary>
    public UiSurfaceView View => _surface.View;

    public UiWaterReflection(int width, int height, float waterY, Vector2 minimumXZ, Vector2 maximumXZ)
    {
        if (!float.IsFinite(waterY)) throw new ArgumentOutOfRangeException(nameof(waterY));
        var extent = maximumXZ - minimumXZ;
        _scale = new(2 / extent.X, -2 / extent.Y);
        if (!(_scale.X > 0 && _scale.Y < 0 && float.IsFinite(_scale.X) && float.IsFinite(_scale.Y)))
            throw new ArgumentException("Supply finite, increasing X and Z bounds.", nameof(maximumXZ));
        _surface = new(width, height);
        _center = minimumXZ + extent * .5f;
        _height = waterY;

        UiMeshVertex Corner(float x, float z) => new(
            new(minimumXZ.X + extent.X * x, waterY, minimumXZ.Y + extent.Y * z),
            Vector3.UnitY, new(x, z), new(255, 255, 255));
        Geometry = new([Corner(0, 0), Corner(0, 1), Corner(1, 1), Corner(1, 0)], [0, 1, 2, 0, 2, 3]);
    }

    /// <summary>Clear the patch and reflect the perspective eye. Returns false with an empty image
    /// if the eye is on or below the water. Include objects outside the main camera frustum.</summary>
    public bool Begin(Vector3 eye)
    {
        if (!UiMeshBatch.Finite(eye)) throw new ArgumentOutOfRangeException(nameof(eye));
        _surface.Clear(default);
        _active = false;
        float d = eye.Y - _height;
        if (d <= 0) return false;

        // Project from the mirrored eye onto XZ. Clip Z at the water plane. W = d + (y - waterY)
        // makes depth increase along the reflected ray and keeps the horizon at infinity.
        var a = _scale * d;
        var b = (new Vector2(eye.X, eye.Z) - _center) * _scale;
        var t = -a * _center - b * _height;
        var matrix = new Matrix4x4(a.X, 0, 0, 0, b.X, b.Y, 1, 1, 0, a.Y, 0, 0, t.X, t.Y, -_height, d - _height);
        if (!UiMeshBatch.Finite(matrix)) throw new ArgumentOutOfRangeException(nameof(eye));
        _mirror = new(matrix, new(eye.X, _height - d, eye.Z), 1, Vector3.UnitY, 0, default, 0, default, 0);
        _active = true;
        return true;
    }

    /// <summary>Draw an unlit silhouette or a cutout with a CPU texture. Animated geometry, projected
    /// shadows and water are excluded. Submit only nearby fixed structures, before drawing the lake.</summary>
    public void Draw(UiMeshGeometry geometry, in UiMeshInstance instance, UiImageData? texture = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (!_active || instance.Blended || geometry.RequiredJoints != 0) return;
        _surface.DrawMesh(geometry, _mirror, [instance with { Shader = UiMeshShader.Unlit }], texture: texture);
    }
}
