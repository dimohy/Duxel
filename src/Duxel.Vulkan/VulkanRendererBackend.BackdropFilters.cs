using System.Numerics;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    // The graphics queue reuses a single scratch image. Each copy waits for the previous
    // fragment read. Parameter records instead live until their frame slot is available.
    private readonly Dictionary<(UiBackdropFilterProgram, bool), Pipeline> _filterPipelines = [];
    private MeshBuffer[] _filterFrames = [];
    private int _filterOffset;
    private TextureResource _filterScratch, _filterStill;
    private UiBackdropSnapshot? _filterSnapshot;
    private const uint BackdropLevels = UiBackdropFilterDraw.MaxLevel + 1;
    private (int Width, int Height, int LastLevel) _snapshotSize;
    private int _snapshotLastFrame;
    private bool _hasBackdropFilters;
    private Image _backdropGroupSource;
    private RenderingAttachmentInfo _backdropGroupAttachment;

    private void BeginBackdropFrame(UiDrawData data)
    {
        _hasBackdropFilters = (data.GetCommandFeatures() & UiDrawCommandFeatures.BackdropFilter) != 0;
        _filterOffset = 0;
        if (_filterStill.Image.Handle != 0 && (_frameIndex - _snapshotLastFrame > 1 || !_hasBackdropFilters))
        {
            _frames[_frameIndex % _frames.Length].PendingTextureDestroys.Add(new(_filterStill, _frameIndex + _frames.Length));
            _filterStill = default;
            _filterSnapshot = null;
        }
    }

    private void DestroyBackdropResources()
    {
        foreach (var pipeline in _filterPipelines.Values)
            _vk.DestroyPipeline(_device, pipeline, null);
        _filterPipelines.Clear();
        foreach (var frame in _filterFrames)
            ReleaseMeshBuffer(frame, false);
        _filterFrames = [];
        if (_filterScratch.Image.Handle != 0)
            DestroyTextureResource(_filterScratch);
        _filterScratch = default;
        if (_filterStill.Image.Handle != 0)
            DestroyTextureResource(_filterStill);
        _filterStill = default;
        _filterSnapshot = null;
    }

    private Pipeline BackdropPipeline(UiBackdropFilterProgram program, bool depth)
    {
        if (_filterPipelines.TryGetValue((program, depth), out var pipeline))
            return pipeline;
        CreateCustomDepthPipeline(LoadEmbeddedShader("Duxel.Vulkan.Shaders.backdrop_filter.vert.spv"),
            program.Code, &pipeline, depth ? DepthPass.Composite : DepthPass.Filter);
        _filterPipelines.Add((program, depth), pipeline);
        return pipeline;
    }

    private void EnsureBackdropScratch(ref TextureResource scratch, int width, int height)
    {
        if (scratch.Image.Handle != 0 && scratch.Width >= width
            && scratch.Height >= height && scratch.Format == _swapchainFormat)
            return;

        width = Math.Max(scratch.Width, (width + 63) & ~63);
        height = Math.Max(scratch.Height, (height + 63) & ~63);
        var bytes = CreateImage(width, height, _swapchainFormat, ImageTiling.Optimal,
            ImageUsageFlags.SampledBit | ImageUsageFlags.TransferDstBit | ImageUsageFlags.TransferSrcBit,
            MemoryPropertyFlags.DeviceLocalBit, out var image, out var memory, mipLevels: BackdropLevels);
        var view = default(ImageView);
        try
        {
            view = CreateImageView(image, _swapchainFormat, mipLevels: BackdropLevels);
            var slot = AllocateBindlessTextureSlot(view, false);
            if (scratch.Image.Handle != 0)
                _frames[_frameIndex % _frames.Length].PendingTextureDestroys.Add(new(scratch, _frameIndex + _frames.Length));
            scratch = new(image, memory, view, slot, width, height, _swapchainFormat, bytes);
        }
        catch
        {
            if (view.Handle != 0)
                _vk.DestroyImageView(_device, view, null);
            DestroyBoundImage(image, memory, default);
            throw;
        }
    }

    // Build only the levels that a wide blur needs. Keep the copy and all reductions
    // on the graphics queue. Each 2x2 footprint must be inside this capture, including
    // when a small dialog reuses a scratch allocation from a full-screen transition.
    private void FinishBackdropCopy(CommandBuffer cb, Image image, int width, int height, int lastLevel)
    {
        var barrier = PaintGroupBarrier(image, ImageLayout.TransferDstOptimal, ImageLayout.TransferSrcOptimal,
            AccessFlags.TransferWriteBit, AccessFlags.TransferReadBit);
        for (uint level = 0; level < lastLevel; level++)
        {
            barrier.SubresourceRange.BaseMipLevel = level;
            _vk.CmdPipelineBarrier(cb, PipelineStageFlags.TransferBit, PipelineStageFlags.TransferBit,
                0, 0, null, 0, null, 1, &barrier);
            width >>= 1;
            height >>= 1;
            var blit = new ImageBlit
            {
                SrcSubresource = new() { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1, MipLevel = level },
                DstSubresource = new() { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1, MipLevel = level + 1 },
                SrcEnd = new(width * 2, height * 2, 1),
                DstEnd = new(width, height, 1)
            };
            _vk.CmdBlitImage(cb, image, ImageLayout.TransferSrcOptimal, image, ImageLayout.TransferDstOptimal, 1, &blit, Filter.Linear);
        }

        var ready = stackalloc ImageMemoryBarrier[2];
        ready[0] = PaintGroupBarrier(image, ImageLayout.TransferDstOptimal, ImageLayout.ShaderReadOnlyOptimal,
            AccessFlags.TransferWriteBit, AccessFlags.ShaderReadBit);
        ready[0].SubresourceRange.BaseMipLevel = (uint)lastLevel;
        ready[0].SubresourceRange.LevelCount = BackdropLevels - (uint)lastLevel;
        if (lastLevel > 0)
        {
            ready[1] = PaintGroupBarrier(image, ImageLayout.TransferSrcOptimal, ImageLayout.ShaderReadOnlyOptimal,
                AccessFlags.TransferReadBit | AccessFlags.TransferWriteBit, AccessFlags.ShaderReadBit);
            ready[1].SubresourceRange.LevelCount = (uint)lastLevel;
        }
        _vk.CmdPipelineBarrier(cb, PipelineStageFlags.TransferBit, PipelineStageFlags.FragmentShaderBit,
            0, 0, null, 0, null, lastLevel > 0 ? 2u : 1u, ready);
    }

    private ulong WriteBackdropParameters(UiBackdropFilterDraw filter, in UiDrawCommand command,
        in CommandFrameContext context, Vector2 origin, Vector4 region, in TextureResource scratch, int lastLevel)
    {
        const int vectors = 4 + UiBackdropFilterDraw.Capacity;
        const int size = 16 * vectors;
        if (_filterFrames.Length < _frames.Length)
            Array.Resize(ref _filterFrames, _frames.Length);
        ref var frame = ref _filterFrames[_frameIndex % _frames.Length];
        if (_filterOffset + size > frame.Capacity)
        {
            var next = AllocateMeshBuffer(Math.Max(size * 16, checked(frame.Capacity * 2)));
            ReleaseMeshBuffer(frame, true);
            frame = next;
            _filterOffset = 0;
        }
        var output = new Span<Vector4>((byte*)frame.Data + _filterOffset, vectors);
        output[0] = new(context.FramebufferWidth, context.FramebufferHeight, context.ClipScaleX, context.ClipScaleY);
        output[1] = new(origin, filter.Bounds.Width, filter.Bounds.Height);
        output[2] = new(command.Opacity, scratch.Width, scratch.Height, lastLevel);
        output[3] = region;
        filter.Parameters.CopyTo(output[4..]);
        output[(4 + filter.Parameters.Length)..].Clear();
        ulong address = frame.Address + (ulong)_filterOffset;
        _filterOffset += size;
        return address;
    }

    private static UiRect BackdropSourcePixels(UiBackdropFilterDraw filter, in UiDrawCommand command,
        in CommandFrameContext context, out Vector2 origin)
    {
        var bounds = filter.Bounds;
        origin = new Vector2((bounds.X + command.Translation.X - context.ClipOffsetX) * context.ClipScaleX,
            (bounds.Y + command.Translation.Y - context.ClipOffsetY) * context.ClipScaleY);
        var margin = filter.SampleMargin;
        int x = (int)MathF.Max(0, MathF.Floor(origin.X - margin * context.ClipScaleX));
        int y = (int)MathF.Max(0, MathF.Floor(origin.Y - margin * context.ClipScaleY));
        int w = (int)MathF.Min(context.FramebufferWidth, MathF.Ceiling(origin.X + (bounds.Width + margin) * context.ClipScaleX)) - x;
        int h = (int)MathF.Min(context.FramebufferHeight, MathF.Ceiling(origin.Y + (bounds.Height + margin) * context.ClipScaleY)) - y;
        return new(x, y, w, h);
    }

    private void RecordBackdropFilter(UiBackdropFilterDraw filter, in UiDrawCommand command, uint imageIndex,
        in CommandFrameContext context, ref CommandRecordingState state)
    {
        var cb = context.CommandBuffer;
        var sourcePixels = BackdropSourcePixels(filter, in command, in context, out var origin);
        int x = (int)sourcePixels.X, y = (int)sourcePixels.Y, w = (int)sourcePixels.Width, h = (int)sourcePixels.Height;
        if (w <= 0 || h <= 0)
            return;
        var group = _backdropGroupSource.Handle != 0;
        var pipeline = BackdropPipeline(filter.Program, !group && _frameUsesDepthLayers);
        var snapshot = filter.Snapshot;
        ref var scratch = ref (snapshot is null ? ref _filterScratch : ref _filterStill);
        int lastLevel = Math.Min(filter.LastLevel, BitOperations.Log2((uint)Math.Min(w, h)));
        bool capture = snapshot is null || _filterSnapshot != snapshot ||
            _snapshotSize != (w, h, lastLevel) || scratch.Format != _swapchainFormat;
        EnsureBackdropScratch(ref scratch, w, h);
        var address = WriteBackdropParameters(filter, in command, in context, origin, new(x, y, w, h), in scratch, lastLevel);
        if (snapshot is not null)
        {
            _filterSnapshot = snapshot;
            _snapshotLastFrame = _frameIndex;
            _snapshotSize = (w, h, lastLevel);
        }
        if (capture)
        {
            EndRendering(cb);
            var source = group ? _backdropGroupSource : _swapchainImages[imageIndex];
            TransitionImageLayout(cb, source, ImageLayout.ColorAttachmentOptimal, ImageLayout.TransferSrcOptimal);
            var image = scratch.Image;
            var barrier = PaintGroupBarrier(image, ImageLayout.Undefined, ImageLayout.TransferDstOptimal,
                AccessFlags.ShaderReadBit, AccessFlags.TransferWriteBit);
            barrier.SubresourceRange.LevelCount = BackdropLevels;
            _vk.CmdPipelineBarrier(cb, PipelineStageFlags.FragmentShaderBit, PipelineStageFlags.TransferBit,
                0, 0, null, 0, null, 1, &barrier);
            var layers = new ImageSubresourceLayers { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1 };
            var copy = new ImageCopy
            {
                SrcSubresource = layers,
                SrcOffset = new Offset3D { X = x, Y = y },
                DstSubresource = layers,
                Extent = new Extent3D { Width = (uint)w, Height = (uint)h, Depth = 1 }
            };
            _vk.CmdCopyImage(cb, source, ImageLayout.TransferSrcOptimal, image, ImageLayout.TransferDstOptimal, 1, &copy);
            TransitionImageLayout(cb, source, ImageLayout.TransferSrcOptimal, ImageLayout.ColorAttachmentOptimal);
            FinishBackdropCopy(cb, image, w, h, lastLevel);
            if (_msaaSampleCount != SampleCountFlags.Count1Bit)
                SynchronizeRepairAttachments(cb);
            if (group)
            {
                var attachment = _backdropGroupAttachment;
                attachment.LoadOp = AttachmentLoadOp.Load;
                var rendering = new RenderingInfo
                {
                    SType = StructureType.RenderingInfo,
                    RenderArea = new(new(0, 0), new((uint)context.FramebufferWidthPixels, (uint)context.FramebufferHeightPixels)),
                    LayerCount = 1,
                    ColorAttachmentCount = 1,
                    PColorAttachments = &attachment
                };
                BeginRendering(cb, &rendering, rendering.RenderArea.Extent);
            }
            else
                BeginRenderArea(cb, imageIndex, _frameUsesDepthLayers, resume: true);
        }

        ApplyPaintPipeline(cb, false, false, ref state.Pipeline, mesh: pipeline);
        PushPrimitiveAddressIfNeeded(cb, address, context.ProfileEnabled, ref state.BufferBinding);
        PushTextureIndexIfNeeded(cb, scratch.SlotIndex, context.ProfileEnabled, ref state.Descriptor);
        var start = BeginFrameProfileTiming(context.ProfileEnabled);
        _vk.CmdDraw(cb, 3, 1, 0, 0);
        RecordDrawCallProfile(context.ProfileEnabled, start, ref state.DrawDispatch);
    }
}
