using System;
using Duxel.Core;

namespace Duxel.Scenes;

/// <summary>Pick and draw the same regular grid. Keep one instance with a unique layer ID per viewport.</summary>
public sealed class BeaconGrid(string layerId)
{
    public const int Columns = 41, Rows = 9;
    public const float SpacingX = 46, SpacingY = 36, Radius = 10;
    private (BeaconRange Range, float Zoom, int Selected) _geometryKey;
    private long _geometryVersion;
    public int GeometryBuilds { get; private set; }

    public static UiVector2 BeaconPosition(int index) =>
        new((index % Columns - Columns / 2) * SpacingX, (index / Columns - Rows / 2) * SpacingY);

    public static int PickBeacon(UiVector2 point)
    {
        int column = (int)MathF.Round(point.X / SpacingX) + Columns / 2;
        int row = (int)MathF.Round(point.Y / SpacingY) + Rows / 2;
        if ((uint)column >= Columns || (uint)row >= Rows) return -1;
        int index = row * Columns + column;
        var center = BeaconPosition(index);
        float dx = point.X - center.X, dy = point.Y - center.Y;
        return dx * dx + dy * dy <= Radius * Radius ? index : -1;
    }

    public int Draw(UiImmediateContext ui, UiCamera2D camera, UiRect visible, int selected, bool cull)
    {
        var zoom = camera.Zoom;
        var range = cull ? VisibleBeacons(visible) : new BeaconRange(0, Columns, 0, Rows);
        var key = (range, zoom, selected);
        if (key != _geometryKey)
        {
            _geometryKey = key;
            _geometryVersion++;
        }
        var options = new UiLayerOptions(false, 1, camera.WorldToScreen(default))
        {
            ContentVersion = _geometryVersion,
            FontAtlasIndependent = true
        };
        if (range.Count != 0 && !ui.TryReplayLayer(layerId, options))
        {
            if (ui.BeginLayer(layerId, options))
            {
                GeometryBuilds++;
                var draw = ui.GetWindowDrawList();
                float radius = Radius * zoom;
                for (int row = range.Top; row < range.Bottom; row++)
                for (int column = range.Left; column < range.Right; column++)
                {
                    int i = row * Columns + column;
                    var world = BeaconPosition(i);
                    var local = new UiVector2(world.X * zoom, world.Y * zoom);
                    var color = i == selected ? new UiColor(255, 215, 115) :
                        i % 7 == 0 ? new UiColor(224, 148, 124) : new UiColor(65, 163, 179);
                    draw.AddCircleFilled(local, radius, color, ui.WhiteTextureId);
                    draw.AddCircleFilled(local, radius * .35f, new UiColor(245, 249, 219), ui.WhiteTextureId);
                }
            }
            ui.EndLayer();
        }
        return range.Count;
    }

    private static BeaconRange VisibleBeacons(UiRect view)
    {
        if (view.Width <= 0 || view.Height <= 0)
            return default;

        static int First(float start, float spacing, int count) =>
            (int)Math.Clamp(MathF.Ceiling((start - Radius) / spacing + count / 2), 0, count);
        static int End(float end, float spacing, int count) =>
            (int)Math.Clamp(MathF.Floor((end + Radius) / spacing + count / 2) + 1, 0, count);

        return new(First(view.X, SpacingX, Columns), End(view.X + view.Width, SpacingX, Columns),
            First(view.Y, SpacingY, Rows), End(view.Y + view.Height, SpacingY, Rows));
    }

    private readonly record struct BeaconRange(int Left, int Right, int Top, int Bottom)
    {
        internal int Count => (Right - Left) * (Bottom - Top);
    }
}
