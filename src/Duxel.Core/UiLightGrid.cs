using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Duxel.Core;

/// <summary>A whole cell, counted from the origin of the world. Y points up.</summary>
public readonly record struct UiCell3D(int X, int Y, int Z);

/// <summary>The cells from First up to, but not including, First + Size.</summary>
public readonly record struct UiCellBox3D(UiCell3D First, UiCell3D Size);

/// <summary>The edge length of a cell in world units, and 4 to 256 cells along each axis.</summary>
public readonly record struct UiLightGridLevel(float CellSize, int Width, int Height, int Depth);

/// <summary>Light that arrives in one cell. Every number is multiplied by Open, so a wall is all zero
/// and the mean of eight cells is the value of one cell twice as long. A cell that a thin wall cuts needs a small weight,
/// such as the values of its open part times 1/16. Otherwise it carries light through the wall.</summary>
/// <param name="Light">Sum of all lamps at full strength: RGB on a surface that faces them, multiplied by the surface color.
/// The renderer bends large sums towards <see cref="UiLightGridView.Ceiling"/>.</param>
/// <param name="Open">1 for air, 0 for a wall or a cell without a value.</param>
/// <param name="Direction">Mean direction towards the light, weighted by intensity.
/// Its length is 1 for a single lamp and 0 for light from all sides.</param>
/// <param name="Sky">Visible share of the sky, 0 to 1. The sun shines in full from a quarter upwards, and not below a sixteenth.</param>
/// <param name="Steady">The part of the largest channel of Light that follows <see cref="UiLightGridView.SteadyStrength"/>,
/// such as a fire that also burns by day. The rest follows <see cref="UiLightGridView.Strength"/>.</param>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiLightCell(Vector3 Light, float Open, Vector3 Direction, float Sky, float Steady = 0);

/// <summary>Lamp light, room light and visible sky in cells around the viewer. The GPU reads them for every lit pixel
/// of a mesh layer, so dusk and weather only change <see cref="UiLightGridView"/> and no mesh needs new colors.
/// The near level has small cells, the optional far level continues with larger ones.</summary>
/// <remarks>Each level holds a window of cells that follows the viewer. All members may be called from any thread, but the
/// app keeps the order of its own writes. Only changed cells are uploaded. Request a frame after a change.</remarks>
public sealed partial class UiLightGrid : IDisposable
{
    private const int BrickShift = 2;
    private const int Reach = (1 << 30) - 1;

    // Cells are stored in GPU format at their world position modulo the size of the window. A move keeps every other cell in place.
    private sealed class Volume(UiLightGridLevel shape)
    {
        public readonly UiLightGridLevel Shape = shape;
        public readonly int Width = shape.Width, Height = shape.Height, Depth = shape.Depth;
        public readonly ulong[] Light = new ulong[shape.Width * shape.Height * shape.Depth];
        public readonly uint[] Side = new uint[shape.Width * shape.Height * shape.Depth];
        public readonly ushort[] Steady = new ushort[shape.Width * shape.Height * shape.Depth];

        // The revision of the last change in each brick of 4x4x4 cells.
        public readonly int BricksX = Bricks(shape.Width), BricksY = Bricks(shape.Height), BricksZ = Bricks(shape.Depth);
        public readonly long[] Changed = new long[Bricks(shape.Width) * Bricks(shape.Height) * Bricks(shape.Depth)];
        public long Revision = 1;
        public UiCell3D First;
        public int Slack;
        public bool Placed;

        private static int Bricks(int cells) => (cells + (1 << BrickShift) - 1) >> BrickShift;

        public void Touch(int first, int last, int y, int z, long revision)
        {
            int brick = first >> BrickShift;
            int row = BricksX * ((y >> BrickShift) + BricksY * (z >> BrickShift));
            Changed.AsSpan(row + brick, (last >> BrickShift) - brick + 1).Fill(revision);
            Revision = revision;
        }
    }

    private readonly object _sync = new();
    private readonly Volume[] _levels;
    private long _revision = 1;
    private bool _anySteady;
    private int _disposed;

    /// <summary>True once an app uses light grids. The browser then compiles the programs for them.</summary>
    internal static bool AnyCreated { get; private set; }

    /// <summary>96x32x96 cells of 0.5 units, then as many of 2 units. They reach about 23 and 91 units
    /// to each side, 7 and 27 units up and down.</summary>
    public UiLightGrid() : this(new(.5f, 96, 32, 96), new(2, 96, 32, 96)) { }

    public UiLightGrid(UiLightGridLevel near, UiLightGridLevel? far = null)
    {
        Check(near, nameof(near));
        if (far is { } wide)
        {
            Check(wide, nameof(far));
            if (wide.CellSize <= near.CellSize)
                throw new ArgumentOutOfRangeException(nameof(far), "The far level needs larger cells than the near level.");
            _levels = [new(near), new(wide)];
        }
        else _levels = [new(near)];
        AnyCreated = true;

        static void Check(UiLightGridLevel level, string name)
        {
            if (!(level.CellSize is >= 1e-3f and <= 1e6f) || level.Width is < 4 or > 256 ||
                level.Height is < 4 or > 256 || level.Depth is < 4 or > 256)
                throw new ArgumentOutOfRangeException(name, "Use a positive cell size and 4 to 256 cells along each axis.");
        }
    }

    public int LevelCount => _levels.Length;
    public UiLightGridLevel Level(int level) => Get(level).Shape;
    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>Every renderer then frees its copy.</summary>
    public void Dispose() => Interlocked.Exchange(ref _disposed, 1);

    /// <summary>The cells that a level holds now. Empty before the first Follow.</summary>
    public UiCellBox3D Window(int level)
    {
        var volume = Get(level);
        lock (_sync)
            return volume.Placed ? new(volume.First, new(volume.Width, volume.Height, volume.Depth)) : default;
    }

    /// <summary>Keep the window of a level around a cell. It moves in whole cells, and only once the center is more than
    /// <paramref name="slack"/> cells away from its middle. Cells that enter have no value until they are written.</summary>
    /// <param name="center">In cells of this level.</param>
    /// <param name="entered">Room for three boxes. They do not overlap.</param>
    /// <param name="slack">Counts along each axis up to an eighth of the cells minus one: 3 of 32 cells, 1 of 16.
    /// The faded border of the level hides a step only up to there.</param>
    /// <returns>The number of boxes that entered. The first call and a jump return the whole window as one box.</returns>
    public int Follow(int level, UiCell3D center, Span<UiCellBox3D> entered, int slack = 1)
    {
        var volume = Get(level);
        if (entered.Length < 3) throw new ArgumentException("Supply room for three boxes.", nameof(entered));
        if (center.X is < -Reach or > Reach || center.Y is < -Reach or > Reach || center.Z is < -Reach or > Reach)
            throw new ArgumentOutOfRangeException(nameof(center));
        if (slack is < 0 or > 255) throw new ArgumentOutOfRangeException(nameof(slack));
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        int w = volume.Width, h = volume.Height, d = volume.Depth;
        int x = center.X - w / 2, y = center.Y - h / 2, z = center.Z - d / 2;
        int count = 0;
        lock (_sync)
        {
            volume.Slack = slack;
            var old = volume.First;
            int kx = Keep(old.X, x, w), ky = Keep(old.Y, y, h), kz = Keep(old.Z, z, d);
            int dx = kx - old.X, dy = ky - old.Y, dz = kz - old.Z;
            if (volume.Placed && Math.Abs(dx) < w && Math.Abs(dy) < h && Math.Abs(dz) < d)
            {
                (x, y, z) = (kx, ky, kz);
                volume.First = new(x, y, z);
                if (dx != 0)
                {
                    int n = Math.Abs(dx);
                    entered[count++] = new(new(dx > 0 ? x + w - n : x, y, z), new(n, h, d));
                    if (dx < 0) x += n;
                    w -= n;
                }
                if (dy != 0)
                {
                    int n = Math.Abs(dy);
                    entered[count++] = new(new(x, dy > 0 ? y + h - n : y, z), new(w, n, d));
                    if (dy < 0) y += n;
                    h -= n;
                }
                if (dz != 0)
                {
                    int n = Math.Abs(dz);
                    entered[count++] = new(new(x, y, dz > 0 ? z + d - n : z), new(w, h, n));
                }
            }
            else
            {
                volume.Placed = true;
                volume.First = new(x, y, z);
                entered[count++] = new(volume.First, new(w, h, d));
            }
            foreach (var box in entered[..count]) Fill(volume, box, 0, 0, 0);
        }
        return count;

        int Keep(int old, int first, int cells)
        {
            int free = Math.Min(slack, Math.Max(cells / 8 - 1, 0));
            return Math.Clamp(old, first - free, first + free);
        }
    }

    /// <summary>Store one value for each cell of a box: X first, then Y, then Z.
    /// Cells outside the window are left out, so a slower thread may write while the window moves.</summary>
    public void Write(int level, UiCellBox3D box, ReadOnlySpan<UiLightCell> cells)
    {
        var volume = Get(level);
        CheckBox(box, cells.Length);
        CheckFinite(cells);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        lock (_sync)
        {
            if (!Clip(volume, box, out var from, out var to)) return;
            long revision = _revision + 1;
            for (int z = from.Z; z < to.Z; z++)
            for (int y = from.Y; y < to.Y; y++)
            {
                var row = cells.Slice(Index(box, from.X, y, z), to.X - from.X);
                int x = Wrap(from.X, volume.Width), wy = Wrap(y, volume.Height), wz = Wrap(z, volume.Depth);
                int run = Math.Min(row.Length, volume.Width - x);
                Put(volume, x, wy, wz, row[..run], revision);
                Put(volume, 0, wy, wz, row[run..], revision);
            }
            _revision = Math.Max(_revision, volume.Revision);
        }
    }

    /// <summary>Store the same value in every cell of a box that lies in the window.</summary>
    public void Fill(int level, UiCellBox3D box, UiLightCell cell)
    {
        var volume = Get(level);
        CheckBox(box);
        CheckFinite(MemoryMarshal.CreateReadOnlySpan(ref cell, 1));
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        Encode(ref Unsafe.As<UiLightCell, float>(ref cell), out ulong light, out uint side, out ushort steady);
        lock (_sync) Fill(volume, box, light, side, steady);
    }

    /// <summary>The stored value of a cell, multiplied by its Open. Default outside the window.</summary>
    public UiLightCell Read(int level, UiCell3D cell)
    {
        UiLightCell value = default;
        Read(level, new(cell, new(1, 1, 1)), MemoryMarshal.CreateSpan(ref value, 1));
        return value;
    }

    /// <summary>The stored values of a box in the order of Write. Default outside the window.
    /// Change only the lamps and write the rest back: equal cells are not uploaded again.</summary>
    public void Read(int level, UiCellBox3D box, Span<UiLightCell> cells)
    {
        var volume = Get(level);
        CheckBox(box, cells.Length);
        cells.Clear();
        lock (_sync)
        {
            if (!Clip(volume, box, out var from, out var to)) return;
            for (int z = from.Z; z < to.Z; z++)
            for (int y = from.Y; y < to.Y; y++)
            {
                int target = Index(box, from.X, y, z);
                int row = volume.Width * (Wrap(y, volume.Height) + volume.Height * Wrap(z, volume.Depth));
                for (int x = from.X; x < to.X; x++)
                {
                    int index = row + Wrap(x, volume.Width);
                    var light = Light(volume.Light[index]);
                    var side = Side(volume.Side[index]);
                    cells[target++] = new(new(light.X, light.Y, light.Z), light.W, new(side.X, side.Y, side.Z), side.W,
                        Steady(volume.Steady[index]));
                }
            }
        }
    }

    private Volume Get(int level) => (uint)level < (uint)_levels.Length ? _levels[level]
        : throw new ArgumentOutOfRangeException(nameof(level));

    private static int Wrap(int value, int size)
    {
        int rest = value % size;
        return rest < 0 ? rest + size : rest;
    }

    private static int Index(UiCellBox3D box, int x, int y, int z) =>
        ((z - box.First.Z) * box.Size.Y + y - box.First.Y) * box.Size.X + x - box.First.X;

    private static void CheckBox(UiCellBox3D box)
    {
        if (box.Size.X < 0 || box.Size.Y < 0 || box.Size.Z < 0)
            throw new ArgumentOutOfRangeException(nameof(box), "The size of a box cannot be negative.");
    }

    private static void CheckBox(UiCellBox3D box, int cells)
    {
        CheckBox(box);
        if ((double)box.Size.X * box.Size.Y * box.Size.Z != cells)
            throw new ArgumentException("Supply one value for each cell of the box.", nameof(cells));
    }

    private static void CheckFinite(ReadOnlySpan<UiLightCell> cells)
    {
        var values = MemoryMarshal.Cast<UiLightCell, float>(cells);
        var bad = Vector128<float>.Zero;
        foreach (var value in MemoryMarshal.Cast<float, Vector128<float>>(values))
            bad |= ~Vector128.Equals(value - value, Vector128<float>.Zero);
        bool finite = Vector128.EqualsAll(bad.AsInt32(), Vector128<int>.Zero);
        foreach (float value in values[(values.Length & ~3)..]) finite &= float.IsFinite(value);
        if (!finite) throw new ArgumentException("Light must be finite.", nameof(cells));
    }

    private static bool Clip(Volume volume, UiCellBox3D box, out UiCell3D from, out UiCell3D to)
    {
        static (int, int) Axis(int first, int length, int window, int size) =>
            (Math.Max(first, window), (int)Math.Min((long)first + length, window + size));
        (int x, int right) = Axis(box.First.X, box.Size.X, volume.First.X, volume.Width);
        (int y, int top) = Axis(box.First.Y, box.Size.Y, volume.First.Y, volume.Height);
        (int z, int back) = Axis(box.First.Z, box.Size.Z, volume.First.Z, volume.Depth);
        from = new(x, y, z);
        to = new(right, top, back);
        return volume.Placed && x < right && y < top && z < back;
    }

    private void Fill(Volume volume, UiCellBox3D box, ulong light, uint side, ushort steady)
    {
        if (!Clip(volume, box, out var from, out var to)) return;
        _anySteady |= steady != 0;
        long revision = _revision + 1;
        int x = Wrap(from.X, volume.Width), run = Math.Min(to.X - from.X, volume.Width - x);
        for (int z = from.Z; z < to.Z; z++)
        for (int y = from.Y; y < to.Y; y++)
        {
            Row(x, run);
            Row(0, to.X - from.X - run);

            void Row(int start, int length)
            {
                int wy = Wrap(y, volume.Height), wz = Wrap(z, volume.Depth);
                int index = start + volume.Width * (wy + volume.Height * wz);
                var lights = volume.Light.AsSpan(index, length);
                var sides = volume.Side.AsSpan(index, length);
                var steadies = volume.Steady.AsSpan(index, length);
                if (lights.IndexOfAnyExcept(light) < 0 && sides.IndexOfAnyExcept(side) < 0 && steadies.IndexOfAnyExcept(steady) < 0) return;
                lights.Fill(light);
                sides.Fill(side);
                steadies.Fill(steady);
                volume.Touch(start, start + length - 1, wy, wz, revision);
            }
        }
        _revision = Math.Max(_revision, volume.Revision);
    }

    // Games write the same values again and again. Only a different value counts as a change.
    private void Put(Volume volume, int x, int y, int z, ReadOnlySpan<UiLightCell> cells, long revision)
    {
        int index = x + volume.Width * (y + volume.Height * z);
        var lights = volume.Light.AsSpan(index, cells.Length);
        var sides = volume.Side.AsSpan(index, cells.Length);
        var steadies = volume.Steady.AsSpan(index, cells.Length);
        int first = -1, last = -1;
        for (int i = 0; i < cells.Length; i++)
        {
            Encode(ref Unsafe.As<UiLightCell, float>(ref Unsafe.AsRef(in cells[i])), out ulong light, out uint side, out ushort steady);
            if (lights[i] == light && sides[i] == side && steadies[i] == steady) continue;
            lights[i] = light;
            sides[i] = side;
            steadies[i] = steady;
            _anySteady |= steady != 0;
            if (first < 0) first = i;
            last = i;
        }
        if (first >= 0) volume.Touch(x + first, x + last, y, z, revision);
    }

    // RGBA16F for the light and the openness, RGBA8 SNORM for the direction and the sky, R16F for the steady part.
    private static void Encode(ref float cell, out ulong light, out uint side, out ushort steady)
    {
        light = 0;
        side = 0;
        steady = 0;
        var first = Vector128.LoadUnsafe(ref cell);
        if (!(first.GetElement(3) > 0)) return;
        var bits = Halves(Vector128.Min(first, Vector128.Create(65504f, 65504f, 65504f, 1f)));
        light = Vector128.Narrow(bits, bits).AsUInt64().ToScalar();

        var unit = Vector128.Max(Vector128.Create(-1f, -1f, -1f, 0f), Vector128.Min(Vector128.LoadUnsafe(ref cell, 4), Vector128<float>.One));
        var steps = Vector128.ConvertToInt32(unit * 127f + Vector128.Create(128.5f)) - Vector128.Create(128);
        var words = Vector128.Narrow(steps, steps);
        side = Vector128.Narrow(words, words).AsUInt32().ToScalar();

        float rest = Unsafe.Add(ref cell, 8);
        if (rest > 0) steady = (ushort)Halves(Vector128.CreateScalar(Math.Min(rest, 65504f))).ToScalar();
    }

    // A half has the mantissa of a float: move the exponent, round and drop 13 bits.
    private static Vector128<uint> Halves(Vector128<float> values) => Vector128.ShiftRightLogical(
        (Vector128.Max(Vector128<float>.Zero, values) * Vector128.Create(1.92592994438723585e-34f)).AsUInt32() + Vector128.Create(0x1000u), 13);

    private static Vector4 Light(ulong value) => new(
        (float)BitConverter.UInt16BitsToHalf((ushort)value), (float)BitConverter.UInt16BitsToHalf((ushort)(value >> 16)),
        (float)BitConverter.UInt16BitsToHalf((ushort)(value >> 32)), (float)BitConverter.UInt16BitsToHalf((ushort)(value >> 48)));

    private static float Steady(ushort value) => (float)BitConverter.UInt16BitsToHalf(value);

    private static Vector4 Side(uint value) =>
        new Vector4((sbyte)value, (sbyte)(value >> 8), (sbyte)(value >> 16), (sbyte)(value >> 24)) / 127f;
}
