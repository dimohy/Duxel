using System.Numerics;
using System.Runtime.CompilerServices;
using Duxel.Core;

internal static class LightGridTests
{
    private static readonly UiCellBox3D Unit = new(default, new(1, 1, 1));

    internal static void Run()
    {
        EncodingTests();
        for (int seed = 0; seed < 12; seed++) StorageTests(seed);
        UploadTests();
        AllocationTests();
        ThreadTests();
        ConstantTests();
        MovementTests();
        PictureTests();
        WallTests();
        BounceTests();
        CeilingTests();
        ArgumentTests();
    }

    private static UiLightCell Cell(Random random)
    {
        float open = random.Next(4) switch { 0 => 0, 1 => (float)random.NextDouble(), _ => 1 };
        Vector3 Next(float scale) => new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble()) * scale;
        var light = Next(2) * open;
        return new(light, open, (Next(1.1f) - new Vector3(.55f)) * open, (float)random.NextDouble() * open, random.Next(3) == 0 ? 0 : light.X);
    }

    private static void EncodingTests()
    {
        var grid = new UiLightGrid(new(1, 4, 4, 4));
        grid.Follow(0, default, new UiCellBox3D[3]);
        var random = new Random(3);
        for (int i = 0; i < 40000; i++)
        {
            float value = i switch
            {
                0 => 0, 1 => 65504, 2 => 1e9f, 3 => 5.9604645e-8f, 4 => -1, 5 => 6.1035156e-5f,
                _ => MathF.Pow(2, (float)random.NextDouble() * 41 - 25)
            };
            float unit = (float)random.NextDouble() * 2.4f - 1.2f;
            grid.Write(0, Unit, [new(new(value, 0, value), 3, new(unit, 1, -1), unit, value)]);
            var read = grid.Read(0, default);
            float expected = Math.Clamp(value, 0, 65504);
            // Half the distance to the next half float.
            float error = Math.Max(expected / 2048, 2.99e-8f);
            Check(Math.Abs(read.Light.X - expected) <= error && read.Light.Y == 0 && read.Light.X == read.Light.Z && read.Light.X == read.Steady && read.Open == 1,
                $"Half float {value:R} became {read.Light.X:R}.");
            Check(Math.Abs(read.Direction.X - Math.Clamp(unit, -1, 1)) <= .5f / 127 + 1e-6f && read.Direction.Y == 1 && read.Direction.Z == -1 &&
                Math.Abs(read.Sky - Math.Clamp(unit, 0, 1)) <= .5f / 127 + 1e-6f, $"Direction or sky {unit:R} became {read.Direction} and {read.Sky}.");
        }
        grid.Write(0, Unit, [new(Vector3.One, 0, Vector3.One, 1, 1)]);
        Check(grid.Read(0, default) == default, "A cell without air stores no light.");
    }

    // Compare with a slow model that knows every cell by its world position.
    private static void StorageTests(int seed)
    {
        var random = new Random(seed);
        int Size() => 4 + random.Next(random.Next(3) == 0 ? 40 : 12);
        UiLightGridLevel[] shapes = [new(1, Size(), Size(), Size()), new(3, Size(), Size(), Size())];
        var grid = new UiLightGrid(shapes[0], shapes[1]);
        var exact = new UiLightGrid(new(1, 4, 4, 4));
        exact.Follow(0, default, new UiCellBox3D[3]);
        UiLightCell Stored(UiLightCell cell)
        {
            exact.Write(0, Unit, [cell]);
            return exact.Read(0, default);
        }
        var model = new Dictionary<UiCell3D, UiLightCell>[] { [], [] };
        var windows = new UiCellBox3D[2];
        var centers = new UiCell3D[2];
        var copies = new[] { new Copy(grid), new Copy(grid), new Copy(grid) };
        var entered = new UiCellBox3D[4];

        for (int step = 0; step < 220; step++)
        {
            int level = random.Next(2);
            int action = random.Next(8);
            if (windows[level].Size == default || action < 4)
            {
                int far = random.Next(12) == 0 ? 300 : 3;
                int Move(int value) => value + random.Next(-far, far + 1);
                centers[level] = new(Move(centers[level].X), Move(centers[level].Y), Move(centers[level].Z));
                int slack = random.Next(3);
                int count = grid.Follow(level, centers[level], entered, slack);
                var next = grid.Window(level);
                var center = centers[level];
                Check(Math.Abs(next.First.X + next.Size.X / 2 - center.X) <= slack && Math.Abs(next.First.Y + next.Size.Y / 2 - center.Y) <= slack &&
                    Math.Abs(next.First.Z + next.Size.Z / 2 - center.Z) <= slack, "The window stays around the viewer.");
                var fresh = Cells(next).Where(cell => !Inside(windows[level], cell)).ToHashSet();
                var boxes = entered.Take(count).SelectMany(Cells).ToList();
                bool whole = count == 1 && entered[0] == next;
                Check(boxes.Count == boxes.Distinct().Count() && (whole || fresh.SetEquals(boxes)),
                    "Follow returns exactly the cells that entered, each of them once.");
                foreach (var cell in model[level].Keys.Where(cell => whole || !Inside(next, cell)).ToArray()) model[level].Remove(cell);
                windows[level] = next;
            }
            else
            {
                var window = windows[level];
                int From(int first, int size) => first + random.Next(-3, size + 2);
                var box = new UiCellBox3D(new(From(window.First.X, window.Size.X), From(window.First.Y, window.Size.Y), From(window.First.Z, window.Size.Z)),
                    new(random.Next(14), random.Next(9), random.Next(14)));
                var cells = Cells(box).ToArray();
                if (action == 7)
                {
                    var value = Cell(random);
                    grid.Fill(level, box, value);
                    foreach (var cell in cells) if (Inside(window, cell)) model[level][cell] = Stored(value);
                }
                else
                {
                    var values = cells.Select(_ => Cell(random)).ToArray();
                    grid.Write(level, box, values);
                    for (int i = 0; i < cells.Length; i++) if (Inside(window, cells[i])) model[level][cells[i]] = Stored(values[i]);
                }
            }

            for (int i = 0; i < copies.Length; i++) if (random.Next(1 + i * 6) == 0) copies[i].Update();
            if (step % 20 != 19) continue;
            for (int i = 0; i < 2; i++)
            {
                if (windows[i].Size == default) continue;
                foreach (var cell in Cells(new(new(windows[i].First.X - 1, windows[i].First.Y - 1, windows[i].First.Z - 1),
                    new(windows[i].Size.X + 2, windows[i].Size.Y + 2, windows[i].Size.Z + 2))))
                    Check(grid.Read(i, cell) == model[i].GetValueOrDefault(cell), $"Level {i} holds another value at {cell} (seed {seed}, step {step}).");
                // A box that sticks out of the window. Writing the same numbers back is no change.
                var part = new UiCellBox3D(new(windows[i].First.X + random.Next(-3, 3), windows[i].First.Y - 1, windows[i].First.Z + 1), new(7, 4, 5));
                var values = new UiLightCell[7 * 4 * 5];
                Array.Fill(values, new(Vector3.One, 1, default, 1));
                grid.Read(i, part, values);
                Check(values.SequenceEqual(Cells(part).Select(cell => model[i].GetValueOrDefault(cell))), "A box reads like its cells.");
                copies[0].Update();
                grid.Write(i, part, values);
                Check(copies[0].Update() == 0, "Values that were read are written back unchanged.");
            }
        }
        foreach (var copy in copies)
        {
            copy.Update();
            Check(copy.Update() == 0, "A renderer that is up to date copies nothing.");
        }
    }

    // What a renderer does: copy the changed regions and remember the revision.
    private sealed class Copy(UiLightGrid grid)
    {
        private readonly ulong[][] _light = [.. Enumerable.Range(0, grid.LevelCount).Select(i => new ulong[Whole(grid, i).Cells])];
        private readonly uint[][] _side = [.. Enumerable.Range(0, grid.LevelCount).Select(i => new uint[Whole(grid, i).Cells])];
        private readonly ushort[][] _steady = [.. Enumerable.Range(0, grid.LevelCount).Select(i => new ushort[Whole(grid, i).Cells])];
        private readonly List<UiLightRegion> _regions = [];
        private long _seen;
        public int Regions => _regions.Count;

        private static UiLightRegion Whole(UiLightGrid grid, int level)
        {
            var shape = grid.Level(level);
            return new(level, 0, 0, 0, shape.Width, shape.Height, shape.Depth);
        }

        public int Update()
        {
            _regions.Clear();
            int cells = 0;
            var marks = _light.Select(level => new bool[level.Length]).ToArray();
            lock (grid.Sync)
            {
                _seen = grid.Collect(_seen, _regions);
                foreach (var r in _regions)
                {
                    var shape = grid.Level(r.Level);
                    Check(r.Width > 0 && r.Height > 0 && r.Depth > 0 && r.X >= 0 && r.Y >= 0 && r.Z >= 0 && r.X + r.Width <= shape.Width &&
                        r.Y + r.Height <= shape.Height && r.Z + r.Depth <= shape.Depth, $"A region leaves the storage: {r}.");
                    var lights = new ulong[r.Cells];
                    var sides = new uint[r.Cells];
                    var steadies = new ushort[r.Cells];
                    grid.CopyLight(r, lights);
                    grid.CopySides(r, sides);
                    grid.CopySteady(r, steadies);
                    int next = 0;
                    for (int z = r.Z; z < r.Z + r.Depth; z++)
                    for (int y = r.Y; y < r.Y + r.Height; y++)
                    {
                        int row = r.X + shape.Width * (y + shape.Height * z);
                        Check(!marks[r.Level].AsSpan(row, r.Width).Contains(true), "Regions overlap.");
                        marks[r.Level].AsSpan(row, r.Width).Fill(true);
                        lights.AsSpan(next, r.Width).CopyTo(_light[r.Level].AsSpan(row));
                        sides.AsSpan(next, r.Width).CopyTo(_side[r.Level].AsSpan(row));
                        steadies.AsSpan(next, r.Width).CopyTo(_steady[r.Level].AsSpan(row));
                        next += r.Width;
                    }
                    cells += r.Cells;
                }
                for (int i = 0; i < _light.Length; i++)
                {
                    var lights = new ulong[_light[i].Length];
                    var sides = new uint[_side[i].Length];
                    var steadies = new ushort[_steady[i].Length];
                    grid.CopyLight(Whole(grid, i), lights);
                    grid.CopySides(Whole(grid, i), sides);
                    grid.CopySteady(Whole(grid, i), steadies);
                    Check(lights.AsSpan().SequenceEqual(_light[i]) && sides.AsSpan().SequenceEqual(_side[i]) && steadies.AsSpan().SequenceEqual(_steady[i]),
                        "A renderer missed a change.");
                }
            }
            return cells;
        }
    }

    private static void UploadTests()
    {
        var grid = new UiLightGrid();
        var copy = new Copy(grid);
        var entered = new UiCellBox3D[3];
        var air = new UiLightCell(new(.5f, .4f, .3f), 1, Vector3.UnitY, .5f);
        int all = 2 * 96 * 32 * 96;
        Check(copy.Update() == all, "The first upload holds every cell.");
        Check(grid.Follow(0, default, entered) == 1 && entered[0].Size == new UiCell3D(96, 32, 96), "The first window enters as a whole.");
        grid.Fill(0, entered[0], air);
        Check(copy.Update() == 96 * 32 * 96, "Only the near level changed.");
        grid.Fill(0, entered[0], air);
        Check(copy.Update() == 0, "The same values again are no change.");
        grid.Fill(0, new(new(1, 1, 1), new(1, 1, 1)), air with { Steady = .5f });
        Check(copy.Update() == 64, "A lamp that only becomes steady is a change of one brick.");
        grid.Fill(0, entered[0], air);
        copy.Update();
        Check(grid.Follow(0, new(1, 0, -1), entered) == 0 && copy.Update() == 0, "A step within the slack moves nothing.");

        var varied = new Random(1);
        // A step along an axis changes one slab of bricks. Crossing slabs are cut apart.
        const int across = 4 * 32 * 96, flat = 96 * 4 * 96;
        int[] limits = [across, flat, across, 2 * across, 2 * across + flat, all], copies = [1, 1, 1, 3, 7, 1];
        for (int step = 0; step < 500; step++)
        {
            int kind = step % 40 == 39 ? 5 : varied.Next(5);
            var window = grid.Window(0);
            UiCell3D center = new(window.First.X + 48, window.First.Y + 16, window.First.Z + 48);
            center = kind switch
            {
                0 => center with { X = center.X + 1 }, 1 => center with { Y = center.Y - 1 }, 2 => center with { Z = center.Z - 1 },
                3 => center with { X = center.X - 1, Z = center.Z + 1 },
                4 => new(center.X + 1, center.Y + (step % 2 == 0 ? 1 : -1), center.Z + 1), _ => center with { X = center.X + 500 }
            };
            int count = grid.Follow(0, center, entered, 0);
            for (int i = 0; i < count; i++) grid.Fill(0, entered[i], air with { Sky = (step % 7 + 1) / 8f });
            int cells = copy.Update();
            Check(cells > 0 && cells <= limits[kind], $"Step {kind} copied {cells} cells.");
            Check(copy.Regions <= copies[kind], $"Step {kind} needed {copy.Regions} copies.");
        }

        // Two lamps far apart, and one that spans the seam of the storage in all three axes.
        var middle = grid.Window(0).First;
        static int Seam(int first, int size) => (int)Math.Ceiling((double)(first + 4) / size) * size;
        UiCell3D seam = new(Seam(middle.X, 96), Seam(middle.Y, 32), Seam(middle.Z, 96));
        grid.Fill(0, new(new(seam.X - 4, seam.Y - 4, seam.Z - 4), new(8, 8, 8)), default);
        int seamCells = copy.Update();
        Check(seamCells is >= 512 and <= 512 * 8 && copy.Regions is > 0 and <= 8, $"A lamp on the seam copied {seamCells} cells in {copy.Regions} regions.");
        static int Beside(int seam, int distance, int end) => seam + distance + 4 <= end ? seam + distance : seam - distance - 4;
        for (int distance = 8; distance <= 40; distance += 32)
            grid.Fill(0, new(new(Beside(seam.X, distance, middle.X + 96), Beside(seam.Y, 8, middle.Y + 32), Beside(seam.Z, distance, middle.Z + 96)),
                new(4, 4, 4)), default);
        int lamps = copy.Update();
        Check(lamps is >= 128 and <= 2 * 512 && copy.Regions == 2, $"Two small changes copied {lamps} cells in {copy.Regions} regions.");
    }

    private static void AllocationTests()
    {
        var grid = new UiLightGrid();
        var regions = new List<UiLightRegion>(64);
        var entered = new UiCellBox3D[3];
        var cells = new UiLightCell[96 * 32 * 96];
        long seen = 0;
        float sum = 0;
        void Frame(int step)
        {
            for (int level = 0; level < 2; level++)
            {
                int count = grid.Follow(level, new(step, step / 7, -step), entered);
                for (int i = 0; i < count; i++)
                {
                    var box = entered[i];
                    var part = cells.AsSpan(0, box.Size.X * box.Size.Y * box.Size.Z);
                    part.Fill(new(new(step % 3), 1, default, 1));
                    grid.Write(level, box, part);
                }
            }
            grid.Fill(0, new(new(step, 0, -step), new(3, 3, 3)), new(Vector3.One, 1, default, step % 2, 1));
            grid.Read(0, new(new(step, 0, -step), new(8, 8, 8)), cells.AsSpan(0, 512));
            regions.Clear();
            lock (grid.Sync)
            {
                seen = grid.Collect(seen, regions);
                sum += grid.Pack(new(grid) { OriginCell = new(step, 0, -step), Center = default(Vector3), Strength = .5f }, grid.Place).Near.Offset.X;
            }
        }
        for (int i = 0; i < 40; i++) Frame(i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 40; i < 140; i++) Frame(i);
        Check(GC.GetAllocatedBytesForCurrentThread() == before && float.IsFinite(sum), "A moving grid allocates nothing.");
    }

    private static void ThreadTests()
    {
        var grid = new UiLightGrid(new(1, 32, 8, 32));
        var copy = new Copy(grid);
        var entered = new UiCellBox3D[3];
        grid.Follow(0, default, entered);
        bool done = false;
        var writer = new Thread(() =>
        {
            var random = new Random(9);
            var cells = new UiLightCell[6 * 6 * 6];
            while (!Volatile.Read(ref done))
            {
                Array.Fill(cells, Cell(random));
                grid.Write(0, new(new(random.Next(-30, 60), random.Next(-6, 4), random.Next(-20, 20)), new(6, 6, 6)), cells);
            }
        });
        writer.Start();
        try
        {
            for (int i = 0; i < 300; i++)
            {
                grid.Follow(0, new(i / 10, 0, 0), entered);
                copy.Update();
            }
        }
        finally
        {
            Volatile.Write(ref done, true);
            writer.Join();
        }
        copy.Update();
    }

    private static void ConstantTests()
    {
        // The same rooms far away from the origin of the world give the same light at the same place on the screen.
        var random = new Random(4);
        var entered = new UiCellBox3D[3];
        var results = new List<Vector4>[2];
        for (int place = 0; place < 2; place++)
        {
            random = new Random(4);
            var far = place == 0 ? default : new UiCell3D(8_000_000, -4_096, -6_000_003);
            var grid = new UiLightGrid(new(.5f, 24, 12, 24), new(2, 24, 12, 24));
            UiCell3D wide = new(FloorDivide(far.X, 4), FloorDivide(far.Y, 4), FloorDivide(far.Z, 4));
            // Far cells hold four near cells along each axis, so the distance between both origins has to be a whole number of far cells.
            far = new(wide.X * 4, wide.Y * 4, wide.Z * 4);
            grid.Follow(0, far, entered);
            grid.Write(0, entered[0], [.. Enumerable.Range(0, 24 * 12 * 24).Select(_ => Cell(random))]);
            grid.Follow(1, wide, entered);
            grid.Write(1, entered[0], [.. Enumerable.Range(0, 24 * 12 * 24).Select(_ => Cell(random))]);
            var eye = new Vector3(.3f, -.7f, .2f);
            var data = grid.Pack(new(grid) { OriginCell = far, Origin = -eye, Center = new(.1f, .2f, -.3f), Strength = .5f }, grid.Place);
            results[place] = [];
            for (int i = 0; i < 4000; i++)
            {
                Vector3 Next(float scale) => (new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble()) - new Vector3(.5f)) * scale;
                grid.Sample(data, Next(i < 2000 ? 12 : 60), Vector3.Normalize(Next(1)), out var light, out var side);
                Check(float.IsFinite(light.LengthSquared() + side.LengthSquared()) && light.X <= 2.01f, "Light is finite and never brighter than its cells.");
                results[place].Add(light);
                results[place].Add(side);
            }
        }
        float error = results[0].Zip(results[1], (a, b) => (a - b).Length()).Max();
        Check(error < 2e-3f, $"Far from the origin the light differs by {error}.");

        // A constant field stays constant up to the border of the grid, and turns into open country behind it.
        var flat = new UiLightGrid(new(1, 16, 16, 16));
        flat.Follow(0, default, entered);
        flat.Fill(0, entered[0], new(new(.8f), 1, new(0, .5f, 0), .25f));
        var packed = flat.Pack(new(flat), flat.Place);
        for (float x = -12; x < 12; x += .01f)
        {
            flat.Sample(packed, new(x, 0, 0), Vector3.UnitY, out var light, out var side);
            float weight = Math.Clamp((8 - Math.Abs(x) - .5f) / 2, 0, 1);
            Check(light.W == 0 && Math.Abs(light.X - .8f * weight) < 1e-3f && Math.Abs(side.W - (1 - .75f * weight)) < 5e-3f,
                $"At {x} the light is {light}, the side {side}.");
        }

        // Both levels blend by distance, even where most of a cell is wall.
        var mixed = new UiLightGrid(new(1, 16, 16, 16), new(2, 16, 16, 16));
        mixed.Follow(0, default, entered);
        mixed.Fill(0, entered[0], new(new(.1f), .1f, default, 0));
        mixed.Follow(1, default, entered);
        mixed.Fill(1, entered[0], new(default, 1, default, .5f));
        packed = mixed.Pack(new(mixed), mixed.Place);
        for (float x = 0; x < 8; x += .01f)
        {
            mixed.Sample(packed, new(x, 0, 0), Vector3.UnitY, out var light, out var side);
            float weight = Math.Clamp((7.5f - x) / 2, 0, 1);
            Check(Math.Abs(light.X - weight) < 2e-3f && Math.Abs(side.W - .5f * (1 - weight)) < 5e-3f, $"At {x} the near level counts {light.X} instead of {weight}.");
        }

        static int FloorDivide(int a, int b) => (int)Math.Floor((double)a / b);
    }

    private static UiMeshGeometry Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
        var white = new UiColor(255, 255, 255);
        return new([new(a, n, default, white), new(b, n, new(1, 0), white), new(c, n, new(1, 1), white), new(d, n, new(0, 1), white)], [0, 1, 2, 0, 2, 3]);
    }

    private static void PictureTests()
    {
        // Look down at a floor of 16 x 16 units with a wall through its middle.
        var floor = Quad(new(-8, 0, 8), new(8, 0, 8), new(8, 0, -8), new(-8, 0, -8));
        var camera = Matrix4x4.CreateLookAt(new(0, 20, 0), Vector3.Zero, -Vector3.UnitZ) * Matrix4x4.CreateOrthographic(16, 16, 1, 40);
        UiMeshView view = new(camera, new(0, 20, 0), .5f, new(.3f, 1, .2f), .4f, Vector3.One, 0, default, 0);
        UiMeshInstance[] gray = [new(Matrix4x4.Identity, new(.6f, .6f, .6f, 1))];
        var entered = new UiCellBox3D[3];
        var plain = new UiOffscreenSurface(64, 64);
        plain.DrawMesh(floor, view, gray);

        UiOffscreenSurface Draw(UiLightGridView light, UiMeshInstance[]? instances = null)
        {
            var surface = new UiOffscreenSurface(64, 64) { LightGrid = light };
            surface.DrawMesh(floor, view, instances ?? gray);
            return surface;
        }

        static (int R, int G, int B) At(UiOffscreenSurface surface, int x)
        {
            var pixel = surface.RgbaPixels.Slice((32 * 64 + x) * 4, 3);
            return (pixel[0], pixel[1], pixel[2]);
        }

        var grid = new UiLightGrid(new(.5f, 48, 16, 48));
        Check(Draw(new(grid)).RgbaPixels.SequenceEqual(plain.RgbaPixels), "A grid without a window changes nothing.");
        grid.Follow(0, default, entered);
        Check(Draw(new(grid)).RgbaPixels.SequenceEqual(plain.RgbaPixels), "Cells without a value change nothing.");
        grid.Fill(0, entered[0], new(default, 1, default, 1));
        Check(Draw(new(grid)).RgbaPixels.SequenceEqual(plain.RgbaPixels), "Open country without a lamp changes nothing.");

        // One dark room on the left, one lit room on the right, a wall two cells thick between them.
        grid.Fill(0, entered[0], new(default, 1, default, 0));
        grid.Fill(0, new(new(1, -8, -24), new(23, 16, 48)), new(new(.9f, .6f, .3f), 1, Vector3.UnitY, 0));
        grid.Fill(0, new(new(-1, -8, -24), new(2, 16, 48)), default);
        var rooms = Draw(new(grid) { IndoorColor = new(.1f, .1f, .1f) });
        var dark = At(rooms, 10);
        var lit = At(rooms, 50);
        Check(dark == (15, 15, 15), $"The dark room has {dark}.");
        Check(lit.R > 120 && lit.G > 80 && lit.B > 40 && lit.R > lit.G && lit.G > lit.B, $"The lit room has {lit}.");
        for (int x = 0; x < 64; x++)
        {
            var color = At(rooms, x);
            Check(color == (x < 32 ? dark : lit) || x is 31 or 32, $"The wall leaks light at column {x}: {color}.");
        }

        // The evening changes one number, glowing things keep their color, and lamps add nothing where the sun is bright.
        // A fire on the right burns at any hour.
        grid.Fill(0, entered[0], new(new(.5f), 1, default, 1));
        grid.Fill(0, new(new(1, -8, -24), new(23, 16, 48)), new(new(.5f), 1, default, 1, .5f));
        var night = view with { Ambient = .1f, Intensity = 0 };
        float last = -1;
        for (float strength = 0; strength <= 1; strength += .125f)
        {
            var surface = new UiOffscreenSurface(64, 64) { LightGrid = new(grid) { Strength = strength, SteadyStrength = .75f } };
            surface.DrawMesh(floor, night, gray);
            float level = At(surface, 20).R, fire = At(surface, 44).R;
            Check(level > last, "More lamp light at night is brighter.");
            Check(strength < .75f ? fire > level : strength > .75f ? fire < level : fire == level, $"At {strength} the fire gives {fire}, the lamp {level}.");
            last = level;
        }
        UiMeshInstance[] glowing = [gray[0] with { Shader = UiMeshShader.Unlit }];
        plain.Clear(default);
        plain.DrawMesh(floor, view, glowing);
        Check(Draw(new(grid), glowing).RgbaPixels.SequenceEqual(plain.RgbaPixels), "Unlit instances ignore the grid.");
        var noon = view with { Ambient = .7f, Intensity = .5f };
        plain.Clear(default);
        plain.DrawMesh(floor, noon, gray);
        var lamps = new UiOffscreenSurface(64, 64) { LightGrid = new(grid) };
        lamps.DrawMesh(floor, noon, gray);
        Check(Math.Abs(At(lamps, 20).R - At(plain, 20).R) <= 6, "Lamps do not overexpose what the sun lights.");
    }

    // While the viewer walks, the light at a fixed place changes without a jump, although the windows move by whole cells.
    private static void MovementTests()
    {
        var entered = new UiCellBox3D[3];
        var grid = new UiLightGrid(new(.5f, 32, 16, 32), new(2, 32, 16, 32));
        // The near level is red, the far level green, and the open country beyond has no lamps.
        void Follow(int level, Vector3 at, float size, int slack)
        {
            int count = grid.Follow(level, new((int)MathF.Floor(at.X / size), (int)MathF.Floor(at.Y / size), (int)MathF.Floor(at.Z / size)), entered, slack);
            for (int i = 0; i < count; i++) grid.Fill(level, entered[i], new(level == 0 ? Vector3.UnitX : Vector3.UnitY, 1, default, level));
        }

        float Largest(bool centered, int slack, Vector3 way)
        {
            float largest = 0;
            var most = Vector3.Zero;
            var least = Vector3.One;
            var last = new Vector3[32];
            const float step = .02f;
            for (int i = 0; i < 1200; i++)
            {
                var viewer = way * (i * step) + new Vector3(.2f, .3f, .1f);
                Follow(0, viewer, .5f, slack);
                Follow(1, viewer, 2, slack);
                var data = grid.Pack(new(grid) { Center = centered ? viewer : null }, grid.Place);
                for (int k = 0; k < last.Length; k++)
                {
                    grid.Sample(data, way * (3 * k - 36) + new Vector3(0, 0, -2), Vector3.UnitY, out var light, out _);
                    var now = new Vector3(light.X, light.Y, light.Z);
                    var change = Vector3.Abs(now - last[k]);
                    if (i > 0) largest = Math.Max(largest, Math.Max(change.X, change.Y));
                    last[k] = now;
                    most = Vector3.Max(most, now);
                    least = Vector3.Min(least, now);
                }
            }
            Check(most is { X: > .99f, Y: > .99f } && least is { X: < .01f, Y: < .01f }, "The path crosses the borders of both levels.");
            return largest;
        }

        // A step of 0.02 units is 0.04 cells, and the levels fade over two cells.
        // The levels are only 16 cells high, too low for the larger values of slack.
        foreach (var way in new[] { new Vector3(1, 0, -.5f), Vector3.UnitY, new Vector3(.5f, -1, .5f) })
        for (int slack = 0; slack < 7; slack++)
        {
            float smooth = Largest(true, slack, way);
            Check(smooth < .025f, $"One small step along {way} changes the light by {smooth} (slack {slack}).");
        }
        Check(Largest(false, 1, new(1, 0, -.5f)) > .2f, "Without a center the steps of the window show.");
    }

    // A wall of half a cell between a dark and a bright room, in both halves of its cell.
    private static void WallTests()
    {
        var floor = Quad(new(-8, 0, 8), new(8, 0, 8), new(8, 0, -8), new(-8, 0, -8));
        var camera = Matrix4x4.CreateLookAt(new(0, 20, 0), Vector3.Zero, -Vector3.UnitZ) * Matrix4x4.CreateOrthographic(4, 4, 1, 40);
        // The noon sun would light a room whose roof is cut away.
        UiMeshView view = new(camera, new(0, 20, 0), .6f, Vector3.UnitY, .5f, Vector3.One, 0, default, 0);
        UiMeshInstance[] white = [new(Matrix4x4.Identity, Vector4.One)];
        var entered = new UiCellBox3D[3];
        for (int right = 0; right < 2; right++)
        for (int open = 0; open < 2; open++)
        {
            var grid = new UiLightGrid(new(.5f, 24, 8, 24));
            grid.Follow(0, default, entered);
            var dark = new UiLightCell(default, 1, default, 0);
            var bright = open == 0 ? new UiLightCell(new(.9f), 1, default, 0) : new(default, 1, default, 1);
            grid.Fill(0, entered[0], dark);
            grid.Fill(0, new(new(0, -4, -12), new(12, 8, 24)), bright);
            // The open half of the cell belongs to one of the rooms.
            var half = right == 0 ? bright : dark;
            grid.Fill(0, new(new(0, -4, -12), new(1, 8, 24)), new(half.Light / 16, 1 / 16f, default, half.Sky / 16));
            var surface = new UiOffscreenSurface(64, 64) { LightGrid = new(grid) { IndoorColor = new(.1f) } };
            surface.DrawMesh(floor, view, white);
            var row = surface.RgbaPixels.Slice(32 * 64 * 4, 64 * 4);
            int black = row[4 * 4], lit = row[60 * 4];
            Check(black is > 15 and < 35 && lit > 200, $"The rooms have {black} and {lit}.");
            for (int x = 0; x < 64; x++)
            {
                // The wall covers four pixels from the middle of the picture on.
                int wall = x - 32 - right * 4;
                if (wall is >= 0 and < 4) continue;
                int level = row[x * 4], expected = wall < 0 ? black : lit;
                Check(Math.Abs(level - expected) <= 16, $"Beside the wall in half {right}, column {x} has {level} instead of {expected}.");
            }

            // The back of a leaf that stands close to the wall and faces it still gets the light of its own room.
            float place = right * .25f - .05f;
            var leaf = Quad(new(place, -.5f, 1), new(place, -.5f, -1), new(place, .5f, -1), new(place, .5f, 1));
            var side = Matrix4x4.CreateLookAt(new(-20, 0, 0), Vector3.Zero, Vector3.UnitY) * Matrix4x4.CreateOrthographic(1, 1, 1, 40);
            var leaves = new UiOffscreenSurface(8, 8) { LightGrid = new(grid) { IndoorColor = new(.1f) } };
            leaves.DrawMesh(leaf, view with { ViewProjection = side, Eye = new(-20, 0, 0) }, white);
            int back = leaves.RgbaPixels[(4 * 8 + 4) * 4];
            Check(leaf.Vertices[0].Normal.X > .9f && back <= 40, $"The back of a leaf at the wall in half {right} has {back}.");
        }
    }

    private static void BounceTests()
    {
        using var grid = new UiLightGrid(new(1, 24, 12, 24));
        grid.Follow(0, default, new UiCellBox3D[3]);
        var room = new UiCellBox3D(new(-4, -2, -4), new(12, 6, 8));
        var air = new UiLightCell(default, 1, default, .35f);
        var direct = Enumerable.Repeat(air, 12 * 6 * 8).ToArray();
        var output = new UiLightCell[direct.Length];
        int At(int x, int y = 0, int z = 0) => x + 4 + 12 * (y + 2 + 6 * (z + 4));
        var white = new UiDiffusePatch(new(-2, 0, 0), Vector3.UnitX, new(2), Vector3.One);
        var red = white with { Albedo = new(1, .1f, .1f) };
        var blue = white with { Albedo = new(.1f, .1f, 1) };
        var mirror = new Copy(grid);
        grid.Write(0, room, direct);
        mirror.Update();

        void Paint(UiDiffusePatch patch)
        {
            UiLightGrid.Bounce(room, direct, [patch], 6, output);
            grid.Write(0, room, output);
        }

        Paint(white);
        int cells = mirror.Update();
        int changed = output.Count(v => v != air);
        float first = output[At(-1)].Light.X;
        Check(changed > 0 && cells >= changed && cells < 24 * 12 * 24 &&
            output[At(-1)].Light == new Vector3(first) && first > output[At(1)].Light.X && output[At(1)].Light.X > 0 &&
            output[At(4)] == air && output[At(-3)] == air, "Diffuse falloff, range and back face.");
        Console.WriteLine($"Bounce: {changed} changed cells, {cells} uploaded cells ({cells * 14} bytes), {direct.Length} in room.");
        var reference = output.ToArray();
        Paint(white);
        Check(output.SequenceEqual(reference) && mirror.Update() == 0 && direct.All(v => v == air), "First bounce cannot feed on the last frame.");
        Paint(red);
        var r = output[At(-1)];
        Paint(blue);
        var b = output[At(-1)];
        Check(r.Light.X == b.Light.Z && r.Light.X > r.Light.Z * 9 && b.Light.Z > b.Light.X * 9 &&
            r.Sky == air.Sky && r.Direction == -Vector3.UnitX, "Only the emitter tints the incoming light.");
        Paint(white with { Albedo = default });
        Check(output.SequenceEqual(direct), "Black surfaces return no light.");
        Paint(white with { Irradiance = default });
        Check(output.SequenceEqual(direct), "A disabled lamp has no residual glow.");
        direct[At(0)] = new(default, 1f / 16, default, 0);
        Paint(white);
        Check(output[At(1)] == air && output[At(-1)].Light.X == first, "Thin walls block a bounce.");
        direct[At(0)] = air;
        direct[At(-1)] = default;
        Paint(white);
        Check(output[At(-1, 1, 1)] == air && output[At(-1, -1)] == air && output[At(1)] == air, "Closed edges and corners have no pinholes.");
        direct[At(-1)] = new(new(.25f), .5f, Vector3.UnitY * .5f, .4f);
        Paint(white with { SteadyFraction = 1 });
        var mixed = output[At(-1)];
        Check(Math.Abs(mixed.Steady - .5f * first) < 1e-6f && mixed.Direction.Length() <= .5f &&
            mixed.Direction.X < 0 && mixed.Direction.Y > 0 && mixed.Sky == .4f, "Premultiplied light mixes direction and the steady component.");
        try { UiLightGrid.Bounce(room, direct, [white], 5, direct); throw new InvalidOperationException("Allowed in-place feedback."); }
        catch (ArgumentException) { }
        try { Paint(white with { Normal = default }); throw new InvalidOperationException("Allowed zero normal."); }
        catch (ArgumentException) { }
    }

    // However many lamps overlap, nothing burns out, and more light of any kind never makes a place darker.
    private static void CeilingTests()
    {
        var floor = Quad(new(-8, 0, 8), new(8, 0, 8), new(8, 0, -8), new(-8, 0, -8));
        var camera = Matrix4x4.CreateLookAt(new(0, 20, 0), Vector3.Zero, -Vector3.UnitZ) * Matrix4x4.CreateOrthographic(16, 16, 1, 40);
        UiMeshInstance[] half = [new(Matrix4x4.Identity, new(.5f, .5f, .5f, 1))];
        var entered = new UiCellBox3D[3];
        var grid = new UiLightGrid(new(1, 8, 8, 8));
        grid.Follow(0, default, entered);
        var levels = new float[17, 12];
        for (int lamp = 0; lamp < 17; lamp++)
        {
            grid.Fill(0, entered[0], new(new(lamp * .25f), 1, default, 1));
            for (int sun = 0; sun < 12; sun++)
            {
                float result = 0;
                var surface = new UiOffscreenSurface(8, 8) { LightGrid = new(grid) };
                // A fragment shader sees the light before it is rounded, and may use the grid itself.
                surface.DrawMesh(floor, new(camera, new(0, 20, 0), sun * .1f, Vector3.UnitY, 0, Vector3.One, 0, default, 0), half,
                    shader: (in UiMeshFragment input, in UiMeshInstance _, in UiMeshView _) =>
                    {
                        if (input.X == 4 && input.Y == 4 && grid.Read(0, default).Open == 1) result = input.Color.X * 2;
                        return input.Color;
                    });
                levels[lamp, sun] = result;
                Check(result <= Math.Max(1.075f, sun * .1f + 1e-4f), $"Lamps of {lamp * .25f} on an ambient light of {sun * .1f} give {result}.");
                Check(lamp == 0 || result >= levels[lamp - 1, sun] - 1e-4f, $"A brighter lamp makes {result} out of {levels[Math.Max(0, lamp - 1), sun]}.");
                Check(sun == 0 || result >= levels[lamp, sun - 1] - 1e-4f, $"A brighter sky makes {result} out of {levels[lamp, Math.Max(0, sun - 1)]}.");
            }
        }
        Check(Math.Abs(levels[2, 0] - .5f) < .005f && levels[16, 0] is > 1 and < 1.03f, $"Lamps alone give {levels[2, 0]} and {levels[16, 0]}.");

        // The highest ceiling bends nothing.
        grid.Fill(0, entered[0], new(new(4), 1, default, 1));
        float bright = 0;
        var open = new UiOffscreenSurface(8, 8) { LightGrid = new(grid) { Ceiling = float.MaxValue } };
        open.DrawMesh(floor, new(camera, new(0, 20, 0), 0, Vector3.UnitY, 0, Vector3.One, 0, default, 0), half,
            shader: (in UiMeshFragment input, in UiMeshInstance _, in UiMeshView _) =>
            {
                if (input.X == 4 && input.Y == 4) bright = input.Color.X * 2;
                return input.Color;
            });
        Check(Math.Abs(bright - 4) < .01f, $"Without a ceiling a lamp of 4 gives {bright}.");
    }

    private static void ArgumentTests()
    {
        static void Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException($"Expected {typeof(T).Name}.");
        }
        Throws<ArgumentOutOfRangeException>(() => _ = new UiLightGrid(new(1, 3, 8, 8)));
        Throws<ArgumentOutOfRangeException>(() => _ = new UiLightGrid(new(1, 8, 257, 8)));
        Throws<ArgumentOutOfRangeException>(() => _ = new UiLightGrid(new(float.NaN, 8, 8, 8)));
        Throws<ArgumentOutOfRangeException>(() => _ = new UiLightGrid(new(1, 8, 8, 8), new(1, 8, 8, 8)));
        var grid = new UiLightGrid(new(1, 8, 8, 8));
        var entered = new UiCellBox3D[3];
        Throws<ArgumentOutOfRangeException>(() => grid.Level(1));
        Throws<ArgumentException>(() => grid.Follow(0, default, new UiCellBox3D[2]));
        Throws<ArgumentOutOfRangeException>(() => grid.Follow(0, default, entered, -1));
        Throws<ArgumentOutOfRangeException>(() => grid.Follow(0, new(int.MaxValue, 0, 0), entered));
        foreach (int end in new[] { -int.MaxValue / 2, int.MaxValue / 2, -int.MaxValue / 2 })
            Check(grid.Follow(0, new(end, end, -end), entered, 0) == 1 && entered[0].First == new UiCell3D(end - 4, end - 4, -end - 4), "A jump across the whole range.");
        Throws<ArgumentException>(() => grid.Write(0, Unit, []));
        Throws<ArgumentOutOfRangeException>(() => grid.Write(0, new(default, new(-1, 1, 1)), []));
        Throws<ArgumentException>(() => grid.Write(0, new(default, new(int.MaxValue, int.MaxValue, 4)), new UiLightCell[4]));
        Throws<ArgumentException>(() => grid.Write(0, Unit, [new(new(float.NaN), 1, default, 0)]));
        Throws<ArgumentException>(() => grid.Fill(0, Unit, new(default, 1, default, float.PositiveInfinity)));
        grid.Follow(0, default, entered);
        grid.Fill(0, new(new(int.MinValue, int.MinValue, int.MinValue), new(int.MaxValue, int.MaxValue, int.MaxValue)), new(default, 1, default, 1));
        Check(grid.Read(0, new(-2, -3, -4)).Sky == 1 && grid.Read(0, new(-1, -1, -1)).Sky == 0, "A huge box is clipped to the window.");
        Check(new UiLayer3D(Matrix4x4.Identity).LightGrid.Enabled == false && new UiLayer3D(Matrix4x4.Identity) { LightGrid = new(grid) }.LightGrid.Enabled,
            "A layer uses no grid by default.");
        // Renderers copy the layer for every command, so an app without a grid pays for a larger one.
        Check(Unsafe.SizeOf<UiLayer3D>() <= 128, $"A layer grew to {Unsafe.SizeOf<UiLayer3D>()} bytes.");
        var dusk = new UiLayer3D(Matrix4x4.Identity) { LightGrid = new(grid) { Strength = .5f } };
        Check(dusk == new UiLayer3D(Matrix4x4.Identity) { LightGrid = new(grid) { Strength = .5f } } && dusk != new UiLayer3D(Matrix4x4.Identity) { LightGrid = new(grid) } &&
            dusk with { LightGrid = default } == new UiLayer3D(Matrix4x4.Identity), "Layers compare the settings of the grid.");
        void Validate(UiLightGridView view) => new UiLayer3D(Matrix4x4.Identity) { LightGrid = view }.Validate();
        Validate(new(grid));
        Check(new UiLightGridView { Grid = grid } == new UiLightGridView(grid) && !default(UiLightGridView).Enabled && !new UiLightGridView().Enabled,
            "An object initializer keeps the default strengths.");
        Throws<ArgumentException>(() => Validate(default(UiLightGridView) with { Grid = grid }));
        Throws<ArgumentException>(() => Validate(new(grid) { Strength = -1 }));
        Throws<ArgumentException>(() => Validate(new(grid) { SteadyStrength = float.PositiveInfinity }));
        Throws<ArgumentException>(() => Validate(new(grid) { Origin = new(float.NaN) }));
        Throws<ArgumentException>(() => Validate(new(grid) { Center = new(0, float.NaN, 0) }));
        Throws<ArgumentException>(() => Validate(new(grid) { Offset = 3 }));
        Throws<ArgumentException>(() => Validate(new(grid) { IndoorColor = new(-1) }));
        Throws<ArgumentException>(() => Validate(new(grid) { SkyColor = new(0, float.NaN, 0) }));
        Throws<ArgumentException>(() => grid.Read(0, Unit, []));
        Throws<ArgumentException>(() => grid.Write(0, Unit, [new(default, 1, default, 0, float.NaN)]));
        Throws<ArgumentException>(() => grid.Write(0, new(default, new(2, 1, 1)), [default, new(default, 1, new(0, float.NaN, 0), 0)]));
        grid.Dispose();
        Check(grid.IsDisposed, "A disposed grid says so.");
        Throws<ObjectDisposedException>(() => Validate(new(grid)));
        Throws<ObjectDisposedException>(() => grid.Fill(0, Unit, default));
    }

    private static bool Inside(UiCellBox3D box, UiCell3D cell) =>
        cell.X >= box.First.X && cell.X < box.First.X + box.Size.X && cell.Y >= box.First.Y && cell.Y < box.First.Y + box.Size.Y &&
        cell.Z >= box.First.Z && cell.Z < box.First.Z + box.Size.Z;

    private static IEnumerable<UiCell3D> Cells(UiCellBox3D box)
    {
        for (int z = 0; z < box.Size.Z; z++)
        for (int y = 0; y < box.Size.Y; y++)
        for (int x = 0; x < box.Size.X; x++)
            yield return new(box.First.X + x, box.First.Y + y, box.First.Z + z);
    }

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
