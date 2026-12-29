using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Duxel.Core;
using static Duxel.Metal.MetalNative;

namespace Duxel.Metal;

internal sealed unsafe partial class MetalRendererBackend
{
    private sealed class Resident(int key)
    {
        internal readonly int Key = key;
        internal long Revision, LastUsed;
    }

    private readonly Dictionary<UiMeshGeometry, Resident> _models = new();
    private readonly Dictionary<UiLightGrid, Resident> _lights = new();
    private readonly List<UiLightRegion> _regions = [];
    private readonly HashSet<int> _meshPrograms = [];
    private int _modelKey, _meshDraws, _shadowDraws, _meshInstances, _meshPost;
    private long _meshTriangles, _colorPixels, _now, _lastTrim;
    private ulong _geometryBytes, _instanceBytes, _lightBytes;
    private byte[] _scratch = [];

    private void BeginMeshes()
    {
        _meshDraws = _shadowDraws = _meshInstances = _meshPost = 0;
        _meshTriangles = _colorPixels = 0;
        _geometryBytes = _instanceBytes = _lightBytes = 0;
        _now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(_lastTrim,_now).TotalSeconds < 1) return;
        _lastTrim = _now;
        foreach (var (geometry, resident) in _models)
            if (geometry.Replaced || Stopwatch.GetElapsedTime(resident.LastUsed,_now).TotalSeconds > 30)
            {
                dm_meshRelease(_device, resident.Key);
                _models.Remove(geometry);
            }
        foreach (var (grid, resident) in _lights)
            if (Stopwatch.GetElapsedTime(resident.LastUsed,_now).TotalSeconds > 30)
            {
                dm_meshRelease(_device, resident.Key);
                _lights.Remove(grid);
            }
    }

    private int Model(UiMeshGeometry geometry)
    {
        if (!_models.TryGetValue(geometry, out var model))
        {
            model = new(++_modelKey);
            fixed (UiMeshVertex* vertices = geometry.Vertices)
            fixed (uint* indices = geometry.Indices)
                Check(dm_model(_device, model.Key, vertices, geometry.Vertices.Length, indices, geometry.Indices.Length));
            _models.Add(geometry,model);
            _geometryBytes += (ulong)geometry.Vertices.Length*(ulong)sizeof(UiMeshVertex)+(ulong)geometry.Indices.Length*4;
        }
        model.LastUsed = _now;
        return model.Key;
    }

    private void Reserve(int bytes)
    {
        if (_scratch.Length < bytes) _scratch = GC.AllocateUninitializedArray<byte>(Math.Max(bytes,65536));
    }

    private int UploadLights(in UiLightGridView light, ref MeshHeader header)
    {
        var grid = light.Grid;
        if (grid is null) return 0;
        lock (grid.Sync)
        {
            if (!_lights.TryGetValue(grid, out var volume))
            {
                volume = new(++_modelKey);
                var near = grid.Level(0);
                var far = grid.LevelCount > 1 ? grid.Level(1) : default;
                Check(dm_grid(_device, volume.Key, near.Width, near.Height, near.Depth, far.Width, far.Height, far.Depth));
                _lights.Add(grid,volume);
            }
            volume.LastUsed = _now;
            _regions.Clear();
            var revision = grid.Collect(volume.Revision,_regions);
            foreach (var region in _regions)
            {
                int layers = Math.Max(1, 32768 / (region.Width*region.Height));
                for (int z = 0; z < region.Depth; z += layers)
                {
                    var part = region with { Z = region.Z + z, Depth = Math.Min(layers,region.Depth-z) };
                    int cells = part.Cells;
                    Reserve(checked(cells*14));
                    fixed (byte* buffer = _scratch)
                    {
                        grid.CopyLight(part,new(buffer,cells));
                        grid.CopySides(part,new(buffer+cells*8,cells));
                        grid.CopySteady(part,new(buffer+cells*12,cells));
                        Check(dm_lightCells(_device, volume.Key, part.Level, part.X, part.Y, part.Z,
                            part.Width, part.Height, part.Depth, buffer));
                    }
                    _lightBytes += (ulong)cells*14;
                }
            }
            volume.Revision = revision;
            header.Lights = grid.Pack(light,grid.Place);
            header.Near1 = 1;
            header.Near2 = 2;
            header.Far0 = 3;
            header.Far1 = 4;
            header.Far2 = 5;
            return volume.Key;
        }
    }

    private void MeshFunction(int key, string name)
    {
        if (_meshPrograms.Contains(key)) return;
        Check(dm_meshProgram(_device,key,ReadShader(name)));
        _meshPrograms.Add(key);
    }

    private int Material(UiMeshBatch batch, bool lighting)
    {
        int shader = (batch.Material?.Decoder?.Width) switch
        {
            16 => 3, 32 => 4, null => batch.Material is null ? 1 : 2,
            _ => throw new NotSupportedException("Unsupported TSNC decoder width.")
        };
        string name = shader switch { 1 => "Mesh", 2 => "MeshMaps", 3 => "MeshTsnc16", _ => "MeshTsnc32" };
        if (lighting) { shader += 4; name += "Light"; }
        MeshFunction(shader,name);
        return shader;
    }

    private void DrawMeshes(ReadOnlySpan<UiDrawCommand> commands, UiRect clip, in UiLightGridView light)
    {
        MeshFunction(0,"MeshVertex");
        MeshFunction(9,"PostVertex");
        MeshFunction(10,"PostFragment");
        var header = new MeshHeader { View = ((UiMeshBatch)commands[0].UserData!).View, ShadowSlot = 4 };
        int grid = UploadLights(light,ref header);
        int batches = 0, instanceBytes = 0, jointBytes = 0, weightBytes = 0, shadow = 0;
        foreach (ref readonly var cmd in commands)
        {
            if (cmd.Opacity <= 0) continue;
            var mesh = (UiMeshBatch)cmd.UserData!;
            batches++;
            instanceBytes = checked(instanceBytes+mesh.Instances.Length*sizeof(UiMeshInstance));
            jointBytes = checked(jointBytes+mesh.Joints.Length*sizeof(Matrix4x4));
            weightBytes = checked(weightBytes+(mesh.Material?.Decoder?.ModelBytes ?? 0));
            if (mesh.ShadowStart < mesh.Instances.Length && header.View.ShadowMap.Enabled)
                shadow = header.View.ShadowMap.Resolution;
        }
        if (shadow > 0)
        {
            MeshFunction(11,"ShadowVertex");
            MeshFunction(12,"ShadowFragment");
        }
        else header.View = header.View with { ShadowMap = default };
        if (sizeof(MeshHeader) != 496 || sizeof(UiMeshInstance) != 96 || sizeof(UiMeshVertex) != 56)
            throw new InvalidOperationException("Invalid Metal mesh layout.");
        int bytes = checked(sizeof(MeshHeader)+batches*sizeof(MeshRecord)+instanceBytes+jointBytes+weightBytes);
        Reserve(bytes);
        fixed (byte* buffer = _scratch)
        {
            *(MeshHeader*)buffer = header;
            var batch = (MeshRecord*)(buffer+sizeof(MeshHeader));
            int instance = sizeof(MeshHeader)+batches*sizeof(MeshRecord);
            int joint = instance+instanceBytes;
            int weight = joint+jointBytes;
            foreach (ref readonly var cmd in commands)
            {
                if (cmd.Opacity <= 0) continue;
                var mesh = (UiMeshBatch)cmd.UserData!;
                var material = mesh.Material;
                var decoder = material?.Decoder;
                *batch++ = new()
                {
                    Texture = cmd.TextureId.Value, Second = material?.Second.Value ?? 0,
                    Third = material?.Third.Value ?? 0, Fourth = material?.Fourth.Value ?? 0,
                    Model = Model(mesh.Geometry), Program = Material(mesh,grid != 0),
                    CameraCount = mesh.CameraCount, ShadowStart = mesh.ShadowStart, InstanceCount = mesh.Instances.Length,
                    Instances = instance, Joints = joint, Weights = decoder is null ? 0 : weight,
                    Mode = decoder?.Activation ?? (material?.Fourth.Value > 0 ? 1 : 0), Opacity = cmd.Opacity
                };
                mesh.Instances.CopyTo(new Span<UiMeshInstance>(buffer+instance,mesh.Instances.Length));
                mesh.Joints.CopyTo(new Span<Matrix4x4>(buffer+joint,mesh.Joints.Length));
                instance += mesh.Instances.Length*sizeof(UiMeshInstance);
                joint += mesh.Joints.Length*sizeof(Matrix4x4);
                if (decoder is not null)
                {
                    decoder.Weights.CopyTo(new Span<float>(buffer+weight,decoder.Weights.Length));
                    weight += decoder.ModelBytes;
                }
                if (mesh.CameraCount != 0) _meshDraws++;
                if (shadow != 0 && mesh.ShadowStart < mesh.Instances.Length) _shadowDraws++;
                _meshInstances += mesh.CameraCount;
                _meshTriangles += (long)(mesh.Geometry.Indices.Length/3)*mesh.CameraCount;
            }
            Check(dm_mesh(_device,clip,buffer,bytes,batches,shadow,grid,header.View.PostEffects.RenderScale,out int pixels));
            _colorPixels += pixels;
            if (header.View.PostEffects.Enabled) _meshPost++;
        }
        _instanceBytes += (ulong)(instanceBytes+jointBytes);
    }
}

internal static unsafe partial class MetalNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct MeshHeader
    {
        internal UiMeshView View;
        internal uint Reserved, ShadowSlot, PostSlot;
        internal UiLightGridData Lights;
        internal uint Near0, Near1, Near2, Near3, Far0, Far1, Far2, Far3;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct MeshRecord
    {
        internal nuint Texture, Second, Third, Fourth;
        internal int Model, Program, CameraCount, ShadowStart, InstanceCount;
        internal int Instances, Joints, Weights, Mode;
        internal float Opacity;
        internal int Reserved0, Reserved1;
    }
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dm_meshProgram(nint device, int key, string source);
    [LibraryImport(Library)] internal static partial int dm_model(nint device, int id, UiMeshVertex* vertices, int count, uint* indices, int elements);
    [LibraryImport(Library)] internal static partial int dm_grid(nint device, int id, int w, int h, int d, int farW, int farH, int farD);
    [LibraryImport(Library)] internal static partial int dm_lightCells(nint device, int id, int level, int x, int y, int z,
        int w, int h, int d, byte* pixels);
    [LibraryImport(Library)] internal static partial int dm_mesh(nint device, UiRect clip, byte* data, int length,
        int count, int shadow, int light, float renderScale, out int pixels);
    [LibraryImport(Library)] internal static partial void dm_meshRelease(nint device, int key);
}
