using System.Numerics;
using Duxel.Core;

/// <summary>A house, street lamps and figures with a light grid, and their picture from the CPU renderer.</summary>
internal static class LightGridVillage
{
    internal const int Width = 840, Height = 600;
    internal static readonly UiColor Background = new(30, 38, 56);

    internal readonly record struct Piece(UiMeshGeometry Mesh, UiMeshInstance[] Instances, Matrix4x4[]? Joints = null);

    // A house with a door towards the viewer and a lamp in it, two street lamps, a ball, and two figures.
    private static readonly Vector3 HouseMin = new(-6, 0, -5), HouseMax = new(1, 3, 1);
    private static readonly (Vector3 Position, Vector3 Color, bool Inside)[] Lamps =
        [(new(-2.5f, 2.4f, -2), new(1, .68f, .38f), true), (new(5.5f, 2.6f, 2), new(1, .72f, .42f), false), (new(-9, 2.6f, 5), new(.9f, .75f, .6f), false)];
    internal static readonly Piece[] Pieces = CreatePieces();

    private static Piece[] CreatePieces()
    {
        static UiMeshInstance Box(Vector3 min, Vector3 max, Vector4 color, float roughness = 1) =>
            new(Matrix4x4.CreateScale((max - min) / 2) * Matrix4x4.CreateTranslation((min + max) / 2), color, roughness);
        Vector4 wall = new(.82f, .74f, .62f, 1), roof = new(.55f, .3f, .24f, 1), post = new(.35f, .36f, .4f, 1);
        var (a, b) = (HouseMin, HouseMax);
        const float w = .5f;
        var glow = Lamps.Select(lamp => new UiMeshInstance(Matrix4x4.CreateScale(.16f) * Matrix4x4.CreateTranslation(lamp.Position),
            new(lamp.Color, 1), Shader: UiMeshShader.Unlit)).ToArray();
        return
        [
            new(MeshSceneTests.Cube, [Box(new(-60, -.5f, -60), new(60, 0, 60), new(.46f, .56f, .38f, 1))]),
            new(MeshSceneTests.Cube,
            [
                Box(a, new(b.X, b.Y, a.Z + w), wall), Box(a, new(a.X + w, b.Y, b.Z), wall), Box(new(b.X - w, 0, a.Z), b, wall),
                Box(new(a.X, 0, b.Z - w), new(-3.5f, b.Y, b.Z), wall), Box(new(-1.5f, 0, b.Z - w), b, wall),
                Box(new(-3.5f, 2.2f, b.Z - w), new(-1.5f, b.Y, b.Z), wall), Box(new(a.X, b.Y, a.Z), new(b.X, b.Y + .5f, b.Z), roof),
                Box(new(5.4f, 0, 1.9f), new(5.6f, 2.4f, 2.1f), post, .5f), Box(new(-9.1f, 0, 4.9f), new(-8.9f, 2.4f, 5.1f), post, .5f),
                Box(new(-5, 0, -4), new(-3.5f, .9f, -3), roof, .4f), Box(new(8, 0, -8), new(11, 1.5f, -5), wall)
            ]),
            new(MeshSceneTests.Ball, [new(Matrix4x4.CreateScale(.8f) * Matrix4x4.CreateTranslation(3, .8f, 3), new(.7f, .3f, .28f, 1), .35f),
                new(Matrix4x4.CreateScale(1, 2, 1) * Matrix4x4.CreateTranslation(20, 1, -12), new(.3f, .5f, .8f, 1), .8f, .5f)]),
            new(MeshSceneTests.Ball, glow),
            new(MeshSceneTests.Column, [new(Matrix4x4.CreateTranslation(-2.6f, 0, 3.2f), new(.3f, .55f, .8f, 1), .7f), new(Matrix4x4.CreateTranslation(-2.2f, 0, -1), Vector4.One, .7f)],
                [Matrix4x4.Identity, Matrix4x4.CreateTranslation(0, -1, 0) * Matrix4x4.CreateRotationZ(.4f) * Matrix4x4.CreateTranslation(0, 1, 0)])
        ];
    }

    /// <summary>The light at a point: zero in a wall, dark and lit by its own lamp in the house, open country around it.</summary>
    private static UiLightCell LightAt(Vector3 p)
    {
        var (a, b) = (HouseMin, HouseMax);
        if (p.Y < 0) return default;
        bool outer = p.X > a.X && p.X < b.X && p.Z > a.Z && p.Z < b.Z && p.Y < b.Y + .5f;
        bool door = p.X > -3.5f && p.X < -1.5f && p.Y < 2.2f && p.Z >= b.Z - .5f;
        bool inside = outer && (door || p.X > a.X + .5f && p.X < b.X - .5f && p.Z > a.Z + .5f && p.Z < b.Z - .5f && p.Y < b.Y);
        if (outer && !inside) return default;
        float toDoor = Vector3.Distance(p, new(-2.5f, 1, b.Z));
        Vector3 light = default, direction = default;
        float sum = 0, steady = 0;
        foreach (var lamp in Lamps)
        {
            float through = lamp.Inside == inside ? 1 : MathF.Exp(-toDoor);
            var to = lamp.Position - p;
            float strength = 2.2f * through / (1 + to.LengthSquared() * .55f);
            light += lamp.Color * strength;
            direction += Vector3.Normalize(to) * strength;
            sum += strength;
            // The hearth of the house burns by day as well.
            if (lamp.Inside) steady += strength;
        }
        return new(light, 1, direction / Math.Max(sum, 1e-6f), inside ? Math.Clamp(.9f - toDoor * .25f, 0, 1) : 1,
            Math.Min(steady, Math.Max(light.X, Math.Max(light.Y, light.Z))));
    }

    internal static UiLightGrid CreateGrid(UiCell3D origin = default)
    {
        var grid = new UiLightGrid(new(.5f, 64, 24, 64), new(2, 48, 12, 48));
        Span<UiCellBox3D> entered = stackalloc UiCellBox3D[3];
        for (int level = 0; level < 2; level++)
        {
            int each = level == 0 ? 1 : 4;
            var place = new UiCell3D(origin.X / each, origin.Y / each, origin.Z / each);
            grid.Follow(level, new(place.X - 3, place.Y + 2, place.Z + 1), entered);
            WriteLight(grid, level, entered[0], place);
        }
        return grid;
    }

    /// <summary>Write the light of the village into a box of cells.</summary>
    internal static void WriteLight(UiLightGrid grid, int level, UiCellBox3D box, UiCell3D origin = default)
    {
        float size = grid.Level(level).CellSize;
        var cells = new UiLightCell[box.Size.X * box.Size.Y * box.Size.Z];
        int i = 0;
        for (int z = 0; z < box.Size.Z; z++)
        for (int y = 0; y < box.Size.Y; y++)
        for (int x = 0; x < box.Size.X; x++)
            cells[i++] = LightAt(new Vector3(box.First.X + x - origin.X + .5f, box.First.Y + y - origin.Y + .5f, box.First.Z + z - origin.Z + .5f) * size);
        grid.Write(level, box, cells);
    }

    internal readonly record struct Moment(string Name, Vector3 Eye, Vector3 Target, float Ambient, float Sun, float Strength, Vector3 Sky,
        bool Point = false, bool Centered = false)
    {
        public UiMeshView View => new(Matrix4x4.CreateLookAt(Eye, Target, Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfView(.9f, (float)Width / Height, .1f, 160),
            Eye, Ambient, new(.5f, 1, .7f), Sun, new(1, .95f, .86f), .012f, new(.12f, .15f, .22f), 12)
        {
            PointLight = Point ? new(new(2, 1.5f, 4), 5, new(.4f, .6f, 1), .8f) : default
        };

        public UiLightGridView Light(UiLightGrid grid, UiCell3D origin = default) => new(grid)
        {
            OriginCell = origin, Strength = Strength, SteadyStrength = Strength == 1 ? 1 : .8f, SkyColor = Sky, IndoorColor = new(.07f, .075f, .09f),
            Center = Centered ? new(-1.7f, 1.1f, .8f) : null
        };
    }

    internal static readonly Moment[] Moments =
    [
        new("noon", new(9, 7, 13), new(-1, .8f, 0), .5f, .75f, 0, Vector3.One),
        new("dusk", new(9, 7, 13), new(-1, .8f, 0), .3f, .3f, .7f, new(1, .92f, .85f), true),
        new("night", new(-13, 5, 11), new(-1, .5f, 1), .12f, .06f, 1, new(.8f, .92f, 1.25f), Centered: true),
        new("house", new(-1.2f, 1.7f, -4.2f), new(-2.8f, 1.1f, 3), .5f, .7f, .1f, Vector3.One),
        new("above", new(-2, 38, 18), new(-1, 0, 0), .12f, .06f, .9f, new(.8f, .92f, 1.25f), Centered: true)
    ];

    internal static void DrawLayer(UiImmediateContext ui, string id, UiRect area, in UiMeshView view, UiLightGridView light, int scope = 1,
        UiMeshMaterial? material = null, UiTextureId? texture = null)
    {
        var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = area, DepthScopeId = scope, LightGrid = light };
        if (!ui.BeginLayer(id, new(false, 1, default) { Scene3D = scene })) throw new InvalidOperationException("Expected a visible layer.");
        try
        {
            foreach (var piece in Pieces)
            {
                if (material != null && piece.Joints == null) ui.SubmitMaterialMesh(piece.Mesh, view, piece.Instances, material);
                else ui.SubmitMesh(piece.Mesh, view, piece.Instances, texture ?? ui.WhiteTextureId, piece.Joints ?? []);
            }
        }
        finally { ui.EndLayer(); }
    }

    internal static byte[] Reference(Moment moment, UiLightGridView light)
    {
        var surface = new UiOffscreenSurface(Width, Height) { LightGrid = light };
        surface.Clear(Background);
        foreach (var piece in Pieces)
            surface.DrawMesh(piece.Mesh, moment.View, piece.Instances, joints: piece.Joints ?? [], parallelRows: true);
        return surface.RgbaPixels.ToArray();
    }
}
