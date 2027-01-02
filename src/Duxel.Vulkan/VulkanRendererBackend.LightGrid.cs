using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    // The light of the near and the far level, then the directions with the sky, then the steady part of the light.
    private const int LightVolumes = 6;
    private static readonly Format[] LightFormats = [Format.R16G16B16A16Sfloat, Format.R8G8B8A8Snorm, Format.R16Sfloat];
    private const int LightCellBytes = sizeof(ulong) + sizeof(uint) + sizeof(ushort);

    private sealed class ResidentLight
    {
        public readonly TextureResource[] Volumes = new TextureResource[LightVolumes];
        public UiLightGridPlace Place;
        public long Revision, Frame, LastUse;
    }

    // mesh_view.glsl reads these constants behind a MeshHeader.
    [StructLayout(LayoutKind.Sequential)]
    private struct LightHeader
    {
        public UiLightGridData Data;
        public LightSlots Near, Far;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct LightSlots(ResidentLight light, int level)
    {
        public readonly uint Light = light.Volumes[level].SlotIndex, Sides = light.Volumes[2 + level].SlotIndex,
            Steady = light.Volumes[4 + level].SlotIndex, Reserved;
    }

    private readonly record struct LightCopy(Image Target, bool Discard, Buffer Source, int First, int Count);

    private readonly Dictionary<UiLightGrid, ResidentLight> _lightGrids = [];
    private readonly List<(UiLightGridView View, LightHeader Header)> _lightViews = [];
    private readonly List<UiLightRegion> _lightRegions = [];
    private readonly List<LightCopy> _lightCopies = [];
    private readonly List<BufferImageCopy> _lightBoxes = [];
    private ulong _lightUploadBytes;
    private bool _lightPending;

    private void ResetLightGrids(long previousFrame)
    {
        // A frame that failed before its submission took its copies along.
        if (_lightPending)
            foreach (var light in _lightGrids.Values) light.Revision = 0;
        _lightPending = false;
        _lightUploadBytes = 0;
        _lightViews.Clear();
        _lightCopies.Clear();
        _lightBoxes.Clear();
        foreach (var (grid, light) in _lightGrids)
        {
            // An app may dispose a grid while a frame that names it still waits.
            if (light.LastUse >= previousFrame || !grid.IsDisposed && _meshTime - light.LastUse <= MeshIdleMilliseconds) continue;
            _lightGrids.Remove(grid);
            RecordRetirement(grid);
            foreach (var volume in light.Volumes)
                if (volume.Image.Handle != 0)
                    _frames[_frameIndex % _frames.Length].PendingTextureDestroys.Add(new(volume, _frameIndex + _frames.Length, LightVolume: true));
        }
    }

    /// <summary>Returns the constants of a layer, or -1 without a grid. The first use in a frame copies the changed cells.</summary>
    private int PrepareLightGrid(in UiLightGridView view)
    {
        if (view.Grid is not { } grid) return -1;
        for (int i = _lightViews.Count - 1; i >= 0; i--)
            if (_lightViews[i].View == view) return i;
        if (!_lightGrids.TryGetValue(grid, out var light)) _lightGrids.Add(grid, light = CreateLightVolumes(grid));
        if (light.Frame != _meshFrameId) UpdateLightVolumes(grid, light);
        light.Frame = _meshFrameId;
        light.LastUse = _meshTime;
        _lightViews.Add((view, new()
        {
            Data = grid.Pack(view, light.Place),
            Near = new(light, 0),
            Far = new(light, grid.LevelCount - 1)
        }));
        return _lightViews.Count - 1;
    }

    private ResidentLight CreateLightVolumes(UiLightGrid grid)
    {
        var light = new ResidentLight();
        try
        {
            for (int i = 0; i < LightVolumes; i++)
            {
                int level = i & 1;
                if (level >= grid.LevelCount) continue;
                var shape = grid.Level(level);
                var format = LightFormats[i >> 1];
                var bytes = CreateBoundImage(shape.Width, shape.Height, format, ImageTiling.Optimal,
                    ImageUsageFlags.TransferDstBit | ImageUsageFlags.SampledBit, MemoryPropertyFlags.DeviceLocalBit,
                    SampleCountFlags.Count1Bit, false, out var image, out var memory, out _, out _, depth: shape.Depth);
                ImageView view = default;
                try
                {
                    view = CreateImageView(image, format, type: ImageViewType.Type3D);
                    var slot = AllocateBindlessTextureSlot(view, _lightSampler);
                    light.Volumes[i] = new(image, memory, view, slot, shape.Width, shape.Height, format, bytes);
                }
                catch
                {
                    if (view.Handle != 0) DestroyRenderTargetView(view);
                    DestroyBoundImage(image, memory, default);
                    throw;
                }
            }
            return light;
        }
        catch
        {
            DestroyLightVolumes(light);
            throw;
        }
    }

    private void UpdateLightVolumes(UiLightGrid grid, ResidentLight light)
    {
        _lightRegions.Clear();
        bool discard = light.Revision == 0;
        lock (grid.Sync)
        {
            light.Place = grid.Place;
            _lightPending = true;
            light.Revision = grid.Collect(light.Revision, _lightRegions);
            if (_lightRegions.Count == 0) return;
            int cells = 0;
            foreach (var region in _lightRegions) cells = checked(cells + region.Cells);
            int bytes = checked(cells * LightCellBytes);
            CreateCompiledBuffer((ulong)bytes, BufferUsageFlags.TransferSrcBit, out var source, out var memory, out var data);
            // This frame still reads the buffer. The queue frees it once its slot comes around again.
            QueueBufferDestroy(source, default, memory);
            // Large cells come first, so every offset stays a multiple of its cell.
            int offset = 0;
            for (int i = 0; i < LightVolumes; i++)
            {
                int first = _lightBoxes.Count;
                foreach (var region in _lightRegions)
                {
                    if (region.Level != (i & 1)) continue;
                    _lightBoxes.Add(new()
                    {
                        BufferOffset = (ulong)offset,
                        ImageSubresource = new() { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1 },
                        ImageOffset = new(region.X, region.Y, region.Z),
                        ImageExtent = new((uint)region.Width, (uint)region.Height, (uint)region.Depth)
                    });
                    byte* target = (byte*)data + offset;
                    if (i < 2) grid.CopyLight(region, new Span<ulong>(target, region.Cells));
                    else if (i < 4) grid.CopySides(region, new Span<uint>(target, region.Cells));
                    else grid.CopySteady(region, new Span<ushort>(target, region.Cells));
                    offset += region.Cells * (sizeof(ulong) >> (i >> 1));
                }
                if (_lightBoxes.Count > first)
                    _lightCopies.Add(new(light.Volumes[i].Image, discard, source, first, _lightBoxes.Count - first));
            }
            _lightUploadBytes += (ulong)bytes;
            if (discard && _retiredAssets?.Remove(grid) == true) _lightReuploadBytes += (ulong)bytes;
        }
    }

    // Earlier frames can still read the volumes, and all of this frame's draws read the new cells.
    private void RecordLightCopies(CommandBuffer cb)
    {
        if (_lightCopies.Count == 0) return;
        var barriers = stackalloc ImageMemoryBarrier[LightVolumes];
        var copies = CollectionsMarshal.AsSpan(_lightCopies);
        while (copies.Length > 0)
        {
            var part = copies[..Math.Min(copies.Length, LightVolumes)];
            copies = copies[part.Length..];
            for (int i = 0; i < part.Length; i++)
                barriers[i] = PaintGroupBarrier(part[i].Target, part[i].Discard ? ImageLayout.Undefined : ImageLayout.ShaderReadOnlyOptimal,
                    ImageLayout.TransferDstOptimal, 0, AccessFlags.TransferWriteBit);
            _vk.CmdPipelineBarrier(cb, PipelineStageFlags.FragmentShaderBit, PipelineStageFlags.TransferBit, 0, 0, null, 0, null, (uint)part.Length, barriers);
            foreach (ref readonly var copy in part)
                fixed (BufferImageCopy* boxes = CollectionsMarshal.AsSpan(_lightBoxes).Slice(copy.First, copy.Count))
                    _vk.CmdCopyBufferToImage(cb, copy.Source, copy.Target, ImageLayout.TransferDstOptimal, (uint)copy.Count, boxes);
            for (int i = 0; i < part.Length; i++)
                barriers[i] = PaintGroupBarrier(part[i].Target, ImageLayout.TransferDstOptimal, ImageLayout.ShaderReadOnlyOptimal,
                    AccessFlags.TransferWriteBit, AccessFlags.ShaderReadBit);
            _vk.CmdPipelineBarrier(cb, PipelineStageFlags.TransferBit, PipelineStageFlags.FragmentShaderBit, 0, 0, null, 0, null, (uint)part.Length, barriers);
        }
    }

    private void DestroyLightVolumes(ResidentLight light)
    {
        foreach (var volume in light.Volumes)
            if (volume.Image.Handle != 0) DestroyTextureResource(volume);
    }

    private void DestroyLightGrids()
    {
        foreach (var light in _lightGrids.Values) DestroyLightVolumes(light);
        _lightGrids.Clear();
        _lightPending = false;
    }
}
