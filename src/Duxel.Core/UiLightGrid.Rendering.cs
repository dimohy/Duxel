using System.Numerics;
using System.Runtime.InteropServices;

namespace Duxel.Core;

/// <summary>How one mesh layer uses a light grid. These values may change every frame. Lit instances then replace the
/// uniform ambient light and add the stored light. Unlit instances, such as glowing lamps, keep their color.
/// The default value uses no grid.</summary>
public readonly record struct UiLightGridView(UiLightGrid Grid)
{
    // An object initializer without the grid as an argument also starts from the values below.
    public UiLightGridView() : this(null!) { }

    public bool Enabled => Grid is not null;

    /// <summary>Position of the lowest corner of <see cref="OriginCell"/>, in the space of the instance transforms.</summary>
    public Vector3 Origin { get; init; }

    /// <summary>A cell of the near level close to the viewer. Together with Origin it keeps a world that moves around the camera exact.</summary>
    public UiCell3D OriginCell { get; init; }

    /// <summary>The point that the windows follow, in the space of the instance transforms. The levels fade around it,
    /// so that the steps of the windows stay invisible. Without it they fade at the border of each window.</summary>
    public Vector3? Center { get; init; }

    /// <summary>Factor of the stored light, for lamps that follow the evening.</summary>
    public float Strength { get; init; } = 1;

    /// <summary>Factor of the <see cref="UiLightCell.Steady"/> part of the stored light.</summary>
    public float SteadyStrength { get; init; } = 1;

    /// <summary>Multiplies the view's ambient light under the open sky.</summary>
    public Vector3 SkyColor { get; init; } = Vector3.One;

    /// <summary>Ambient light where no sky is visible.</summary>
    public Vector3 IndoorColor { get; init; }

    /// <summary>How far in front of a surface its light is read, in cells from 0 to 2. More than half a cell can pass thin walls.</summary>
    public float Offset { get; init; } = .5f;

    /// <summary>How much darker a surface is that faces away from directed light, 0 to 1.</summary>
    public float Shape { get; init; } = .74f;

    /// <summary>Lamps fill up to about this brightness, so that they do not overexpose each other or what the sun already lights.</summary>
    public float Ceiling { get; init; } = 1.07f;

    /// <summary>How far strong stored light pushes back the light of the sky and the sun, 0 to 1. Zero only adds.</summary>
    public float Dimming { get; init; } = .72f;

    internal void Validate()
    {
        if (Grid is null) return;
        ObjectDisposedException.ThrowIf(Grid.IsDisposed, Grid);
        static bool Factor(float value) => value is >= 0 and <= float.MaxValue;
        static bool Color(Vector3 value) => Factor(value.X) && Factor(value.Y) && Factor(value.Z);
        if (!UiMeshBatch.Finite(Origin) || !UiMeshBatch.Finite(Center ?? default) || !Color(SkyColor) || !Color(IndoorColor) ||
            !Factor(Strength) || !Factor(SteadyStrength) || !(Ceiling is >= 1e-3f and <= float.MaxValue) ||
            !(Offset is >= 0 and <= 2) || !(Shape is >= 0 and <= 1) || !(Dimming is >= 0 and <= 1))
            throw new ArgumentException("Invalid light grid settings.");
    }
}

/// <summary>Changed cells at their place in storage. Regions never wrap around and never overlap.</summary>
internal readonly record struct UiLightRegion(int Level, int X, int Y, int Z, int Width, int Height, int Depth)
{
    public int Cells => Width * Height * Depth;
}

/// <summary>Where a window lay when a renderer copied its cells. Another thread may move it right after that.</summary>
internal readonly record struct UiLightPlace(UiCell3D First, int Slack);
internal readonly record struct UiLightGridPlace(UiLightPlace? Near, UiLightPlace? Far, bool Steady);

/// <summary>Constants of one level in the layout of the shaders. Limits are the distances from the middle where the level ends.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UiLightGridWindow
{
    public Vector4 Offset;  // Cell coordinate of the view's origin inside the window, cells per world unit.
    public Vector4 Inverse; // One over the cells per axis, limit along X.
    public Vector4 Wrap;    // Texture coordinate of the first cell, limit along Y.
    public Vector4 Middle;  // Where the level is centered, in cells of the window, limit along Z.
}

/// <summary>Constants of one view in the layout of the shaders. 192 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct UiLightGridData
{
    public UiLightGridWindow Near, Far;
    public Vector4 Sky;    // RGB, strength.
    public Vector4 Indoor; // RGB, strength of the steady part.
    public Vector4 Room;   // Ceiling, slope, dimming, fade per cell of the near level.
    public Vector4 Limits; // Shape, offset, unused, fade per cell of the far level.
}

public sealed partial class UiLightGrid
{
    private const int MaximumBricks = 256 >> BrickShift;
    // One more copy costs about as much as this many bricks.
    private const int CopyCost = 64;
    private const int MaximumCopies = 16;

    /// <summary>Hold this lock while reading the place and the changed cells.</summary>
    internal object Sync => _sync;

    internal UiLightGridPlace Place
    {
        get
        {
            static UiLightPlace? Of(Volume volume) => volume.Placed ? new(volume.First, volume.Slack) : null;
            lock (_sync) return new(Of(_levels[0]), _levels.Length > 1 ? Of(_levels[1]) : null, _anySteady);
        }
    }

    /// <summary>Copies the RGBA16F light of a region without gaps.</summary>
    internal void CopyLight(in UiLightRegion region, Span<ulong> target) => Copy(_levels[region.Level].Light, region, target);

    /// <summary>Copies the RGBA8 SNORM directions and sky of a region without gaps.</summary>
    internal void CopySides(in UiLightRegion region, Span<uint> target) => Copy(_levels[region.Level].Side, region, target);

    /// <summary>Copies the R16F steady part of a region without gaps.</summary>
    internal void CopySteady(in UiLightRegion region, Span<ushort> target) => Copy(_levels[region.Level].Steady, region, target);

    private void Copy<T>(T[] cells, in UiLightRegion region, Span<T> target)
    {
        var volume = _levels[region.Level];
        for (int z = region.Z; z < region.Z + region.Depth; z++)
        for (int y = region.Y; y < region.Y + region.Height; y++)
        {
            cells.AsSpan(region.X + volume.Width * (y + volume.Height * z), region.Width).CopyTo(target);
            target = target[region.Width..];
        }
    }

    /// <summary>Adds the regions that changed after a revision, or everything after revision zero.</summary>
    /// <returns>The revision that a renderer has once it has copied the regions.</returns>
    internal long Collect(long seen, List<UiLightRegion> regions)
    {
        for (int level = 0; level < _levels.Length; level++)
        {
            var volume = _levels[level];
            if (volume.Revision <= seen) continue;
            int start = regions.Count;
            regions.Add(new(level, 0, 0, 0, volume.BricksX, volume.BricksY, volume.BricksZ));
            if (seen > 0) Cut(volume, seen, regions, start);
            foreach (ref var region in CollectionsMarshal.AsSpan(regions)[start..])
            {
                int x = region.X << BrickShift, y = region.Y << BrickShift, z = region.Z << BrickShift;
                region = new(level, x, y, z, Math.Min(region.Width << BrickShift, volume.Width - x),
                    Math.Min(region.Height << BrickShift, volume.Height - y), Math.Min(region.Depth << BrickShift, volume.Depth - z));
            }
        }
        return _revision;
    }

    private readonly record struct Bricks(int X0, int Y0, int Z0, int X1, int Y1, int Z1)
    {
        public static readonly Bricks None = new(int.MaxValue, int.MaxValue, int.MaxValue, 0, 0, 0);
        public int Count => X1 <= X0 ? 0 : (X1 - X0) * (Y1 - Y0) * (Z1 - Z0);
        public Bricks Union(in Bricks b) => new(Math.Min(X0, b.X0), Math.Min(Y0, b.Y0), Math.Min(Z0, b.Z0),
            Math.Max(X1, b.X1), Math.Max(Y1, b.Y1), Math.Max(Z1, b.Z1));
    }

    // Cover the changed bricks with a few tight boxes. Cut a box while that saves more than another copy costs:
    // a diagonal step changes two slabs, and a window that wraps around splits every other change.
    private static void Cut(Volume volume, long seen, List<UiLightRegion> regions, int start)
    {
        Span<Bricks> planes = stackalloc Bricks[3 * MaximumBricks];
        Span<Bricks> behind = stackalloc Bricks[MaximumBricks];
        Span<int> filled = stackalloc int[3 * MaximumBricks];
        for (int i = start; i < regions.Count;)
        {
            var box = regions[i];
            planes.Fill(Bricks.None);
            filled.Clear();
            for (int z = box.Z; z < box.Z + box.Depth; z++)
            for (int y = box.Y; y < box.Y + box.Height; y++)
            {
                var row = volume.Changed.AsSpan(volume.BricksX * (y + volume.BricksY * z) + box.X, box.Width);
                for (int k = 0; k < row.Length; k++)
                {
                    if (row[k] <= seen) continue;
                    int x = box.X + k;
                    var brick = new Bricks(x, y, z, x + 1, y + 1, z + 1);
                    planes[x] = planes[x].Union(brick);
                    planes[MaximumBricks + y] = planes[MaximumBricks + y].Union(brick);
                    planes[2 * MaximumBricks + z] = planes[2 * MaximumBricks + z].Union(brick);
                    filled[x]++;
                    filled[MaximumBricks + y]++;
                    filled[2 * MaximumBricks + z]++;
                }
            }

            var tight = Bricks.None;
            foreach (ref readonly var plane in planes[..MaximumBricks]) tight = tight.Union(plane);
            Bricks left = tight, right = Bricks.None, before = tight, after = Bricks.None;
            int best = tight.Count - CopyCost, steepest = CopyCost;
            for (int axis = 0; axis < 3 && regions.Count - start < MaximumCopies; axis++)
            {
                var along = planes.Slice(axis * MaximumBricks, MaximumBricks);
                var fill = filled.Slice(axis * MaximumBricks, MaximumBricks);
                var rest = Bricks.None;
                for (int k = MaximumBricks - 1; k >= 0; k--)
                {
                    behind[k] = rest;
                    rest = rest.Union(along[k]);
                }
                var front = Bricks.None;
                for (int k = 0; k < MaximumBricks; k++)
                {
                    front = front.Union(along[k]);
                    if (front.Count == 0 || behind[k].Count == 0) continue;
                    int count = front.Count + behind[k].Count, jump = Math.Abs(fill[k + 1] - fill[k]);
                    if (count < best) (best, left, right) = (count, front, behind[k]);
                    if (jump > steepest) (steepest, before, after) = (jump, front, behind[k]);
                }
            }
            // A step along all three axes changes three crossing slabs, and no single cut saves anything.
            // Then cut beside a slab, where the number of changed bricks jumps, so that the next cuts can.
            if (right.Count == 0) (left, right) = (before, after);
            regions[i] = Region(left);
            if (right.Count == 0) i++;
            else regions.Add(Region(right));

            UiLightRegion Region(in Bricks b) => new(box.Level, b.X0, b.Y0, b.Z0, b.X1 - b.X0, b.Y1 - b.Y0, b.Z1 - b.Z0);
        }
    }

    /// <summary>Constants for the cells that lay at this place.</summary>
    internal UiLightGridData Pack(in UiLightGridView view, in UiLightGridPlace place)
    {
        UiLightGridData data = default;
        float near = 0, far = 0;
        if (place.Near is { } first) near = Pack(_levels[0], view, first, out data.Near);
        if (place.Far is { } second) far = Pack(_levels[1], view, second, out data.Far);
        data.Sky = new(view.SkyColor, view.Strength);
        // Shaders read the steady part only if the strengths differ.
        data.Indoor = new(view.IndoorColor, place.Steady ? view.SteadyStrength : view.Strength);
        // Above this the slope would become too small for the shaders.
        float ceiling = Math.Min(view.Ceiling, 1e6f);
        data.Room = new(ceiling, 1.07f / (1.02f * ceiling), view.Dimming, near);
        data.Limits = new(view.Shape, view.Offset, 0, far);
        return data;
    }

    private float Pack(Volume volume, in UiLightGridView view, in UiLightPlace place, out UiLightGridWindow window)
    {
        double near = _levels[0].Shape.CellSize, cell = volume.Shape.CellSize;
        float Offset(int origin, float position, int first) => (float)((origin * near - position) / cell - first);
        Vector3 offset = new(Offset(view.OriginCell.X, view.Origin.X, place.First.X), Offset(view.OriginCell.Y, view.Origin.Y, place.First.Y),
            Offset(view.OriginCell.Z, view.Origin.Z, place.First.Z));
        var size = new Vector3(volume.Width, volume.Height, volume.Depth);
        float scale = (float)(1 / cell);

        // The window follows in whole cells and may lag behind by the slack. Leave out that border and center the rest on the viewer.
        var middle = size * .5f;
        var limit = middle - new Vector3(.5f);
        if (view.Center is { } center)
        {
            var lag = Vector3.Min(new(place.Slack + 1), size * .125f);
            middle = Vector3.Clamp(center * scale + offset, middle - lag, middle + lag);
            limit -= lag;
        }
        window = new()
        {
            Offset = new(offset, scale),
            Inverse = new(Vector3.One / size, limit.X),
            Wrap = new((float)Wrap(place.First.X, volume.Width) / volume.Width, (float)Wrap(place.First.Y, volume.Height) / volume.Height,
                (float)Wrap(place.First.Z, volume.Depth) / volume.Depth, limit.Y),
            Middle = new(middle, limit.Z)
        };
        // The outer half cell has no neighbor to blend with. Fade over an eighth of the window, at most four cells.
        return 1 / Math.Clamp(Math.Min(size.X, Math.Min(size.Y, size.Z)) / 8, 1, 4);
    }

    /// <summary>The same lookup as in the shaders: light with its steady part, direction and sky.
    /// Reads the current cells at the place of the constants, without a lock.</summary>
    internal void Sample(in UiLightGridData data, Vector3 position, Vector3 face, out Vector4 light, out Vector4 side)
    {
        light = side = default;
        float rest = 1;
        for (int i = 0; i < _levels.Length && rest > 0; i++)
        {
            ref readonly var window = ref i == 0 ? ref data.Near : ref data.Far;
            var cell = position * window.Offset.W + Xyz(window.Offset);
            var front = cell + face * data.Limits.Y;
            var edge = (new Vector3(window.Inverse.W, window.Wrap.W, window.Middle.W) - Vector3.Abs(front - Xyz(window.Middle)))
                * (i == 0 ? data.Room.W : data.Limits.W);
            float weight = rest * Math.Clamp(Math.Min(edge.X, Math.Min(edge.Y, edge.Z)), 0, 1);
            if (!(weight > 0)) continue;
            var volume = _levels[i];
            float open = Filter(volume, window.Wrap, front, out var a, out var b);
            if (open <= SmallestOpenness)
            {
                var size = new Vector3(volume.Width, volume.Height, volume.Depth);
                open = Filter(volume, window.Wrap, Vector3.Clamp(cell, new(.5f), size - new Vector3(.5f)), out a, out b);
                if (open <= SmallestOpenness) continue;
            }
            // Each level counts by its distance alone, however much of the cells is wall.
            light += weight / open * a;
            side += weight / open * b;
            rest -= weight;
        }
        // Beyond the grid lies open country without lamps.
        side.W += rest;
    }

    private const float SmallestOpenness = 1 / 256f;
    private static Vector3 Xyz(Vector4 value) => new(value.X, value.Y, value.Z);

    private static float Filter(Volume volume, Vector4 wrap, Vector3 cell, out Vector4 light, out Vector4 side)
    {
        light = side = default;
        float open = 0;
        cell -= new Vector3(.5f);
        int x = (int)MathF.Floor(cell.X), y = (int)MathF.Floor(cell.Y), z = (int)MathF.Floor(cell.Z);
        var t = cell - new Vector3(x, y, z);
        x += (int)MathF.Round(wrap.X * volume.Width);
        y += (int)MathF.Round(wrap.Y * volume.Height);
        z += (int)MathF.Round(wrap.Z * volume.Depth);
        for (int corner = 0; corner < 8; corner++)
        {
            int i = corner & 1, j = corner >> 1 & 1, k = corner >> 2;
            float weight = (i == 0 ? 1 - t.X : t.X) * (j == 0 ? 1 - t.Y : t.Y) * (k == 0 ? 1 - t.Z : t.Z);
            int index = Wrap(x + i, volume.Width) + volume.Width * (Wrap(y + j, volume.Height) + volume.Height * Wrap(z + k, volume.Depth));
            var value = Light(volume.Light[index]);
            open += weight * value.W;
            light += weight * (value with { W = Steady(volume.Steady[index]) });
            side += weight * Side(volume.Side[index]);
        }
        return open;
    }
}
