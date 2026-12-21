using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private sealed class MeshTarget
    {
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
        [FieldOffset(16)] public ulong Frame;
    }

    private Pipeline _meshShadowPipeline, _meshPostPipeline;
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
            if (command.UserData is UiMeshBatch batch && (batch.View.ShadowMap.Enabled || batch.View.PostEffects.Enabled))
            {
                first = batch;
                clip = command.ClipRect;
                break;
            }
        }
        if (first == null) return null;

        var post = first.View.PostEffects.Enabled;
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
            if (batch.View != first.View || (post && command.ClipRect != clip))
                throw new InvalidOperationException("Mesh effects require a shared view and clip within a layer.");
        }

        if (first.View.ShadowMap.Enabled)
        {
            if (_meshShadowPipeline.Handle == 0)
                fixed (Pipeline* pipeline = &_meshShadowPipeline)
                    CreateCustomDepthPipeline(LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_shadow.vert.spv"),
                        LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_shadow.frag.spv"), pipeline, DepthPass.Shadow);
            var size = first.View.ShadowMap.Resolution;
            EnsureMeshTarget(ref pass.Shadow, size, size, Format.R32Sfloat, SampleCountFlags.Count1Bit);
        }
        else ReleaseMeshTarget(ref pass.Shadow, true);

        if (post)
        {
            if (_meshPostPipeline.Handle == 0)
                fixed (Pipeline* pipeline = &_meshPostPipeline)
                    CreateCustomDepthPipeline(LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_post.vert.spv"),
                        LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh_post.frag.spv"), pipeline, DepthPass.Composite);
            var area = list.Scene3D!.Value.Viewport!.Value;
            float resolution = first.View.PostEffects.RenderScale;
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
        var bytes = CreateImage(width, height, format, ImageTiling.Optimal,
            ImageUsageFlags.SampledBit | ImageUsageFlags.ColorAttachmentBit,
            MemoryPropertyFlags.DeviceLocalBit, out var color, out var memory);
        ImageView view = default;
        try
        {
            view = CreateImageView(color, format);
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
        if (_meshShadowPipeline.Handle != 0) _vk.DestroyPipeline(_device, _meshShadowPipeline, null);
        if (_meshPostPipeline.Handle != 0) _vk.DestroyPipeline(_device, _meshPostPipeline, null);
        _meshShadowPipeline = _meshPostPipeline = default;
    }

    private void CountMeshDraw(UiMeshBatch batch)
    {
        _meshCalls++;
        _meshInstances += batch.Instances.Length;
        _meshTriangles += (long)(batch.Geometry.Indices.Length / 3) * batch.Instances.Length;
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
        var clear = new ClearValue { Color = shadow ? new(1f, 1f, 1f, 1f) : default };
        var attachment = PrepareSampledColorTarget(cb, color, target.Initialized, target.Msaa, target.MsaaView, clear);
        var depth = PrepareDepthLayerAttachment(cb, target.Depth, target.DepthView);
        var info = new RenderingInfo
        {
            SType = StructureType.RenderingInfo, RenderArea = scissor, LayerCount = 1,
            ColorAttachmentCount = 1, PColorAttachments = &attachment, PDepthAttachment = &depth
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
        foreach (ref readonly var command in list.Commands.AsSpan())
        {
            if (command.UserData is not UiMeshBatch batch || command.Opacity <= 0) continue;
            if (!_textures.TryGetValue(command.TextureId, out var texture))
                throw new InvalidOperationException("Missing texture for mesh effect pass.");
            var pipeline = shadow ? _meshShadowPipeline : SelectMeshPipeline(batch);
            if (activePipeline.Handle != pipeline.Handle)
            {
                _vk.CmdBindPipeline(cb, PipelineBindPoint.Graphics, pipeline);
                activePipeline = pipeline;
            }
            var draw = _meshDraws[batch];
            var mesh = draw.Geometry;
            var push = new MeshPush
            {
                Opacity = command.Opacity, Vertices = mesh.Vertices.Address, Frame = _meshFrameAddress + draw.Offset
            };
            var textureIndex = CommandTextureIndex(command, texture, false);
            _vk.CmdPushConstants(cb, _pipelineLayout, ShaderStageFlags.VertexBit, 16, (uint)sizeof(MeshPush), &push);
            PushTextureIndexIfNeeded(cb, textureIndex, false, ref descriptor);
            if (!shadow && batch.Material is { } material) PushMaterial(cb, material);
            if (lastIndices.Handle != mesh.Indices.Buffer.Handle)
            {
                _vk.CmdBindIndexBuffer(cb, mesh.Indices.Buffer, 0, IndexType.Uint32);
                lastIndices = mesh.Indices.Buffer;
            }
            _vk.CmdDrawIndexed(cb, (uint)batch.Geometry.Indices.Length, (uint)batch.Instances.Length, 0, 0, 0);
            _meshOffscreenCalls++;
            if (shadow) _meshShadowCalls++;
            else CountMeshDraw(batch);
        }
        FinishSampledColorTarget(cb, color.Image);
        target.Initialized = true;
    }
}
