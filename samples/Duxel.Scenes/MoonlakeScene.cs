using Duxel.Core;

namespace Duxel.Scenes;

public sealed class MoonlakeScene
{
    private readonly UiSprite[] _glints = new UiSprite[480];

    private enum Plane { Sky, DistantRidge, NearRidge, Shoreline, Lake, Reflection, Foreground, Fireflies }
    private static long _nextId;
    private readonly string[] _layers;
    public MoonlakeScene()
    {
        var id = Interlocked.Increment(ref _nextId);
        _layers = Array.ConvertAll(Enum.GetNames<Plane>(), name => $"moonlake-{id}/{name}");
    }

    /// <summary>Draws at the supplied time. Returns false when the host clips the entire scene.</summary>
    public bool Draw(UiImmediateContext ui, UiRect bounds, float seconds) =>
        Draw(ui, bounds, seconds, null, 0);

    internal bool Draw(UiImmediateContext ui, UiRect bounds, float seconds, float? steering, float distance)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0 || !ui.IsPresentationPass) return false;
        bool chase = steering.HasValue;
        float height = chase ? 842 : 560;
        float scale = bounds.Height / height, width = bounds.Width / scale;
        float cameraX = chase ? -steering.Value * 38 : 41 * MathF.Sin(seconds * .17f);
        var camera = new UiParallaxCamera(bounds, new(cameraX * scale, 0)) { Clip = ui.GetWindowDrawList().GetClipRect() };
        var visible = camera.VisibleViewport;
        if (visible.Width <= 0 || visible.Height <= 0) return false;
        // The camera changes every frame. Only the viewport dimensions affect retained geometry.
        long sizeVersion = (long)BitConverter.SingleToInt32Bits(bounds.Width) << 32
            | (uint)BitConverter.SingleToInt32Bits(bounds.Height);
        if (chase) sizeVersion = ~sizeVersion;
        MoonlakeLandscape Canvas() => new(ui.GetWindowDrawList(), ui.WhiteTextureId, scale, width);
        bool Begin(Plane layer, float parallax, float z, bool retained = true) =>
            ui.BeginLayer(_layers[(int)layer], new(false, 1, default)
            {
                Scene3D = camera.Layer(parallax, z),
                ContentVersion = retained ? sizeVersion : null
            });

        if (Begin(Plane.Sky, .06f, .95f)) Canvas().Sky();
        ui.EndLayer();
        if (Begin(Plane.DistantRidge, .18f, .82f)) Canvas().Peaks();
        ui.EndLayer();
        if (Begin(Plane.NearRidge, .42f, .71f)) Canvas().Foothills();
        ui.EndLayer();
        if (Begin(Plane.Shoreline, .58f, .61f)) Canvas().Shore();
        ui.EndLayer();
        if (Begin(Plane.Lake, 0, .5f)) Canvas().Lake(height);
        ui.EndLayer();
        if (Begin(Plane.Reflection, .06f, .45f, false))
            Canvas().Reflection(seconds, _glints, height, distance, cameraX * .52f);
        ui.EndLayer();
        if (chase) return true;
        if (Begin(Plane.Foreground, 1f, .28f)) Canvas().Foreground();
        ui.EndLayer();
        if (Begin(Plane.Fireflies, 1.2f, .13f, false)) Canvas().Fireflies(seconds);
        ui.EndLayer();
        return true;
    }

    /// <summary>Releases the retained layers when removing this instance from a long-lived UI context.</summary>
    public void Remove(UiImmediateContext ui)
    {
        foreach (var layer in _layers) ui.RemoveLayer(layer);
    }
}
