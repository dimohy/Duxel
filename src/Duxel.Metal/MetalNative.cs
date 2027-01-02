using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Duxel.Core;

namespace Duxel.Metal;

[SupportedOSPlatform("macos")]
internal static unsafe partial class MetalNative
{
    internal enum SurfaceMode { Direct, Mailbox, Retained, DirectLowLatency }
    internal const string Library = "libDuxelMac.dylib";
    [StructLayout(LayoutKind.Sequential)]
    internal struct Stats
    {
        internal double GpuUs, PresentedInterval;
        internal ulong Uploaded, Presented;
        internal int Draws, Samples;
        internal ulong Queued;
        internal double QueueTime, QueueInterval, PresentedTime, DisplayLatency;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct Draw(in UiDrawCommand cmd, UiRect clip)
    {
        internal readonly UiRect Clip = clip;
        internal readonly UiVector2 Shift = cmd.Translation;
        internal readonly float Opacity = cmd.Opacity;
        internal readonly uint Flags = (cmd.TintFromTextureAlpha ? 2u : 0u) | (cmd.IsBackdropComposite ? 8u : 0u);
        internal readonly nuint Texture = cmd.TextureId.Value;
        internal readonly nuint Secondary = cmd.SecondaryTextureId?.Value ?? 0;
        internal readonly uint Kind = (uint)cmd.Kind, Variant = cmd.VertexOffset, Offset = cmd.IndexOffset, Count = cmd.ElementCount;
        internal readonly uint Instances = cmd.PrimitiveInstanceCount, Mask = cmd.CircleCutoutIndexPlusOne;
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint dm_create(nint layer, string shaders, int frames, nuint white, nuint font, int nearest,
        int profile, out int features, byte* message, int capacity);
    [LibraryImport(Library)] internal static partial void dm_dispose(nint device);
    [LibraryImport(Library)] internal static partial void dm_error(nint device, byte* message, int capacity);
    [LibraryImport(Library)] internal static partial int dm_current(nint device, int width, int height, out Stats stats);
    [LibraryImport(Library)] internal static partial int dm_highlight(nint device, UiRect* areas, int count);
    [LibraryImport(Library)] internal static partial int dm_begin(nint device, int vsync, int samples, SurfaceMode mode, double acquireAt, out int width, out int height);
    [LibraryImport(Library)] internal static partial void dm_abort(nint device);
    [LibraryImport(Library)] internal static partial int dm_texture(nint device, nuint id, int kind, int format, int width,
        int height, int x, int y, int w, int h, byte* pixels, int bytes, int flags);
    [LibraryImport(Library)] internal static partial int dm_target_regions(nint device, nuint target, UiRect bounds,
        int width, int height, uint color, int preserveSamples, UiRect* areas, int count);
    [LibraryImport(Library)] internal static partial int dm_load_canvas(nint device);
    [LibraryImport(Library)] internal static partial int dm_repair(nint device);
    [LibraryImport(Library)] internal static partial int dm_layer(nint device, UiRect viewport, Matrix4x4* matrix,
        UiDrawVertex* vertices, int nv, uint* indices, int ni, UiRectFilledPrimitive* rects, int nr,
        UiCircleFilledPrimitive* circles, int nc, int depth, int scope);
    [LibraryImport(Library)] internal static partial int dm_draw(nint device, Draw* draws, int count);
    [LibraryImport(Library)] internal static partial int dm_theme(nint device, nuint capture, nuint reveal);
    [LibraryImport(Library)] internal static partial int dm_brush(nint device, int key, nuint id, int width, int height, Vector4* values);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dm_filterProgram(nint device, int key, string shader);
    [LibraryImport(Library)]
    internal static partial int dm_filter(nint device, int key, UiRect clip, UiRect bounds, float margin, float opacity,
        int snapshot, int levels, Vector4* parameters, int count, int reserveWidth, int reserveHeight, int reserveLevels);
    [LibraryImport(Library)] internal static partial int dm_end(nint device, byte* rgba, int bytes, out Stats stats);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dm_vectorProgram(nint device, string shader, int stack);
    [StructLayout(LayoutKind.Sequential)]
    internal struct VectorPass
    {
        internal Vector4 Camera, Blur;
        internal UiVector2 Scale, Origin;
        internal int Width, Height, Commands, TileOffset, Columns, Rows, Flags, Stack;
        internal float SourceWidth, SourceHeight;
        internal uint Background;
        internal int Linear, StrokeBytes, Output;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Dependency
    {
        internal ulong Output;
        internal int Width, Height;
        internal UiRect Bounds;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Stroke
    {
        internal ulong Edges;
        internal uint Capacity, Count;
        internal int Offset, Reserved0, Reserved1, Reserved2;
    }
    [LibraryImport(Library)] internal static partial int dm_vector(nint device, nuint id, VectorPass* pass,
        Vector4* scene, int length, Dependency* dependencies, int dependencyCount, Stroke* strokes, int strokeCount);
}
