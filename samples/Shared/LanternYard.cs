using System.Numerics;
using Duxel.Core;

namespace Duxel.Samples;

// A yard of blocks with lanterns. A light grid holds the light of the lanterns and the view of the sky. The blocks
// keep the colors of their materials, so the evening changes neither an instance nor a cell.
internal sealed class LanternYard : IDisposable
{
    // Blocks are one unit long, cells half a unit. The yard begins at x = z = -12 and stands on y = 0.
    private const int Blocks = 24, Tall = 7, Half = Blocks / 2;
    // A lantern reaches 14 cells in every direction.
    private const int Reach = 14, Span = 2 * Reach + 1;
    private const int MostLanterns = 24;
    // Nothing lies further behind the middle of the yard.
    private const float Behind = 30;

    // The four outer cells of the grid blend into open country, so the grid begins well below the ground.
    private static readonly UiCell3D Middle = new(0, 8, 0);
    private readonly UiLightGrid _light = new(new(.5f, 64, 32, 64));

    /// <summary>What a lamp sends into the cells around it: the direction towards it and its brightness.</summary>
    private sealed record Lamp(Vector3 Position, Vector3 Color, UiCell3D First, Vector4[] Cells, bool Hearth)
    {
        internal Vector4 At(UiCell3D cell)
        {
            int x = cell.X - First.X, y = cell.Y - First.Y, z = cell.Z - First.Z;
            return (uint)x < Span && (uint)y < Span && (uint)z < Span ? Cells[x + Span * (y + Span * z)] : default;
        }
    }

    // The color of a block, or zero for air.
    private readonly Vector3[] _blocks = new Vector3[Blocks * Tall * Blocks];
    private readonly Vector3[] _ground = new Vector3[Blocks * Blocks];
    private readonly float[] _sky = new float[2 * Blocks * 2 * Tall * 2 * Blocks];
    private readonly List<Lamp> _lamps = [];
    private readonly List<UiMeshInstance> _drawn = [];
    private readonly UiMeshGeometry _cube = Cube();
    private UiMeshInstance[] _instances = [];
    private UiLightCell[] _cells = [];
    private Vector3 _zenith, _horizon;
    private bool _roof = true;

    internal int Lanterns => _lamps.Count - 1;

    internal LanternYard()
    {
        Build();
        LookAtSky();
        _lamps.Add(Shine(new(-4.5f, .6f, -8.4f), new(1.7f, .85f, .36f), hearth: true));
        for (int i = 0; i < 4; i++) _lamps.Add(Shine(Places[i] + Glass, Warm));
        Span<UiCellBox3D> entered = stackalloc UiCellBox3D[3];
        _light.Follow(0, Middle, entered);
        Write(entered[0]);
        Gather();
    }

    private static readonly Vector3 Glass = new(0, 1.35f, 0), Warm = new(1, .62f, .3f);
    private static readonly Vector3[] Places =
        [new(-8.5f, 0, -.5f), new(-1.5f, 0, .5f), new(3.5f, 0, 3.5f), new(-7.5f, 0, 6.5f), new(5.5f, 0, -3.5f),
         new(9.5f, 0, 3.5f), new(-1.5f, 0, 8.5f), new(-10.5f, 0, -10.5f), new(3.5f, 0, -9.5f), new(10.5f, 0, -8.5f), new(8.5f, 0, 10.5f)];

    /// <summary>Place a lantern at the next free spot.</summary>
    internal bool AddLantern()
    {
        foreach (var place in Places)
            if (Find(place) < 0) return Toggle(place);
        return false;
    }

    internal void RemoveLanterns()
    {
        for (int i = _lamps.Count - 1; i >= 0; i--)
            if (!_lamps[i].Hearth) Toggle(_lamps[i].Position - Glass);
    }

    /// <summary>Take away the lantern below the pointer, or place one on the block there.</summary>
    internal bool Click(UiRect viewport, float yaw, float elevation, UiVector2 pointer)
    {
        if (!Matrix4x4.Invert(Camera(viewport, yaw, elevation, out var eye), out var inverse)) return false;
        var far = Vector4.Transform(new Vector4(2 * (pointer.X - viewport.X) / viewport.Width - 1,
            1 - 2 * (pointer.Y - viewport.Y) / viewport.Height, 1, 1), inverse);
        var step = Vector3.Normalize(new Vector3(far.X, far.Y, far.Z) / far.W - eye) * .05f;
        for (var place = eye; Vector3.Distance(place, eye) < eye.Length() + Behind; place += step)
        {
            int lantern = Touch(place);
            if (lantern >= 0) return Toggle(_lamps[lantern].Position - Glass);
            if (!Solid(place + step, _roof)) continue;
            var foot = new Vector3(MathF.Floor(place.X) + .5f, MathF.Floor(place.Y + .01f), MathF.Floor(place.Z) + .5f);
            // Beside a wall or a tree the lantern stands on the block below.
            while (!Solid(foot - new Vector3(0, .5f, 0), _roof)) foot.Y--;
            return Toggle(foot);
        }
        return false;
    }

    // The lantern whose pole or glass is at this place.
    private int Touch(Vector3 place) => _lamps.FindIndex(lamp => !lamp.Hearth && place.Y > lamp.Position.Y - Glass.Y &&
        place.Y < lamp.Position.Y + .25f && MathF.Abs(place.X - lamp.Position.X) < .25f && MathF.Abs(place.Z - lamp.Position.Z) < .25f);

    private int Find(Vector3 foot) => _lamps.FindIndex(lamp => !lamp.Hearth && Vector3.Distance(lamp.Position, foot + Glass) < .9f);

    private bool Toggle(Vector3 foot)
    {
        int found = Find(foot);
        if (found < 0 && (Lanterns == MostLanterns || Solid(foot + Glass) || MathF.Abs(foot.X) > Half || MathF.Abs(foot.Z) > Half)) return false;
        var lamp = found < 0 ? Shine(foot + Glass, Warm) : _lamps[found];
        if (found < 0) _lamps.Add(lamp);
        else _lamps.RemoveAt(found);
        // Only the cells around this lantern change.
        Write(new(lamp.First, new(Span, Span, Span)));
        Gather();
        return true;
    }

    private void Write(UiCellBox3D box)
    {
        int count = box.Size.X * box.Size.Y * box.Size.Z, i = 0;
        if (_cells.Length < count) _cells = new UiLightCell[count];
        for (int z = 0; z < box.Size.Z; z++)
        for (int y = 0; y < box.Size.Y; y++)
        for (int x = 0; x < box.Size.X; x++)
            _cells[i++] = CellAt(new(box.First.X + x, box.First.Y + y, box.First.Z + z));
        _light.Write(0, box, _cells.AsSpan(0, count));
    }

    private UiLightCell CellAt(UiCell3D cell)
    {
        if (Solid(Center(cell))) return default;
        Vector3 light = default, direction = default;
        float total = 0, hearth = 0;
        foreach (var lamp in _lamps)
        {
            var part = lamp.At(cell);
            light += part.W * lamp.Color;
            direction += part.W * new Vector3(part.X, part.Y, part.Z);
            total += part.W;
            if (lamp.Hearth) hearth = part.W * lamp.Color.X;
        }
        int index = Index(cell);
        float sky = index < 0 ? 1 : _sky[index];
        if (total == 0) return new(default, 1, default, sky);
        direction /= total;
        // Between two lamps the mean direction gets short. Both sides of a wall are then lit, but not twice as bright.
        float same = direction.Length(), level = same + (1 - same) * .445f;
        return new(light * level, 1, direction, sky, hearth * level);
    }

    // Walk from cell to cell, so that walls stop the light. A cell that does not see the lamp gets a weak light around the corner.
    private Lamp Shine(Vector3 lamp, Vector3 color, bool hearth = false)
    {
        var middle = new UiCell3D((int)MathF.Floor(lamp.X * 2), (int)MathF.Floor(lamp.Y * 2), (int)MathF.Floor(lamp.Z * 2));
        var first = new UiCell3D(middle.X - Reach, middle.Y - Reach, middle.Z - Reach);
        var cells = new Vector4[Span * Span * Span];
        var seen = new bool[cells.Length];
        var queue = new Queue<(UiCell3D Cell, Vector3 From, float Walked)>();
        queue.Enqueue((middle, lamp, 0));
        while (queue.TryDequeue(out var step))
        {
            int x = step.Cell.X - first.X, y = step.Cell.Y - first.Y, z = step.Cell.Z - first.Z;
            if ((uint)x >= Span || (uint)y >= Span || (uint)z >= Span) continue;
            int index = x + Span * (y + Span * z);
            var place = Center(step.Cell);
            if (seen[index] || Solid(place)) continue;
            seen[index] = true;
            bool direct = Sees(place, lamp);
            float distance = direct ? Vector3.Distance(place, lamp) : step.Walked;
            float fade = 1 - 4 * distance * distance / (Reach * Reach);
            if (fade <= 0) continue;
            var towards = (direct ? lamp : step.From) - place;
            cells[index] = new(towards / MathF.Max(towards.Length(), .01f),
                (direct ? 2.6f : 1.1f) * fade * fade / (1 + .32f * distance * distance));
            foreach (var side in Sides) queue.Enqueue((Next(step.Cell, side), place, distance + .5f));
        }
        return new(lamp, color, first, cells, hearth);
    }

    // The share of the sky that a cell sees, from rays in all directions and softened with the cells next to it.
    private void LookAtSky()
    {
        var rays = new Vector3[12];
        for (int i = 0; i < rays.Length; i++)
        {
            float up = (i + .5f) / rays.Length, along = MathF.Sqrt(1 - up * up);
            var (sin, cos) = MathF.SinCos(i * 2.4f);
            rays[i] = 12 * new Vector3(along * cos, up, along * sin);
        }
        var seen = new float[_sky.Length];
        for (int pass = 0; pass < 2; pass++)
        for (int z = -Blocks; z < Blocks; z++)
        for (int y = 0; y < 2 * Tall; y++)
        for (int x = -Blocks; x < Blocks; x++)
        {
            var cell = new UiCell3D(x, y, z);
            var place = Center(cell);
            if (Solid(place)) continue;
            float sum = 0;
            int count = 0, index = Index(cell);
            if (pass == 0)
            {
                foreach (var ray in rays)
                    if (Sees(place, place + ray)) sum++;
                seen[index] = sum / rays.Length;
                continue;
            }
            foreach (var side in Sides)
            {
                var next = Next(cell, side);
                int other = Index(next);
                if (other < 0 || Solid(Center(next))) continue;
                sum += seen[other];
                count++;
            }
            _sky[index] = count == 0 ? seen[index] : .4f * seen[index] + .6f * sum / count;
        }
    }

    private static readonly UiCell3D[] Sides = [new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];
    private static UiCell3D Next(UiCell3D cell, UiCell3D side) => new(cell.X + side.X, cell.Y + side.Y, cell.Z + side.Z);

    private bool Sees(Vector3 from, Vector3 to)
    {
        var way = to - from;
        float length = way.Length();
        way /= MathF.Max(length, .001f);
        for (float t = .3f; t < length; t += .3f)
        {
            var place = from + t * way;
            if (place.Y > Tall || MathF.Abs(place.X) > Half || MathF.Abs(place.Z) > Half) return true;
            if (Solid(place)) return false;
        }
        return true;
    }

    private bool Solid(Vector3 place, bool roof = true)
    {
        int x = (int)MathF.Floor(place.X) + Half, y = (int)MathF.Floor(place.Y), z = (int)MathF.Floor(place.Z) + Half;
        // The land around the yard is ground, too.
        if (y < 0) return true;
        return (uint)x < Blocks && (uint)z < Blocks && y < Tall && _blocks[Block(x, y, z)] != default && (roof || !IsRoof(x, y, z));
    }

    private static int Block(int x, int y, int z) => x + Blocks * (y + Tall * z);
    private static bool IsRoof(int x, int y, int z) => y >= 3 && x is >= 1 and <= 13 && z is >= 1 and <= 10;
    private static Vector3 Center(UiCell3D cell) => new Vector3(cell.X + .5f, cell.Y + .5f, cell.Z + .5f) * .5f;

    // The place of a cell in the sky values, which cover the yard only.
    private static int Index(UiCell3D cell)
    {
        int x = cell.X + Blocks, y = cell.Y, z = cell.Z + Blocks;
        return (uint)x < 2 * Blocks && (uint)y < 2 * Tall && (uint)z < 2 * Blocks ? x + 2 * Blocks * (y + 2 * Tall * z) : -1;
    }

    internal static Matrix4x4 Camera(UiRect viewport, float yaw, float elevation, out Vector3 eye)
    {
        var target = new Vector3(0, -.8f, 0);
        // Stand further back when the preview is narrow.
        float distance = 37 * MathF.Max(1, 1.6f * viewport.Height / viewport.Width);
        eye = target + Vector3.Transform(new Vector3(0, 0, distance), Matrix4x4.CreateFromYawPitchRoll(yaw, -elevation, 0));
        return Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY) *
            Matrix4x4.CreatePerspectiveFieldOfView(.62f, viewport.Width / viewport.Height, 1, distance + Behind);
    }

    internal void Draw(UiImmediateContext ui, UiRect viewport, float yaw, float elevation, float hour, bool grid, bool shadows, bool roof)
    {
        if (_roof != roof)
        {
            _roof = roof;
            Gather();
        }
        var camera = Camera(viewport, yaw, elevation, out var eye);
        var view = Light(camera, eye, hour, shadows, out var light);
        ui.GetWindowDrawList().AddRectFilledMultiColor(viewport, Color(_zenith), Color(_zenith), Color(_horizon), Color(_horizon));
        var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = viewport, DepthScopeId = 1, LightGrid = grid ? light : default };
        bool draw = ui.BeginLayer("yard", new(false, 1, default) { Scene3D = scene });
        try
        {
            if (draw) ui.SubmitMesh(_cube, view, _instances);
        }
        finally { ui.EndLayer(); }
    }

    // Everything that depends on the hour. None of it touches a cell.
    internal UiMeshView Light(Matrix4x4 camera, Vector3 eye, float hour, bool shadows, out UiLightGridView grid)
    {
        float turn = (hour - 6) / 12 * MathF.PI, height = MathF.Sin(turn);
        float day = Smooth(-.12f, .4f, height), dusk = MathF.Exp(-14 * height * height);
        _horizon = Mix(new(.05f, .07f, .14f), new(.68f, .8f, .88f), day, new(.86f, .5f, .36f), .75f * dusk);
        _zenith = Mix(new(.02f, .03f, .08f), new(.3f, .52f, .76f), day, new(.24f, .22f, .4f), .75f * dusk);

        // The moon replaces the sun at night.
        bool sun = height > 0;
        var towards = Vector3.Normalize(sun ? new(-MathF.Cos(turn), height + .18f, .45f) : new(-.45f, .8f, .5f));
        var color = sun ? Vector3.Lerp(new(1, .96f, .88f), new(1, .5f, .24f), dusk) : new(.55f, .68f, 1);
        float strength = sun ? .72f * Smooth(0, .14f, height) : .1f * Smooth(0, .2f, -height);
        var shadow = Matrix4x4.CreateLookAt(new Vector3(0, 2, 0) + 38 * towards, new(0, 2, 0), Vector3.UnitY) *
            Matrix4x4.CreateOrthographic(38, 38, 1, 76);

        grid = new(_light)
        {
            Center = Center(Middle),
            // The lanterns light up at dusk. The hearth burns all day and flickers.
            Strength = 1 - Smooth(.02f, .3f, height),
            SteadyStrength = (1 - .5f * day) * (1 + .06f * MathF.Sin(hour * 11) + .04f * MathF.Sin(hour * 17)),
            SkyColor = Mix(new(.62f, .78f, 1.4f), Vector3.One, day, new(1.12f, .86f, .92f), .7f * dusk),
            IndoorColor = Vector3.Lerp(new(.07f, .07f, .09f), new(.21f, .2f, .19f), day)
        };
        return new(camera, eye, .2f + .14f * dusk + .34f * day, towards, strength, color, 0, default, 0)
        {
            ShadowMap = shadows ? new(shadow, .85f, .00025f, .028f, 2048) : default
        };
    }

    private static Vector3 Mix(Vector3 night, Vector3 day, float light, Vector3 evening, float share) =>
        Vector3.Lerp(Vector3.Lerp(night, day, light), evening, share);

    private static UiColor Color(Vector3 c) => new((byte)(255 * c.X), (byte)(255 * c.Y), (byte)(255 * c.Z));

    private static float Smooth(float low, float high, float value)
    {
        float t = Math.Clamp((value - low) / (high - low), 0, 1);
        return t * t * (3 - 2 * t);
    }

    // All blocks and lanterns as copies of one cube.
    private void Gather()
    {
        void Box(Vector3 low, Vector3 size, Vector3 color, UiMeshShader shader = UiMeshShader.Lit) => _drawn.Add(new(
            Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(low + size / 2), new(color, 1), .9f, Shader: shader));
        _drawn.Clear();
        Box(new(-Half, -2, -Half), new(Blocks, 1.5f, Blocks), new(.42f, .31f, .22f));
        for (int z = 0; z < Blocks; z++)
        for (int x = 0; x < Blocks; x++)
        {
            Box(new(x - Half, -.5f, z - Half), new(1, .5f, 1), _ground[x + Blocks * z]);
            for (int y = 0; y < Tall; y++)
                if (_blocks[Block(x, y, z)] is var color && color != default && (_roof || !IsRoof(x, y, z)))
                    Box(new(x - Half, y, z - Half), Vector3.One, color);
        }
        foreach (var lamp in _lamps)
        {
            var place = lamp.Position;
            if (lamp.Hearth)
            {
                Box(place - new Vector3(.3f, .6f, .1f), new(.6f, .5f, .2f), new(1, .56f, .22f), UiMeshShader.Unlit);
                continue;
            }
            Box(place - new Vector3(.07f, 1.35f, .07f), new(.14f, 1.2f, .14f), new(.2f, .17f, .16f));
            Box(place - new Vector3(.15f), new(.3f), new(1, .84f, .56f), UiMeshShader.Unlit);
            Box(place + new Vector3(-.2f, .15f, -.2f), new(.4f, .08f, .4f), new(.2f, .17f, .16f));
        }
        _instances = [.. _drawn];
    }

    private void Build()
    {
        Vector3 grass = new(.36f, .5f, .27f), stone = new(.56f, .55f, .54f), path = new(.63f, .57f, .47f), plaster = new(.84f, .77f, .64f);
        Vector3 timber = new(.45f, .3f, .2f), roof = new(.56f, .27f, .21f), leaves = new(.3f, .5f, .25f), trunk = new(.38f, .27f, .19f);
        // Neighbors differ a little, so that single blocks stay visible.
        static Vector3 Vary(Vector3 color, int x, int y, int z)
        {
            uint n = (uint)(x * 73 + y * 179 + z * 283) * 2654435761u;
            return color * (.93f + .14f * (n >> 24) / 255);
        }
        void Fill(int x0, int y0, int z0, int x1, int y1, int z1, Vector3 color)
        {
            for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                _blocks[Block(x, y, z)] = color == default ? default : Vary(color, x, y, z);
        }
        void Pave(int x0, int z0, int x1, int z1)
        {
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                _ground[x + Blocks * z] = Vary(path, x, 1, z);
        }
        for (int i = 0; i < _ground.Length; i++) _ground[i] = Vary(grass, i % Blocks, 0, i / Blocks);

        // The house: walls, room, door, windows, hearth, roof and chimney.
        Fill(2, 0, 2, 12, 2, 9, plaster);
        Fill(3, 0, 3, 11, 2, 8, default);
        foreach (var (x, z) in new[] { (2, 2), (12, 2), (2, 9), (12, 9) }) Fill(x, 0, z, x, 2, z, timber);
        Fill(6, 0, 9, 7, 1, 9, default);
        Fill(4, 1, 9, 4, 1, 9, default);
        Fill(9, 1, 9, 10, 1, 9, default);
        Fill(12, 1, 5, 12, 1, 6, default);
        Fill(6, 0, 3, 6, 2, 3, stone);
        Fill(8, 0, 3, 8, 2, 3, stone);
        Fill(1, 3, 1, 13, 3, 10, roof);
        Fill(2, 4, 3, 12, 4, 8, roof);
        Fill(3, 5, 5, 11, 5, 6, roof);
        Fill(10, 4, 3, 10, 6, 3, stone);
        Pave(3, 3, 11, 8);

        // The path, a garden wall with a gate and a well.
        Pave(6, 9, 7, 14);
        Pave(8, 13, 19, 14);
        Fill(20, 0, 4, 20, 1, 21, stone);
        Fill(20, 0, 13, 20, 1, 14, default);
        Fill(20, 2, 12, 20, 2, 12, stone);
        Fill(20, 2, 15, 20, 2, 15, stone);
        Pave(20, 13, 23, 14);
        Fill(13, 0, 16, 15, 0, 18, stone);
        Fill(14, 0, 17, 14, 0, 17, default);
        _ground[14 + Blocks * 17] = new(.16f, .34f, .46f);

        foreach (var (x, z, tall) in new[] { (16, 4, 3), (3, 19, 3), (22, 9, 2) })
        {
            Fill(x - 1, tall, z - 1, x + 1, tall + 2, z + 1, leaves);
            Fill(x, tall + 3, z, x, tall + 3, z, leaves);
            Fill(x - 1, tall + 2, z - 1, x - 1, tall + 2, z - 1, default);
            Fill(x + 1, tall + 2, z + 1, x + 1, tall + 2, z + 1, default);
            Fill(x, 0, z, x, tall, z, trunk);
        }
    }

    private static UiMeshGeometry Cube()
    {
        var vertices = new List<UiMeshVertex>();
        var indices = new List<uint>();
        foreach (var normal in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
        {
            var right = normal.Y == 0 ? Vector3.Cross(Vector3.UnitY, normal) : Vector3.UnitX;
            var up = Vector3.Cross(normal, right);
            uint first = (uint)vertices.Count;
            foreach (var (u, v) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                vertices.Add(new(.5f * (normal + u * right + v * up), normal, new(.5f + .5f * u, .5f - .5f * v), new(255, 255, 255)));
            indices.AddRange([first, first + 1, first + 2, first + 2, first + 3, first]);
        }
        return new(vertices.ToArray(), indices.ToArray());
    }

    public void Dispose() => _light.Dispose();
}
