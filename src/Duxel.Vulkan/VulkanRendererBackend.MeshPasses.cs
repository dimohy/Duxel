using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private sealed class MeshTarget
    {
        // A shadow map samples its depth image directly and has no other attachment.
        public TextureResource Color;
        public SampleCountFlags Samples;
        public Image Msaa, Depth;
        public ImageView MsaaView, DepthView;
        public DeviceMemory MsaaMemory, DepthMemory;
        public ulong MsaaBytes, DepthBytes;
        public bool Initialized;

        public RetiredRenderTargets Attachments => new([], Msaa, MsaaView, MsaaMemory, MsaaBytes,
            [Depth], [DepthView], [DepthMemory], DepthBytes);
    }

    // One set of targets per active viewport. The graphics queue barriers order the reads
    // and writes across submissions, so we do not need full-size images per frame in flight.
    private sealed class MeshPass
    {
        public UiDrawList? List;
        public UiMeshBatch? First;
        public MeshTarget? Shadow, Post;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct MeshPush
    {
        [FieldOffset(0)] public float Opacity;
        [FieldOffset(8)] public ulong Vertices;
        [FieldOffset(16)] public ulong Instances;
    }

    private readonly Pipeline[] _meshShadowPipelines = new Pipeline[4];
    private Pipeline _meshPostPipeline;
    private readonly List<MeshPass> _meshPasses = [];
    private int _meshPassCount, _meshOffscreenCalls, _meshShadowCalls, _meshPostPasses;
    private ulong _meshEffectTargetBytes;
    private long _meshColorPixels;

    private void ResetMeshPasses()
    {
        _meshPassCount = _meshOffscreenCalls = _meshShadowCalls = _meshPostPasses = 0;
        _meshEffectTargetBytes = 0;
        _meshColorPixels = 0;
    }

    private MeshPass? PrepareMeshPass(UiDrawList list, UiVector2 scale)
    {
        var commands = list.Commands.AsSpan();
        UiMeshBatch? first = null;
        UiRect clip = default;
        foreach (ref readonly var command in commands)
        {
            if (command.UserData is UiMeshBatch batch && (batch.SharedView.Value.ShadowMap.Enabled || batch.SharedView.Value.PostEffects.Enabled))
            {
                first = batch;
                clip = command.ClipRect;
                break;
            }
        }
        if (first == null) return null;

        var shared = first.SharedView;
        ref readonly var view = ref shared.Value;
        var post = view.PostEffects.Enabled;
        if (_meshPasses.Count == _meshPassCount) _meshPasses.Add(new());
        var pass = _meshPasses[_meshPassCount++];
        pass.List = list;
        pass.First = first;
        foreach (ref readonly var command in commands)
        {
            // Clip and texture changes may emit empty delimiters, just as in the main draw schedule.
            if (command.ElementCount == 0 && command.Callback is null) continue;
            if (command.UserData is not UiMeshBatch batch)
            {
                if (post) throw new InvalidOperationException($"Post-processing requires a separate mesh-only layer. Found {command.Kind}, elements={command.ElementCount}.");
                continue;
            }
            if ((batch.SharedView != shared && batch.SharedView.Value != view) || (post && command.ClipRect != clip))
                throw new InvalidOperationException("Mesh effects require a shared view and clip within a layer.");
        }

        if (view.ShadowMap.Enabled)
        {
            var size = view.ShadowMap.Resolution;
            EnsureMeshTarget(ref pass.Shadow, size, size, Format.D32Sfloat, SampleCountFlags.Count1Bit);
        }
        else ReleaseMeshTarget(ref pass.Shadow, true);

        if (post)
        {
            if (_meshPostPipeline.Handle == 0)
                fixed (Pipeline* pipeline = &_meshPostPipeline)
                    CreateCustomDepthPipeline(LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_post.vert.spv"),
                        LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_post.frag.spv"), pipeline, DepthPass.Composite);
            var area = list.Scene3D!.Value.Viewport!.Value;
            float resolution = view.PostEffects.RenderScale;
            int Size(float pixels) => Math.Max(1, checked((int)MathF.Round(MathF.Round(pixels) * resolution, MidpointRounding.AwayFromZero)));
            int width = Size(area.Width * scale.X), height = Size(area.Height * scale.Y);
            _meshColorPixels += (long)width * height;
            EnsureMeshTarget(ref pass.Post, width, height, _swapchainFormat, _msaaSampleCount);
        }
        else ReleaseMeshTarget(ref pass.Post, true);
        return pass;
    }

    private void EnsureMeshTarget(ref MeshTarget? target, int width, int height, Format format, SampleCountFlags samples)
    {
        if ((uint)width > _maxImageDimension2D || (uint)height > _maxImageDimension2D)
            throw new InvalidOperationException("Mesh target exceeds the device image limit.");
        if (target is null || target.Color.Width != width || target.Color.Height != height ||
            target.Samples != samples || target.Color.Format != format)
        {
            ReleaseMeshTarget(ref target, true);
            target = CreateMeshTarget(width, height, format, samples);
        }
        _meshEffectTargetBytes += target.Color.AllocationBytes + target.DepthBytes + target.MsaaBytes;
    }

    private MeshTarget CreateMeshTarget(int width, int height, Format format, SampleCountFlags samples)
    {
        var target = new MeshTarget { Samples = samples };
        bool depthOnly = format == Format.D32Sfloat;
        var bytes = CreateImage(width, height, format, ImageTiling.Optimal,
            ImageUsageFlags.SampledBit | (depthOnly ? ImageUsageFlags.DepthStencilAttachmentBit : ImageUsageFlags.ColorAttachmentBit),
            MemoryPropertyFlags.DeviceLocalBit, out var color, out var memory);
        ImageView view = default;
        try
        {
            view = CreateImageView(color, format, aspect: depthOnly ? ImageAspectFlags.DepthBit : ImageAspectFlags.ColorBit);
            if (depthOnly)
            {
                target.Color = new(color, memory, view, AllocateBindlessTextureSlot(view, false), width, height, format, bytes);
                return target;
            }
            if (samples != SampleCountFlags.Count1Bit)
            {
                target.MsaaBytes = CreateImage(width, height, format, ImageTiling.Optimal,
                    ImageUsageFlags.TransientAttachmentBit | ImageUsageFlags.ColorAttachmentBit,
                    MemoryPropertyFlags.DeviceLocalBit, out target.Msaa, out target.MsaaMemory, samples);
                target.MsaaView = CreateImageView(target.Msaa, format);
            }
            target.DepthBytes = CreateImage(width, height, Format.D32Sfloat, ImageTiling.Optimal,
                ImageUsageFlags.DepthStencilAttachmentBit, MemoryPropertyFlags.DeviceLocalBit,
                out target.Depth, out target.DepthMemory, samples);
            target.DepthView = CreateImageView(target.Depth, Format.D32Sfloat, aspect: ImageAspectFlags.DepthBit);
            var slot = AllocateBindlessTextureSlot(view, false);
            target.Color = new(color, memory, view, slot, width, height, format, bytes);
            return target;
        }
        catch
        {
            if (view.Handle != 0) DestroyRenderTargetView(view);
            DestroyBoundImage(color, memory, default);
            DestroyRetiredRenderTargets(target.Attachments);
            throw;
        }
    }

    private void ReleaseMeshTarget(ref MeshTarget? target, bool deferred)
    {
        if (target is null) return;
        if (deferred)
        {
            _frames[_frameIndex % _frames.Length].PendingTextureDestroys.Add(new(target.Color, _frameIndex + _frames.Length));
            QueueRetiredRenderTargets(target.Attachments);
        }
        else
        {
            DestroyTextureResource(target.Color);
            DestroyRetiredRenderTargets(target.Attachments);
        }
        target = null;
    }

    private void TrimMeshPasses()
    {
        while (_meshPasses.Count > _meshPassCount)
        {
            var pass = _meshPasses[^1];
            ReleaseMeshTarget(ref pass.Shadow, true);
            ReleaseMeshTarget(ref pass.Post, true);
            _meshPasses.RemoveAt(_meshPasses.Count - 1);
        }
    }

    private void DestroyMeshPasses()
    {
        foreach (var pass in _meshPasses)
        {
            ReleaseMeshTarget(ref pass.Shadow, false);
            ReleaseMeshTarget(ref pass.Post, false);
        }
        _meshPasses.Clear();
        ResetMeshPasses();
        DestroyPipelines(_meshShadowPipelines);
        if (_meshPostPipeline.Handle != 0) _vk.DestroyPipeline(_device, _meshPostPipeline, null);
        _meshPostPipeline = default;
    }

    private void CountMeshDraw(UiMeshBatch batch)
    {
        _meshCalls++;
        _meshInstances += batch.CameraCount;
        _meshTriangles += (long)(batch.Geometry.Indices.Length / 3) * batch.CameraCount;
    }

    /// <summary>Solid casters need no fragment stage. The depth test alone writes the map.</summary>
    private Pipeline GetShadowPipeline(bool solid, bool skinned)
    {
        int index = (solid ? 1 : 0) + (skinned ? 2 : 0);
        if (_meshShadowPipelines[index].Handle == 0)
            fixed (Pipeline* pipeline = &_meshShadowPipelines[index])
                CreateCustomDepthPipeline(LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_shadow.vert.spv"),
                    solid ? [] : LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_shadow.frag.spv"), pipeline, DepthPass.Shadow, solid, skinned);
        return _meshShadowPipelines[index];
    }

    private void PushMeshView(CommandBuffer cb, ulong address) =>
        _vk.CmdPushConstants(cb, _pipelineLayout, MeshStages, MeshViewPushOffset, sizeof(ulong), &address);

    private void PushJoints(CommandBuffer cb, UiMeshBatch batch, in MeshDraw draw)
    {
        ulong address = _meshFrameAddress + (ulong)draw.Instances + (ulong)(batch.Instances.Length * sizeof(UiMeshInstance));
        _vk.CmdPushConstants(cb, _pipelineLayout, MeshStages, MeshViewPushOffset + sizeof(ulong), sizeof(ulong), &address);
    }

    private void RecordMeshPasses(CommandBuffer cb)
    {
        foreach (var pass in _meshPasses)
        {
            if (pass.Shadow != null) RecordMeshTarget(cb, pass.List!, pass.Shadow, shadow: true);
            if (pass.Post != null) RecordMeshTarget(cb, pass.List!, pass.Post, shadow: false);
        }
    }

    private void RecordMeshTarget(CommandBuffer cb, UiDrawList list, MeshTarget target, bool shadow)
    {
        var color = target.Color;
        var extent = new Extent2D((uint)color.Width, (uint)color.Height);
        var scissor = new Rect2D(new(0, 0), extent);
        var viewport = new Viewport(0, 0, color.Width, color.Height, 0, 1);
        var attachment = shadow ? default : PrepareSampledColorTarget(cb, color, target.Initialized, target.Msaa, target.MsaaView, default);
        var depth = shadow ? PrepareSampledDepthTarget(cb, target) : PrepareDepthLayerAttachment(cb, target.Depth, target.DepthView);
        var info = new RenderingInfo
        {
            SType = StructureType.RenderingInfo, RenderArea = scissor, LayerCount = 1,
            ColorAttachmentCount = shadow ? 0u : 1u, PColorAttachments = shadow ? null : &attachment, PDepthAttachment = &depth
        };
        BeginRendering(cb, &info, extent, color.Format, target.Samples);
        BindGlobalBindlessTextureSet(cb);
        Pipeline activePipeline = default;
        _vk.CmdSetViewport(cb, 0, 1, &viewport);
        _vk.CmdSetScissor(cb, 0, 1, &scissor);
        // Offscreen passes have their own binding state. Reuse repeated
        // textures and index buffers within a pass only.
        CommandDescriptorState descriptor = default;
        Buffer lastIndices = default;
        int lastView = -1;
        foreach (ref readonly var command in list.Commands.AsSpan())
        {
            if (command.UserData is not UiMeshBatch batch || command.Opacity <= 0) continue;
            int first = shadow ? batch.ShadowStart : 0, count = shadow ? batch.Instances.Length - first : batch.CameraCount;
            if (count == 0) continue;
            ref readonly var draw = ref CollectionsMarshal.GetValueRefOrNullRef(_meshDraws, batch);
            bool skinned = !batch.Joints.IsEmpty;
            var pipeline = shadow ? GetShadowPipeline(draw.Solid, skinned) : SelectMeshPipeline(batch, draw.Solid && command.Opacity >= 1, draw.Light >= 0);
            if (activePipeline.Handle != pipeline.Handle)
            {
                _vk.CmdBindPipeline(cb, PipelineBindPoint.Graphics, pipeline);
                activePipeline = pipeline;
            }
            var mesh = draw.Geometry;
            var push = new MeshPush
            {
                Opacity = command.Opacity, Vertices = mesh.Vertices.Address, Instances = _meshFrameAddress + (ulong)draw.Instances
            };
            _vk.CmdPushConstants(cb, _pipelineLayout, ShaderStageFlags.VertexBit, 16, (uint)sizeof(MeshPush), &push);
            if (lastView != draw.View) PushMeshView(cb, _meshFrameAddress + (ulong)(lastView = draw.View));
            if (skinned) PushJoints(cb, batch, draw);
            if (!shadow || !draw.Solid)
            {
                if (!_textures.TryGetValue(command.TextureId, out var texture))
                    throw new InvalidOperationException("Missing texture for mesh effect pass.");
                PushTextureIndexIfNeeded(cb, CommandTextureIndex(command, texture, false), false, ref descriptor);
            }
            if (!shadow && batch.Material is { } material) PushMaterial(cb, material);
            if (lastIndices.Handle != mesh.Indices.Buffer.Handle)
            {
                _vk.CmdBindIndexBuffer(cb, mesh.Indices.Buffer, 0, IndexType.Uint32);
                lastIndices = mesh.Indices.Buffer;
            }
            _vk.CmdDrawIndexed(cb, (uint)batch.Geometry.Indices.Length, (uint)count, 0, 0, (uint)first);
            _meshOffscreenCalls++;
            if (shadow) _meshShadowCalls++;
            else CountMeshDraw(batch);
        }
        if (shadow) FinishSampledDepthTarget(cb, color.Image);
        else FinishSampledColorTarget(cb, color.Image);
        target.Initialized = true;
    }

    private const PipelineStageFlags DepthStages = PipelineStageFlags.EarlyFragmentTestsBit | PipelineStageFlags.LateFragmentTestsBit;

    private RenderingAttachmentInfo PrepareSampledDepthTarget(CommandBuffer cb, MeshTarget target)
    {
        // A previous submission may still read the map.
        var barrier = DepthTargetBarrier(target.Color.Image,
            target.Initialized ? ImageLayout.ShaderReadOnlyOptimal : ImageLayout.Undefined, ImageLayout.DepthStencilAttachmentOptimal,
            target.Initialized ? AccessFlags.ShaderReadBit : 0,
            AccessFlags.DepthStencilAttachmentReadBit | AccessFlags.DepthStencilAttachmentWriteBit);
        _vk.CmdPipelineBarrier(cb, PipelineStageFlags.FragmentShaderBit | DepthStages, DepthStages, 0, 0, null, 0, null, 1, &barrier);
        return new RenderingAttachmentInfo
        {
            SType = StructureType.RenderingAttachmentInfo,
            ImageView = target.Color.View,
            ImageLayout = ImageLayout.DepthStencilAttachmentOptimal,
            LoadOp = AttachmentLoadOp.Clear,
            StoreOp = AttachmentStoreOp.Store,
            ClearValue = new ClearValue { DepthStencil = new ClearDepthStencilValue { Depth = 1f } }
        };
    }

    private void FinishSampledDepthTarget(CommandBuffer cb, Image image)
    {
        EndRendering(cb);
        var barrier = DepthTargetBarrier(image, ImageLayout.DepthStencilAttachmentOptimal, ImageLayout.ShaderReadOnlyOptimal,
            AccessFlags.DepthStencilAttachmentWriteBit, AccessFlags.ShaderReadBit);
        _vk.CmdPipelineBarrier(cb, DepthStages, PipelineStageFlags.FragmentShaderBit, 0, 0, null, 0, null, 1, &barrier);
    }

    private static ImageMemoryBarrier DepthTargetBarrier(Image image, ImageLayout from, ImageLayout to,
        AccessFlags source, AccessFlags destination) => PaintGroupBarrier(image, from, to, source, destination) with
        {
            SubresourceRange = new(ImageAspectFlags.DepthBit, 0, 1, 0, 1)
        };
}
