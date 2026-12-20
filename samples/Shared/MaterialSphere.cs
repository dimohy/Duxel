using System.Numerics;
using Duxel.Core;

namespace Duxel.Samples;

// Shared by the file-based preview and the Gallery. Each instance retains its own geometry.
internal sealed class MaterialSphere
{
    private readonly UiMeshGeometry _sphere = Sphere();

    internal void Draw(UiImmediateContext ui, UiRect viewport, Vector3 light, UiMeshShader shader,
        UiMeshMaterial material, float yaw = 0f)
    {
        var eye = new Vector3(0, 0, 3.1f);
        var camera = Matrix4x4.CreateLookAt(eye, Vector3.Zero, Vector3.UnitY)
            * Matrix4x4.CreatePerspectiveFieldOfView(.73f, 1, .1f, 10);
        var view = new UiMeshView(camera, eye, .26f, Vector3.Normalize(light), .96f, Vector3.One, 0, default, 0)
            { PointLight = new(new(1.4f, .2f, -.3f), 2.4f, new(.56f, .75f, 1), .8f) };
        var scene = new UiLayer3D(Matrix4x4.Identity) { Viewport = viewport, DepthScopeId = 1 };
        bool draw = ui.BeginLayer("surface", new(false, 1, default) { Scene3D = scene });
        try
        {
            if (draw)
            {
                var world = Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateRotationX(.22f) * Matrix4x4.CreateRotationZ(-.28f);
                ui.SubmitMaterialMesh(_sphere, view, [new(world, Vector4.One, 1, 1, Shader: shader)], material);
            }
        }
        finally { ui.EndLayer(); }
    }

    private static UiMeshGeometry Sphere()
    {
        const int nx = 128, ny = 64;
        var vertices = new UiMeshVertex[(nx + 1) * (ny + 1)];
        var indices = new uint[nx * ny * 6];
        int index = 0;
        for (int y = 0; y <= ny; y++)
        for (int x = 0; x <= nx; x++)
        {
            float u = (float)x / nx, v = (float)y / ny;
            float a = (u - .5f) * MathF.Tau, b = v * MathF.PI;
            var p = new Vector3(MathF.Sin(a) * MathF.Sin(b), MathF.Cos(b), MathF.Cos(a) * MathF.Sin(b));
            int i = y * (nx + 1) + x;
            vertices[i] = new(p, p, new(u, v), new(255, 255, 255));
            if (x == 0 || y == 0) continue;
            uint right = (uint)i, above = right - nx - 1;
            indices[index++] = above - 1; indices[index++] = right - 1; indices[index++] = right;
            indices[index++] = above - 1; indices[index++] = right; indices[index++] = above;
        }
        return new(vertices, indices);
    }
}
