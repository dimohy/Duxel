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
    private readonly bool _prepareMeshes = Environment.GetEnvironmentVariable("DUXEL_METAL_PREPARE_MESHES") != "0";
    private readonly bool _solidMeshes = Environment.GetEnvironmentVariable("DUXEL_METAL_SOLID_MESHES") != "0";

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
        if (lighting) shader += 4;
        string name = shader switch
        {
            1 => "Mesh", 2 => "MeshMaps", 3 => "MeshTsnc16", 4 => "MeshTsnc32",
            5 => "MeshLight", 6 => "MeshMapsLight", 7 => "MeshTsnc16Light", _ => "MeshTsnc32Light"
        };
        MeshFunction(shader,name);
        return shader;
    }

    private static int MeshEnd(ReadOnlySpan<UiDrawCommand> commands, int start, UiMeshBatch mesh)
    {
        ref readonly var first = ref commands[start];
        int end = start + 1;
        while (end < commands.Length && commands[end].UserData is UiMeshBatch next
            && commands[end].ClipRect == first.ClipRect && commands[end].Translation == first.Translation
            && (ReferenceEquals(mesh.SharedView, next.SharedView) || mesh.SharedView.Holds(next.SharedView.Value)))
            end++;
        return end;
    }

    // A clip or texture change may leave an empty command before the first
    // mesh marker. Match the presentation loop, including transparent draws.
    private static int MeshStart(ReadOnlySpan<UiDrawCommand> commands)
    {
        int start = 0;
        while (start < commands.Length && (commands[start].ElementCount == 0 || commands[start].Opacity <= 0)) start++;
        return start;
    }

    private static bool IsMeshLayer(UiDrawList list)
    {
        if (list.Scene3D is not { WriteDepth: true, Viewport: not null, WidgetTransform: null }
            || list.GetCommandFeatures() != UiDrawCommandFeatures.Mesh) return false;
        var commands = list.Commands.AsSpan();
        int start = MeshStart(commands);
        if (start == commands.Length) return false;
        ref readonly var first = ref commands[start];
        return first.UserData is UiMeshBatch mesh && first.ClipRect.Width > 0 && first.ClipRect.Height > 0 &&
            MeshEnd(commands, start, mesh) == commands.Length;
    }

    // Consecutive parts of one view (e.g. shadowed, distant and transparent
    // objects) must test against the same depth samples. A post effect has
    // private depth. A second shadow pass or light upload would end encoding.
    private static int CameraEnd(IReadOnlyList<UiDrawList> lists, int start)
    {
        var scene = lists[start].Scene3D!.Value;
        var commands = lists[start].Commands.AsSpan();
        ref readonly var first = ref commands[MeshStart(commands)];
        var view = ((UiMeshBatch)first.UserData!).View;
        int end = start + 1;
        if (view.PostEffects.Enabled) return end;
        while (end < lists.Count)
        {
            var list = lists[end];
            if (list.Scene3D is not { } next || next.DepthScopeId != scene.DepthScopeId ||
                next.Viewport != scene.Viewport || next.LightGrid.Grid is not null || !IsMeshLayer(list)) break;
            var other = list.Commands.AsSpan();
            ref readonly var command = ref other[MeshStart(other)];
            var camera = ((UiMeshBatch)command.UserData!).View;
            if (command.ClipRect != first.ClipRect || command.Translation != first.Translation ||
                camera.PostEffects.Enabled || camera.ShadowMap.Enabled || camera.ViewProjection != view.ViewProjection) break;
            end++;
        }
        return end;
    }

    // One main view and one additional colour image. Keep the ranges for
    // both encoding and compositing so each layer is inspected only once.
    internal const int CameraCapacity = 2;
    internal readonly record struct CameraRange(int Start, int End, UiRect Viewport, UiRect Clip);

    internal static int PlanCameras(IReadOnlyList<UiDrawList> lists, Span<CameraRange> cameras)
    {
        int count = 0;
        for (int i = 0; i < lists.Count; i++)
        {
            var list = lists[i];
            var features = list.GetCommandFeatures();
            if (features == UiDrawCommandFeatures.None && list.Scene3D is not { WriteDepth: true }) continue;
            if (count >= Math.Min(cameras.Length, CameraCapacity) || !IsMeshLayer(list)) return 0;
            var commands = list.Commands.AsSpan();
            ref readonly var first = ref commands[MeshStart(commands)];
            int end = CameraEnd(lists, i);
            cameras[count++] = new(i, end, list.Scene3D!.Value.Viewport!.Value, TranslateClip(first.ClipRect, first.Translation));
            i = end - 1;
        }
        return count;
    }

    private void PrepareMeshes(IReadOnlyList<UiDrawList> lists, ReadOnlySpan<CameraRange> cameras, UiRect bounds, int width, int height)
    {
        float sx = width / bounds.Width, sy = height / bounds.Height;
        for (int i = 0; i < cameras.Length; i++)
        {
            ref readonly var camera = ref cameras[i];
            DrawCamera(lists, camera.Start, camera.End, default, i + 1, camera.Viewport.Width * sx, camera.Viewport.Height * sy);
        }
    }

    private void DrawCamera(IReadOnlyList<UiDrawList> lists, int start, int end, UiRect clip,
        int slot = 0, float width = 0, float height = 0)
    {
        for (int i = start; i < end; i++)
        {
            var commands = lists[i].Commands.AsSpan();
            DrawMeshes(commands[MeshStart(commands)..], clip, lists[i].Scene3D!.Value.LightGrid,
                slot, width, height, i != start, i == end - 1);
        }
    }

    private void DrawMeshes(ReadOnlySpan<UiDrawCommand> commands, UiRect clip, in UiLightGridView light,
        int slot = 0, float pixelWidth = 0, float pixelHeight = 0, bool continuation = false, bool last = true)
    {
        MeshFunction(0,"MeshVertex");
        MeshFunction(9,"PostVertex");
        var header = new MeshHeader { View = ((UiMeshBatch)commands[0].UserData!).View, ShadowSlot = 4 };
        bool copy = slot != 0 && !header.View.PostEffects.Enabled;
        if (copy) MeshFunction(14,"PostCopy");
        else MeshFunction(10,"PostFragment");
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
            MeshFunction(13,"ShadowSolid");
        }
        else header.View = header.View with { ShadowMap = default };
        if (sizeof(MeshHeader) != 496 || sizeof(MeshRecord) != 80 || sizeof(UiMeshInstance) != 96 || sizeof(UiMeshVertex) != 56)
            throw new InvalidOperationException("Invalid Metal mesh layout.");
        // Only the CPU reads batch records. Write the actual shader inputs
        // straight into the frame's shared Metal buffer while we own its page.
        Reserve(checked(batches * sizeof(MeshRecord)));
        int bytes = checked(sizeof(MeshHeader) + instanceBytes + jointBytes + weightBytes);
        Check(dm_reserveMesh(_device, bytes, out var storage));
        fixed (byte* records = _scratch)
        {
            var buffer = storage.Data;
            *(MeshHeader*)buffer = header;
            var batch = (MeshRecord*)records;
            int instance = sizeof(MeshHeader);
            int joint = instance+instanceBytes;
            int weight = joint+jointBytes;
            foreach (ref readonly var cmd in commands)
            {
                if (cmd.Opacity <= 0) continue;
                var mesh = (UiMeshBatch)cmd.UserData!;
                var material = mesh.Material;
                var decoder = material?.Decoder;
                bool solid = slot != 0 && _solidMeshes && cmd.Opacity == 1 && mesh.IsSolid(
                    cmd.TextureId == default || cmd.TextureId == _whiteTexture || decoder != null || _opaqueTextures.Contains(cmd.TextureId));
                *batch++ = new()
                {
                    Texture = cmd.TextureId.Value, Second = material?.Second.Value ?? 0,
                    Third = material?.Third.Value ?? 0, Fourth = material?.Fourth.Value ?? 0,
                    Model = Model(mesh.Geometry), Program = Material(mesh,grid != 0), Solid = solid ? 1 : 0,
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
            Check(dm_mesh(_device,clip,in storage,(MeshRecord*)records,batches,shadow,grid,header.View.PostEffects.RenderScale,
                slot,pixelWidth,pixelHeight,continuation ? 1 : 0,last ? 1 : 0,copy ? 14 : 10,out int pixels));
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
        internal int Solid, Reserved;
    }
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dm_meshProgram(nint device, int key, string source);
    [LibraryImport(Library)] internal static partial int dm_model(nint device, int id, UiMeshVertex* vertices, int count, uint* indices, int elements);
    [LibraryImport(Library)] internal static partial int dm_grid(nint device, int id, int w, int h, int d, int farW, int farH, int farD);
    [LibraryImport(Library)] internal static partial int dm_lightCells(nint device, int id, int level, int x, int y, int z,
        int w, int h, int d, byte* pixels);
    [StructLayout(LayoutKind.Sequential)]
    internal struct MeshStorage
    {
        internal byte* Data;
        internal nuint Page, Offset;
    }
    [LibraryImport(Library)] internal static partial int dm_reserveMesh(nint device, int length, out MeshStorage storage);
    [LibraryImport(Library)] internal static partial int dm_mesh(nint device, UiRect clip, in MeshStorage storage, MeshRecord* records,
        int count, int shadow, int light, float renderScale, int slot, float pixelWidth, float pixelHeight,
        int continuation, int last, int post, out int pixels);
    [LibraryImport(Library)] internal static partial int dm_compositeMesh(nint device, UiRect viewport, UiRect clip, int slot);
    [LibraryImport(Library)] internal static partial void dm_meshRelease(nint device, int key);
}
