using System.Numerics;
using Duxel.Core;
using static Duxel.Metal.MetalNative;

namespace Duxel.Metal;

internal sealed unsafe partial class MetalRendererBackend
{
    private void PrepareVectorProgram(int key, string shader)
    {
        if (_vectorStacks.Contains(key)) return;
        Check(dm_vectorProgram(_device, ReadShader(shader), key));
        _vectorStacks.Add(key);
    }

    private void RenderVector(in UiTextureUpdate update, UiGpuVectorScene scene)
    {
        int output = 0;
        VectorSurface(scene, update.Width, update.Height, update.VectorCamera, null, ref output,
            update.TextureId.Value, update.VectorBackground);
    }

    private Dependency VectorSurface(UiGpuVectorScene scene, int width, int height, UiGpuVectorCamera? camera,
        UiGpuVectorFilter? filter, ref int nextOutput, nuint id = 0, UiColor background = default)
    {
        if (width <= 0 || height <= 0 || (long)width*height > 16 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(width), "GPU vector surface exceeds the pixel budget.");
        var scale = UiVectorSurface.VectorSceneScale(scene, width, height, camera);
        var view = UiVectorSurface.VectorSceneView(scene, width, height, camera);
        var full = camera?.FullPixelSize ?? new UiVector2(width, height);
        var pass = new VectorPass
        {
            Width = width, Height = height, Stack = scene.StackCapacity, Background = background.Rgba,
            SourceWidth = scene.Size.X, SourceHeight = scene.Size.Y, Commands = scene.CommandCount,
            TileOffset = scene.TileOffset, Columns = scene.TileColumns, Rows = scene.TileRows,
            Camera = camera is { } c ? new(c.FullPixelSize.X, c.FullPixelSize.Y, c.PixelOrigin.X, c.PixelOrigin.Y) : default,
            Flags = (filter is null ? 0 : 1) | (camera is { Stretch: true } ? 2 : 0),
            Scale = new(scale.X, scale.Y),
            Origin = new((full.X-scene.Size.X*scale.X)*.5f, (full.Y-scene.Size.Y*scale.Y)*.5f),
            Output = id == 0 ? ++nextOutput : 0
        };
        PrepareVectorProgram(pass.Stack, "Vector");
        if (filter is not null)
        {
            var a = new Vector2(filter.Horizontal.X, filter.Horizontal.Y) * scale;
            var b = new Vector2(filter.Vertical.X, filter.Vertical.Y) * scale;
            float maximum = MathF.Max(a.Length(), b.Length());
            if (!float.IsFinite(maximum) || MathF.Ceiling(3*maximum) > 2048)
                throw new ArgumentOutOfRangeException(nameof(filter), "GPU vector blur exceeds the shader kernel capacity.");
            pass.Blur = new(a.X, a.Y, b.X, b.Y);
            pass.Linear = filter.LinearRgb ? 1 : 0;
            PrepareVectorProgram(-2, "Blur");
        }
        int depCount = scene.Filters.Count + scene.Patterns.Count;
        Dependency[] deps = depCount == 0 ? [] : new Dependency[depCount];
        for (int i = 0; i < scene.Filters.Count; i++)
        {
            var child = scene.Filters[i];
            if (UiVectorSurface.FilterSurface(child, scene, view, scale, width, height, camera) is { } s)
                deps[i] = VectorSurface(child.Scene, s.Width, s.Height, s.Camera, child, ref nextOutput);
        }
        for (int i = 0; i < scene.Patterns.Count; i++)
        {
            var child = scene.Patterns[i];
            var s = UiVectorSurface.PatternSurface(child, scale);
            deps[scene.Filters.Count+i] = VectorSurface(child.Scene, s.Width, s.Height, s.Camera, null, ref nextOutput);
        }
        Stroke[] strokes = scene.Strokes.Count == 0 ? [] : new Stroke[scene.Strokes.Count];
        for (int i = 0; i < strokes.Length; i++)
        {
            var path = scene.Strokes[i];
            uint capacity = UiVectorSurface.StrokeCapacity(in path, view, scale);
            if (capacity == 0) continue;
            strokes[i] = new() { Edges = (ulong)pass.StrokeBytes, Count = (uint)path.PrimitiveCount,
                Capacity = capacity, Offset = path.Offset };
            long bytes = checked(pass.StrokeBytes + (long)path.PrimitiveCount * (capacity + 65) * 16);
            if (bytes > 64 * 1024 * 1024)
                throw new InvalidOperationException("GPU stroke geometry exceeds the per-output 64 MiB work budget.");
            pass.StrokeBytes = (int)bytes;
        }
        if (pass.StrokeBytes != 0) PrepareVectorProgram(-1, "Stroke");
        fixed (Vector4* records = scene.Data.Span)
        fixed (Dependency* inputs = deps)
        fixed (Stroke* programs = strokes)
            Check(dm_vector(_device, id, &pass, records, scene.Data.Length, inputs, deps.Length, programs, strokes.Length));
        return new() { Output = (ulong)pass.Output, Width = width, Height = height, Bounds = filter is null ? default : view };
    }
}
